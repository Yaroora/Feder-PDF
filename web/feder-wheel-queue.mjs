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
export function createWheelZoomQueue({snapshot, apply, requestFrame, cancelFrame}) {
  let pending = null, frame = 0;
  function cancel() {
    if (frame) cancelFrame(frame);
    frame = 0; pending = null;
  }
  function same(a,b) {
    return a && b && a.doc === b.doc && a.scale === b.scale &&
      a.rotation === b.rotation && a.mode === b.mode &&
      a.left === b.left && a.top === b.top && b.allowed;
  }
  function flush() {
    if (frame) cancelFrame(frame);
    frame = 0;
    const p = pending; pending = null;
    if (!p || !same(p.base, snapshot())) return;
    if (p.target !== p.base.scale) apply(p.target / p.base.scale, p.origin);
  }
  function push(steps, origin) {
    if (!steps) return;
    const base = snapshot();
    if (!base?.allowed || !Number.isFinite(base.scale) || base.scale <= 0) {cancel(); return;}
    if (pending && (!same(pending.base, base) || pending.origin[0] !== origin[0] || pending.origin[1] !== origin[1])) flush();
    const current = snapshot();
    if (!current?.allowed) return;
    pending ||= {base:current, target:current.scale, origin:[...origin]};
    pending.target = stepScale(pending.target, steps);
    if (!frame) frame = requestFrame(flush);
  }
  return {push, flush, cancel};
}
