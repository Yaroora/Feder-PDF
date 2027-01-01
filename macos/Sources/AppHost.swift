import AppKit
import WebKit
import Network

private let federHostTesting = ProcessInfo.processInfo.arguments.contains("--self-test")
private func federHostLog(_ message: String) { if federHostTesting { fputs("[Feder host] \(message)\n", stderr); fflush(stderr) } }

// A loopback-only, read-only resource origin keeps PDF.js module workers on a real
// HTTP origin. User PDFs never pass through this server.
final class FederResourceServer {
    private let root: URL
    private let token = UUID().uuidString + UUID().uuidString
    private var listener: NWListener?
    private let queue = DispatchQueue(label: "org.federpdf.resources")
    private(set) var baseURL: URL?
    init(root: URL) { self.root = root.standardizedFileURL.resolvingSymlinksInPath() }
    func start(completion: @escaping (Result<URL, Error>) -> Void) {
        do {
            let parameters = NWParameters.tcp
            parameters.requiredLocalEndpoint = .hostPort(host: "127.0.0.1", port: .any)
            let listener = try NWListener(using: parameters)
            self.listener = listener
            var reported = false
            listener.stateUpdateHandler = { [weak self] state in
                guard let self = self, !reported else { return }
                switch state {
                case .ready:
                    guard let port = listener.port, let url = URL(string: "http://127.0.0.1:\(port.rawValue)/\(self.token)/") else { return }
                    reported = true; self.baseURL = url; federHostLog("resource listener ready; port=\(port.rawValue)")
                    DispatchQueue.main.async { completion(.success(url)) }
                case .failed(let error):
                    reported = true; federHostLog("listener failure: \(error)"); DispatchQueue.main.async { completion(.failure(error)) }
                default: break
                }
            }
            listener.newConnectionHandler = { [weak self] connection in
                connection.start(queue: self?.queue ?? .global())
                self?.receive(connection, bytes: Data())
            }
            listener.start(queue: queue)
        } catch { completion(.failure(error)) }
    }
    private func receive(_ connection: NWConnection, bytes: Data) {
        connection.receive(minimumIncompleteLength: 1, maximumLength: 16384) { [weak self] data, _, complete, error in
            guard let self = self else { connection.cancel(); return }
            var bytes = bytes; if let data = data { bytes.append(data) }
            if bytes.count > 16384 { self.respond(connection, status: "431 Request Header Fields Too Large", body: Data()); return }
            if let end = bytes.range(of: Data("\r\n\r\n".utf8)) {
                self.serve(connection, header: String(decoding: bytes[..<end.lowerBound], as: UTF8.self)); return
            }
            if complete || error != nil { connection.cancel(); return }
            self.receive(connection, bytes: bytes)
        }
    }
    private func serve(_ connection: NWConnection, header: String) {
        let lines = header.components(separatedBy: "\r\n")
        let first = (lines.first ?? "").split(separator: " ").map(String.init)
        guard first.count == 3, ["GET", "HEAD"].contains(first[0]), first[2] == "HTTP/1.1" || first[2] == "HTTP/1.0" else { respond(connection, status: "405 Method Not Allowed", body: Data()); return }
        guard let base = baseURL, let port = base.port else { connection.cancel(); return }
        let host = lines.dropFirst().first(where: { $0.lowercased().hasPrefix("host:") })?.dropFirst(5).trimmingCharacters(in: .whitespaces)
        guard host == "127.0.0.1:\(port)" else { respond(connection, status: "403 Forbidden", body: Data()); return }
        let encoded = first[1].components(separatedBy: "?")[0]
        guard let decoded = encoded.removingPercentEncoding, decoded.hasPrefix("/\(token)/"), !decoded.contains("\0"), !decoded.contains("\\") else { respond(connection, status: "404 Not Found", body: Data()); return }
        let relative = String(decoded.dropFirst(token.count + 2))
        if federHostTesting { federHostLog("HTTP \(first[0]) asset=\(relative)") }
        guard !relative.isEmpty, !relative.split(separator: "/").contains("..") else { respond(connection, status: "404 Not Found", body: Data()); return }
        let file = root.appendingPathComponent(relative).standardizedFileURL.resolvingSymlinksInPath()
        guard file.path.hasPrefix(root.path + "/"), (try? file.resourceValues(forKeys: [.isRegularFileKey]).isRegularFile) == true, let data = try? Data(contentsOf: file, options: .mappedIfSafe) else { respond(connection, status: "404 Not Found", body: Data()); return }
        let types = ["html":"text/html; charset=utf-8", "js":"text/javascript; charset=utf-8", "mjs":"text/javascript; charset=utf-8", "css":"text/css; charset=utf-8", "json":"application/json", "svg":"image/svg+xml", "png":"image/png", "jpg":"image/jpeg", "jpeg":"image/jpeg", "gif":"image/gif", "webp":"image/webp", "woff":"font/woff", "woff2":"font/woff2", "ttf":"font/ttf", "otf":"font/otf", "wasm":"application/wasm", "ftl":"text/plain; charset=utf-8", "bcmap":"application/octet-stream", "pfb":"application/octet-stream"]
        respond(connection, status: "200 OK", body: data, mime: types[file.pathExtension.lowercased()] ?? "application/octet-stream", head: first[0] == "HEAD")
    }
    private func respond(_ connection: NWConnection, status: String, body: Data, mime: String = "text/plain", head: Bool = false) {
        if federHostTesting && status != "200 OK" { federHostLog("HTTP \(status)") }
        var packet = Data("HTTP/1.1 \(status)\r\nContent-Type: \(mime)\r\nContent-Length: \(body.count)\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nCross-Origin-Resource-Policy: same-origin\r\nConnection: close\r\n\r\n".utf8)
        if !head { packet.append(body) }
        connection.send(content: packet, completion: .contentProcessed { _ in connection.cancel() })
    }
    func permits(_ url: URL?) -> Bool {
        guard let url = url, let base = baseURL else { return false }
        return url.scheme == "http" && url.host == "127.0.0.1" && url.port == base.port && url.path.hasPrefix(base.path)
    }
    func permitsViewer(_ url: URL?) -> Bool {
        guard permits(url), let url = url, let base = baseURL else { return false }
        return url.path == base.appendingPathComponent("web/viewer.html").path
    }
    deinit { listener?.cancel() }
}

