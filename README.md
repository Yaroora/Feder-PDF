# Feder PDF

A free, open-source PDF editor for Windows. Made for reading, annotating and organizing documents without getting in the way.

[Download the latest release](https://github.com/Yaroora/Feder-PDF/releases/latest)

## Features

- Tabs and color-coded document groups
- Pen, highlighter, eraser, ruler, shapes and text annotations
- Rich text, including superscript and subscript
- Selection, signatures, undo/redo, version history and autosave
- Print preview and updates through GitHub\n- Interface in English, German, French, Italian and Spanish

## Installation

Download the Windows x64 installer from Releases. Feder requires the Microsoft Edge WebView2 Runtime. The installer is not code-signed yet.

## Privacy

Feder processes PDFs locally. The built-in updater checks this GitHub repository for new releases and downloads updates only when you choose to install them. Your documents are not uploaded.

## Build from source

Windows, .NET 8 SDK and PowerShell:

```powershell
.\build.ps1
```

To rebuild the bundled PDF.js viewer, install Python 3.10+ and run `.\build.ps1 -Repack`.

## License

Feder PDF is licensed under the MIT License. Forks, modifications and projects built on Feder are welcome. Please keep the original copyright and license notice, credit Feder PDF, and distinguish your fork from the official project.

Third-party components retain their own licenses. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
