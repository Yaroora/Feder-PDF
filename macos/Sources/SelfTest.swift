import AppKit
import WebKit

// Runs only when explicitly launched with --self-test. All files are synthetic.
@MainActor
final class FederSelfTest {
    private static var instance: FederSelfTest?
    let app: FederAppDelegate
    let output: URL
    var checks: [[String: Any]] = []
    var finished = false
    init(app: FederAppDelegate, output: URL) { self.app = app; self.output = output }
    static func run(app: FederAppDelegate, outputDirectory: URL) {
        let test = FederSelfTest(app: app, output: outputDirectory)
        instance = test
        Task { await test.execute() }
        DispatchQueue.main.asyncAfter(deadline: .now() + 150) {
            if !test.finished { test.record(false, "Suite timeout", "Native app did not finish within 150 seconds"); test.finish() }
        }
    }
    func record(_ ok: Bool, _ name: String, _ detail: String = "") {
        checks.append(["name": name, "passed": ok, "detail": detail])
        print("\(ok ? "PASS" : "FAIL") \(name) \(detail)")
    }
    func pause(_ milliseconds: UInt64 = 100) async { try? await Task.sleep(nanoseconds: milliseconds * 1_000_000) }
    func js(_ tab: FederTab, _ expression: String) async throws -> Any {
        try await withCheckedThrowingContinuation { continuation in
            tab.webView.callAsyncJavaScript("return (\(expression));", arguments: [:], in: nil, in: .page) { result in
                continuation.resume(with: result)
            }
        }
    }
    func wait(_ tab: FederTab, _ expression: String, _ seconds: Double = 15) async -> Bool {
        let limit = Date().addingTimeInterval(seconds)
        while Date() < limit {
            if let value = try? await js(tab, "Boolean(\(expression))"), (value as? Bool) == true { return true }
            await pause()
        }
        return false
    }
    func require(_ tab: FederTab, _ expression: String, _ name: String, _ seconds: Double = 15) async throws {
        let ok = await wait(tab, expression, seconds)
        if ok { record(true, name) }
        else {
            let diagnostic = await diagnostics(tab)
            record(false, name, diagnostic)
            await snapshot(tab, "failure.png")
        }
        if !ok { throw NSError(domain: "FederSelfTest", code: 1, userInfo: [NSLocalizedDescriptionKey: name]) }
    }
    func diagnostics(_ tab: FederTab) async -> String {
        let frame = tab.webView.frame
        let url = tab.webView.url
        let native = "ready=\(tab.ready) document=\(tab.document != nil) local=\(app.resourceServer.permits(url)) scheme=\(url?.scheme ?? "nil") frame=\(frame.width)x\(frame.height) loading=\(tab.webView.isLoading)"
        let script = """
        JSON.stringify({state:document.readyState,application:typeof window.PDFViewerApplication,bridge:typeof window.chrome?.webview,save:typeof window.federSave,file:typeof window.federFile,pages:window.PDFViewerApplication?.pdfDocument?.numPages??null,canvas:[...document.querySelectorAll('.page canvas')].map(c=>({w:c.width,h:c.height})),viewport:[innerWidth,innerHeight],toolbar:!!document.getElementById('fed'),error:document.querySelector('#notice')?.textContent?.slice(0,200),pdfError:document.querySelector('#errorMessage')?.textContent?.slice(0,200),errors:window.federMacErrors??[],scripts:[...document.scripts].map(s=>s.src.split('/').pop())})
        """
        do { return native + " web=" + String(describing: try await js(tab, script)) }
        catch { return native + " diagnostic JS error=" + error.localizedDescription }
    }
    func snapshot(_ tab: FederTab, _ name: String) async {
        await withCheckedContinuation { (continuation: CheckedContinuation<Void, Never>) in
            tab.webView.takeSnapshot(with: nil) { image, error in
                if let image = image, let tiff = image.tiffRepresentation, let bitmap = NSBitmapImageRep(data: tiff), let png = bitmap.representation(using: .png, properties: [:]) {
                    try? png.write(to: self.output.appendingPathComponent(name))
                } else { self.record(false, "Screenshot \(name)", error?.localizedDescription ?? "No image") }
                continuation.resume()
            }
        }
    }
    // Minimal one-page PDF built with a correct xref table, never copied from user data.
    func blankPDF() -> Data {
        var bytes = Data("%PDF-1.4\n".utf8)
        let objects = ["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << >> /Contents 4 0 R >>", "<< /Length 0 >>\nstream\n\nendstream"]
        var offsets = [Int]()
        for (i, object) in objects.enumerated() { offsets.append(bytes.count); bytes.append(Data("\(i+1) 0 obj\n\(object)\nendobj\n".utf8)) }
        let start = bytes.count
        bytes.append(Data("xref\n0 5\n0000000000 65535 f \n".utf8))
        for offset in offsets { bytes.append(Data(String(format: "%010d 00000 n \n", offset).utf8)) }
        bytes.append(Data("trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n\(start)\n%%EOF\n".utf8))
        return bytes
    }
    func fileSafetyTests() throws {
        let folder = output.appendingPathComponent("file-service-tests", isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let service = try FederFileService(supportDirectory: folder.appendingPathComponent("state", isDirectory: true))
        let file = folder.appendingPathComponent("fixture.pdf")
        let initial = blankPDF()
        try initial.write(to: file, options: .atomic)
        let state = try service.open(url: file)
        try service.begin(state)
        var rejected = false
        do { try service.append(base64: "%%%invalid%%%", to: state) } catch { rejected = true }
        record(rejected && (try? Data(contentsOf: file)) == initial, "Invalid Base64 rejected without altering PDF")
        try service.begin(state)
        try service.append(base64: Data("not a PDF".utf8).base64EncodedString(), to: state)
        rejected = false
        do { try service.finish(state) } catch { rejected = true }
        record(rejected && (try? Data(contentsOf: file)) == initial, "Incomplete staged PDF rejected; original preserved")
        try service.begin(state)
        try service.append(base64: initial.base64EncodedString(), to: state)
        service.abort(state)
        record(!state.writing && (try? Data(contentsOf: file)) == initial, "Explicit abort releases writer and preserves original")
        let left = try FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)
        record(!left.contains(where: { $0.lastPathComponent.hasPrefix(".Feder-") }), "All failed and aborted staging files removed")
        try service.begin(state)
        try service.append(base64: initial.base64EncodedString(), to: state)
        var external = initial
        external.append(Data("\n% external writer\n".utf8))
        try external.write(to: file, options: .atomic)
        rejected = false
        do { try service.finish(state) } catch { rejected = true }
        record(rejected && (try? Data(contentsOf: file)) == external, "Concurrent external file edit is never overwritten")
        rejected = false
        do { _ = try service.open(url: URL(string: "https://example.invalid/private.pdf")!) } catch { rejected = true }
        record(rejected, "Remote document URL rejected by file service")
        rejected = false
        do { try service.saveCopy(initial, to: file) } catch { rejected = true }
        record(rejected && (try? Data(contentsOf: file)) == external, "Save Copy cannot overwrite an open original")
        rejected = false
        do { try service.restore(id: "../fixture.pdf", in: state) } catch { rejected = true }
        record(rejected, "History restore rejects path traversal")
        let sessionURL = service.supportDirectory.appendingPathComponent("session.json")
        let corrupt = Data("{malformed-session".utf8)
        try corrupt.write(to: sessionURL)
        rejected = false
        do { _ = try service.loadSession() } catch { rejected = true }
        record(rejected, "Malformed prior session detected")
        rejected = false
        do { try service.saveSession(FederSessionState(tabs: [], active: 0)) } catch { rejected = true }
        record(rejected && (try? Data(contentsOf: sessionURL)) == corrupt, "Malformed session preserved rather than overwritten")
    }
    func execute() async {
        do {
            try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
            try fileSafetyTests()
            let source = output.appendingPathComponent("synthetic-input.pdf")
            let initial = blankPDF()
            try initial.write(to: source, options: .atomic)
            guard let tab = app.addTab(url: source) else { throw NSError(domain: "FederSelfTest", code: 2, userInfo: [NSLocalizedDescriptionKey: "Native tab creation failed"]) }
            app.selectTab(tab)
            try await require(tab, "window.PDFViewerApplication?.pdfDocument?.numPages===1 && document.querySelector('.page canvas')?.width>0 && typeof window.federSave==='function'", "Native WKWebView opens and renders synthetic PDF", 45)
            record(app.resourceServer.permits(tab.webView.url), "Viewer is served from local resources", tab.webView.url?.scheme ?? "nil")
            record(!app.resourceServer.permits(URL(string: "https://example.invalid/")) && !app.resourceServer.permits(URL(fileURLWithPath: "/etc/passwd")), "Navigation policy rejects external and arbitrary file URLs")
            if let base = app.resourceServer.baseURL {
                let probes: [(String, Int)] = [("web/%2e%2e/%2e%2e/etc/passwd",404), ("web/missing-qa-resource.txt",404)]
                for (path, expected) in probes {
                    let (data,response) = try await URLSession.shared.data(from: URL(string: base.absoluteString + path)!)
                    record((response as? HTTPURLResponse)?.statusCode == expected && data.isEmpty, "Resource server rejects \(path)")
                }
                var components = URLComponents(url: base, resolvingAgainstBaseURL: false)!
                components.path = "/wrong-token/web/viewer.html"
                let (data,response) = try await URLSession.shared.data(from: components.url!)
                record((response as? HTTPURLResponse)?.statusCode == 404 && data.isEmpty, "Resource server rejects unauthenticated resource URL")
            }
            _ = try await js(tab, "(()=>{localStorage.federAuto='off'; PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'; window.__qaErrors=[]; window.addEventListener('error',e=>__qaErrors.push(e.message)); window.addEventListener('unhandledrejection',e=>__qaErrors.push(String(e.reason)));return true})()")
            try await require(tab, "['open','mouse','pen','mark','textTool','shapes','write','prefs'].every(id=>document.getElementById(id))", "Original Feder toolbar loaded")
            _ = try await js(tab, "(()=>{document.getElementById('textTool').click();return true})()")
            try await require(tab, "PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager.getLayer(0)?.federTextReady()", "Text editor layer ready")
            _ = try await js(tab, "(()=>{let l=PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager.getLayer(0),r=l.div.getBoundingClientRect();let e=l.createAndAddNewEditor({offsetX:r.width*.2,offsetY:r.height*.25},false,{color:'#2549ce',fontSize:18});window.__qaEditor=e;e.editorDiv.focus();document.execCommand('insertText',false,'Feder Mac H₂O');e.editorDiv.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:'Feder Mac H₂O'}));return true})()")
            try await require(tab, "document.querySelector('.freeTextEditor .internal')?.innerText==='Feder Mac H₂O'", "Original text editor accepts Unicode formula")
            _ = try await js(tab, "(()=>{document.getElementById('mouse').click();federModified();return true})()")
            try await require(tab, "federDirty(false)", "Editing marks document unsaved")
            await snapshot(tab, "viewer.png")
            _ = try await js(tab, "(()=>{document.getElementById('write').click();return true})()")
            try await require(tab, "!federDirty(false)&&!federBusy()", "Save button completes native chunked save", 25)
            let saved = try Data(contentsOf: source)
            record(saved != initial && saved.starts(with: Data("%PDF-".utf8)), "Atomic write produces changed PDF on disk")
            guard let second = app.addTab(url: source) else { throw NSError(domain: "FederSelfTest", code: 3, userInfo: [NSLocalizedDescriptionKey: "Second tab creation failed"]) }
            app.selectTab(second)
            try await require(second, "window.PDFViewerApplication?.pdfDocument?.numPages===1 && document.querySelector('.page canvas')?.width>0", "Saved PDF reopens in another native tab", 30)
            let annotations = try await js(second, "(async()=>{let a=await (await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();return a.filter(x=>x.subtype==='FreeText').map(x=>x.contentsObj?.str)})()")
            record((annotations as? [String])?.contains("Feder Mac H₂O") == true, "Saved FreeText annotation survives reopen", String(describing: annotations))
            await snapshot(second, "reopen.png")
            app.selectTab(tab)
            record(app.activeTab === tab, "Native tab selection preserves original document")
            let errors = try await js(tab, "[...(window.federMacErrors??[]),...(window.__qaErrors??[])]")
            record((errors as? [String])?.isEmpty == true, "No unhandled JavaScript errors during editing", String(describing: errors))

        } catch { record(false, "Suite interrupted", error.localizedDescription) }
        finish()
    }
    func finish() {
        guard !finished else { return }; finished = true
        let failed = checks.filter { ($0["passed"] as? Bool) != true }.count
        #if arch(arm64)
        let architecture = "arm64"
        #else
        let architecture = "x86_64"
        #endif
        let report: [String:Any] = ["passed": checks.count-failed, "failed": failed, "checks": checks, "platform": ProcessInfo.processInfo.operatingSystemVersionString, "architecture": architecture, "coverageLimits": ["Real trackpad, physical keyboard, printing, Gatekeeper first-launch, accessibility and manual drag/drop require a Mac tester. Editor creation uses the actual PDF.js editor API, not physical pointer input."]]
        if let data = try? JSONSerialization.data(withJSONObject: report, options: [.prettyPrinted,.sortedKeys]) { try? data.write(to: output.appendingPathComponent("report.json"), options: .atomic) }
        fflush(stdout)
        exit(failed == 0 ? 0 : 1)
    }
}