@MainActor
final class FederTab: NSObject, WKScriptMessageHandler, WKNavigationDelegate, WKUIDelegate {
    let id = UUID()
    weak var owner: FederAppDelegate?
    var webView: WKWebView!
    var fileURL: URL?
    var document: FederDocumentState?
    var ready = false
    var changed = false
    var position: String?
    private var titleObservation: NSKeyValueObservation?
    init(owner: FederAppDelegate, url: URL?) throws {
        self.owner = owner; self.fileURL = url
        super.init()
        let config = WKWebViewConfiguration()
        let controller = WKUserContentController()
        let bootstrap = try FederBridge.bootstrapScript()
        guard !bootstrap.isEmpty else { throw NSError(domain: "Feder", code: 1, userInfo: [NSLocalizedDescriptionKey: "The Mac bridge is missing from this app. Please download a complete build."]) }
        controller.add(self, name: "feder")
        controller.addUserScript(WKUserScript(source: owner.preferenceBootstrap, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        controller.addUserScript(WKUserScript(source: bootstrap, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        config.userContentController = controller
        config.preferences.javaScriptCanOpenWindowsAutomatically = false
        config.websiteDataStore = owner.testOutputDirectory == nil ? .default() : .nonPersistent()
        webView = WKWebView(frame: .zero, configuration: config)
        webView.navigationDelegate = self; webView.uiDelegate = self
        webView.setValue(false, forKey: "drawsBackground")
        webView.translatesAutoresizingMaskIntoConstraints = false
        titleObservation = webView.observe(\.title, options: [.new]) { [weak self] _, _ in
            Task { @MainActor [weak self] in
                guard let self = self else { return }
                self.changed = self.webView.title?.hasPrefix("*") == true
                self.owner?.refreshTabs()
            }
        }
        guard let base = owner.resourceServer.baseURL else { throw NSError(domain: "Feder", code: 2, userInfo: [NSLocalizedDescriptionKey: "Local viewer did not start."]) }
        var components = URLComponents(url: base.appendingPathComponent("web/viewer.html"), resolvingAgainstBaseURL: false)!
        components.queryItems = [URLQueryItem(name: "file", value: "")]
        federHostLog("initial viewer load; file=\(url != nil), webview bounds=\(webView.bounds.size)")
        webView.load(URLRequest(url: components.url!))
    }
    func run(_ js: String, completion: ((Any?, Error?) -> Void)? = nil) { webView.evaluateJavaScript(js, completionHandler: completion) }
    func reply(_ payload: [String: Any]) {
        guard JSONSerialization.isValidJSONObject(payload), let data = try? JSONSerialization.data(withJSONObject: payload, options: [.fragmentsAllowed]), let json = String(data: data, encoding: .utf8) else { return }
        run("window.federMacReceive(\(json))")
    }
    func loadDocument(_ url: URL) {
        fileURL = url; owner?.refreshTabs()
        if ready { owner?.bridge.open(url, in: self) }
    }
    func userContentController(_ userContentController: WKUserContentController, didReceive message: WKScriptMessage) {
        let local = owner?.resourceServer.permitsViewer(message.frameInfo.request.url) == true
        if federHostTesting, let body = message.body as? String { federHostLog("bridge message type=\(body.split(separator: ":", maxSplits: 1).first ?? "") main=\(message.frameInfo.isMainFrame) local=\(local) ready=\(ready)") }
        guard message.frameInfo.isMainFrame, local else { return }
        owner?.bridge.handle(message.body, from: self)
    }
    func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction, decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        let permitted = owner?.resourceServer.permitsViewer(navigationAction.request.url) == true
        federHostLog("navigation policy allowed=\(permitted), main=\(navigationAction.targetFrame?.isMainFrame == true), scheme=\(navigationAction.request.url?.scheme ?? "none")")
        if permitted { decisionHandler(.allow); return }
        decisionHandler(.cancel)
        if navigationAction.navigationType == .linkActivated, let url = navigationAction.request.url { owner?.offerExternal(url) }
    }
    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration, for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if navigationAction.navigationType == .linkActivated, let url = navigationAction.request.url { owner?.offerExternal(url) }
        return nil
    }
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) { federHostLog("provisional navigation error \((error as NSError).domain) \((error as NSError).code)"); owner?.showError(error) }
    func webView(_ webView: WKWebView, didFail navigation: WKNavigation!, withError error: Error) { federHostLog("navigation error \((error as NSError).domain) \((error as NSError).code)"); owner?.showError(error) }
    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        guard federHostTesting else { return }
        federHostLog("navigation finished bounds=\(webView.bounds.size) ready=\(ready)")
        run("JSON.stringify({state:document.readyState, bridge:typeof window.chrome?.webview,app:typeof window.PDFViewerApplication,save:typeof window.federSave,errors:window.federMacErrors||[]})") { value, error in federHostLog("document state: \(String(describing: value)); error: \(String(describing: error))") }
    }
    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        owner?.showError(NSError(domain: "Feder", code: 3, userInfo: [NSLocalizedDescriptionKey: "The PDF viewer stopped. Your saved PDF is unchanged. Reopen the document to continue; unsaved edits may not have been saved."]))
    }
    func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping () -> Void) {
        let alert = NSAlert(); alert.messageText = "Feder PDF"; alert.informativeText = message; alert.addButton(withTitle: "OK")
        if let window = webView.window { alert.beginSheetModal(for: window) { _ in completionHandler() } } else { alert.runModal(); completionHandler() }
    }
    func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
        let alert = NSAlert(); alert.messageText = "Feder PDF"; alert.informativeText = message; alert.addButton(withTitle: "OK"); alert.addButton(withTitle: "Cancel")
        if let window = webView.window { alert.beginSheetModal(for: window) { completionHandler($0 == .alertFirstButtonReturn) } } else { completionHandler(alert.runModal() == .alertFirstButtonReturn) }
    }
    func dispose() { titleObservation = nil; webView.stopLoading(); webView.configuration.userContentController.removeScriptMessageHandler(forName: "feder"); webView.navigationDelegate = nil; webView.uiDelegate = nil; webView.removeFromSuperview() }
}

