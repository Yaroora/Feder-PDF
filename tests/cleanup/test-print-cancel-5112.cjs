"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
const unhandled=[];process.on("unhandledRejection",err=>unhandled.push(err));
function hold(){let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}}
async function ticks(n=2){while(n--)await new Promise(r=>setImmediate(r))}
async function until(fn){for(let i=0;i<80;i++){if(fn())return;await ticks(1)}throw Error("hold not reached")}
function harness(file){
 const src=fs.readFileSync(file,"utf8"),body=src.slice(src.indexOf("function renderPage(activeServiceOnEntry"),src.indexOf("const print = window.print;",src.indexOf("function renderPage(activeServiceOnEntry")));
 const log={pages:[],renders:[],cancel:0,callbacks:[],images:[],urls:[],revoked:[],progress:[],errors:[],closeOverlay:0,renderHold:null,pageHold:null,blobAuto:true,imageAuto:true,failRaster:null,blobNull:false};
 class RenderingCancelledException extends Error{}
 const document={querySelector:()=>({setAttribute(){},removeAttribute(){}}),adoptedStyleSheets:[],createElement(type){
  if(type==="canvas")return {width:0,height:0,getContext(){return {save(){},restore(){},fillRect(){}}},toBlob(cb){log.callbacks.push(cb);if(log.blobAuto)queueMicrotask(()=>cb(log.blobNull?null:{data:true}))}};
  if(type==="img"){let src;const img={onload:null,onerror:null,get src(){return src},set src(v){src=v;if(log.imageAuto)queueMicrotask(()=>img.onload?.())}};log.images.push(img);return img}
  return {className:"",style:{},append(){}}
 }};
 const URL={createObjectURL(blob){if(!blob)throw Error("null blob");let id="blob:"+log.urls.length;log.urls.push(id);return id},revokeObjectURL(id){log.revoked.push(id)}};
 const context={window:{federPrintPages:null,federPrintRotation:null,PDFViewerApplication:{pdfViewer:{getPageView(){return null}}}},document,URL,PixelsPerInch:{PDF:72},AnnotationMode:{ENABLE_STORAGE:3},RenderingCancelledException,console:{error:e=>log.errors.push(e)},ensureOverlay:()=>Promise.resolve(),overlayManager:{closeIfActive:()=>log.closeOverlay++},dialog:{},renderProgress:(index,total)=>log.progress.push([index,total]),CSSStyleSheet:class{replaceSync(r){this.rules=r}},getXfaHtmlForPrinting:()=>{log.xfa=true},setTimeout};
 const api=vm.runInNewContext("let activeService=null;\n"+body+"\n({create:params=>activeService=new PDFPrintService(params)})",context);
 const pdfPage=n=>({getViewport:o=>({rotation:o.rotation,scale:o.scale}),render(opts){
  log.renders.push({n,rotation:opts.viewport.rotation,canvas:[opts.canvas.width,opts.canvas.height],annotationMode:opts.annotationMode,intent:opts.intent});
  const gate=log.renderHold;log.renderHold=null;
  return {promise:log.failRaster?Promise.reject(log.failRaster):gate?.promise??Promise.resolve(),cancel(){log.cancel++;gate?.reject(new RenderingCancelledException("cancelled"))}}
 }});
 const pdf={isPureXfa:false,getOptionalContentConfig:()=>Promise.resolve({}),getPage(n){log.pages.push(n);const gate=log.pageHold;log.pageHold=null;return gate?gate.promise.then(()=>pdfPage(n)):Promise.resolve(pdfPage(n))}};
 const create=(selected=null,xfa=false)=>{context.window.federPrintPages=selected;pdf.isPureXfa=xfa;return api.create({pdfDocument:pdf,pagesOverview:[{width:600,height:800,rotation:0},{width:800,height:600,rotation:90}],printContainer:{textContent:"",append(){}},printResolution:150,printAnnotationStoragePromise:Promise.resolve({})})};
 return {log,create};
}
function observed(p){const r={done:false,error:null};p.then(()=>r.done=true,e=>{r.done=true;r.error=e});return r}
async function run(file,patched){
 let n=0;function check(label,fn){fn();n++;console.log("PASS "+label)}
 {
 const {log,create}=harness(file),s=create([1]),gate=log.pageHold=hold(),r=observed(s.renderPages());await until(()=>log.pages.length===1);s.destroy();gate.resolve();await until(()=>r.done);
 check("cancel while page retrieval pending never starts stale raster",()=>{assert.equal(log.renders.length,patched?0:1);assert(r.error)});
 }
 {
 const {log,create}=harness(file),s=create([1]),gate=log.renderHold=hold(),r=observed(s.renderPages());await until(()=>log.renders.length===1);s.destroy();await ticks();
 check("cancel active raster cancels real RenderTask and settles job",()=>{assert.equal(log.cancel,patched?1:0);assert.equal(r.done,patched);if(patched)assert(r.error)});
 if(!patched){gate.resolve();await until(()=>r.done)}
 }
 {
 const {log,create}=harness(file),s=create([1]),start=unhandled.length;log.blobAuto=false;const r=observed(s.renderPages());await until(()=>log.callbacks.length===1);s.destroy();log.callbacks[0]({data:true});await ticks(4);
 check("cancel while toBlob pending creates no orphan URL or unhandled rejection",()=>{assert.equal(log.urls.length,patched?0:1);assert.equal(log.revoked.length,0);assert.equal(r.done,patched);assert.equal(unhandled.length-start,patched?0:1)});
 }
 {
 const {log,create}=harness(file),s=create([1]),start=unhandled.length;log.imageAuto=false;const r=observed(s.renderPages());await until(()=>log.urls.length===1);s.destroy();log.images[0].onload?.();await ticks(4);
 check("cancel waiting image decode revokes owned URL and settles job",()=>{assert.equal(log.revoked.length,1);assert.equal(r.done,patched);assert.equal(unhandled.length-start,patched?0:1)});
 }
 {
 const {log,create}=harness(file),s=create([2,1]);s.layout();await s.renderPages();
 check("mixed-size selected pages preserve order/rotation/dimensions and annotation intent",()=>{assert.deepEqual(log.renders,[{n:2,rotation:90,canvas:[1666,1250],annotationMode:3,intent:"print"},{n:1,rotation:0,canvas:[1250,1666],annotationMode:3,intent:"print"}]);assert.deepEqual(log.progress,[[0,2],[1,2],[2,2]]);assert.equal(log.urls.length,2)});
 s.destroy();check("successful print destroys both owned URLs",()=>assert.deepEqual(log.revoked,log.urls));
 }
 {
 const {log,create}=harness(file),s=create([1]);log.blobAuto=false;const r=observed(s.renderPages());await until(()=>log.callbacks.length===1);let error=null;try{log.callbacks[0](null)}catch(e){error=e}await ticks();
 check("failed image encoding rejects job without URL",()=>{assert.equal(log.urls.length,0);assert.equal(r.done,patched);if(patched){assert(r.error);assert.equal(error,null)}else assert(error)});
 s.destroy();
 }
 {
 const {log,create}=harness(file),s=create([1]);log.failRaster=Error("real raster error");const r=observed(s.renderPages());await until(()=>r.done);
 check("current genuine raster failure stays logged and rejected",()=>{assert.equal(log.errors.length,1);assert.equal(r.error,log.failRaster)});s.destroy();
 }
 {
 const {log,create}=harness(file),old=create([1]);old.destroy();const newer=create([2]);await ticks();
 check("old asynchronous destroy cannot close replacement print overlay",()=>assert.equal(log.closeOverlay,patched?0:1));newer.destroy();
 }
 {
 const {log,create}=harness(file),s=create(null,true);await s.renderPages();
 check("XFA print path unchanged",()=>{assert.equal(log.xfa,true);assert.equal(log.renders.length,0)});s.destroy();
 }
 console.log("TOTAL "+n+" expected "+(patched?"candidate":"baseline behavior")+" cases")
}
(async()=>{if(process.argv[2])await run(process.argv[2],false);await run(process.argv[3]||"web/viewer.mjs",true)})().catch(e=>{console.error(e);process.exitCode=1});
