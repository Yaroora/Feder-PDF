import {OriginalScale} from './baseline-update-scale.mjs';
import assert from 'node:assert/strict';import fs from 'node:fs';import vm from 'node:vm';import {createWheelZoomQueue,createPinchZoomQueue} from '../../../web/feder-wheel-queue.mjs';
const src=fs.readFileSync(new URL('../../../web/feder.js',import.meta.url),'utf8');const a=src.indexOf('const zoomSnapshot='),b=src.indexOf('function installPageGestures(){',a);assert(a>=0&&b>a);
function fixture(){const jobs=new Map(),handlers={},calls=[];let id=0;const viewer={scrollLeft:0,scrollTop:0,contains:()=>true};const app={pdfDocument:{},pdfViewer:{currentScale:1,pagesRotation:0,scrollMode:0,isInPresentationMode:false},overlayManager:{active:false},_isScrolling:false,updateZoom:(steps,f,origin)=>{const original=new OriginalScale(app.pdfViewer.currentScale);original.updateScale({steps,scaleFactor:f,origin});app.pdfViewer.currentScale=original._currentScale;calls.push({scale:app.pdfViewer.currentScale,origin})}};const c={app,viewer,createWheelZoomQueue,createPinchZoomQueue,document:{visibilityState:'visible',hidden:false,addEventListener:()=>{}},window:{addEventListener:(n,f)=>{(handlers[n]??=[]).push(f)}},active:0,cutting:false,objectDrag:null,batchBusy:false,multiDrag:null,textMove:null,textWidthDrag:null,requestAnimationFrame:f=>{jobs.set(++id,f);return id},cancelAnimationFrame:i=>jobs.delete(i)};vm.createContext(c);vm.runInContext(src.slice(a,b),c);return {c,app,calls,jobs,event:(n,e={})=>handlers[n]?.forEach(f=>f(e)),pinch:(amount,origin=[1,2])=>{const e={target:{},ctrlKey:true,deltaMode:0,deltaY:-amount*100,clientX:origin[0],clientY:origin[1],preventDefault(){this.prevented=true},stopImmediatePropagation(){}};handlers.wheel.forEach(f=>f(e));return e},run:()=>{for(const [i,f]of[...jobs]){jobs.delete(i);f()}}}}
let m=fixture();m.pinch(.2);m.app.federWheelZoom(1,[1,2]);assert.deepEqual(m.calls.map(x=>x.scale),[1.22]);m.run();assert.deepEqual(m.calls.map(x=>x.scale),[1.22,1.4]);assert.equal(m.jobs.size,0);
m=fixture();m.app.federWheelZoom(1,[1,2]);m.pinch(.2);assert.deepEqual(m.calls.map(x=>x.scale),[1.1]);m.run();assert.deepEqual(m.calls.map(x=>x.scale),[1.1,1.34]);
m=fixture();m.app.federWheelZoom(2,[1,2]);vm.runInContext('pinchZoom.push(.2,[1,2])',m.c);m.event('pointerdown');m.run();assert.equal(m.calls.length,0);assert.equal(m.jobs.size,0);assert.equal(m.app.pdfViewer.currentScale,1);
m=fixture();m.app.federWheelZoom(2,[1,2]);m.run();assert.equal(m.app.pdfViewer.currentScale,1.3);m.event('pointerdown');assert.equal(m.app.pdfViewer.currentScale,1.3);
console.log('PASS 4 input-order cases: pinch -> wheel, wheel -> pinch, pointer cancels pending both, rendered scale preserved');
for(const base of [.1,1,25])for(const pinch of [-.2,.2])for(const step of [-1,1]){
 const m=fixture();m.app.pdfViewer.currentScale=base;
 m.pinch(pinch);
 const original=new OriginalScale(base);original.updateScale({scaleFactor:Math.exp(pinch)});original.updateScale({steps:step});
 m.app.federWheelZoom(step,[1,2]);m.run();assert.equal(m.app.pdfViewer.currentScale,original._currentScale);
}
m=fixture();m.app.federWheelZoom(2,[1,2]);m.event('pointerdown');m.run();m.app.federWheelZoom(1,[1,2]);m.run();assert.equal(m.app.pdfViewer.currentScale,1.1);
console.log('PASS 12 mixed pinch/wheel boundary cases plus subsequent wheel after cancellation');
// PDF.js may publish its own scroll notification after an earlier zoom in the same frame.
// The second input was accepted at ingress and its base position already includes that zoom.
m=fixture();m.app.federWheelZoom(1,[1,2]);m.app.federWheelZoom(1,[3,4]);assert.equal(m.calls.length,1);m.app._isScrolling=true;m.run();assert.equal(m.app.pdfViewer.currentScale,1.3);assert.equal(m.calls.length,2);
// A genuine intervening scroll changes the captured geometry, so the pending input is stale.
m=fixture();m.app.federWheelZoom(1,[1,2]);m.app.federWheelZoom(1,[3,4]);m.app._isScrolling=true;m.c.viewer.scrollTop+=10;m.run();assert.equal(m.app.pdfViewer.currentScale,1.1);assert.equal(m.calls.length,1);
// Mixed pinch/wheel also generates a prior scale application before the ordinary RAF.
m=fixture();m.pinch(.2);m.app.federWheelZoom(1,[1,2]);m.app._isScrolling=true;m.run();assert.equal(m.app.pdfViewer.currentScale,1.4);assert.equal(m.calls.length,2);
console.log('PASS 3 asynchronous scroll-state cases: prior own zoom does not invalidate accepted input; changed position cancels pending');

// Actual precision-touchpad ingress, not private variable injection.
m=fixture();m.pinch(.15,[1,2]);m.pinch(.15,[3,4]);m.run();assert.deepEqual(m.calls.map(x=>x.scale),[1.35]);assert.equal(m.calls[0].origin[0],3);assert.equal(m.calls[0].origin[1],4);
m=fixture();assert(m.pinch(.2).prevented);m.c.textWidthDrag={};m.run();assert.equal(m.calls.length,0);assert.equal(m.jobs.size,0);
m=fixture();m.c.textWidthDrag={};assert(m.pinch(.2).prevented);m.run();assert.equal(m.calls.length,0);
m=fixture();m.pinch(.2);m.app.pdfDocument={};m.run();assert.equal(m.calls.length,0);
m=fixture();m.pinch(.2);m.app.pdfViewer.currentScale=2;m.run();assert.equal(m.calls.length,0);
m=fixture();m.pinch(.2);m.c.viewer.scrollTop+=20;m.run();assert.equal(m.calls.length,0);
m=fixture();m.pinch(.2);m.event('blur');m.run();assert.equal(m.calls.length,0);assert.equal(m.jobs.size,0);
m=fixture();m.event('keydown',{key:'Control'});assert(!m.pinch(.2).prevented);m.run();assert.equal(m.calls.length,0);m.event('keyup',{key:'Control'});assert(m.pinch(.2).prevented);m.run();assert.equal(m.calls.length,1);
m=fixture();m.pinch(.2);m.event('wheel',{ctrlKey:false,metaKey:false,deltaY:1});assert.equal(m.calls.length,1);m.run();assert.equal(m.calls.length,1);
m=fixture();m.app.federWheelZoom(2,[1,2]);m.pinch(.2);m.event('pointerdown');m.run();assert.equal(m.calls.length,1);assert.equal(m.app.pdfViewer.currentScale,1.3);assert.equal(m.jobs.size,0);
console.log('PASS 10 additional precision pinch ingress cases: last origin, width gesture, doc/scale/position, blur, physical Ctrl, scroll ordering, prior-flushed wheel retained');
