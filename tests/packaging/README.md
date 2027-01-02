# Asset packaging checks

From the repository root, run `python pack.py` and then
`python tests/packaging/test-package.py`.

The package is built from the vendor entries in `pdf.zip` and the custom
runtime files explicitly listed in `site-assets.txt`. Add intentional new
custom assets to that list as `text` (UTF-8 with canonical LF in the ZIP) or
`binary` (unchanged bytes). Local generated files, PDFs, source maps and
test artifacts do not enter `site.zip`. PDF.js source archive, all shipped
PDF.js resources and all licenses/notices are retained.

The test checks production `pack.py` on a fresh isolated directory, a repeated
pack, stale generated vendor assets, stray local files and failing manifest
entries. A Git checkout additionally flags a newly tracked web/build asset
missing from the manifest. No application install or private files are used.

Benchmark generation cost with:

```
python tests/packaging/benchmark-pack.py <baseline-dir> <candidate-dir> --repeats 5
```

The comparison times complete pack.py runs, excluding staging copies, and
reports ranges and generated web/build bytes. Canonical ZIP ordering,
timestamps, permissions and compression are stable with a fixed Python/zlib
version; cross-version compression may differ while entry contents match.

The installer output name is derived from the three-part project version.
The Windows release/updater filename format and Mac-compatible resource bundle
remain unchanged.
