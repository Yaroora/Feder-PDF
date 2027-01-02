# Input regression tests

Requires Node.js 20 or newer. From the repository root:

```sh
node tests/performance/input/run.mjs
```

No npm packages, native application, documents, network access or installation required. These deterministic tests execute the actual wheel queue module and selected scheduling code extracted from `web/feder.js` against an isolated mock event/animation-frame environment.

- `wheel-queue.test.mjs`: 12 cases, including 5,000 deterministic sequences of 20 events compared with the original PDF.js scale arithmetic; event-by-event limits and rounding, origin changes, document/scroll/rotation invalidation, zero input and cancellation.
- `picked-queue.test.mjs`: 4 cases, selection-box refresh coalescing and stale selection handling.
- `input-order.test.mjs`: 20 cases, pinch/wheel ordering, bounds, pending pointerdown cancellation, rendered scale preservation, subsequent wheel input and self-generated scroll-state notifications.

`baseline-update-scale.mjs` preserves PDF.js arithmetic from the bundled 5.10.11 implementation to prevent comparing the queue to itself. See the repository root's `LICENSE-PDFJS.txt` for attribution and license.

These unit regressions prove event and scale arithmetic behavior under the stated mocks. They do not measure native rendering speed, actual hardware input, WebView2 timing, or pixel anchor fidelity. The native QA harness and benchmark provide separate evidence.