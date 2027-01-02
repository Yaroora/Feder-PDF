# Bug-fix regression tests

Feder 5.10.13 passed 25 integrated Windows native TEST scenarios (666 assertions). Fixtures are generated locally and are not personal documents.

The suite covers startup/restore, source-isolated tab shortcuts, rotated and adjacent-page zoom anchors, active text zoom and undoable clear, async shape completion, imported group translation, clipboard geometry/late completion, save receipt replay and concurrent file recovery, plus the earlier save, rendering, annotation, keyboard, focus and update regressions. The tests use isolated TEST profiles and never install or operate the normal Feder instance.

Run one TEST executable at a time. See `tests/performance/BENCHMARK-README.md` for the .NET 8 build invocation and generated fixture setup. `make-render-async-fixture.cjs` and `make-group-fixture.cjs` create the additional disposable PDFs used by the new regression methods. The native checks exercise actual WebView2 interactions; physical secondary-monitor and input hardware coverage is limited.

A rare concurrent atomic file replacement cannot be prevented by a path hash alone. Feder now preserves the actual overwritten preimage in a named recovery file and reports a conflict instead of a successful save. It does not automatically roll back over another edit.
