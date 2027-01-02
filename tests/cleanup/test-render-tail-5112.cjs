"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
function harness(file){
 const source=fs.readFileSync(file,"utf8"),cls=source.slice(source.indexOf("class PDFPageView extends BasePDFPageView {"),source.indexOf(";// ./web/pdf_viewer.js"));
 const e={annHold:null,drawHold:null,textHold:null,structHold:null,events:[],logs:[],draws:0,parents:0,editors:[],manager:{id:"old"},annStarts:0,drawStarts:0,textStarts:0};
 function element(){const properties=new Map();return {style:{setProperty(name,value,priority=""){properties.set(name,[String(value),priority])},removeProperty(name){const old=this.getPropertyValue(name);properties.delete(name);return old},getPropertyValue(name){return properties.get(name)?.[0]??""},getPropertyPriority(name){return properties.get(name)?.[1]??""}},classList:{add(){},remove(){},contains(){return false}},childNodes:[],setAttribute(){},removeAttribute(){},append(){},prepend(){},after(){},replaceWith(){},remove(){},hasChildNodes(){return false}}}
 class Base{constructor(options){Object.assign(this,options);this.renderingState=0;this.canvas=null;this.enableSelectionRendering=false;this.imagesRightClickMinSize=-1;this.recordedBBoxes=null;this.enableOptimizedPartialRendering=false} _createCanvas(show){const canvas=this.canvas=element();show(canvas);return {canvas,prevCanvas:null}} async _drawCanvas(_o,_c,finish){this.renderingState=3;finish({separateAnnots:false})} _resetCanvas(){this.canvas=null} cancelRendering(){} dispatchPageRender(){} dispatchPageRendered(){}}
 class Ann{constructor(){this.div=element();this.annotationLayer={};this.linksInjected=true;this.cancelled=false} async render(){e.annStarts++;let p=e.annHold;e.annHold=null;if(p)await p.promise} cancel(){this.cancelled=true} hide(){}}
 class Draw{constructor(){e.draws++} async render(){e.drawStarts++;let p=e.drawHold;e.drawHold=null;if(p)await p.promise} setParent(){e.parents++} getDrawLayer(){return this} cancel(){}}
 class Editor{constructor(o){this.div=element();e.editors.push(o.uiManager)} async render(){} cancel(){} hide(){}}
 class Text{constructor(){this.div=element()} async render(){e.textStarts++;let p=e.textHold;e.textHold=null;if(p)await p.promise} cancel(){} hide(){}}
 class Struct{async render(){let p=e.structHold;e.structHold=null;if(p)return p.promise;return null} show(){} hide(){} updateTextLayer(){}}
 const context={BasePDFPageView:Base,AnnotationLayerBuilder:Ann,AnnotationEditorLayerBuilder:Editor,DrawLayerBuilder:Draw,TextLayerBuilder:Text,StructTreeLayerBuilder:Struct,TextHighlighter:class{},TextAccessibilityManager:class{},TextLayerImages:class{},AbortException:class extends Error{},RenderingStates:{INITIAL:0,RUNNING:1,FINISHED:3},AnnotationMode:{DISABLE:0,ENABLE_FORMS:2},TextLayerMode:{DISABLE:0,ENABLE:1,ENABLE_PERMISSIONS:2},LAYERS_ORDER:new Map([["canvasWrapper",0],["textLayer",1],["annotationLayer",2],["annotationEditorLayer",3]]),DEFAULT_LAYER_PROPERTIES:{},AppOptions:{get:()=>100},document:{createElement:element},genericl10n_GenericL10n:class{},setLayerDimensions(){},approximateFraction:()=>[1,1],floorToDivide:n=>n,calcRound:Math.round,console:{error:(...args)=>e.logs.push(args)},shadow:(target,key,value)=>{Object.defineProperty(target,key,{value});return value}};
 const Page=vm.runInNewContext(cls+"\nPDFPageView",context);
 const create=(text=false)=>{const p=new Page({id:1,defaultViewport:{rotation:0,userUnit:1,width:600,height:800,rawDims:{},scale:1},textLayerMode:text?1:0,annotationMode:2,l10n:{pause(){},resume(){}},renderingQueue:{hasViewer:()=>true},eventBus:{dispatch:(name,evt)=>e.events.push([name,evt.error])},layerProperties:{get annotationEditorUIManager(){return e.manager},findController:{},annotationStorage:{},linkService:{}},enableAutoLinking:false,enableDetailCanvas:false});
 p.pdfPage={isPureXfa:false,filterFactory:{}};p.outputScale={sx:1,sy:1,scaled:false};return p};
 return {e,create};
}
function hold(){let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}}
async function until(fn){for(let i=0;i<50;i++){if(fn())return;await new Promise(r=>setImmediate(r))}throw Error("test hold was not entered")}
async function run(file,patched){
 let n=0;function check(label,f){f();n++;console.log("PASS "+label)}
 // Actual extracted PDFPageView.draw reaches its annotation await.
 {
 const {e,create}=harness(file),p=create(),gate=e.annHold=hold(),draw=p.draw();await until(()=>e.annStarts===1);p.cancelRendering();e.manager={id:"replacement"};gate.resolve();await draw;
 check("document cancellation while real annotation tail held",()=>{assert.equal(e.draws,patched?0:1);assert.equal(e.editors.length,0);assert.equal(e.parents,patched?0:1);assert.equal(e.events.filter(x=>x[0]==="annotationlayerrendered").length,patched?0:1)});
 }
 // Old and new render both have FINISHED; state alone cannot identify ownership.
 {
 const {e,create}=harness(file),p=create(),gate=e.annHold=hold(),old=p.draw();await until(()=>e.annStarts===1);p.cancelRendering();p.renderingState=0;await p.draw();const before=e.parents;gate.resolve();await old;
 check("old continuation cannot re-parent a newer finished render",()=>{assert.equal(before,1);assert.equal(e.parents,patched?1:2);assert.equal(e.editors.length,1)});
 }
 // Cancellation after DrawLayerBuilder.render await formerly dereferenced null.
 {
 const {e,create}=harness(file),p=create(),gate=e.drawHold=hold(),old=p.draw();await until(()=>e.drawStarts===1);p.cancelRendering();gate.resolve();let error=null;try{await old}catch(ex){error=ex}
 check("draw-layer interruption neither reparents nor throws",()=>{assert.equal(e.parents,0);if(patched)assert.equal(error,null);else assert.match(String(error),/setParent/)});
 }
 // Real current failure remains visible (do not hide unexpected render errors).
 {
 const {e,create}=harness(file),p=create(),gate=e.annHold=hold(),draw=p.draw();await until(()=>e.annStarts===1);const err=Error("real current failure");gate.reject(err);await draw;
 check("current annotation failure still logged and dispatched",()=>{assert.equal(e.logs.length,1);assert.equal(e.logs[0][1],err);assert(e.events.some(x=>x[0]==="annotationlayerrendered"&&x[1]===err))});
 }
 // Retained same builder may finish CSS-update work; keep event but abort draw tail.
 {
 const {e,create}=harness(file),p=create(),gate=e.annHold=hold(),draw=p.draw();await until(()=>e.annStarts===1);p.cancelRendering({keepAnnotationLayer:true});gate.resolve();await draw;
 check("retained annotation layer keeps current event but skips stale editor construction",()=>{assert.equal(e.events.filter(x=>x[0]==="annotationlayerrendered").length,1);assert.equal(e.draws,patched?0:1)});
 }
 // Stale callback with a rejected old builder is irrelevant; preserved active errors above.
 {
 const {e,create}=harness(file),p=create(),gate=e.annHold=hold(),draw=p.draw();await until(()=>e.annStarts===1);p.cancelRendering();gate.reject(Error("old canceled layer"));await draw;
 check("canceled builder rejection cannot report a stale page event",()=>{assert.equal(e.logs.length,patched?0:1);assert.equal(e.events.filter(x=>x[0]==="annotationlayerrendered").length,patched?0:1)});
 }
 // Text layer is intentionally fire-and-forget; old callback should abort.
 {
 const {e,create}=harness(file),p=create(true),gate=e.textHold=hold();await p.draw();await until(()=>e.textStarts===1);p.cancelRendering();gate.resolve();await new Promise(r=>setImmediate(r));
 check("canceled text layer cannot emit a stale completion",()=>assert.equal(e.events.filter(x=>x[0]==="textlayerrendered").length,patched?0:1));
 }
 // No interruption: all phases run, editor created for original manager.
 {
 const {e,create}=harness(file),p=create(true);await p.draw();await new Promise(r=>setImmediate(r));
 check("ordinary render unchanged",()=>{assert.equal(e.draws,1);assert.equal(e.parents,1);assert.equal(e.editors.length,1);assert.equal(e.editors[0].id,"old");assert.equal(e.logs.length,0);assert(e.events.some(x=>x[0]==="annotationlayerrendered"));assert(e.events.some(x=>x[0]==="annotationeditorlayerrendered"));assert(e.events.some(x=>x[0]==="textlayerrendered"))});
 }
 console.log("TOTAL "+n+" expected "+(patched?"candidate":"baseline behavior")+" cases");
}
(async()=>{if(process.argv[2])await run(process.argv[2],false);await run(process.argv[3]||"web/viewer.mjs",true)})().catch(e=>{console.error(e);process.exitCode=1});