@MainActor
final class FederAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    var window: NSWindow!
    let fileService: FederFileService
    lazy var bridge = FederBridge(owner: self)
    let resourceServer: FederResourceServer
    var tabs: [FederTab] = []
    var activeTab: FederTab?
    var testOutputDirectory: URL?
    private let tabBar = NSStackView()
    private let container = NSView()
    private var isClosing = false
    private var pendingURLs: [URL] = []
    private var started = false
    private var restoring = false
    init(fileService: FederFileService, resources: URL, testOutputDirectory: URL?) {
        self.fileService = fileService; self.resourceServer = FederResourceServer(root: resources); self.testOutputDirectory = testOutputDirectory
        super.init()
    }
    func applicationDidFinishLaunching(_ notification: Notification) {
        installMenu()
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1280, height: 850), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.title = "Feder PDF"; window.minSize = NSSize(width: 760, height: 520); window.delegate = self; window.isReleasedWhenClosed = false
        window.titlebarAppearsTransparent = true; window.backgroundColor = NSColor(srgbRed: 0.086, green: 0.118, blue: 0.137, alpha: 1)
        let layout = NSStackView(); layout.orientation = .vertical; layout.spacing = 0; layout.translatesAutoresizingMaskIntoConstraints = false
        tabBar.orientation = .horizontal; tabBar.spacing = 6; tabBar.edgeInsets = NSEdgeInsets(top: 5, left: 9, bottom: 5, right: 9)
        tabBar.alignment = .centerY; tabBar.setHuggingPriority(.required, for: .vertical)
        let scroller = NSScrollView(); scroller.documentView = tabBar; scroller.hasHorizontalScroller = true; scroller.autohidesScrollers = true; scroller.drawsBackground = false; scroller.translatesAutoresizingMaskIntoConstraints = false
        tabBar.translatesAutoresizingMaskIntoConstraints = false
        NSLayoutConstraint.activate([tabBar.heightAnchor.constraint(equalTo: scroller.contentView.heightAnchor), tabBar.widthAnchor.constraint(greaterThanOrEqualTo: scroller.contentView.widthAnchor), scroller.heightAnchor.constraint(equalToConstant: 43)])
        layout.addArrangedSubview(scroller); layout.addArrangedSubview(container)
        let content = window.contentView!; content.addSubview(layout)
        NSLayoutConstraint.activate([layout.leadingAnchor.constraint(equalTo: content.leadingAnchor), layout.trailingAnchor.constraint(equalTo: content.trailingAnchor), layout.topAnchor.constraint(equalTo: content.topAnchor), layout.bottomAnchor.constraint(equalTo: content.bottomAnchor)])
        window.center(); window.makeKeyAndOrderFront(nil); NSApp.activate(ignoringOtherApps: true)
        resourceServer.start { [weak self] result in
            guard let self = self else { return }
            switch result {
            case .failure(let error): self.showError(error)
            case .success:
                self.started = true
                if let directory = self.testOutputDirectory {
                    _ = self.addTab()
                    Task { @MainActor in FederSelfTest.run(app: self, outputDirectory: directory) }
                    return
                }
                let files = CommandLine.arguments.dropFirst().filter { !$0.hasPrefix("-") && $0.lowercased().hasSuffix(".pdf") }.map { URL(fileURLWithPath: $0) }
                self.restoreSession()
                self.open(self.pendingURLs + files); self.pendingURLs.removeAll()
                if self.tabs.isEmpty { _ = self.addTab() }
            }
        }
    }
    func application(_ sender: NSApplication, openFiles filenames: [String]) { open(filenames.map { URL(fileURLWithPath: $0) }); sender.reply(toOpenOrPrint: .success) }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool { window?.makeKeyAndOrderFront(nil); return true }
    @discardableResult func addTab(url: URL? = nil) -> FederTab? {
        do {
            let tab = try FederTab(owner: self, url: url); tabs.append(tab); container.addSubview(tab.webView)
            NSLayoutConstraint.activate([tab.webView.leadingAnchor.constraint(equalTo: container.leadingAnchor), tab.webView.trailingAnchor.constraint(equalTo: container.trailingAnchor), tab.webView.topAnchor.constraint(equalTo: container.topAnchor), tab.webView.bottomAnchor.constraint(equalTo: container.bottomAnchor)])
            selectTab(tab); return tab
        } catch { showError(error); return nil }
    }
    func open(_ urls: [URL]) {
        guard started else { pendingURLs.append(contentsOf: urls); return }
        for url in urls where url.isFileURL && url.pathExtension.lowercased() == "pdf" {
            let canonical = url.standardizedFileURL
            if let existing = tabs.first(where: { $0.fileURL?.standardizedFileURL == canonical }) { selectTab(existing) }
            else if let blank = tabs.first(where: { $0.fileURL == nil && !$0.changed }) { selectTab(blank); blank.loadDocument(canonical) }
            else { _ = addTab(url: canonical) }
        }
    }
    func selectTab(_ tab: FederTab) {
        if let old = activeTab, old !== tab { old.reply(["action":"deactivate"]); capturePosition(old) }
        activeTab = tab
        for candidate in tabs { candidate.webView.isHidden = candidate !== tab }
        tab.reply(["action":"activate"]); window?.makeFirstResponder(tab.webView); refreshTabs()
    }
    func refreshTabs() {
        for view in tabBar.arrangedSubviews { tabBar.removeArrangedSubview(view); view.removeFromSuperview() }
        for (index, tab) in tabs.enumerated() {
            let title = (tab.changed ? "● " : "") + (tab.fileURL?.lastPathComponent ?? "New tab")
            let button = NSButton(title: title, target: self, action: #selector(selectTabButton(_:))); button.tag = index; button.bezelStyle = .rounded; button.state = tab === activeTab ? .on : .off; button.setButtonType(.toggle)
            button.toolTip = tab.fileURL?.path; tabBar.addArrangedSubview(button)
            let close = NSButton(title: "×", target: self, action: #selector(closeTabButton(_:))); close.tag = index; close.isBordered = false; close.toolTip = "Close tab"; close.setAccessibilityLabel("Close \(tab.fileURL?.lastPathComponent ?? "tab")"); tabBar.addArrangedSubview(close)
        }
        let add = NSButton(title: "+", target: self, action: #selector(newTab(_:))); add.isBordered = false; add.toolTip = "New tab"; tabBar.addArrangedSubview(add)
        window?.title = activeTab?.fileURL.map { $0.lastPathComponent + " — Feder PDF" } ?? "Feder PDF"
        window?.isDocumentEdited = activeTab?.changed ?? false
        persistSession()
    }
    var preferenceBootstrap: String {
        let choice = testOutputDirectory == nil ? (UserDefaults.standard.string(forKey: "FederLanguage") ?? "system") : "en"
        let lang = choice == "system" ? (Locale.preferredLanguages.first ?? "en") : choice
        let langJSON = String(data: (try? JSONSerialization.data(withJSONObject: [lang,choice])) ?? Data("[\"en\",\"system\"]".utf8), encoding: .utf8)!
        return "(()=>{const l=\(langJSON);window.FEDER_LANGUAGE=l[0].split('-')[0];window.FEDER_LOCALE=l[0];window.FEDER_LANGUAGE_CHOICE=l[1]})()"
    }
    private func restoreSession() {
        guard testOutputDirectory == nil else { return }
        restoring = true; defer { restoring = false }
        do {
            if let state = try fileService.loadSession() {
                for entry in state.tabs {
                    guard let path = entry.path, FileManager.default.fileExists(atPath: path) else { continue }
                    if let tab = addTab(url: URL(fileURLWithPath: path)) { tab.position = entry.position }
                }
                if tabs.indices.contains(state.active) { selectTab(tabs[state.active]) }
            }
        } catch { showError(error) }
    }
    private func persistSession() {
        guard started, !restoring, testOutputDirectory == nil else { return }
        let entries = tabs.map { FederSessionEntry(path: $0.fileURL?.path, position: $0.position) }
        let active = tabs.firstIndex(where: { $0 === activeTab }) ?? 0
        do { try fileService.saveSession(FederSessionState(tabs: entries, active: active)) }
        catch { NSLog("Feder session could not be saved: %@", error.localizedDescription) }
    }
    private func capturePosition(_ tab: FederTab) {
        tab.run("window.federTabState?.()") { value, _ in
            if let state = value as? [String: Any], let spot = state["spot"], JSONSerialization.isValidJSONObject(spot), let data = try? JSONSerialization.data(withJSONObject: spot), let text = String(data: data, encoding: .utf8) { tab.position = text; tab.document?.spot = text; self.persistSession() }
        }
    }
    func shortcut(_ command: String, from tab: FederTab) {
        switch command {
        case "new": _ = addTab()
        case "close": closeTab(tab)
        case "next", "previous", "prev": if let index = tabs.firstIndex(where: { $0 === tab }), !tabs.isEmpty { selectTab(tabs[(index + (command == "next" ? 1 : tabs.count - 1)) % tabs.count]) }
        case "open": openPanel(nil)
        default: break
        }
    }
    func closeTab(_ tab: FederTab) {
        guard !isClosing else { return }; isClosing = true
        canClose(tab) { [weak self] yes in
            guard let self = self else { return }; self.isClosing = false; guard yes else { return }
            self.bridge.discard(tab); self.tabs.removeAll { $0 === tab }; tab.dispose()
            if self.tabs.isEmpty { _ = self.addTab() } else { self.selectTab(self.tabs.last!) }
        }
    }
    private func canClose(_ tab: FederTab, completion: @escaping (Bool) -> Void) {
        if !tab.ready { completion(!tab.changed); return }
        tab.run("({dirty:window.federDirty?.(),busy:window.federBusy?.()})") { [weak self] state, error in
            guard let self = self else { completion(false); return }
            guard error == nil, let state = state as? [String: Any], state["dirty"] is Bool, state["busy"] is Bool else { self.showMessage("The viewer could not confirm that your changes are saved. The document will stay open."); completion(false); return }
            if state["busy"] as? Bool == true { self.showMessage("Saving is still in progress. Wait for it to finish before closing."); completion(false); return }
            if state["dirty"] as? Bool != true { completion(true); return }
            let alert = NSAlert(); alert.messageText = "Save changes?"; alert.informativeText = tab.fileURL?.lastPathComponent ?? "Untitled PDF"
            alert.addButton(withTitle: "Save"); alert.addButton(withTitle: "Cancel"); alert.addButton(withTitle: "Don't Save")
            alert.beginSheetModal(for: self.window) { result in
                if result == .alertThirdButtonReturn { completion(true) }
                else if result != .alertFirstButtonReturn { completion(false) }
                else { tab.run("window.federSave?.()"); self.awaitSave(tab, remaining: 300, completion: completion) }
            }
        }
    }
    private func awaitSave(_ tab: FederTab, remaining: Int, completion: @escaping (Bool) -> Void) {
        guard remaining > 0 else { showMessage("Saving did not complete. The document will stay open."); completion(false); return }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.1) {
            tab.run("({dirty:window.federDirty?.(),busy:window.federBusy?.()})") { value, error in
                if error != nil { completion(false); return }
                if let value = value as? [String:Any], value["dirty"] as? Bool == false, value["busy"] as? Bool == false { completion(true) }
                else { self.awaitSave(tab, remaining: remaining - 1, completion: completion) }
            }
        }
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool { NSApp.terminate(nil); return false }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if testOutputDirectory != nil { return .terminateNow }
        guard !isClosing else { return .terminateCancel }; isClosing = true
        closeForQuit(index: 0) { yes in self.isClosing = false; sender.reply(toApplicationShouldTerminate: yes) }
        return .terminateLater
    }
    private func closeForQuit(index: Int, completion: @escaping (Bool) -> Void) {
        guard index < tabs.count else { completion(true); return }
        selectTab(tabs[index]); canClose(tabs[index]) { yes in if yes { self.closeForQuit(index: index + 1, completion: completion) } else { completion(false) } }
    }
    func setTheme(_ light: Bool) { window?.appearance = NSAppearance(named: light ? .aqua : .darkAqua); window?.backgroundColor = light ? NSColor(srgbRed: 0.914, green: 0.937, blue: 0.929, alpha: 1) : NSColor(srgbRed: 0.086, green: 0.118, blue: 0.137, alpha: 1) }
    func languageChanged(_ choice: String) { UserDefaults.standard.set(choice, forKey: "FederLanguage"); showMessage("Language saved. Reopen Feder PDF to apply it to every tab.") }
    func checkUpdates(from tab: FederTab) { offerExternal(URL(string: "https://github.com/Yaroora/Feder-PDF/releases")!) }
    func offerExternal(_ url: URL) {
        guard ["https","http"].contains(url.scheme?.lowercased() ?? "") else { return }
        let alert = NSAlert(); alert.messageText = "Open link in your browser?"; alert.informativeText = url.absoluteString; alert.addButton(withTitle: "Open Link"); alert.addButton(withTitle: "Cancel")
        alert.beginSheetModal(for: window) { if $0 == .alertFirstButtonReturn { NSWorkspace.shared.open(url) } }
    }
    func showError(_ error: Error) { showMessage(error.localizedDescription) }
    func showMessage(_ message: String) {
        if testOutputDirectory != nil { fputs("Feder: \(message)\n", stderr); return }
        let alert = NSAlert(); alert.messageText = "Feder PDF"; alert.informativeText = message; alert.addButton(withTitle: "OK")
        if let window = window, window.attachedSheet == nil { alert.beginSheetModal(for: window) } else { NSLog("Feder PDF: %@", message) }
    }
    @objc private func selectTabButton(_ sender: NSButton) { if tabs.indices.contains(sender.tag) { selectTab(tabs[sender.tag]) } }
    @objc private func closeTabButton(_ sender: NSButton) { if tabs.indices.contains(sender.tag) { closeTab(tabs[sender.tag]) } }
    @objc private func newTab(_ sender: Any?) { _ = addTab() }
    @objc private func openPanel(_ sender: Any?) { fileService.chooseOpen(window: window) { self.open($0) } }
    @objc private func undoEdit(_ sender: Any?) { activeTab?.run("(()=>{const e=document.activeElement;if(e?.isContentEditable||e?.matches(\"input,textarea\"))document.execCommand(\"undo\");else document.getElementById(\"undo\")?.click()})()") }
    @objc private func redoEdit(_ sender: Any?) { activeTab?.run("(()=>{const e=document.activeElement;if(e?.isContentEditable||e?.matches(\"input,textarea\"))document.execCommand(\"redo\");else document.getElementById(\"redo\")?.click()})()") }
    @objc private func saveDocument(_ sender: Any?) { activeTab?.run("window.federSave?.()") }
    @objc private func closeDocument(_ sender: Any?) { if let tab = activeTab { closeTab(tab) } }
    @objc private func settings(_ sender: Any?) { activeTab?.run("document.querySelector('#prefs')?.click()") }
    @objc private func updates(_ sender: Any?) { if let tab = activeTab { checkUpdates(from: tab) } }
    private func installMenu() {
        let main = NSMenu(); let appItem = NSMenuItem(); main.addItem(appItem); let appMenu = NSMenu(); appItem.submenu = appMenu
        appMenu.addItem(withTitle: "About Feder PDF", action: #selector(NSApplication.orderFrontStandardAboutPanel(_:)), keyEquivalent: "")
        appMenu.addItem(withTitle: "Check for Updates…", action: #selector(updates(_:)), keyEquivalent: "")
        appMenu.addItem(.separator()); appMenu.addItem(withTitle: "Hide Feder PDF", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h"); appMenu.addItem(withTitle: "Quit Feder PDF", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let fileItem = NSMenuItem(); main.addItem(fileItem); let file = NSMenu(title: "File"); fileItem.submenu = file
        file.addItem(withTitle: "New Tab", action: #selector(newTab(_:)), keyEquivalent: "t"); file.addItem(withTitle: "Open…", action: #selector(openPanel(_:)), keyEquivalent: "o"); file.addItem(withTitle: "Save", action: #selector(saveDocument(_:)), keyEquivalent: "s"); file.addItem(withTitle: "Close Tab", action: #selector(closeDocument(_:)), keyEquivalent: "w")
        let editItem = NSMenuItem(); main.addItem(editItem); let edit = NSMenu(title: "Edit"); editItem.submenu = edit
        edit.addItem(withTitle: "Undo", action: #selector(undoEdit(_:)), keyEquivalent: "z"); let redo = edit.addItem(withTitle: "Redo", action: #selector(redoEdit(_:)), keyEquivalent: "Z"); redo.keyEquivalentModifierMask = [.command,.shift]
        edit.addItem(.separator()); edit.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x"); edit.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c"); edit.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v"); edit.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        let windowItem = NSMenuItem(); main.addItem(windowItem); let windowMenu = NSMenu(title: "Window"); windowItem.submenu = windowMenu; windowMenu.addItem(withTitle: "Minimize", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m"); windowMenu.addItem(withTitle: "Zoom", action: #selector(NSWindow.performZoom(_:)), keyEquivalent: ""); NSApp.windowsMenu = windowMenu
        NSApp.mainMenu = main
    }
}
