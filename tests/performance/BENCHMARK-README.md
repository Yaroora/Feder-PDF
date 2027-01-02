# Zoom performance tests

These tests use generated PDFs and isolated Windows TEST builds. They never read a user's documents or installed Feder profile.

## Reproduce

1. Run `node make-zoom-fixtures.cjs`, then optionally `node make-zoom-dense.cjs` or `node make-zoom-1000.cjs`.
2. Build with .NET 8: `dotnet publish Feder/Feder.csproj -c Release -r win-x64 --self-contained true -p:DefineConstants=TEST -p:PublishSingleFile=false -o dist-test`.
3. In a fresh disposable working directory, copy a generated PDF as `fixture.pdf`, plus `zoom-profiler.js` and `zoom-preload.js`. Write `zoomburst5112` to `step32`, then launch the test executable with `fixture.pdf`. Run one TEST instance at a time.
4. Compare `zoom-results.json` between versions, using the same runtime, fixture, viewport, and delivered wheel delta. The test records trusted input, frame gaps, scale/anchor, browser performance counters, and visible raster settling. Its stability wait is not a measurement of raw rendering latency.

## Repeat measurements

Two independent baseline runs (Feder 5.10.11, `ea9069b`) and two runs of the optimized candidate used the same 100- and 300-page mixed-size synthetic PDFs. All eight workloads matched the starting page/canvas footprint and final scale/raster footprint. The figures below are observed ranges, not guaranteed speeds.

| Metric | 5.10.11 | Candidate |
|---|---:|---:|
| Browser task time, all eight workloads | 4.69–4.73 s | 3.98–4.18 s |
| 300-page intrinsic-rotation zoom, frame-gap p95 | 66.6–83.4 ms | 16.9–33.3 ms |
| 300-page intrinsic-rotation zoom, synchronous zoom p95 | 21.8–37.7 ms | 16.3–17.6 ms |
| Ordinary mouse zoom operations, identical delivered wheel input | 24 | 16–18 |

Total browser task time was about 13% lower across the suite. Individual workloads vary; some per-call mouse timings increased, and double-rotation p95 ranges overlap. This is not a whole-app or low-end-device speed guarantee.

Separate synthetic microbenchmarks measured approximately 5× faster Base64 decoding with reduced temporary allocations and approximately 89× faster repeated native group-label width lookup. These are isolated subpaths, not app-wide speedups.

## Regression work

Additional TEST cases cover visible render priority, page/rotation anchors, text and annotation save/reopen, tab groups, update state, and native save transactions. Do not mark a release ready from timing results alone.

Native comparison confirmed two unchanged behaviors from 5.10.11: scaling commits a live text editor (contents survive save/reopen), and six high-zoom rotated-page anchor checks retain the same small offset. The full annotation preservation suite passed 118 checks, and the anchor comparison produced identical results for all 54 checks. Both behaviors are tracked for the next fix round.

A separate synthetic same-turn burst of 50 wheel events reached the same zoom limit using 50 baseline scale updates versus one candidate update. Synchronous handling changed from 24.4 ms to 0.8 ms; elapsed time through two animation frames was 28.2 ms versus 30.2 ms. This demonstrates work avoidance, not a 50x end-to-end latency improvement.
