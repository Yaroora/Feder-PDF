# Feder PDF

A free, open-source PDF editor for Windows and macOS. Made for reading, annotating and organizing documents without getting in the way.

[Windows — stable](https://github.com/Yaroora/Feder-PDF/releases/latest)  
[macOS — beta](https://github.com/Yaroora/Feder-PDF/releases/tag/macos-beta-1)

## Features (Windows)

- Tabs and color-coded document groups
- Pen, highlighter, eraser, ruler, shapes and text annotations
- Rich text, including superscript and subscript
- Selection, signatures, undo/redo, version history and autosave
- Print preview and updates through GitHub
- Interface in English, German, French, Italian and Spanish

## Installation

**Windows:** Download the x64 installer from the stable release. Feder requires the Microsoft Edge WebView2 Runtime. The installer is not code-signed yet.

**macOS:** Requires macOS 15 or later. Choose `arm64` for Apple silicon or `x86_64` for Intel on the [beta release page](https://github.com/Yaroora/Feder-PDF/releases/tag/macos-beta-1). Updates are manual during the beta. The app is not notarized; see the [Mac installation instructions and limitations](https://github.com/Yaroora/Feder-PDF/blob/macos-beta/macos/README.md).

## Privacy

Feder processes PDFs locally. On Windows, the built-in updater checks this GitHub repository for new releases and downloads updates only when you choose to install them. Your documents are not uploaded.

## Build from source

Windows, .NET 8 SDK and PowerShell:

```powershell
.\build.ps1
```

To rebuild the bundled PDF.js viewer, install Python 3.10+ and run `.\build.ps1 -Repack`.

For macOS build instructions, see the [Mac source branch](https://github.com/Yaroora/Feder-PDF/tree/macos-beta/macos).

## License

Feder PDF is licensed under the MIT License. Forks, modifications and projects built on Feder are welcome. Please keep the original copyright and license notice, credit Feder PDF, and distinguish your fork from the official project.

Third-party components retain their own licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
