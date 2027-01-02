/*
 * Reference arithmetic from the bundled PDF.js PDFViewer.updateScale method
 * in Feder PDF 5.10.11. PDF.js copyright Mozilla Foundation and contributors.
 * Licensed under the Apache License, Version 2.0; see LICENSE-PDFJS.txt at the
 * repository root. The wrapper supplies only a scale sink, not a renderer.
 */
const MathClamp=(v,min,max)=>Math.min(max,Math.max(min,v)); export class OriginalScale { constructor(scale){this._currentScale=scale;this.pdfDocument={}} #setScale(scale){this._currentScale=scale}
  updateScale({
    drawingDelay,
    scaleFactor = null,
    steps = null,
    origin,
    pan = null
  }) {
    if (steps === null && scaleFactor === null) {
      throw new Error("Invalid updateScale options: either `steps` or `scaleFactor` must be provided.");
    }
    if (!this.pdfDocument) {
      return;
    }
    let newScale = this._currentScale;
    if (scaleFactor > 0 && scaleFactor !== 1) {
      newScale = Math.round(newScale * scaleFactor * 100) / 100;
    } else if (steps) {
      const delta = steps > 0 ? (/* inlined export .DEFAULT_SCALE_DELTA */1.1) : 1 / (/* inlined export .DEFAULT_SCALE_DELTA */1.1);
      const round = steps > 0 ? Math.ceil : Math.floor;
      steps = Math.abs(steps);
      do {
        newScale = round((newScale * delta).toFixed(2) * 10) / 10;
      } while (--steps > 0);
    }
    newScale = MathClamp(newScale, (/* inlined export .MIN_SCALE */0.1), (/* inlined export .MAX_SCALE */25));
    this.#setScale(newScale, {
      noScroll: false,
      drawingDelay,
      origin,
      pan
    });
  }

}