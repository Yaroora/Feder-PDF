const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
function load(zip,left=false){
 const s=cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("web/viewer.mjs"))',zip],{encoding:'utf8',maxBuffer:16*1024*1024})
 const a=s.indexOf('class Sidebar {'),b=s.indexOf(';// ./web/comment_manager.js',a);assert(a>=0&&b>a)
 const c=vm.createContext({AbortController})
 vm.runInContext(`
 const RESIZE_TIMEOUT=400;let inObserver=false,next=0,frames=new Map(),timers=new Map(),writes=[],observers=[];
 const stopEvent=e=>{e.preventDefault?.();e.stopPropagation?.()},noContextMenu=()=>{};
 class Elem{
  constructor(){this.hidden=false;this.listeners={};this._classes=new Set();this.classList={add:(...cs)=>cs.forEach(c=>this._classes.add(c)),remove:(...cs)=>cs.forEach(c=>this._classes.delete(c))};this.style={};this.parentElement={style:{}}}
  addEventListener(n,f,o={}){(this.listeners[n]??=[]).push({f,signal:o.signal})}
  emit(n,e={}){for(const {f,signal}of this.listeners[n]||[])if(!signal?.aborted)f(e)}
  getBoundingClientRect(){return {width:parseFloat(this.style.width)||230}}
 }
 const window=new Elem();window.getComputedStyle=()=>({getPropertyValue:n=>n==='--sidebar-width'?'230px':'0px'});
 class ResizeObserver{constructor(fn){this.fn=fn;observers.push(this)}observe(){}disconnect(){this.dead=true}deliver(width){if(this.dead)return;inObserver=true;try{this.fn([{borderBoxSize:[{inlineSize:width}]}])}finally{inObserver=false}}}
 const requestAnimationFrame=f=>{frames.set(++next,f);return next},cancelAnimationFrame=i=>frames.delete(i),setTimeout=f=>{timers.set(++next,f);return next},clearTimeout=i=>timers.delete(i);
 ${s.slice(a,b)}
 const sidebar=new Elem(),resizer=new Elem(),button=new Elem();
 class TestSidebar extends Sidebar{onResizing(w){writes.push({w,inObserver,inset:sidebar.parentElement.style.insetInlineStart})}onStopResizing(){writes.push({stop:this.width,applied:writes.filter(x=>x.w!==undefined).at(-1)?.w??null})}}
 const view=new TestSidebar({sidebar,resizer,toggleButton:button},true,${left},new AbortController().signal);
 const flush=map=>{for(const[i,f] of [...map]){map.delete(i);f()}};
 globalThis.state={view,sidebar,resizer,window,writes,frames,timers,observer:observers[0],frame:()=>flush(frames),timeout:()=>flush(timers)}
 `,c);return c.state
}
const [baseline,candidate]=process.argv.slice(2);assert(baseline&&candidate)
let pass=0
function test(name,fn){fn();pass++;console.log('PASS SIDEBAR RESIZE '+name)}
test('baseline observer synchronously writes layout, candidate defers and coalesces latest measured width',()=>{
 const a=load(baseline),b=load(candidate);for(const m of [a,b]){m.view.toggle(true);m.observer.deliver(240);m.observer.deliver(250);m.observer.deliver(260)}
 assert.equal(a.writes.length,3);assert(a.writes.every(x=>x.inObserver));assert.equal(b.writes.length,0);assert.equal(b.view.width,260);assert.equal(b.frames.size,1);b.frame();assert.deepEqual(Array.from(b.writes,x=>[x.w,x.inObserver]),[[260,false]])
})
test('width remains unchanged while hidden; reopening retains last visible measured value',()=>{
 const a=load(baseline),b=load(candidate);for(const m of [a,b]){m.view.toggle(true);m.observer.deliver(290);m.frame();m.view.toggle(false);m.observer.deliver(0);m.frame()}
 assert.equal(a.view.width,0);assert.equal(b.view.width,290);assert.equal(b.writes.at(-1).w,290);b.view.toggle(true);b.observer.deliver(290);b.frame();assert.equal(b.writes.length,1)
})
test('same width notifications do not mutate layout after initial write',()=>{
 const b=load(candidate);b.view.toggle(true);b.observer.deliver(245);b.frame();for(let i=0;i<10;i++){b.observer.deliver(245);b.frame()}assert.equal(b.writes.length,1)
})
test('left sidebar parent inset uses identical rounded geometry, outside observer',()=>{
 const a=load(baseline,true),b=load(candidate,true);for(const m of [a,b]){m.view.toggle(true);m.observer.deliver(271.375);m.frame()}assert.equal(a.sidebar.parentElement.style.insetInlineStart,b.sidebar.parentElement.style.insetInlineStart);assert.equal(b.sidebar.parentElement.style.insetInlineStart,'-41.375px');assert.equal(b.writes[0].inObserver,false)
})
test('pointerup flushes latest applied width before stop event even before observer delivers',()=>{
 const a=load(baseline),b=load(candidate);for(const m of [a,b]){m.view.toggle(true);m.resizer.emit('pointerdown',{clientX:100});m.window.emit('pointermove',{clientX:151});assert.equal(m.sidebar.style.width,'281px');m.window.emit('pointerup',{})}
 assert.equal(a.writes.at(-1).stop,230);assert.equal(b.writes.at(-1).stop,281);assert.equal(b.writes.at(-1).applied,281);assert.equal(b.frames.size,0)
})
test('keyboard resize settles final width before stop event; future observer identical no-op',()=>{
 const b=load(candidate);b.view.toggle(true);b.resizer.emit('keydown',{key:'ArrowRight',ctrlKey:true});assert.equal(b.sidebar.style.width,'240px');b.timeout();assert.equal(b.writes.at(-1).stop,240);assert.equal(b.writes.at(-1).applied,240);b.observer.deliver(240);b.frame();assert.equal(b.writes.length,2)
})
test('measured width changes mid-drag retain exact pointer coefficient and next width',()=>{
 for(const zip of [baseline,candidate]){const b=load(zip);b.view.toggle(true);b.resizer.emit('pointerdown',{clientX:100});b.window.emit('pointermove',{clientX:120});b.observer.deliver(250);b.window.emit('pointermove',{clientX:135});assert.equal(b.sidebar.style.width,'265px');b.window.emit('pointerup',{})}
})
test('destroy cancels pending frame, late observer no layout changes',()=>{
 const b=load(candidate);b.view.toggle(true);b.observer.deliver(280);assert.equal(b.frames.size,1);b.view.destroy();assert.equal(b.frames.size,0);b.frame();b.observer.deliver(300);b.frame();assert.equal(b.writes.length,0)
})
console.log('SIDEBAR RESIZE TOTAL '+pass+' pass 0 fail')
