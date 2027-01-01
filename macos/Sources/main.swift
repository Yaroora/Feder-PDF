import AppKit

@MainActor func launchFeder() {
let application = NSApplication.shared
application.setActivationPolicy(.regular)
var testOutput: URL?
if let index = CommandLine.arguments.firstIndex(of: "--self-test"), CommandLine.arguments.indices.contains(index + 1) {
    testOutput = URL(fileURLWithPath: CommandLine.arguments[index + 1], isDirectory: true)
}
do {
    let support = testOutput?.appendingPathComponent("app-support", isDirectory: true)
    let service = try FederFileService(supportDirectory: support)
    guard let resources = Bundle.main.resourceURL else { throw NSError(domain: "Feder", code: 1, userInfo: [NSLocalizedDescriptionKey: "App resources are missing."]) }
    let delegate = FederAppDelegate(fileService: service, resources: resources.appendingPathComponent("site", isDirectory: true), testOutputDirectory: testOutput)
    application.delegate = delegate
    application.run()
    withExtendedLifetime(delegate) {}
} catch {
    if testOutput != nil { fputs("Feder startup failed: \(error.localizedDescription)\n", stderr); exit(1) }
    let alert = NSAlert(); alert.messageText = "Feder PDF could not start"; alert.informativeText = error.localizedDescription; alert.runModal()
    exit(1)
}

}
MainActor.assumeIsolated { launchFeder() }
