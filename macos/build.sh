#!/bin/bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
MODE="${1:-build}"
ARCH="${2:-$(uname -m)}"
case "$ARCH" in arm64|x86_64) ;; *) echo "Unsupported architecture: $ARCH" >&2; exit 2;; esac
VERSION="5.10.8-beta.1"
DIST="$ROOT/macos/dist/$ARCH"
APP="$DIST/Feder PDF.app"
EXE="$APP/Contents/MacOS/FederPDF"
if [[ "$(uname -s)" != Darwin ]]; then echo 'Build on macOS with Xcode Command Line Tools.' >&2; exit 2; fi
if [[ "$MODE" == package ]]; then
  test -x "$EXE"
  /usr/bin/codesign --verify --strict --verbose=2 "$APP"
  ARCHIVE="$DIST/Feder_PDF_${VERSION}_${ARCH}.zip"
  test ! -e "$ARCHIVE" || { echo 'Refusing to overwrite existing archive.' >&2; exit 2; }
  /usr/bin/ditto -c -k --sequesterRsrc --keepParent "$APP" "$ARCHIVE"
  STAGE="$(mktemp -d "${TMPDIR:-/tmp}/feder-zip.XXXXXX")"
  trap 'case "$STAGE" in "${TMPDIR:-/tmp}"/feder-zip.*) rm -rf -- "$STAGE";; esac' EXIT
  /usr/bin/ditto -x -k "$ARCHIVE" "$STAGE"
  RESTORED="$STAGE/Feder PDF.app"
  /usr/bin/codesign --verify --strict --verbose=2 "$RESTORED"
  [[ "$(/usr/bin/lipo -archs "$RESTORED/Contents/MacOS/FederPDF")" == "$ARCH" ]]
  (cd "$DIST" && shasum -a 256 "$(basename "$ARCHIVE")" > SHA256SUMS.txt)
  echo "Packaged and reverified: $ARCHIVE"
  exit 0
fi
[[ "$MODE" == build ]] || { echo 'Usage: build.sh build|package [arm64|x86_64]' >&2; exit 2; }
test ! -e "$APP" || { echo 'App output already exists; use a clean checkout/build directory.' >&2; exit 2; }
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources/site"
cp "$ROOT/macos/Info.plist" "$APP/Contents/Info.plist"
/usr/bin/plutil -lint "$APP/Contents/Info.plist"
/usr/bin/ditto -x -k "$ROOT/site.zip" "$APP/Contents/Resources/site"
test -f "$APP/Contents/Resources/site/web/viewer.html"
# Keep the validated Windows web payload intact; overlay only Mac-specific adapter files.
if [[ -d "$ROOT/macos/web" ]]; then /usr/bin/ditto "$ROOT/macos/web" "$APP/Contents/Resources/site/web"; fi
test -f "$APP/Contents/Resources/site/web/mac-bridge.js"
# PDF.js modules run in both document and worker realms; WKUserScript cannot
# reach a worker's global object. Prefix the Mac-only compatibility prelude
# independently in each exact packed module, without changing source archives.
python3 - "$APP/Contents/Resources/site" <<'PY'
import pathlib, sys
root = pathlib.Path(sys.argv[1])
prelude = (root / 'web/mac-polyfills.js').read_bytes()
assert prelude.strip(), 'Missing compatibility prelude'
for relative in ('web/viewer.mjs', 'build/pdf.mjs', 'build/pdf.worker.mjs'):
    module = root / relative
    original = module.read_bytes()
    assert original.strip() and not original.startswith(b'#!'), relative
    module.write_bytes(prelude + b'\n;\n' + original)
    print('Injected Mac-only polyfill:', relative)
PY
cp "$ROOT/LICENSE" "$ROOT/THIRD-PARTY-NOTICES.md" "$ROOT/LICENSE-PDFJS.txt" "$ROOT/macos/INSTALL.txt" "$APP/Contents/Resources/"
ICONSET="$DIST/Feder.iconset"
mkdir -p "$ICONSET"
# Reuse the largest embedded PNG rather than the ICO's first 16px frame.
python3 - "$ROOT/Feder/feder.ico" "$DIST/icon-source.png" <<'PY'
import pathlib, struct, sys
blob = pathlib.Path(sys.argv[1]).read_bytes()
reserved, kind, count = struct.unpack_from('<HHH', blob)
assert reserved == 0 and kind == 1 and count > 0
frames = []
for i in range(count):
    w, h, _, _, _, _, size, offset = struct.unpack_from('<BBBBHHII', blob, 6 + 16*i)
    payload = blob[offset:offset+size]
    if len(payload) == size and payload.startswith(b'\x89PNG\r\n\x1a\n'):
        frames.append(((w or 256)*(h or 256), payload))
assert frames, 'Icon has no valid PNG frame'
pathlib.Path(sys.argv[2]).write_bytes(max(frames, key=lambda f:f[0])[1])
PY
for size in 16 32 128 256 512; do
  /usr/bin/sips -z "$size" "$size" "$DIST/icon-source.png" --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
  double=$((size*2))
  /usr/bin/sips -z "$double" "$double" "$DIST/icon-source.png" --out "$ICONSET/icon_${size}x${size}@2x.png" >/dev/null
done
/usr/bin/iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/Feder.icns"
SDK="$(xcrun --sdk macosx --show-sdk-path)"
xcrun swiftc -swift-version 5 -O -target "$ARCH-apple-macos15.0" -sdk "$SDK" \
  -framework AppKit -framework WebKit -framework PDFKit -framework UniformTypeIdentifiers \
  "$ROOT"/macos/Sources/*.swift -o "$EXE"
# Ad-hoc signing is free and satisfies Apple Silicon code-integrity requirements.
# It is NOT Developer ID signing or Apple notarization.
/usr/bin/codesign --force --sign - --timestamp=none "$APP"
/usr/bin/codesign --verify --strict --verbose=2 "$APP"
[[ "$(/usr/bin/lipo -archs "$EXE")" == "$ARCH" ]] || { echo "Unexpected executable architecture" >&2; exit 1; }
echo "Built: $APP"
