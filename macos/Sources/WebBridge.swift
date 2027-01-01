import AppKit
import Foundation
import WebKit

/// Adapts the existing Windows WebView message protocol without trusting paths
/// from document JavaScript. Every writable document originates in a native picker.
@MainActor
final class FederBridge {
    weak var owner: FederAppDelegate?
    private struct CopyTransfer { var name: String; var expected: Int; var data = Data() }
    private var copies: [UUID: CopyTransfer] = [:]
    private var copyPicking = Set<UUID>()
    private struct Prompt { let tabID: UUID; let completion: (Bool) -> Void }
    private var prompts: [String: Prompt] = [:]
    private var approvedRestore: [UUID: String] = [:]
    init(owner: FederAppDelegate) { self.owner = owner }
    static func bootstrapScript(in bundle: Bundle = .main) throws -> String {
        guard let resources = bundle.resourceURL else { throw BridgeError.message("Application resources are missing.") }
        let testing = ProcessInfo.processInfo.arguments.contains("--self-test")
        let preferences = testing ? [:] : (UserDefaults.standard.dictionary(forKey: "FederWebPreferences") ?? [:])
        let polyfills = try String(contentsOf: resources.appendingPathComponent("site/web/mac-polyfills.js"), encoding: .utf8)
        return polyfills + ";\n" + "globalThis.FEDER_MAC_TESTING=" + (testing ? "true" : "false") + ";globalThis.FEDER_MAC_PREFERENCES=" + json(preferences) + ";\n" + (try String(contentsOf: resources.appendingPathComponent("site/web/mac-bridge.js"), encoding: .utf8))
    }
    enum BridgeError: LocalizedError {
        case message(String)
        var errorDescription: String? { if case let .message(text) = self { return text }; return nil }
    }
    static func json(_ value: Any) -> String {
        guard let data = try? JSONSerialization.data(withJSONObject: value, options: [.fragmentsAllowed]),
              let text = String(data: data, encoding: .utf8) else { return "null" }
        return text
    }
    private func iso(_ date: Date) -> String { ISO8601DateFormatter().string(from: date) }
    func open(_ url: URL, in tab: FederTab) {
        guard let owner else { return }
        do {
            guard tab.document?.writing != true else { throw BridgeError.message("Please wait for saving to finish.") }
            let state = try owner.fileService.open(url: url)
            let bytes = try owner.fileService.read(state)
            tab.document = state; tab.fileURL = state.url
            tab.run("window.federMacBeginOpen(\(Self.json(state.url.lastPathComponent)))") { [weak self, weak tab] _, error in
                guard let self, let tab else { return }
                if let error { self.fail(error, in: tab); return }
                self.feed(bytes, offset: 0, in: tab)
            }
        } catch { fail(error, in: tab) }
    }
    private func feed(_ bytes: Data, offset: Int, in tab: FederTab) {
        if offset == bytes.count {
            tab.run("window.federMacEndOpen()") { [weak self, weak tab] _, error in
                if let error, let self, let tab { self.fail(error, in: tab) }
            }; return
        }
        let end = min(offset + 524288, bytes.count)
        let chunk = bytes.subdata(in: offset..<end).base64EncodedString()
        tab.run("window.federMacOpenChunk(\(Self.json(chunk)))") { [weak self, weak tab] _, error in
            guard let self, let tab else { return }
            if let error { self.fail(error, in: tab); return }
            self.feed(bytes, offset: end, in: tab)
        }
    }
    private func fail(_ error: Error, in tab: FederTab) {
        if let state = tab.document { owner?.fileService.abort(state) }
        copies.removeValue(forKey: tab.id)
        tab.reply(["action":"error", "message": error.localizedDescription])
    }
    private func document(_ tab: FederTab) throws -> FederDocumentState {
        guard let state = tab.document else { throw BridgeError.message("Choose a local PDF first.") }; return state
    }
    func handle(_ body: Any, from tab: FederTab) {
        guard let owner, let message = body as? String, message.utf8.count <= 800000 else { return }
        do {
            switch message {
            case "ready":
                guard !tab.ready else { return }; tab.ready = true
                if let url = tab.fileURL { open(url, in: tab) }
            case "file":
                let state = try document(tab)
                let date = (try? state.url.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? Date()
                tab.reply(["action":"load", "spot": tab.position as Any? ?? NSNull(), "saved":iso(date)])
                owner.refreshTabs()
            case "open": owner.fileService.chooseOpen(window: tab.webView.window) { [weak owner] urls in owner?.open(urls) }
            case "new": _ = owner.addTab()
            case "close": owner.closeTab(tab)
            case "begin": try owner.fileService.begin(try document(tab)); tab.reply(["action":"next"])
            case "end":
                let date = try owner.fileService.finish(try document(tab))
                tab.reply(["action":"saved", "saved":iso(date)]); owner.refreshTabs()
            case "abort": if let state = tab.document { owner.fileService.abort(state) }
            case "reset":
                if tab.document?.writing != true { tab.document = nil; tab.fileURL = nil; tab.position = nil; owner.refreshTabs() }
            case "history": tab.reply(["action":"history", "list":try owner.fileService.history(try document(tab))])
            case "usage": tab.reply(try owner.fileService.usage().merging(["action":"usage"], uniquingKeysWith: { _, new in new }))
            case "theme:light": owner.setTheme(true)
            case "theme:dark": owner.setTheme(false)
            case "checkUpdates": owner.checkUpdates(from: tab)
            case "copyAbort": copies.removeValue(forKey: tab.id)
            case "copyEnd":
                guard let transfer = copies.removeValue(forKey: tab.id), transfer.data.count == transfer.expected else { throw BridgeError.message("Copy transfer was incomplete.") }
                copyPicking.insert(tab.id)
                owner.fileService.chooseSave(window: tab.webView.window, suggestedName: transfer.name) { [weak self, weak tab] url in
                    guard let self, let tab else { return }; self.copyPicking.remove(tab.id)
                    guard let url else { return }
                    do {
                        if url.standardizedFileURL == tab.fileURL?.standardizedFileURL { throw BridgeError.message("Use Save to write the original. Choose another name for a copy.") }
                        try self.owner?.fileService.saveCopy(transfer.data, to: url)
                        tab.reply(["action":"notice", "text":"Copy saved."])
                    } catch { tab.reply(["action":"notice", "text":error.localizedDescription]) }
                }
            default:
                if message.hasPrefix("preferences:") {
                    let text = String(message.dropFirst(12))
                    if text.utf8.count <= 65536, let data = text.data(using:.utf8), let preferences = try JSONSerialization.jsonObject(with:data) as? [String:String], preferences.count <= 32 {
                        let allowed = Set(["federPens","federAuto","federSaveDetail","federScale","federTheme","federToolLabels","federCanvas","federKeys","saveDelay","startZoom","textColor","textSize","shapeColor","shapeWidth","lastShape"])
                        guard preferences.keys.allSatisfy({allowed.contains($0)}), preferences.values.allSatisfy({$0.utf8.count <= 8192}) else { return }
                        if !ProcessInfo.processInfo.arguments.contains("--self-test") { UserDefaults.standard.set(preferences, forKey:"FederWebPreferences") }
                    }
                } else if message.hasPrefix("data:") {
                    try owner.fileService.append(base64:String(message.dropFirst(5)), to:document(tab)); tab.reply(["action":"next"])
                } else if message.hasPrefix("spot:") {
                    let value = String(message.dropFirst(5))
                    if value.utf8.count < 8192, let data = value.data(using:.utf8), (try? JSONSerialization.jsonObject(with:data)) is [String:Any] {
                        tab.position = value; tab.document?.spot = value
                    }
                } else if message.hasPrefix("tab:") {
                    let command = String(message.dropFirst(4))
                    if ["group","new","close","next","prev","reopen","1","2","3","4","5","6","7","8","9"].contains(command) { owner.shortcut(command, from:tab) }
                } else if message.hasPrefix("language:") {
                    let language = String(message.dropFirst(9))
                    if ["system","de","en","fr","it","es","pt","nl","pl"].contains(language) { owner.languageChanged(language) }
                } else if message.hasPrefix("limits:") {
                    let parts = message.dropFirst(7).split(separator:",")
                    if parts.count == 2, let count = Int(parts[0]), let mb = Int(parts[1]) {
                        try owner.fileService.setLimits(count:count, megabytes:mb)
                        tab.reply(try owner.fileService.usage().merging(["action":"usage"], uniquingKeysWith:{ _, new in new }))
                    }
                } else if message.hasPrefix("scale:"), let scale = Double(message.dropFirst(6)) {
                    tab.webView.pageZoom = min(1.6,max(0.9,scale/100))
                } else if message.hasPrefix("spell:") {
                    let parts = message.dropFirst(6).split(separator:":", maxSplits:1)
                    if parts.count == 2, let ticket = Int(parts[0]), parts[1].count <= 80 {
                        let word = String(parts[1])
                        let guesses = NSSpellChecker.shared.guesses(forWordRange:NSRange(location:0,length:word.utf16.count), in:word, language:nil, inSpellDocumentWithTag:0) ?? []
                        tab.reply(["action":"spell","ticket":ticket,"suggestions":Array(guesses.prefix(8))])
                    }
                } else if message.hasPrefix("restorePrompt:") {
                    let id = String(message.dropFirst(14)), state = try document(tab)
                    guard !state.writing, try owner.fileService.history(state).contains(where:{ ($0["id"] as? String) == id }) else { return }
                    prompt("Restore this version?", detail:"The current saved PDF will remain in history.", in:tab) { [weak self, weak tab] yes in
                        guard yes, let self, let tab else { return }; self.approvedRestore[tab.id] = id
                        tab.reply(["action":"restore-approved","id":id])
                    }
                } else if message.hasPrefix("restore:") {
                    let id = String(message.dropFirst(8))
                    guard approvedRestore.removeValue(forKey:tab.id) == id else { throw BridgeError.message("Restore was not confirmed.") }
                    let state = try document(tab); _ = try owner.fileService.restore(id:id, in:state)
                    tab.document = nil; tab.ready = false; tab.webView.reload()
                } else if message.hasPrefix("federModal:") {
                    guard let data = String(message.dropFirst(11)).data(using:.utf8),
                          let response = try JSONSerialization.jsonObject(with:data) as? [String:Any],
                          let id = response["id"] as? String, let pending = prompts[id], pending.tabID == tab.id else { return }
                    prompts.removeValue(forKey:id); pending.completion(response["value"] as? String == "yes")
                } else if message.hasPrefix("copyBegin:") {
                    guard copies[tab.id] == nil, !copyPicking.contains(tab.id),
                          let data = String(message.dropFirst(10)).data(using:.utf8),
                          let value = try JSONSerialization.jsonObject(with:data) as? [String:Any],
                          let name = value["name"] as? String, let size = value["size"] as? Int,
                          size > 0, size <= 536870912, name.count <= 255, !name.contains("/"), !name.contains("\\"), name.lowercased().hasSuffix(".pdf") else { throw BridgeError.message("Invalid copy request.") }
                    copies[tab.id] = CopyTransfer(name:name, expected:size)
                } else if message.hasPrefix("copyData:") {
                    guard var transfer = copies[tab.id], let data = Data(base64Encoded:String(message.dropFirst(9))),
                          data.count <= 524288, transfer.data.count + data.count <= transfer.expected else { throw BridgeError.message("Invalid copy data.") }
                    transfer.data.append(data); copies[tab.id] = transfer
                }
            }
        } catch {
            if message.hasPrefix("copy") { copies.removeValue(forKey:tab.id); tab.reply(["action":"notice","text":error.localizedDescription]) }
            else { fail(error, in:tab) }
        }
    }
    func prompt(_ title: String, detail: String, in tab: FederTab, completion: @escaping (Bool)->Void) {
        let id = UUID().uuidString
        let model: [String:Any] = ["id":id,"title":title,"description":detail,"cancelValue":"no","initialValue":"no", "buttons":[["label":"Cancel","value":"no"],["label":"Restore","value":"yes","primary":true]]]
        prompts[id] = Prompt(tabID:tab.id,completion:completion)
        tab.run("window.federModal?.open(\(Self.json(model)))") { [weak self] result, error in
            if error != nil || result as? Bool != true { self?.prompts.removeValue(forKey:id)?.completion(false) }
        }
    }
    func discard(_ tab: FederTab) {
        if let state = tab.document { owner?.fileService.abort(state) }
        copies.removeValue(forKey:tab.id); copyPicking.remove(tab.id); approvedRestore.removeValue(forKey:tab.id)
        let ids = prompts.filter { $0.value.tabID == tab.id }.map(\.key)
        for id in ids { prompts.removeValue(forKey:id)?.completion(false) }
    }
}
