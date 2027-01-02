"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
function harness(file){
 const src=fs.readFileSync(file,"utf8"),body=src.slice(src.indexOf("class BasePDFPageView extends RenderableView {"),src.indexOf(";// ./web/draw_layer_builder.js"));
 class RenderingCancelledException extends Error{}
 class RenderableView{renderTask=null;resume=null}
 let next=0;const shown=[],finishes=[],cancels=[],tasks=[],events=[],env={highest:true};
 const element=()=>({id:++next,width:20,height:20,remove(){this.removed=true},replaceWith(el){shown.push(el.id);this.removed=true},classList:{add(){},remove(){}},cloneNode(){return element()},getContext(){return {drawImage(){}}}});
 const ctx={RenderableView,RenderingStates:{INITIAL:0,RUNNING:1,PAUSED:2,FINISHED:3},FeatureTest:{isBackdropFilterSupported:true},RenderingCancelledException,document:{createElement:element},setTimeout,clearTimeout,performance};
 const Base=vm.runInNewContext(body+"\nBasePDFPageView",ctx);
 const page=new Base({id:1,eventBus:{dispatch:(name,evt)=>events.push([name,evt.error])},renderingQueue:{isHighestPriority:()=>env.highest},minDurationToUpdateCanvas:0,enableOptimizedPartialRendering:true,imagesRightClickMinSize:0});
 page.div=element();
 page.pdfPage={imageCoordinates:[1,2],render(){let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b}),task={promise,resolve,reject,isWorkerRendering:false,recordedBBoxes:{id:tasks.length},cancel(){const e=new RenderingCancelledException("cancelled");reject(e);task.onError?.(e)}};tasks.push(task);return task}};
 function start(label,hide=false){page.renderingState=1;page._createCanvas(canvas=>shown.push(canvas.id),hide);const canvas=page.canvas;const promise=page._drawCanvas({},()=>{cancels.push(label);page._resetCanvas()},()=>{finishes.push(label);page.dispatchPageRendered(false,hide)});const task=tasks.at(-1);return {label,canvas,promise,task}}
 return {page,start,env,shown,finishes,cancels,events,RenderingCancelledException};
}
async function run(file,patched){
 let n=0;function check(label,fn){fn();console.log("PASS "+label);n++}
 // Actual task promise settled successfully; synchronous cancel/replacement
 // occurs before its queued BasePDFPageView continuation runs.
 {
 const h=harness(file),old=h.start("old");old.task.resolve();h.page.cancelRendering();h.page.renderingState=0;const fresh=h.start("fresh");await old.promise;
 check("resolved stale task cannot show unfinished replacement or mark FINISHED",()=>{assert.equal(h.page.renderTask,fresh.task);assert.equal(h.page.renderingState,patched?1:3);assert.equal(h.shown.includes(fresh.canvas.id),!patched);assert.deepEqual(h.finishes,patched?[]:["old"])});
 fresh.task.resolve();await fresh.promise;
 check("replacement completion remains normal",()=>{assert.equal(h.page.renderingState,3);assert.equal(h.page.renderTask,null);assert.equal(h.finishes.at(-1),"fresh");assert.equal(h.page.recordedBBoxes.id,1)});
 }
 // Stale onFrame/onContinue can fire after a reset/worker message.
 {
 const h=harness(file),old=h.start("old");h.page.cancelRendering();await old.promise;const fresh=h.start("fresh");let continued=0;old.task.onFrame();old.task.onContinue(()=>continued++);
 check("stale worker frame and continuation cannot affect newer canvas",()=>{assert.equal(continued,patched?0:1);assert.equal(h.shown.includes(fresh.canvas.id),!patched);assert.equal(h.page.renderTask,fresh.task)});
 fresh.task.resolve();await fresh.promise;
 }
 {
 const h=harness(file),old=h.start("old");h.page.cancelRendering();await old.promise;const fresh=h.start("fresh");old.task.onError(new h.RenderingCancelledException("late cancel"));
 check("stale cancellation callback cannot reset newer canvas",()=>{assert.equal(h.page.canvas,patched?fresh.canvas:null);assert.deepEqual(h.cancels,patched?["old"]:["old","old"])});
 fresh.task.resolve();await fresh.promise;
 }
 {
 const h=harness(file);h.env.highest=false;const old=h.start("old");let continued=0;old.task.onContinue(()=>continued++);const resume=h.page.resume;assert.equal(h.page.renderingState,2);h.page.cancelRendering();await old.promise;const fresh=h.start("fresh");fresh.task.onContinue(()=>{});assert.equal(h.page.renderingState,2);resume();
 check("stale captured resume cannot restart prior task or change newer PAUSED state",()=>{assert.equal(continued,patched?0:1);assert.equal(h.page.renderingState,patched?2:1)});
 h.page.cancelRendering();await fresh.promise;
 }
 {
 const h=harness(file),r=h.start("current");h.page.cancelRendering();await r.promise;
 check("current active cancellation still invokes cleanup exactly once",()=>{assert.deepEqual(h.cancels,["current"]);assert.deepEqual(h.finishes,[]);assert.equal(h.page.canvas,null);assert.equal(h.page.renderTask,null)});
 }
 {
 const h=harness(file),r=h.start("current",true);r.task.resolve();await r.promise;
 check("normal current detail canvas still shown, finished and metadata recorded",()=>{assert.deepEqual(h.shown,[r.canvas.id]);assert.deepEqual(h.finishes,["current"]);assert.equal(h.page.renderingState,3);assert.equal(h.page.recordedBBoxes.id,0);assert.deepEqual(h.page.imageCoordinates,[1,2])});
 }
 {
 const h=harness(file),r=h.start("current"),err=Error("current render failure");r.task.reject(err);let got;try{await r.promise}catch(e){got=e}
 check("genuine current render failure remains thrown, event reports exact error",()=>{assert.equal(got,err);assert.equal(h.events[0][1],err);assert.equal(h.page.renderingState,3)});
 }
 {
 const h=harness(file),old=h.start("old"),err=Error("old genuine failure");old.task.reject(err);h.page.cancelRendering();const fresh=h.start("fresh");let got;try{await old.promise}catch(e){got=e}
 check("genuine stale non-cancellation failure remains reported without mutating replacement",()=>{assert.equal(got,err);assert.equal(h.page.renderingState,patched?1:3);assert.equal(h.shown.includes(fresh.canvas.id),!patched);assert.deepEqual(h.finishes,patched?[]:["old"])});
 fresh.task.resolve();await fresh.promise;
 }
 console.log("TOTAL "+n+" expected "+(patched?"candidate":"baseline behavior")+" cases");
}
(async()=>{if(process.argv[2])await run(process.argv[2],false);await run(process.argv[3]||"web/viewer.mjs",true)})().catch(e=>{console.error(e);process.exitCode=1});
