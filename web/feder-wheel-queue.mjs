// Batches ordinary wheel ticks without changing PDF.js step rounding or bounds.
// Touchpad pinch and programmatic/preset zoom do not use this queue.
export function stepScale(scale, steps) {
  if (!steps) return scale;
  const delta = steps > 0 ? 1.1 : 1 / 1.1;
  const round = steps > 0 ? Math.ceil : Math.floor;
  let count = Math.abs(steps);
  do { scale = round((scale * delta).toFixed(2) * 10) / 10; } while (--count > 0);
  return Math.max(.1, Math.min(25, scale));
}
function validSnapshot(base) {
  return !!base?.allowed && Number.isFinite(base.scale) && base.scale > 0;
}
function sameSnapshot(a,b) {
  return a && validSnapshot(b) && a.doc === b.doc && a.scale === b.scale &&
    a.rotation === b.rotation && a.mode === b.mode && a.page === b.page &&
    a.left === b.left && a.top === b.top;
}
export function createWheelZoomQueue({snapshot, apply, requestFrame, cancelFrame}) {
  let pending = null, frame = 0;
  function cancel() {
    if (frame) cancelFrame(frame);
    frame = 0; pending = null;
  }
  function flush() {
    if (frame) cancelFrame(frame);
    frame = 0;
    const p = pending; pending = null;
    if (!p || !sameSnapshot(p.base, snapshot())) return;
    if (p.target !== p.base.scale) apply(p.target / p.base.scale, p.origin);
  }
  function push(steps, origin) {
    if (!steps) return;
    let base = snapshot();
    if (!validSnapshot(base)) {cancel(); return;}
    if (pending && (!sameSnapshot(pending.base, base) || pending.origin[0] !== origin[0] || pending.origin[1] !== origin[1])) {
      flush();
      base = snapshot(); // Only a preceding flush can change the accepted geometry.
      if (!validSnapshot(base)) return;
    }
    pending ||= {base, target:base.scale, origin:[...origin]};
    pending.target = stepScale(pending.target, steps);
    if (!frame) frame = requestFrame(flush);
  }
  return {push, flush, cancel};
}

// Precision touchpads deliver pixel Ctrl-wheel deltas. Keep the original
// per-frame sum, clamp and last pointer origin, but never pan/scale a different
// document, page, or geometry after an intervening input.
export function createPinchZoomQueue({snapshot, apply, requestFrame, cancelFrame}) {
  let pending = null, frame = 0;
  function cancel() {
    if (frame) cancelFrame(frame);
    frame = 0; pending = null;
  }
  function flush() {
    if (frame) cancelFrame(frame);
    frame = 0;
    const p = pending; pending = null;
    if (!p || !p.amount || !sameSnapshot(p.base, snapshot())) return;
    apply(Math.exp(Math.max(-.55, Math.min(.55, p.amount))), p.origin);
  }
  function push(amount, origin) {
    if (!Number.isFinite(amount) || !amount) return;
    const base = snapshot();
    if (!validSnapshot(base)) {cancel(); return;}
    if (pending && !sameSnapshot(pending.base, base)) cancel();
    pending ||= {base, amount:0, origin:[...origin]};
    pending.amount += amount;
    pending.origin = [...origin];
    if (!frame) frame = requestFrame(flush);
  }
  return {push, flush, cancel};
}
