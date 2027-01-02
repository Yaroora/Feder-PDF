const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
const {performance}=require('node:perf_hooks')
function zipEntry(zip,name){return cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]))',zip,name],{encoding:'utf8',maxBuffer:16*1024*1024})}
function part(s,a,b){let x=s.indexOf(a),y=s.indexOf(b,x+a.length);assert(x>=0&&y>x,a);return s.slice(x,y)}
function load(zip){
 const p=zipEntry(zip,'build/pdf.mjs'),v=zipEntry(zip,'web/viewer.mjs')
 const viewport=part(p,'class PageViewport {',';// ./src/display/xfa_text.js')
 const util=part(p,'  static applyTransform(p, m, pos = 0) {','  static applyTransformToBezier')+part(p,'  static applyInverseTransform(p, m) {','  static axialAlignedBoundingBox')
 const page=part(v,'class PDFPageView extends BasePDFPageView {',';// ./web/pdf_viewer.js')
 const c=vm.createContext({performance})
 vm.runInContext(`
 const PixelsPerInch={PDF_TO_CSS_UNITS:4/3}, AnnotationMode={ENABLE_FORMS:2},TextLayerMode={ENABLE:1},RenderingStates={INITIAL:0,FINISHED:3};
 const DEFAULT_LAYER_PROPERTIES={},AppOptions={get:()=>1},genericl10n_GenericL10n=class {},OutputScale=class{sx=1;sy=1;limitCanvas(){return false}};
 const document={createElement:()=>{const properties=new Map(),attributes=new Map();return {className:'',style:{height:'',getPropertyValue:n=>properties.get(n)?.value??'',getPropertyPriority:n=>properties.get(n)?.priority??'',setProperty(n,value,priority=''){properties.set(n,{value:String(value),priority:String(priority)})},removeProperty(n){const value=this.getPropertyValue(n);properties.delete(n);return value}},getAttribute:n=>attributes.get(n)??null,setAttribute(n,value){attributes.set(n,String(value))},hasChildNodes(){return !!this.children}}}};
 const setLayerDimensions=(div,v)=>{div.style.height=String(v.height);div.dimensionCalls=(div.dimensionCalls||0)+1};
 class BasePDFPageView{constructor(o){this.id=o.id;this.renderingQueue=o.renderingQueue;this.canvas=null;this.renderingState=0}}
 class Util{${util}}
 ${viewport}
 ${page}
 const create=(i)=>{const r=(i%4)*90,w=200+(i*53%500),h=300+(i*73%550),viewBox=[-13+i%11,9-i%7,w,h],userUnit=1+i%3/2;
   const page=new PDFPageView({id:i+1,defaultViewport:new PageViewport({viewBox,userUnit,scale:4/3,rotation:r}),renderingQueue:{hasViewer:()=>true},maxCanvasPixels:0});
   page.reset=()=>{};page.cssTransform=()=>{};return page};
 const makeDoc=(i)=>{const r=(i%4)*90;const viewBox=[-5,7,500+i,720+i*2],userUnit=1+(i%4)/2;return {rotate:r,getViewport:({scale,rotation})=>new PageViewport({viewBox,userUnit,scale,rotation}),clone(){return this}}};
 const shape=v=>({viewBox:v.viewBox,userUnit:v.userUnit,scale:v.scale,rotation:v.rotation,offsetX:v.offsetX,offsetY:v.offsetY,transform:v.transform,width:v.width,height:v.height});
 const snapshot=page=>JSON.stringify({scale:page.scale,viewport:shape(page.viewport),point:page.getPagePoint(23,71),dimensions:[page.width,page.height],dimensionCalls:page.div.dimensionCalls});
 const run=(n,frames,visible,measureClones=false)=>{const pages=Array.from({length:n},(_,i)=>create(i));let count=0,sum=0,original=PageViewport.prototype.clone;
   if(measureClones)PageViewport.prototype.clone=function(...a){count++;return original.apply(this,a)};
   const t=performance.now();
   for(let f=0;f<frames;f++){const scale=.3+(f*13%61)/10;for(const p of pages)p.update({scale,drawingDelay:250});
     const first=(f*7)%n;for(let j=0;j<visible;j++){const p=pages[(first+j)%n];sum+=p.width+p.height+p.getPagePoint(10,20)[0]}}
   const ms=performance.now()-t;
   PageViewport.prototype.clone=original;
   return {ms,count,sum,final:JSON.stringify(pages.map(snapshot))}};
 globalThis.PageViewport=PageViewport;globalThis.create=create;globalThis.makeDoc=makeDoc;globalThis.snapshot=snapshot;globalThis.run=run;
 `,c)
 return c
}
const [oldZip,newZip]=process.argv.slice(2);assert(oldZip&&newZip,'Usage: node tests/performance/zoom-lazy-viewport.test.cjs baseline-site.zip candidate-site.zip')
const a=load(oldZip),b=load(newZip)
let pass=0
function test(name,fn){fn();pass++;console.log('PASS LAZY VIEWPORT '+name)}
function pair(fn){const x=fn(a),y=fn(b);assert.equal(y,x)}
test('mixed crop boxes, intrinsic rotations, userUnits, fractional scale and exact inverse coordinates after arbitrary deferred reads',()=>{
 pair(c=>{const pages=Array.from({length:32},(_,i)=>c.create(i));for(let j=0;j<100;j++){for(const p of pages)p.update({scale:.1+(j*17%249)/10,drawingDelay:200});if(j%4===0)void pages[j%pages.length].viewport}return JSON.stringify(pages.map(c.snapshot))})
})
test('stable viewport reference within each scale and previous reference stays immutable',()=>{
 for(const c of [a,b]){const p=c.create(3),old=p.viewport,before=JSON.stringify(old);p.update({scale:2});p.update({scale:4});assert.notEqual(p.viewport,old);assert.equal(p.viewport,p.viewport);assert.equal(JSON.stringify(old),before);assert.equal(p.viewport.scale,16/3)}
})
test('settle-only refresh keeps deferred geometry, output scale invalidation unchanged',()=>{
 pair(c=>{const p=c.create(1);p.outputScale={};p.update({scale:2});assert.equal(p.outputScale,null);p.update({});return c.snapshot(p)})
})
test('real page hydration replaces placeholder viewport at latest scale and rotation',()=>{
 pair(c=>{const p=c.create(2);p.update({scale:3});p.update({scale:.7});p.setPdfPage(c.makeDoc(3));return c.snapshot(p)})
})
test('full rotation branch and optional-content refresh consume current viewport correctly',()=>{
 pair(c=>{const p=c.create(1);p.update({scale:3});p.update({rotation:180});p.update({scale:1.5});p.update({optionalContentConfigPromise:{}});return c.snapshot(p)})
})
test('populated annotation/editor/text/canvas/XFA/draw/detail paths remain eager',()=>{
 for(const key of ['canvas','annotationLayer','annotationEditorLayer','textLayer','xfaLayer','drawLayer','detailView']){
  pair(c=>{const p=c.create(0);p.update({scale:2});p[key]={update(){}};p.update({scale:3});return c.snapshot(p)})
 }
})
test('child-node and standalone paths retain full update, exact dimensions',()=>{
 pair(c=>{const p=c.create(2);p.div.children=true;p.update({scale:3});p.div.children=false;p._isStandalone=true;p.update({scale:2});return c.snapshot(p)})
})
test('copied page hydration after deferred scale is exact',()=>{
 // Use setPdfPage with real clone path; reset stub applies to original and cloned page.
 for(const c of [a,b])vm.runInContext('Object.getPrototypeOf(create(0)).reset=function(){}',c)
 pair(c=>{const p=c.create(0);p.setPdfPage(c.makeDoc(2));p.update({scale:4});return c.snapshot(p.clone(7))})
})
test('actual clone work avoided, visible/cold final state matches exactly',()=>{
 for(const n of [100,300,1000]){const x=a.run(n,100,5,true),y=b.run(n,100,5,true);assert.equal(x.sum,y.sum);assert.equal(x.final,y.final);assert.equal(x.count,100*n);assert.equal(y.count,500);console.log('CLONE COUNTS',n,x.count,'->',y.count)}
})
console.log('LAZY VIEWPORT TOTAL '+pass+' pass 0 fail')
const median=a=>a.slice().sort((x,y)=>x-y)[Math.floor(a.length/2)]
for(const n of [100,300,1000]){
 const frames=400,visible=5;for(const c of [a,b])for(let i=0;i<3;i++)c.run(n,150,visible);
 const t0=[],t1=[];for(let i=0;i<9;i++){const order=i%2?[b,a]:[a,b];const x=order[0].run(n,frames,visible),y=order[1].run(n,frames,visible);assert.equal(x.sum,y.sum);assert.equal(x.final,y.final);t0.push(i%2?y.ms:x.ms);t1.push(i%2?x.ms:y.ms)}
 console.log('MICROBENCH',JSON.stringify({pages:n,frames,visibleReadsPerFrame:visible,baselineMs:t0,candidateMs:t1,baselineMedianMs:median(t0),candidateMedianMs:median(t1),speedRatio:median(t0)/median(t1)}))
}
const eagerA=[],eagerB=[];for(let i=0;i<9;i++){const order=i%2?[b,a]:[a,b];const x=order[0].run(100,200,100),y=order[1].run(100,200,100);assert.equal(x.sum,y.sum);assert.equal(x.final,y.final);eagerA.push(i%2?y.ms:x.ms);eagerB.push(i%2?x.ms:y.ms)}
console.log('ALL-READ CONTROL',JSON.stringify({baselineMs:eagerA,candidateMs:eagerB,baselineMedianMs:median(eagerA),candidateMedianMs:median(eagerB),speedRatio:median(eagerA)/median(eagerB)}))
