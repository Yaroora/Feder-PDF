// macOS-only WebKit adapter. The Windows frontend remains unmodified.
(() => {
  'use strict';
  if (globalThis.FEDER_MAC_TESTING) {
    globalThis.federMacErrors = [];
    const record = error => { if (globalThis.federMacErrors.length < 50) globalThis.federMacErrors.push(String(error).slice(0,2000)); };
    window.addEventListener('error', event => record(event.message));
    window.addEventListener('unhandledrejection', event => record(event.reason));
  }
  const native = globalThis.webkit?.messageHandlers?.feder;
  if (!native) throw new Error('Feder native bridge is unavailable');
  if (!Promise.withResolvers) Promise.withResolvers = function () { let resolve, reject; const promise = new this((a,b) => {resolve=a;reject=b}); return {promise,resolve,reject}; };
  if (!URL.parse) URL.parse = (url, base) => { try { return new URL(url, base); } catch { return null; } };
  const preferenceKeys = ['federPens','federAuto','federSaveDetail','federScale','federTheme','federToolLabels','federCanvas','federKeys','saveDelay','startZoom','textColor','textSize','shapeColor','shapeWidth','lastShape'];
  for (const key of preferenceKeys) {
    const value = globalThis.FEDER_MAC_PREFERENCES?.[key];
    if (typeof value === 'string' && value.length <= 8192) localStorage.setItem(key,value);
  }
  const listeners = new Set();
  const post = value => {
    if (typeof value !== 'string' || value.length > 800000) throw new Error('Invalid native message');
    native.postMessage(value);
  };
  const reply = data => {
    for (const listener of [...listeners]) {
      try { listener({ data }); } catch (error) { console.error(error); }
    }
  };
  globalThis.chrome = globalThis.chrome || {};
  globalThis.chrome.webview = Object.freeze({
    postMessage: post,
    addEventListener(type, fn) { if (type === 'message' && typeof fn === 'function') listeners.add(fn); },
    removeEventListener(type, fn) { if (type === 'message') listeners.delete(fn); },
    postMessageWithAdditionalObjects(type) {
      if (type === 'file' && nativeFilePending) { nativeFilePending = false; post('file'); }
      else if (type === 'file' || type === 'batch') {
        // WebKit does not expose filesystem paths for browser File objects.
        // Ask for explicit native selection rather than guessing a writable path.
        reply({ action: 'notice', text: 'Please choose the PDF in the file picker to enable safe saving.' });
        post('open');
      }
    }
  });
  globalThis.federMacReceive = reply;
  let savedPreferences = '';
  const persistPreferences = () => {
    const values = {};
    for (const key of preferenceKeys) { const value = localStorage.getItem(key); if (value !== null) values[key] = value; }
    const json = JSON.stringify(values);
    if (json !== savedPreferences) { savedPreferences = json; post('preferences:' + json); }
  };
  setInterval(persistPreferences, 500);
  window.addEventListener('pagehide', persistPreferences);
  for (const type of ['change','input','click']) window.addEventListener(type, () => setTimeout(persistPreferences, 0), true);
  let nativeFilePending = false;
  let opening = null;
  globalThis.federMacBeginOpen = name => { opening = { name, chunks: [] }; };
  globalThis.federMacOpenChunk = base64 => {
    if (!opening) throw new Error('No pending PDF');
    const raw = atob(base64), bytes = new Uint8Array(raw.length);
    for (let i = 0; i < raw.length; i++) bytes[i] = raw.charCodeAt(i);
    opening.chunks.push(bytes);
  };
  globalThis.federMacEndOpen = () => {
    if (!opening || typeof globalThis.federFile !== 'function') throw new Error('Viewer is not ready');
    const file = new File(opening.chunks, opening.name, { type: 'application/pdf' });
    opening = null; nativeFilePending = true; globalThis.federFile(file);
  };
  globalThis.federMacOpen = (base64, name) => {
    globalThis.federMacBeginOpen(name); globalThis.federMacOpenChunk(base64); globalThis.federMacEndOpen();
  };
  const encode = bytes => {
    let raw = '';
    for (let i = 0; i < bytes.length; i += 16384) raw += String.fromCharCode(...bytes.subarray(i, i + 16384));
    return btoa(raw);
  };
  let copyBusy = false;
  const installDownloads = () => {
    const app = globalThis.PDFViewerApplication;
    if (!app?.downloadManager) { setTimeout(installDownloads, 30); return; }
    app.downloadManager.download = async (data, url, name) => {
      if (copyBusy) { reply({ action:'notice', text:'A copy is already being saved.' }); return; }
      copyBusy = true;
      try {
        if (!data) throw new Error('Download has no PDF data');
        const bytes = data instanceof Uint8Array ? data : new Uint8Array(data);
        if (bytes.length > 536870912) throw new Error('PDF exceeds the 512 MiB beta limit');
        post('copyBegin:' + JSON.stringify({ name: String(name || 'Document.pdf').split(/[\\/]/).pop(), size: bytes.length }));
        for (let i = 0; i < bytes.length; i += 524288) post('copyData:' + encode(bytes.subarray(i, i + 524288)));
        post('copyEnd');
      } catch (error) {
        post('copyAbort'); reply({ action:'notice', text:String(error.message || error) });
      } finally { copyBusy = false; }
    };
  };
  installDownloads();
  // Translate only Command-key keyboard shortcuts. Never reinterpret Control-click
  // or trackpad pinch, and leave native editable clipboard/undo shortcuts intact.
  for (const type of ['keydown', 'keyup']) window.addEventListener(type, event => {
    if (!event.metaKey || event.ctrlKey || event.altKey || event.isComposing || event.__federMapped) return;
    const editable = event.target?.closest?.('input,textarea,[contenteditable=true],[role=textbox]');
    const key = event.key.toLowerCase();
    if (editable && !['s','p','o'].includes(key)) return;
    if (!['s','p','o','t','w','g','z','y','+','-','=','0','1','2','3','4','5','6','7','8','9','tab','pageup','pagedown'].includes(key)) return;
    const translated = new KeyboardEvent(type, { key:event.key, code:event.code, ctrlKey:true, metaKey:true,
      shiftKey:event.shiftKey, bubbles:true, cancelable:true, repeat:event.repeat });
    Object.defineProperty(translated, '__federMapped', { value:true });
    event.preventDefault(); event.stopImmediatePropagation(); event.target.dispatchEvent(translated);
  }, true);
  document.addEventListener('DOMContentLoaded', () => {
    const observer = new MutationObserver(() => {
      for (const node of document.querySelectorAll('[title*="Strg"],[title*="Ctrl"],kbd')) {
        if (node.hasAttribute('title')) node.title = node.title.replace(/Strg|Ctrl/g, '⌘');
        if (node.tagName === 'KBD' && /Strg|Ctrl/.test(node.textContent)) node.textContent = node.textContent.replace(/Strg|Ctrl/g, '⌘');
      }
    });
    observer.observe(document.body, {childList:true, subtree:true});
  });
})();
