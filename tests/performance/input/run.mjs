// Run all input unit regressions without launching Feder PDF.
await import('./wheel-queue.test.mjs');
await import('./pinch-queue.test.mjs');
await import('./picked-queue.test.mjs');
await import('./input-order.test.mjs');
console.log('PASS 57 input regression cases (including 100,000 deterministic randomized wheel events).');