"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{performance}=require("node:perf_hooks");
function harness(file){
 const s=fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n"),util=s.slice(s.indexOf("class Util {"),s.indexOf("function stringToUTF8String(")),outline=s.slice(s.indexOf("class Outline {"),s.indexOf(";// ./src/display/editor/drawers/freedraw.js")),inkOutline=s.slice(s.indexOf("class InkDrawOutline extends Outline {"),s.indexOf(";// ./src/display/editor/ink.js")),draw=s.slice(s.indexOf("  serializeDraw(isForCopying) {"),s.indexOf("  renderAnnotationElement(annotation) {",s.indexOf("  serializeDraw(isForCopying) {"))),start=s.indexOf("class InkEditor extends DrawingEditor"),ink=s.slice(s.indexOf("  serialize(isForCopying = false) {",start),s.indexOf("  renderAnnotationElement(annotation) {",start));
 const stats={calls:0,coords:0,bytes:0};
 const context={stats,Float32Array,F32_BBOX_INIT:new Float32Array([Infinity,Infinity,-Infinity,-Infinity]),MathClamp:(x,a,b)=>Math.min(b,Math.max(a,x)),unreachable:s=>{throw Error(s)},shadow:(o,k,v)=>{Object.defineProperty(o,k,{value:v});return v}};
 return vm.runInNewContext(util+"\n"+outline+"\n"+inkOutline+`
 class AnnotationEditor {
 static _colorManager={convert:s=>{if(!/^#[0-9a-f]{6}$/i.test(s))throw Error("invalid color");return [1,3,5].map(i=>parseInt(s.slice(i,i+2),16))}}
 }
 class DrawingEditor {
 constructor(opts){Object.assign(this,opts);this.pageTranslation=[0,0];this.pageDimensions=[600,800]}
 isEmpty(){return !!this.empty}
 serializeDeleted(){return {id:this.annotationElementId,deleted:true,pageIndex:this.pageIndex}}
 serialize(){return {annotationType:15,pageIndex:this.pageIndex,rotation:this.rotation??0,rect:[10,20,40,70],popupRef:""}}
 addComment(s){if(this.hasEditedComment)s.popup={contents:"edited",rect:[1,2,3,4]}}
 ${draw}
 }
 class InkEditor extends DrawingEditor { ${ink} }
 function create(n=128,opts={}){
   const p=new Float32Array(n*2),l=new Float32Array(n*6);l.fill(NaN);for(let i=0;i<n;i++){
    const x=.1+.8*i/Math.max(1,n-1),y=.2+.1*Math.sin(i/12);p[i*2]=x;p[i*2+1]=y;
    if(i===0){l[4]=x;l[5]=y}else{const a=p[(i-1)*2],b=p[(i-1)*2+1];l.set([a,b,x,y,x,y],i*6)}
   }
   const o=new InkDrawOutline();o.build([{line:l,points:opts.odd?new Float32Array([.1,.2,.3]):p}],600,800,1,opts.rotation??0,2,3);
   const orig=o.serialize;o.serialize=function(...a){stats.calls++;const result=orig.apply(this,a);for(const x of [...result.lines,...result.points]){stats.coords+=x.length;stats.bytes+=x.length*4}return result};
   return new InkEditor({annotationElementId:"old1",_initialData:{color:[18,52,86],thickness:2,opacity:1,pageIndex:0},_drawingOptions:{stroke:"#123456","stroke-opacity":1,"stroke-width":2},pageIndex:0,_drawOutlines:o,...opts})
 }
 ({create,InkDrawOutline,stats})
 `,context);
}
const b=harness(process.argv[2]),c=harness(process.argv[3]);
function normalize(v){return JSON.stringify(v,(_,x)=>ArrayBuffer.isView(x)?Array.from(x):x)}
let n=0;function check(label,f){f();console.log("PASS "+label);n++}
for(const rotation of [0,90,180,270]){
 const a=b.create(256,{rotation}),z=c.create(256,{rotation});b.stats.calls=c.stats.calls=0;
 check("unchanged original Ink rotation "+rotation+" exact null with geometry skipped",()=>{assert.equal(a.serialize(),null);assert.equal(z.serialize(),null);assert.equal(b.stats.calls,1);assert.equal(c.stats.calls,0)});
}
for(const [label,opts] of [
 ["color",{_drawingOptions:{stroke:"#ff0000","stroke-opacity":1,"stroke-width":2}}],
 ["thickness",{_drawingOptions:{stroke:"#123456","stroke-opacity":1,"stroke-width":7}}],
 ["opacity",{_drawingOptions:{stroke:"#123456","stroke-opacity":.45,"stroke-width":2}}],
 ["page",{pageIndex:1}],["moved",{_hasBeenMoved:true}],["resized",{_hasBeenResized:true}],["reshaped",{federReshaped:true}],["comment",{hasEditedComment:true}],["new",{annotationElementId:null}],["deleted",{deleted:true}],["empty",{empty:true}]
]){
 const a=b.create(128,opts),z=c.create(128,opts);
 check(label+" path retains exact baseline output",()=>assert.equal(normalize(a.serialize()),normalize(z.serialize())))
}
{
 const a=b.create(128),z=c.create(128);check("copy original carries exact full arrays and copy flag",()=>{const x=a.serialize(true),y=z.serialize(true);assert.equal(normalize(x),normalize(y));assert.equal(y.isCopy,true);assert(y.paths.points[0].length>0)})
}
for(const [label,get] of [["missing outline",h=>null],["uninitialized actual outline",h=>new h.InkDrawOutline()],["foreign malformed outline",h=>({serialize(){throw Error("malformed path")}})]]){const a=b.create(),z=c.create();a._drawOutlines=get(b);z._drawOutlines=get(c);check(label+" still fails rather than silently dropping populated annotation",()=>{assert.throws(()=>a.serialize());assert.throws(()=>z.serialize())})}
{
 const a=b.create(128,{odd:true}),z=c.create(128,{odd:true});b.stats.calls=c.stats.calls=0;check("odd malformed points use original serialization path",()=>{assert.equal(a.serialize(),z.serialize());assert.equal(b.stats.calls,1);assert.equal(c.stats.calls,1)})
}
for(const [h,label] of [[b,"baseline"],[c,"candidate"]]){
 const dense=Array.from({length:256},()=>h.create(1024));h.stats.calls=h.stats.coords=h.stats.bytes=0;const at=performance.now();for(const e of dense)assert.equal(e.serialize(),null);const ms=performance.now()-at;
 console.log(label,"dense unchanged 256x1024 pts ms",ms.toFixed(2),"geometry calls",h.stats.calls,"coordinates copied",h.stats.coords,"allocated bytes",h.stats.bytes)
 check("dense "+label+" expected geometry allocations",()=>{assert.equal(h.stats.calls,label==="baseline"?256:0);assert.equal(h.stats.coords,label==="baseline"?256*1024*8:0)})
}
console.log("TOTAL "+n+" pass 0 fail");
