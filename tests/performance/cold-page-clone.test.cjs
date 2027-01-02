const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
const {performance}=require('node:perf_hooks')
function zipEntry(zip,name){return cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read(sys.argv[2]))',zip,name],{encoding:'utf8',maxBuffer:16*1024*1024})}
function part(s,a,b){let x=s.indexOf(a),y=s.indexOf(b,x+a.length);assert(x>=0&&y>x,a);return s.slice(x,y)}
function load(zip,reverse=false){
 const p=zipEntry(zip,'build/pdf.mjs');let v=zipEntry(zip,'web/viewer.mjs');if(reverse){for(const p of require('../../cold-page-clone-patch.json').slice().reverse()){assert.equal(v.split(p.new).length,2);v=v.replace(p.new,p.old)}}
 const viewport=part(p,'class PageViewport {',';// ./src/display/xfa_text.js')
 const util=part(p,'  static applyTransform(p, m, pos = 0) {','  static applyTransformToBezier')+part(p,'  static applyInverseTransform(p, m) {','  static axialAlignedBoundingBox')
 const page=part(v,'class PDFPageView extends BasePDFPageView {',';// ./web/pdf_viewer.js')
 const mapperStart=p.indexOf('class PagesMapper {'),mapperEnd=p.indexOf('\n}',mapperStart);assert(mapperStart>=0&&mapperEnd>mapperStart);const mapper=p.slice(mapperStart,mapperEnd+2);
 const onPagesEdited=part(v.slice(v.indexOf('class PDFViewer {')),'  onPagesEdited({','  setPageLabels(labels)');
 const c=vm.createContext({performance})
 vm.runInContext(`
 const PixelsPerInch={PDF_TO_CSS_UNITS:4/3}, AnnotationMode={ENABLE_FORMS:2},TextLayerMode={ENABLE:1},RenderingStates={INITIAL:0,FINISHED:3};
 const shadow=(o,k,v)=>(Object.defineProperty(o,k,{value:v,configurable:true,writable:true}),v),MathClamp=(n,lo,hi)=>Math.max(lo,Math.min(n,hi)),TextHighlighter=class{constructor(options){this.pageIdx=options.pageIndex}},ScrollMode={PAGE:3},setTimeout=()=>0;
 const DEFAULT_LAYER_PROPERTIES={},AppOptions={get:()=>1},genericl10n_GenericL10n=class {},OutputScale=class{sx=1;sy=1;limitCanvas(){return false}};
 const document={createElement:()=>{const properties=new Map(),attributes=new Map();return {className:'',style:{height:'',getPropertyValue:n=>properties.get(n)?.value??'',getPropertyPriority:n=>properties.get(n)?.priority??'',setProperty(n,value,priority=''){properties.set(n,{value:String(value),priority:String(priority)})},removeProperty(n){const value=this.getPropertyValue(n);properties.delete(n);return value}},getAttribute:n=>attributes.get(n)??null,setAttribute(n,value){attributes.set(n,String(value))},removeAttribute(n){attributes.delete(n)},hasChildNodes(){return !!this.children}}}};
 const setLayerDimensions=(div,v)=>{div.style.height=String(v.height);div.dimensionCalls=(div.dimensionCalls||0)+1};
 class BasePDFPageView{constructor(o){this.id=o.id;this.renderingQueue=o.renderingQueue;this.canvas=null;this.renderingState=0}}
 class Util{${util}}
 ${viewport}
 ${page}
 ${mapper}
 class ModelViewer{#copiedPageViews;#savedPageViews;#deletedPageNumbers;#annotationEditorUIManager=null;constructor(pages){this._pages=pages;this._scrollMode=ScrollMode.PAGE} ${onPagesEdited}}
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
 globalThis.ModelViewer=ModelViewer;globalThis.PagesMapper=PagesMapper; globalThis.PageViewport=PageViewport;globalThis.create=create;globalThis.makeDoc=makeDoc;globalThis.snapshot=snapshot;globalThis.run=run;
 `,c)
 return c
}

const [base,candidate,mode]=process.argv.slice(2);assert(base&&candidate);const reverse=mode==='--reverse-cold-clone';if(reverse)assert.equal(require('node:path').resolve(base),require('node:path').resolve(candidate));
const a=load(base,reverse),b=load(candidate);let pass=0;
function test(name,fn){fn();pass++;console.log('PASS COLD CLONE '+name)}
for(const c of [a,b])vm.runInContext('Object.getPrototypeOf(create(0)).reset=function(){}',c)
test('actual cold PageView clone baseline dereferences null; candidate creates independent cold logical view',()=>{
 const old=a.create(0);assert.equal(old.pdfPage,null);assert.throws(()=>old.clone(10),/clone/);
 const src=b.create(2);src.update({scale:2});const copy=src.clone(10);assert.equal(copy.id,10);assert.equal(copy.pdfPage,null);assert.notEqual(copy.div,src.div);assert.equal(copy.scale,src.scale);assert.equal(JSON.stringify(copy.viewport),JSON.stringify(src.viewport))
});
test('cold clone scale changes independent, late real mixed-rotation hydration matches exact viewport',()=>{
 const src=b.create(3);src.update({scale:2});const copy=src.clone(10);copy.update({scale:3});assert.equal(src.scale,2);assert.equal(copy.scale,3);assert.equal(src.viewport.scale,8/3);assert.equal(copy.viewport.scale,4);
 src.update({scale:1.1});const doc=b.makeDoc(2);copy.setPdfPage(doc);assert.equal(copy.pdfPage,doc);assert.equal(src.pdfPage,null);assert.equal(copy.viewport.rotation,(doc.rotate+copy.rotation)%360);assert.equal(copy.viewport.scale,4);assert.equal(src.scale,1.1)
});
test('hydrated copy still invokes actual proxy.clone with zero-based new logical index and identical geometry',()=>{
 const snaps=[];for(const c of [a,b]){const src=c.create(1),doc=c.makeDoc(3),newDoc=c.makeDoc(3);let id=null;doc.clone=n=>{id=n;return newDoc};src.setPdfPage(doc);src.update({scale:3});const copy=src.clone(10);assert.equal(id,9);assert.equal(copy.pdfPage,newDoc);assert.notEqual(copy.pdfPage,src.pdfPage);snaps.push(c.snapshot(copy))}
 assert.equal(snaps[0],snaps[1])
});
test('actual PagesMapper copy/paste plus PDFViewer.onPagesEdited structural event completes instead of corrupting partial page array',()=>{
 for(const [c,fixed] of [[a,false],[b,true]]){
  const pages=[c.create(0),c.create(1),c.create(2)],source=pages[2],v=new c.ModelViewer(pages),m=new c.PagesMapper();m.pagesNumber=3;
  m.copyPages(Uint32Array.of(3));v.onPagesEdited({pagesMapper:m,type:'copy',pageNumbers:[3]});m.pastePages(1);
  const paste=()=>v.onPagesEdited({pagesMapper:m,type:'paste',hasBeenCut:false});
  if(!fixed){assert.throws(paste,/clone/);assert.equal(v._pages.length,1);assert.equal(m.pagesNumber,4);continue}
  paste();assert.equal(v._pages.length,4);assert.equal(v._pages[3],source);assert.notEqual(v._pages[1],source);assert.equal(v._pages[1].id,2);assert.equal(source.id,4);assert.equal(m.getPageId(2),3);assert.equal(m.getPageId(4),3);assert.equal(v._pages[1].pdfPage,null);assert.equal(source.pdfPage,null)
 }
});
console.log('COLD PAGE CLONE TOTAL '+pass+' pass 0 fail');
