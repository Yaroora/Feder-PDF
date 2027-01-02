"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{File}=require("node:buffer");
function hold(){let resolve,reject;const promise=new Promise((r,j)=>{resolve=r;reject=j});return{promise,resolve,reject}}
function model(file){
 const s=fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n"),cls=s.slice(s.indexOf("class ImageManager {"),s.indexOf("class CommandManager {"));
 const e={decode:0,fetch:0,holdDecode:false,gates:[],bitmaps:[],warnings:[],blobGate:null,svgGates:[],holdSvg:false,svgLoads:0};
 function bitmap(content){const b={width:12,height:8,content,closed:false,close(){this.closed=true}};e.bitmaps.push(b);return b}
 class Canvas{constructor(w,h){this.width=w;this.height=h;this.content=null}getContext(kind){return kind==="bitmaprenderer"?{transferFromImageBitmap:b=>{this.content=b.content;b.closed=true}}:{drawImage:b=>{this.content=b.content},getImageData:()=>({data:new Uint8ClampedArray(4)})}}transferToImageBitmap(){return bitmap(this.content)}convertToBlob(){const b=new Blob([this.content],{type:"image/png"});if(e.blobGate){e.blobGate.blob=b;return e.blobGate.promise}return Promise.resolve(b)}}
 class Image {constructor(){this.width=12;this.height=8;this.content="svg";}set src(value){this._src=value;if(this.onload){e.svgLoads++;if(e.holdSvg)e.svgGates.push(()=>this.onload());else queueMicrotask(()=>this.onload())}}get src(){return this._src}async decode(){}}
 class FileReader{readAsDataURL(blob){void blob.arrayBuffer().then(b=>{this.result="data:"+blob.type+";base64,"+Buffer.from(b).toString("base64");this.onload()})}}
 const context={Blob,File,OffscreenCanvas:Canvas,Image,FileReader,SVG_NS:"http://www.w3.org/2000/svg",getUuid:()=>"test",shadow:(o,k,v)=>{Object.defineProperty(o,k,{value:v});return v},warn:e2=>e.warnings.push(String(e2)),fetchData:async url=>{assert.equal(typeof url,"string");e.fetch++;return new Blob([url],{type:url.startsWith("data:image/svg+xml")?"image/svg+xml":"image/png"})},createImageBitmap:async im=>{e.decode++;const content=await im.text();if(e.holdDecode){const gate=hold();e.gates.push(gate);await gate.promise}return bitmap(content)}};
 const m=vm.runInNewContext(cls+"\nnew ImageManager()",context);return{m,e}
}
const path=process.argv[2]||"pdf-image-shared-identity-candidate.mjs",tick=()=>new Promise(r=>setImmediate(r));let n=0;
async function check(label,fn){await fn();console.log("PASS",label);n++}
const URL="data:image/png;base64,synthetic";
(async()=>{
 await check("three same URL initial callers decode once and reserve exact refs before consumer releases",async()=>{
  const {m,e}=model(path);e.holdDecode=true;const p=m.getFromUrl(URL),q=m.getFromUrl(URL),r=m.getFromUrl(URL);await tick();assert.equal(e.gates.length,1);e.gates[0].resolve();
  const a=await p,bitmap=a.bitmap;assert.equal(a.refCounter,3);m.deleteId(a.id);assert(!bitmap.closed);
  const b=await q,c=await r;assert.equal(a,b);assert.equal(b,c);assert.equal(c.refCounter,2);m.deleteId(b.id);assert(!bitmap.closed);assert.equal(c.refCounter,1);m.deleteId(c.id);assert(bitmap.closed);assert.equal(c.refCounter,0);assert.equal(c.bitmap,null);assert.equal(e.fetch,1);assert.equal(e.decode,1);
 });
 await check("concurrent URL redo after zero refs reacquires original ID once, preserves first owner's remaining pixels",async()=>{
  const {m,e}=model(path),a=await m.getFromUrl(URL),b=await m.getFromUrl(URL);const id=a.id,initial=a.bitmap;m.deleteId(id);m.deleteId(id);assert(initial.closed);e.holdDecode=true;
  const p=m.getFromId(id),q=m.getFromId(id);await tick();assert.equal(e.gates.length,1);e.gates[0].resolve();const x=await p,y=await q;assert.equal(x,y);assert.equal(x.id,id);assert.equal(x.refCounter,2);assert.equal(x.bitmap.content,URL);const bitmap=x.bitmap;m.deleteId(id);assert(!bitmap.closed);assert.equal(y.bitmap,bitmap);m.deleteId(id);assert(bitmap.closed);assert.equal(e.bitmaps.length,2);assert.equal(e.decode,2);
 });
 await check("late caller while reserved redo completion publishes bitmap keeps exact ref count",async()=>{
  const {m,e}=model(path),a=await m.getFromUrl(URL),id=a.id;m.deleteId(id);e.holdDecode=true;const p=m.getFromId(id),q=m.getFromId(id);await tick();e.gates[0].resolve();for(let i=0;i<20&&!a.bitmap;i++)await Promise.resolve();assert(a.bitmap);const r=m.getFromUrl(URL);const all=await Promise.all([p,q,r]);assert(all.every(x=>x===a));assert.equal(a.refCounter,3);for(const _ of all)m.deleteId(id);assert.equal(a.refCounter,0);
 });
 await check("same exact File initial and redo coalesce; distinct colliding metadata Files remain independent",async()=>{
  const {m,e}=model(path),file=new File(["red1"],"clipboard.png",{type:"image/png",lastModified:1}),other=new File(["blue"],"clipboard.png",{type:"image/png",lastModified:1});e.holdDecode=true;
  const p=m.getFromFile(file),q=m.getFromFile(file),r=m.getFromFile(other);await tick();assert.equal(e.gates.length,2);e.gates.forEach(g=>g.resolve());const [a,b,c]=await Promise.all([p,q,r]);assert.equal(a,b);assert.equal(a.refCounter,2);assert.equal(c.refCounter,1);assert.notEqual(a.id,c.id);assert.equal(a.bitmap.content,"red1");assert.equal(c.bitmap.content,"blue");m.deleteId(a.id);m.deleteId(a.id);assert(!c.bitmap.closed);
  e.gates=[];const x=m.getFromId(a.id),y=m.getFromId(a.id);await tick();assert.equal(e.gates.length,1);e.gates[0].resolve();const [xx,yy]=await Promise.all([x,y]);assert.equal(xx.id,a.id);assert.equal(xx,yy);assert.equal(xx.refCounter,2);assert.equal(xx.bitmap.content,"red1");assert.equal(e.decode,3);
 });
 await check("different URL keys decode and retain independent IDs",async()=>{
  const {m,e}=model(path);e.holdDecode=true;const p=m.getFromUrl(URL),q=m.getFromUrl(URL+"2");await tick();assert.equal(e.gates.length,2);e.gates.reverse().forEach(g=>g.resolve());const [a,b]=await Promise.all([p,q]);assert.notEqual(a.id,b.id);assert.equal(a.bitmap.content,URL);assert.equal(b.bitmap.content,URL+"2");m.deleteId(a.id);assert(!b.bitmap.closed);
 });
 await check("concurrent failed decoder gives every waiter null, one warning, existing negative cache semantics",async()=>{
  const {m,e}=model(path);e.holdDecode=true;const p=m.getFromUrl(URL),q=m.getFromUrl(URL);await tick();assert.equal(e.gates.length,1);e.gates[0].reject(Error("decode failed"));assert.equal(await p,null);assert.equal(await q,null);assert.equal(e.warnings.length,1);assert.equal(await m.getFromUrl(URL),null);assert.equal(e.decode,1);
 });
 await check("concurrent imported canvas blob redo retains promise and coalesces exact ref count",async()=>{
  const {m,e}=model(path),data=m.getFromCanvas("original-canvas",{width:12,height:8,content:"imported"}),id=data.id;e.blobGate=hold();m.deleteId(id);assert.equal(data.refCounter,0);
  const p=m.getFromId(id),q=m.getFromId(id);await tick();assert.equal(e.decode,0);e.holdDecode=true;e.blobGate.resolve(e.blobGate.blob);await tick();assert.equal(e.gates.length,1);e.gates[0].resolve();const [a,b]=await Promise.all([p,q]);assert.equal(a,b);assert.equal(a.id,id);assert.equal(a.refCounter,2);assert.equal(a.bitmap.content,"imported");assert.equal(data.blobPromise,undefined);assert.equal(e.warnings.length,0);m.deleteId(id);assert(!a.bitmap.closed);e.blobGate=null;m.deleteId(id);assert.equal(a.refCounter,0);assert(a.blobPromise);
 });
 await check("stale completed caller release while second owner still awaiting does not close shared bitmap",async()=>{
  const {m,e}=model(path);e.holdDecode=true;const stale=m.getFromUrl(URL),live=m.getFromUrl(URL);await tick();e.gates[0].resolve();const x=await stale,bitmap=x.bitmap;m.deleteId(x.id);const y=await live;assert.equal(y.refCounter,1);assert.equal(y.bitmap,bitmap);assert(!bitmap.closed);m.deleteId(y.id);assert(bitmap.closed);
 });
 await check("SVG same URL decode staged once, correct URL and independent ref releases",async()=>{
  const {m,e}=model(path),url="data:image/svg+xml;base64,synthetic";e.holdSvg=true;const p=m.getFromUrl(url),q=m.getFromUrl(url);await tick();assert.equal(e.svgGates.length,1);e.svgGates[0]();const [a,b]=await Promise.all([p,q]);assert.equal(a,b);assert(a.isSvg);assert.equal(a.refCounter,2);assert(m.getSvgUrl(a.id).startsWith("data:image/svg+xml;base64,"));m.deleteId(a.id);assert(a.bitmap);m.deleteId(a.id);assert.equal(a.bitmap,null);assert.equal(e.fetch,1);assert.equal(e.svgLoads,1);
 });
 console.log("TOTAL "+n+" pass 0 fail");
})().catch(e=>{console.error(e);process.exitCode=1});
