import AppKit
import Foundation
import PDFKit
import CryptoKit
import UniformTypeIdentifiers

/// File access is performed only for URLs explicitly chosen by the user or restored
/// from this app's private session. Web content never supplies a filesystem path.
final class FederDocumentState {
    let id = UUID()
    let url: URL
    fileprivate(set) var baseline: String
    fileprivate(set) var writing = false
    var spot: String?
    var readOnly: Bool { !FileManager.default.isWritableFile(atPath: url.path) }
    fileprivate var temporaryURL: URL?
    fileprivate var output: FileHandle?
    fileprivate var transferred: UInt64 = 0
    fileprivate let lock = NSRecursiveLock()

    fileprivate init(url: URL, baseline: String) {
        self.url = url
        self.baseline = baseline
    }
}

struct FederSessionEntry: Codable {
    var path: String?
    var position: String?
    init(path: String?, position: String? = nil) {
        self.path = path
        self.position = position
    }
}

struct FederSessionState: Codable {
    var tabs: [FederSessionEntry]
    var active: Int
    init(tabs: [FederSessionEntry], active: Int) {
        self.tabs = tabs
        self.active = active
    }
}

struct FederFileError: LocalizedError {
    let message: String
    var errorDescription: String? { message }
}

private final class FederWeakDocument {
    weak var value: FederDocumentState?
    init(_ value: FederDocumentState) { self.value = value }
}

final class FederFileService {
    let supportDirectory: URL
    private let manager = FileManager.default
    private let settingsLock = NSRecursiveLock()
    private var historyCount = 15
    private var historyMegabytes = 256
    private var sessionReadable = true
    private var openedDocuments: [FederWeakDocument] = []
    private let maxPDFBytes: UInt64 = 1_073_741_824

    init(supportDirectory: URL? = nil) throws {
        if let supportDirectory = supportDirectory {
            self.supportDirectory = supportDirectory
        } else {
            let standard = try FileManager.default.url(for: .applicationSupportDirectory,
                in: .userDomainMask, appropriateFor: nil, create: true)
            self.supportDirectory = standard.appendingPathComponent("FederPDF", isDirectory: true)
        }
        try Self.privateDirectory(self.supportDirectory)
        try Self.privateDirectory(self.supportDirectory.appendingPathComponent("Versions", isDirectory: true))
        let limitsURL = self.supportDirectory.appendingPathComponent("limits.json")
        if let data = try? Data(contentsOf: limitsURL),
           let values = try? JSONDecoder().decode([Int].self, from: data), values.count == 2 {
            historyCount = min(30, max(1, values[0]))
            historyMegabytes = min(4096, max(16, values[1]))
        }
    }

    private static func privateDirectory(_ url: URL) throws {
        let manager = FileManager.default
        if manager.fileExists(atPath: url.path) {
            let values = try url.resourceValues(forKeys: [.isDirectoryKey, .isSymbolicLinkKey])
            guard values.isDirectory == true, values.isSymbolicLink != true else {
                throw FederFileError(message: "Feder's private storage is not a regular directory.")
            }
        }
        try manager.createDirectory(at: url, withIntermediateDirectories: true,
                                    attributes: [.posixPermissions: 0o700])
        try manager.setAttributes([.posixPermissions: 0o700], ofItemAtPath: url.path)
    }

    private func fail(_ message: String) -> FederFileError { FederFileError(message: message) }

