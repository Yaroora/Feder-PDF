# Feder PDF for macOS

An experimental native Mac version of Feder PDF. It reuses the existing PDF viewer and editing tools in a macOS window. The stable Windows release is unchanged.

## Cost and installation

The beta is free. Neither the developer nor the person using it needs a paid Apple Developer membership for this build. It uses a free ad-hoc code signature, not a Developer ID certificate, and is not notarized by Apple.

Requires macOS 15 or later. Download the Mac beta from this repository's prereleases when available. Choose `arm64` for an Apple Silicon Mac or `x86_64` for an Intel Mac. Unzip the downloaded archive and drag Feder PDF to Applications.

macOS can block the first launch because Apple has not verified the developer. Only consider approving the app if you trust the source and have verified the download. Follow [Apple's per-app guidance](https://support.apple.com/102445); do not disable system security globally. A school or employer may prohibit unnotarized applications.

## Beta scope

Use copies of important documents while testing.

The Mac host provides local PDF opening, editing, saving, version history and multiple document tabs. Some platform features differ from Windows:

- Updates are manual. **Check for Updates** opens the GitHub releases page; it does not download or replace the application automatically.
- The first beta does not provide the Windows color-coded tab groups.
- Dragging a PDF into the viewer may ask you to select it again in the native file picker so saving has an explicitly selected destination.
- Native window menus and file pickers use macOS controls.
- Files larger than 1 GiB cannot be opened in this beta. Save a Copy currently has a 512 MiB limit.

Check the release notes for the minimum macOS version and the exact native tests completed for that build. An older deployment target or a successful compile does not establish compatibility with an older WebKit version.

## Data handling

PDF processing is local. The bundled interface is served through a read-only loopback listener on `127.0.0.1`; document contents are not served by it. Files reach the viewer through the native bridge. Opening an external link requires confirmation.

PDF version history and document session state are stored locally. The Mac beta has no document-upload service. The standard GitHub build tests use synthetic PDFs, not personal documents.

## Build and test

On a Mac with Xcode Command Line Tools installed:

```sh
bash macos/build.sh build arm64
bash macos/tests/run.sh "macos/dist/arm64/Feder PDF.app"
bash macos/build.sh package arm64
```

Use `x86_64` instead on Intel. The `macos-beta` workflow builds and runs the application on separate Apple Silicon and Intel macOS runners. It creates and verifies the signed application ZIPs only after the native test report passes.

Automated tests do not replace manual checks of Gatekeeper first launch, trackpad gestures, printing, accessibility, or a managed Mac's restrictions.

## License

The Mac host is covered by the repository's MIT License. Bundled third-party components retain their existing licenses.
