# Feder PDF

Feder is a lightweight PDF editor for Windows 10/11 (x64), designed for studying, annotating and organizing documents.

## Funktionen

- PDF-Tabs und farbige Gruppen mit gespeicherter Sitzung
- Stift, Marker, Radierer, Formen, Lineal, Auswahl und Textfelder
- Hoch- und tiefgestellte Zeichen und formatierte Zwischenablage
- Speichern direkt in PDF-Dateien, Verlauf und Druck
- GitHub-Updates mit einer Bestätigung vor der Installation

## Download

Die Windows-Installationsdateien liegen unter [Releases](https://github.com/Yaroora/Feder-PDF/releases). Benötigt wird die Microsoft Edge WebView2 Runtime. Die EXE ist derzeit nicht digital signiert; die Versionsdownloads werden mit SHA-256 geprüft. Bestehende Dokumente bleiben lokal.

## Build

.NET 8 SDK, Windows x64, PowerShell.

```powershell
.\build.ps1
```

Die mitgelieferte site.zip enthält den eingebetteten Viewer. Um die PDF.js-Assets neu aufzubereiten, benötigst du zusätzlich Python 3.10 oder neuer:

```powershell
.\build.ps1 -Repack
```

## Datenschutz

Feder verarbeitet PDF-Dateien lokal. Es fragt GitHub für verfügbare Programmversionen ab. Der Quellcode enthält keine Schlüssel, persönlichen Profile oder privaten Dokumente.

## Lizenz

Eigener Feder-Code: MIT (siehe LICENSE). PDF.js und weitere Fremdbibliotheken behalten ihre ursprünglichen Lizenzen (siehe THIRD-PARTY-NOTICES.md, LICENSE-PDFJS.txt und die beigefügten Lizenzdateien).