    private func normalizedPDF(_ url: URL, mustExist: Bool = true) throws -> URL {
        guard url.isFileURL, url.pathExtension.lowercased() == "pdf" else {
            throw fail("Please select a local PDF file.")
        }
        let resolved = url.standardizedFileURL.resolvingSymlinksInPath()
        if mustExist {
            let values = try resolved.resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey])
            guard values.isRegularFile == true else { throw fail("This is not a regular PDF file.") }
            guard UInt64(max(0, values.fileSize ?? 0)) <= maxPDFBytes else {
                throw fail("This PDF is too large for this beta (maximum 1 GB).")
            }
        }
        return resolved
    }

    private func hash(_ url: URL) throws -> String {
        let handle = try FileHandle(forReadingFrom: url)
        defer { try? handle.close() }
        var digest = SHA256()
        while let block = try handle.read(upToCount: 262_144), !block.isEmpty { digest.update(data: block) }
        return digest.finalize().map { String(format: "%02x", $0) }.joined()
    }

    private func validatePDF(_ url: URL, allowLocked: Bool = false) throws {
        let handle = try FileHandle(forReadingFrom: url)
        defer { try? handle.close() }
        let length = try handle.seekToEnd()
        guard length > 8, length <= maxPDFBytes else { throw fail("Invalid or incomplete PDF. The original is unchanged.") }
        try handle.seek(toOffset: 0)
        let head = try handle.read(upToCount: 1024) ?? Data()
        guard head.range(of: Data("%PDF-".utf8)) != nil else { throw fail("The file is not a PDF. The original is unchanged.") }
        try handle.seek(toOffset: length > 4096 ? length - 4096 : 0)
        let tail = try handle.readToEnd() ?? Data()
        guard tail.range(of: Data("%%EOF".utf8)) != nil else { throw fail("The PDF export is incomplete. The original is unchanged.") }
        guard let pdf = PDFDocument(url: url) else { throw fail("The PDF is damaged or unreadable. The original is unchanged.") }
        if allowLocked && pdf.isLocked { return }
        guard !pdf.isLocked, pdf.pageCount > 0, pdf.page(at: 0) != nil,
              pdf.page(at: pdf.pageCount - 1) != nil else {
            throw fail("The PDF is locked, damaged or empty. The original is unchanged.")
        }
    }

    func open(url: URL) throws -> FederDocumentState {
        let file = try normalizedPDF(url)
        try validatePDF(file, allowLocked: true)
        let state = FederDocumentState(url: file, baseline: try hash(file))
        settingsLock.lock()
        openedDocuments.removeAll { $0.value == nil }
        openedDocuments.append(FederWeakDocument(state))
        settingsLock.unlock()
        return state
    }

    func read(_ state: FederDocumentState) throws -> Data {
        state.lock.lock(); defer { state.lock.unlock() }
        // Read owned bytes rather than a mutable mapping and hash the actual bytes
        // handed to the viewer, so a concurrent replacement cannot mix versions.
        let data = try Data(contentsOf: state.url)
        let currentHash = SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
        guard currentHash == state.baseline else {
            throw fail("The PDF changed outside Feder. Reopen it before editing.")
        }
        return data
    }

    func begin(_ state: FederDocumentState) throws {
        state.lock.lock(); defer { state.lock.unlock() }
        guard !state.writing else { throw fail("A save is already running.") }
        guard !state.readOnly else { throw fail("This PDF is read-only. Use Save a Copy.") }
        guard try hash(state.url) == state.baseline else {
            throw fail("The PDF changed outside Feder. Use Save a Copy to preserve your edits.")
        }
        let stage = state.url.deletingLastPathComponent().appendingPathComponent(".Feder-\(UUID().uuidString).tmp")
        guard manager.createFile(atPath: stage.path, contents: nil, attributes: [.posixPermissions: 0o600]) else {
            throw fail("Cannot write in this folder. Use Save a Copy.")
        }
        do {
            state.output = try FileHandle(forWritingTo: stage)
            state.temporaryURL = stage
            state.transferred = 0
            state.writing = true
        } catch {
            try? manager.removeItem(at: stage)
            throw error
        }
    }

    func append(base64: String, to state: FederDocumentState) throws {
        state.lock.lock(); defer { state.lock.unlock() }
        guard state.writing, let output = state.output else { throw fail("No save is in progress.") }
        guard base64.utf8.count <= 3_000_000, let data = Data(base64Encoded: base64),
              data.count <= 2_097_152, state.transferred + UInt64(data.count) <= maxPDFBytes else {
            abort(state)
            throw fail("Invalid or oversized save data. The original is unchanged.")
        }
        do {
            try output.write(contentsOf: data)
            state.transferred += UInt64(data.count)
        } catch {
            abort(state)
            throw error
        }
    }

    @discardableResult
    func finish(_ state: FederDocumentState) throws -> Date {
        state.lock.lock(); defer { state.lock.unlock() }
        guard state.writing, let stage = state.temporaryURL, let output = state.output else {
            throw fail("The save transfer was interrupted. The original is unchanged.")
        }
        do {
            try output.synchronize()
            try output.close()
            state.output = nil
            try commit(stage, to: state)
            state.temporaryURL = nil
            state.writing = false
            state.transferred = 0
            return (try? modifiedDate(state.url)) ?? Date()
        } catch {
            abort(state)
            throw error
        }
    }

    func abort(_ state: FederDocumentState) {
        state.lock.lock(); defer { state.lock.unlock() }
        try? state.output?.close()
        state.output = nil
        if let url = state.temporaryURL { try? manager.removeItem(at: url) }
        state.temporaryURL = nil
        state.transferred = 0
        state.writing = false
    }

    private func modifiedDate(_ url: URL) throws -> Date {
        let values = try url.resourceValues(forKeys: [.contentModificationDateKey])
        return values.contentModificationDate ?? Date()
    }

    private func versionsDirectory(_ state: FederDocumentState) -> URL {
        let digest = SHA256.hash(data: Data(state.url.path.utf8)).map { String(format: "%02x", $0) }.joined()
        return supportDirectory.appendingPathComponent("Versions", isDirectory: true).appendingPathComponent(digest, isDirectory: true)
    }

    private func commit(_ stage: URL, to state: FederDocumentState) throws {
        try validatePDF(stage)
        let nextHash = try hash(stage)
        let coordinator = NSFileCoordinator(filePresenter: nil)
        var coordinationError: NSError?
        var operationError: Error?
        coordinator.coordinate(writingItemAt: state.url, options: .forReplacing, error: &coordinationError) { destination in
            do {
                guard manager.isWritableFile(atPath: destination.path) else { throw fail("This PDF is read-only. Use Save a Copy.") }
                guard try hash(destination) == state.baseline else {
                    throw fail("The PDF changed outside Feder. Use Save a Copy to preserve your edits.")
                }
                if nextHash == state.baseline {
                    try manager.removeItem(at: stage)
                    return
                }
                let folder = versionsDirectory(state)
                try Self.privateDirectory(folder)
                let formatter = DateFormatter()
                formatter.locale = Locale(identifier: "en_US_POSIX")
                formatter.dateFormat = "yyyy-MM-dd HH-mm-ss-SSS"
                let name = formatter.string(from: Date()) + "-" + String(UUID().uuidString.prefix(8)) + ".pdf"
                let backup = folder.appendingPathComponent(name)
                try manager.copyItem(at: destination, to: backup)
                try manager.setAttributes([.posixPermissions: 0o600], ofItemAtPath: backup.path)
                guard try hash(backup) == state.baseline, try hash(destination) == state.baseline else {
                    // Keep this recovery file if an external writer has raced us.
                    throw fail("A save conflict was detected. Your original has not been replaced.")
                }
                do {
                    // The default replacement preserves the original file's metadata,
                    // including its permissions, rather than the staging file's metadata.
                    _ = try manager.replaceItemAt(destination, withItemAt: stage, backupItemName: nil, options: [])
                } catch {
                    if manager.fileExists(atPath: destination.path), (try? hash(destination)) == state.baseline {
                        try? manager.removeItem(at: backup)
                    }
                    throw error
                }
                state.baseline = nextHash
                try? trimVersions(state)
            } catch { operationError = error }
        }
        if let error = coordinationError { throw error }
        if let error = operationError { throw error }
    }

    func history(_ state: FederDocumentState) throws -> [[String: Any]] {
        state.lock.lock(); defer { state.lock.unlock() }
        let directory = versionsDirectory(state)
        guard manager.fileExists(atPath: directory.path) else { return [] }
        return try manager.contentsOfDirectory(at: directory, includingPropertiesForKeys: [.fileSizeKey, .isRegularFileKey])
            .filter { $0.pathExtension.lowercased() == "pdf" }
            .sorted { $0.lastPathComponent > $1.lastPathComponent }
            .compactMap { url -> [String: Any]? in
                guard let values = try? url.resourceValues(forKeys: [.isRegularFileKey, .fileSizeKey]), values.isRegularFile == true else { return nil }
                return ["id": url.lastPathComponent, "size": values.fileSize ?? 0]
            }
    }

    private func historyURL(id: String, state: FederDocumentState) throws -> URL {
        guard !id.isEmpty, id.count <= 160, id == (id as NSString).lastPathComponent,
              !id.contains("/"), !id.contains("\\"), id.lowercased().hasSuffix(".pdf") else {
            throw fail("Invalid version identifier.")
        }
        let directory = versionsDirectory(state).standardizedFileURL.resolvingSymlinksInPath()
        let version = directory.appendingPathComponent(id).standardizedFileURL.resolvingSymlinksInPath()
        guard version.deletingLastPathComponent() == directory else { throw fail("Invalid version identifier.") }
        return version
    }

    func hasVersion(id: String, in state: FederDocumentState) -> Bool {
        guard let url = try? historyURL(id: id, state: state) else { return false }
        return manager.fileExists(atPath: url.path)
    }

    @discardableResult
    func restore(id: String, in state: FederDocumentState) throws -> Date {
        state.lock.lock(); defer { state.lock.unlock() }
        guard !state.writing else { throw fail("Saving is still running. Please try again.") }
        let old = try historyURL(id: id, state: state)
        try validatePDF(old)
        try begin(state)
        do {
            guard let stage = state.temporaryURL, let output = state.output else { throw fail("Could not prepare the restore.") }
            let input = try FileHandle(forReadingFrom: old)
            defer { try? input.close() }
            while let chunk = try input.read(upToCount: 262_144), !chunk.isEmpty {
                state.transferred += UInt64(chunk.count)
                guard state.transferred <= maxPDFBytes else { throw fail("Version is too large.") }
                try output.write(contentsOf: chunk)
            }
            // finish validates the staged PDF, checks the original baseline and
            // keeps the current original as a history entry before replacement.
            _ = stage
            return try finish(state)
        } catch {
            abort(state)
            throw error
        }
    }

    func setLimits(count: Int, megabytes: Int) throws {
        settingsLock.lock(); defer { settingsLock.unlock() }
        let values = [min(30, max(1, count)), min(4096, max(16, megabytes))]
        let data = try JSONEncoder().encode(values)
        try data.write(to: supportDirectory.appendingPathComponent("limits.json"), options: .atomic)
        historyCount = values[0]
        historyMegabytes = values[1]
    }

    func usage() -> [String: Any] {
        settingsLock.lock(); defer { settingsLock.unlock() }
        let folder = supportDirectory.appendingPathComponent("Versions", isDirectory: true)
        var bytes: Int64 = 0
        if let iterator = manager.enumerator(at: folder, includingPropertiesForKeys: [.fileSizeKey, .isRegularFileKey], options: [.skipsHiddenFiles]) {
            for case let url as URL in iterator where url.pathExtension.lowercased() == "pdf" {
                if let values = try? url.resourceValues(forKeys: [.fileSizeKey, .isRegularFileKey]), values.isRegularFile == true {
                    bytes += Int64(values.fileSize ?? 0)
                }
            }
        }
        return ["bytes": bytes, "limits": [historyCount, historyMegabytes]]
    }

    private func trimVersions(_ state: FederDocumentState) throws {
        settingsLock.lock(); let count = historyCount; let megabytes = historyMegabytes; settingsLock.unlock()
        let rows = try history(state)
        var total: Int64 = 0
        for (index, row) in rows.enumerated() {
            total += Int64(row["size"] as? Int ?? 0)
            if index > 0 && (index >= count || total > Int64(megabytes) * 1_048_576), let id = row["id"] as? String {
                try? manager.removeItem(at: historyURL(id: id, state: state))
            }
        }
    }

    /// Save Copy is deliberately separate from original-save state. It cannot
    /// accidentally redirect a queued original save to a different document.
    func saveCopy(_ data: Data, to url: URL) throws {
        let destination = try normalizedPDF(url, mustExist: false)
        settingsLock.lock()
        let isOpenOriginal = openedDocuments.contains { $0.value?.url == destination }
        settingsLock.unlock()
        guard !isOpenOriginal else {
            throw fail("Choose a different filename for Save a Copy. Use Save to update an open original safely.")
        }
        guard UInt64(data.count) <= maxPDFBytes else { throw fail("PDF is too large for this beta.") }
        let stage = destination.deletingLastPathComponent().appendingPathComponent(".Feder-\(UUID().uuidString).tmp")
        defer { try? manager.removeItem(at: stage) }
        try data.write(to: stage, options: .withoutOverwriting)
        try manager.setAttributes([.posixPermissions: 0o600], ofItemAtPath: stage.path)
        try validatePDF(stage)
        if manager.fileExists(atPath: destination.path) {
            let target = try normalizedPDF(destination)
            guard manager.isWritableFile(atPath: target.path) else { throw fail("The selected destination is read-only.") }
            _ = try manager.replaceItemAt(target, withItemAt: stage, backupItemName: nil, options: [])
        } else {
            try manager.moveItem(at: stage, to: destination)
        }
    }

    func loadSession() throws -> FederSessionState? {
        settingsLock.lock(); defer { settingsLock.unlock() }
        let url = supportDirectory.appendingPathComponent("session.json")
        guard manager.fileExists(atPath: url.path) else { return nil }
        do {
            let data = try Data(contentsOf: url)
            guard data.count <= 1_048_576 else { throw fail("Saved session is too large.") }
            let session = try JSONDecoder().decode(FederSessionState.self, from: data)
            guard session.tabs.count <= 128 else { throw fail("Saved session has too many tabs.") }
            sessionReadable = true
            return session
        } catch {
            // Never overwrite an unreadable session with an empty new one.
            sessionReadable = false
            throw error
        }
    }

    func saveSession(_ session: FederSessionState) throws {
        settingsLock.lock(); defer { settingsLock.unlock() }
        guard sessionReadable else { throw fail("The previous session could not be read and has been preserved.") }
        guard session.tabs.count <= 128 else { throw fail("Too many tabs to save in this session.") }
        let data = try JSONEncoder().encode(session)
        guard data.count <= 1_048_576 else { throw fail("Session is too large.") }
        let url = supportDirectory.appendingPathComponent("session.json")
        try data.write(to: url, options: .atomic)
        try manager.setAttributes([.posixPermissions: 0o600], ofItemAtPath: url.path)
    }

    func chooseOpen(window: NSWindow?, completion: @escaping ([URL]) -> Void) {
        precondition(Thread.isMainThread)
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.pdf]
        panel.allowsMultipleSelection = true
        panel.canChooseDirectories = false
        panel.canChooseFiles = true
        if let window = window {
            panel.beginSheetModal(for: window) { response in completion(response == .OK ? panel.urls : []) }
        } else {
            panel.begin { response in completion(response == .OK ? panel.urls : []) }
        }
    }

    func chooseSave(window: NSWindow?, suggestedName: String, completion: @escaping (URL?) -> Void) {
        precondition(Thread.isMainThread)
        let panel = NSSavePanel()
        panel.allowedContentTypes = [.pdf]
        panel.canCreateDirectories = true
        panel.nameFieldStringValue = (suggestedName as NSString).lastPathComponent
        panel.isExtensionHidden = false
        if let window = window {
            panel.beginSheetModal(for: window) { response in completion(response == .OK ? panel.url : nil) }
        } else {
            panel.begin { response in completion(response == .OK ? panel.url : nil) }
        }
    }
}