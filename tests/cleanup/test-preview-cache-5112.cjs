"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{performance}=require("node:perf_hooks");
function deferred(){let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}}
async function ticks(n=2){while(n--)await new Promise(r=>setImmediate(r))}
async function until(fn){for(let i=0;i<100;i++){if(fn())return;await ticks(1)}throw Error("condition not reached")}
function harness(file,count=4){
 const src=fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n"),start=src.indexOf("{\n const nativePrint=window.print.bind(window)"),block=src.slice(start,src.indexOf("\n\nlet textMove=",start));
 const pdf=fs.readFileSync("build/pdf.mjs","utf8"),storageSource=pdf.slice(pdf.indexOf("const SEED = 0xc3d2e1f0;"),pdf.indexOf(";// ./src/display/api_utils.js"));
 const e={tasks:[],canvases:[],snapshots:[],serializations:0,snapshotMs:0,lateCancels:0,cancels:0,nativePrints:0,tells:[],busy:false,manager:true,fallbacks:0,mouseCalls:0,holdPage:null,forcePageLookup:false,revAtPrint:[]};
 const ids=new Map,radios=[{},{},{}];for(const radio of radios){let checked=false;Object.defineProperty(radio,"checked",{get:()=>checked,set(v){if(v)for(const other of radios)if(other!==radio)other.checked=false;checked=v}})}
 function element(){let text="";return {children:[],disabled:false,hidden:false,open:false,value:"",setAttribute(){},querySelectorAll(sel){return sel==="input[type=radio]"?radios:sel==="canvas"?this.children.filter(c=>c.tagName==="CANVAS"):[]},append(c){this.children.push(c)},replaceChildren(){this.children=[];text=""},get textContent(){return text},set textContent(v){text=v;this.children=[]},showModal(){this.open=true},close(){this.open=false;queueMicrotask(()=>this.onclose?.())},focus(){this.onfocus?.()}}}
 for(const id of ["pdRange","pdBack","pdNext","pdPage","pdGo","pdCount","pdClose","pdName","pdPaper"])ids.set(id,element());
 const document={body:{append(el){ids.set(el.id,el)}},createElement(tag){if(tag==="dialog")return element();if(tag==="canvas"){let w=0,h=0;const canvas={tagName:"CANVAS",inUse:false,get width(){return w},set width(v){if(v===0)assert(!this.inUse,"canvas zeroed during active raster");w=v},get height(){return h},set height(v){if(v===0)assert(!this.inUse,"canvas zeroed during active raster");h=v},getContext(){return {}}};e.canvases.push(canvas);return canvas}throw Error(tag)},querySelector(sel){if(sel==="dialog[open]")return ids.get("printDesk")?.open?ids.get("printDesk"):null}};
 const ctx={e,document,$:id=>ids.get(id),icons:new Proxy({}, {get:()=>"icon"}),docName:"synthetic",rev:0,cutting:false,block:false,textGesture:null,composingText:false,ui:()=>e.manager?{getMode:()=>0}:null,mouseMode(){e.mouseCalls++;if(e.mouseCommit) e.mouseCommit()},finishEdit(){e.fallbacks++},tell:s=>e.tells.push(s),structuredClone,performance,ArrayBuffer,Uint8Array,shadow:(o,key,v)=>{Object.defineProperty(o,key,{value:v});return v},unreachable:s=>{throw Error(s)}};
 const viewer={printingAllowed:true,pagesRotation:0,federModeQueue:Promise.resolve(),getPageView:i=>e.forcePageLookup?null:{pdfPage:ctx.app.pdfDocument.pages[i]}};
 ctx.app={pdfDocument:null,pdfViewer:viewer,page:1,printService:null};
 ctx.window={federBusy:()=>e.busy,print(){e.nativePrints++;e.revAtPrint.push(ctx.rev);void ctx.app.pdfDocument.annotationStorage.print}};
 // Actual PDF.js annotation storage, geometry serialization, hash and snapshot
 // cloning: simulated editors use representative path arrays and transfer buffers.
 const makeStorage=vm.runInNewContext(storageSource+`
 class AnnotationEditor{
 constructor(i){this.id="e"+i;this.annotationElementId=null;this.value=i;this.index=i}
 serialize(){e.serializations++;const v={annotationType:15,paths:{points:[Array.from({length:128},(_,j)=>this.value+j/10)]},pageIndex:this.index%4,rect:[1,2,3,4]};if(this.index%50===0)v.bitmap=new ArrayBuffer(65536);return v}
 }
 (count)=>{const s=new AnnotationStorage();const d=Object.getOwnPropertyDescriptor(AnnotationStorage.prototype,"print");Object.defineProperty(s,"print",{get(){const at=performance.now(),snapshot=d.get.call(this);e.snapshotMs+=performance.now()-at;e.snapshots.push(snapshot);return snapshot}});for(let i=0;i<count;i++){const ed=new AnnotationEditor(i);s.setValue(ed.id,ed)}return s}
 `,ctx);
 function makeDoc(n){const storage=makeStorage(n);const d={numPages:4,annotationStorage:storage,pages:[]};for(let i=0;i<4;i++)d.pages.push({rotate:i%2?90:0,getViewport({scale,rotation}){return {width:(rotation%180?800:600)*scale,height:(rotation%180?600:800)*scale,rotation,scale}},render(opts){const gate=deferred(),r={canvas:opts.canvas,snapshot:opts.printAnnotationStorage,page:i+1,done:false,canceled:false,settle(error=null){if(this.done)return;this.done=true;this.canvas.inUse=false;error?gate.reject(error):gate.resolve()}};r.canvas.inUse=true;e.tasks.push(r);return {promise:gate.promise,cancel(){if(r.done)e.lateCancels++;else{r.canceled=true;e.cancels++}}}}});d.getPage=i=>e.holdPage?e.holdPage.promise.then(()=>d.pages[i-1]):Promise.resolve(d.pages[i-1]);return d}
 ctx.app.pdfDocument=makeDoc(count);
 vm.runInNewContext(block,ctx);
 return {e,ctx,ids,viewer,makeDoc,open:()=>ctx.window.print(),close:()=>ids.get("pdClose").onclick(),async settle(i){await until(()=>e.tasks.length>i);e.tasks[i].settle();await ticks()},next:()=>ids.get("pdNext").onclick(),go:()=>ids.get("pdGo").onclick()};
}
async function run(file,patched){
 let n=0;function check(label,fn){fn();console.log("PASS "+label);n++}
 {
 const h=harness(file,2000),{e,ids}=h;h.open();await h.settle(0);for(let i=1;i<4;i++){h.next();await h.settle(i)}
 check("dense 2000-editor four-page preview snapshot and full resolution",()=>{assert.equal(e.snapshots.length,patched?1:4);assert.equal(e.serializations,patched?2000:8000);assert.equal(e.lateCancels,patched?0:3);assert(e.tasks.every(t=>Math.max(t.canvas.width,t.canvas.height)===1300||patched&&t.canvas.width===0&&t.canvas.height===0));assert.equal(ids.get("pdPaper").children.length,1);assert.equal(Math.max(ids.get("pdPaper").children[0].width,ids.get("pdPaper").children[0].height),1300)});
 console.log("DENSE SNAPSHOTS",e.snapshots.length,"serialized",e.serializations,"snapshot-ms",e.snapshotMs.toFixed(1),"detached-pixels",e.canvases.slice(0,-1).reduce((n,c)=>n+c.width*c.height,0));
 h.close();await ticks();check("close disposes displayed buffer and reopens fresh snapshot",()=>assert.equal(e.canvases.at(-1).width,patched?0:1300));h.open();await h.settle(4);assert.equal(e.snapshots.length,patched?2:5);h.close();await ticks()
 }
 {
 const h=harness(file),{e,ctx}=h;const gate=deferred();h.viewer.federModeQueue=gate.promise;h.open();await ticks();check("pending draft mode-settlement before preview snapshot",()=>assert.equal(e.snapshots.length,patched?0:1));ctx.rev++;gate.resolve();await h.settle(0);h.close();await ticks()
 }
 {
 const h=harness(file),{e,ctx,ids}=h;h.open();await until(()=>e.tasks.length===1);ctx.rev++;ctx.app.pdfDocument.annotationStorage.getRawValue("e0").value=999;e.tasks[0].settle();await ticks();if(patched)await h.settle(1);
 check("revision changed while preview rendering discards stale canvas and rerenders",()=>{assert.equal(e.tasks.length,patched?2:1);assert.equal(e.snapshots.length,patched?2:1);assert.equal(ids.get("pdGo").disabled,false);const map=e.tasks.at(-1).snapshot.serializable.map;assert.equal(map.get("e0").paths.points[0][0],patched?999:0);if(patched)assert.equal(e.tasks[0].canvas.width,0)});h.close();await ticks()
 }
 {
 const h=harness(file),{e,ctx}=h;h.open();await h.settle(0);ctx.rev++;h.go();
 if(patched){await h.settle(1);assert.equal(e.nativePrints,0);h.go()}
 check("print actions use fresh actual snapshot, stale displayed revision refreshed first",()=>{assert.equal(e.nativePrints,1);assert.equal(e.revAtPrint[0],1);assert.equal(e.snapshots.length,patched?3:2)});await ticks()
 }
 {
 const h=harness(file),{e,ctx}=h;e.forcePageLookup=true;e.holdPage=deferred();h.open();await ticks();ctx.app.pdfDocument=h.makeDoc(4);e.holdPage.resolve();await ticks();if(!patched)await h.settle(0);
 check("external document replacement while page load pending starts no stale preview raster",()=>assert.equal(e.tasks.length,patched?0:1));h.close();await ticks()
 }
 {
 const h=harness(file),{e}=h;h.open();await until(()=>e.tasks.length===1);const c=e.tasks[0].canvas;h.close();await ticks();assert(c.width>0&&c.inUse);e.tasks[0].settle(Error("cancelled"));await ticks();
 check("pending cancellation releases canvas only after render promise settles",()=>{assert.equal(e.cancels,1);assert.equal(c.width,patched?0:1300*600/800)});
 }
 {
 const h=harness(file),{e}=h;e.busy=true;h.open();await ticks();
 check("busy pending edit operation cannot snapshot inconsistent state",()=>{assert.equal(e.tasks.length,patched?0:1);assert.equal(e.tells.length,patched?1:0)});if(!patched){await h.settle(0);h.close();await ticks()}
 }
 {
 const h=harness(file),{e,ctx}=h;h.open();await h.settle(0);ctx.rev++;ctx.app.pdfDocument.annotationStorage.getRawValue("e0").value=777;h.next();await h.settle(1);
 check("sidebar/annotation revision navigation updates snapshot",()=>{assert.equal(e.snapshots.length,2);assert.equal(e.tasks[1].snapshot.serializable.map.get("e0").paths.points[0][0],777)});h.close();await ticks()
 }
 {
 const h=harness(file),{e}=h;e.manager=false;h.open();await h.settle(0);
 check("no annotation manager (read-only/XFA) preview bypasses edit-mode transition",()=>{assert.equal(e.mouseCalls,patched?0:1);assert.equal(e.fallbacks,patched?1:0)});h.close();await ticks()
 }
 console.log("TOTAL "+n+" expected "+(patched?"candidate":"baseline behavior")+" cases");
}
(async()=>{if(process.argv[2])await run(process.argv[2],false);await run(process.argv[3]||"web/feder.js",true)})().catch(e=>{console.error(e);process.exitCode=1});
