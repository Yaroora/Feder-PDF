"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
function harness(file,dpr=1,dprY=dpr){
 const src=fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n"),start=src.indexOf("  copyCanvas(maxDataDimension, maxPreviewDimension, createImageData = false) {"),end=src.indexOf("  #serializeBitmap(toUrl) {",start);
 const stats={temps:[],draws:[],closes:[]};
 class Bitmap{constructor(w,h,owned=false){this.width=w;this.height=h;this.owned=owned;this.closed=false;this.content="synthetic"}close(){assert(this.owned&&!this.closed);this.closed=true;this.width=this.height=0;stats.closes.push(this)}}
 class Canvas{
  constructor(w,h,kind){assert(Number.isFinite(w)&&Number.isFinite(h)&&w>=1&&h>=1,"invalid OffscreenCanvas dimensions");this.width=w;this.height=h;this.kind=kind;this.content=null}
  getContext(){return{fillRect(){},createPattern(){},drawImage:(im,...a)=>{assert(!im.closed);this.content=im.content;stats.draws.push([this.kind,this.width,this.height,im.width,im.height,...a])},getImageData:(x,y,w,h)=>{assert(w>=1&&h>=1);return{data:this.content}}}}
  transferToImageBitmap(){const b=new Bitmap(this.width,this.height,true);stats.temps.push(b);return b}
 }
 const context={OffscreenCanvas:class extends Canvas{constructor(w,h){super(w,h,"offscreen");assert(stats.temps.length<64,"unbounded scale loop");}},document:{createElement:()=>new Canvas(300,150,"display")},OutputScale:class{constructor(){this.sx=dpr;this.sy=dprY;this.symmetric=dpr===dprY}},ColorScheme:{isDarkMode:false}};
 const construct=vm.runInNewContext(`class StampEditor{#bitmap;#isSvg;#canvas;constructor(bitmap,canvas,isSvg,dim,width,height){this.#bitmap=bitmap;this.#isSvg=isSvg;this.#canvas=canvas;this.parentDimensions=dim;this.width=width;this.height=height;this._uiManager={hcmFilter:"none"}}draw(){this.#drawBitmap()} scale(w,h){return this.#scaleBitmap(w,h)} ${src.slice(start,end)} }(args=>new StampEditor(...args))`,context);
 function create(w,h,isSvg=false,drawW=250,drawH=175){const original=new Bitmap(w,h),display=new Canvas(10,10,"display"),editor=construct([original,display,isSvg,[1000,1000],drawW/1000,drawH/1000]);return{original,display,editor}}
 return{create,stats}
}
const old=process.argv[2]||"pdf-stamp-bitmap-candidate.mjs",next=process.argv[3]||"pdf-stamp-dimension-candidate.mjs";let n=0;
function check(label,f){f();n++;console.log("PASS",label)}
{
 const a=harness(old).create(224,224),b=harness(next).create(224,224);
 check("exact maxDataDimension former undefined OffscreenCanvas size fixed",()=>{assert.throws(()=>a.editor.copyCanvas(224,null,true),/invalid OffscreenCanvas/);const r=b.editor.copyCanvas(224,null,true);assert.equal(r.imageData.width,224);assert.equal(r.imageData.height,224);assert.equal(r.imageData.data,"synthetic")});
}
{
 const a=harness(old,1.5,1).create(100,80),b=harness(next,1.5,1).create(100,80);
 check("asymmetric device scale with small source uses initialized dimensions",()=>{assert.throws(()=>a.editor.copyCanvas(224,null,true),/invalid OffscreenCanvas/);const r=b.editor.copyCanvas(224,null,true);assert.equal(r.imageData.width,100);assert.equal(r.imageData.height,80)});
}
for(const [w,h] of [[1,10000],[10000,1]]){
 const c=harness(next),x=c.create(w,h);
 check(w+"x"+h+" extreme aspect ratio bounded, positive preview/data sizes and cleanup",()=>{const r=x.editor.copyCanvas(128,320,true);assert.deepEqual([r.width,r.height],w===1?[1,320]:[320,1]);assert.deepEqual([r.imageData.width,r.imageData.height],w===1?[1,128]:[128,1]);assert.equal(r.imageData.data,"synthetic");assert(c.stats.temps.length>0&&c.stats.temps.length<32);assert(c.stats.temps.every(v=>v.closed));assert(!x.original.closed)});
}
{
 const c=harness(next),x=c.create(3000,2000);
 check("direct zero/negative/nonfinite scaling fails immediately instead of unbounded ceil-halving",()=>{for(const d of [[0,100],[-1,100],[100,0],[NaN,100],[100,Infinity]])assert.throws(()=>x.editor.scale(...d),/Invalid stamp bitmap/);assert.equal(c.stats.temps.length,0)});
 check("invalid transient display dimensions keep existing raster untouched",()=>{x.editor.draw();const w=x.display.width,h=x.display.height,draws=c.stats.draws.length;x.editor.width=0;x.editor.draw();x.editor.width=NaN;x.editor.draw();assert.deepEqual([x.display.width,x.display.height],[w,h]);assert.equal(c.stats.draws.length,draws)});
}
for(const [w,h,preview,data,dpr] of [[4096,3072,320,128,1],[300,200,180,512,1],[90,180,200,224,2],[500,350,256,224,1.25]]){
 const a=harness(old,dpr),b=harness(next,dpr),x=a.create(w,h),y=b.create(w,h);
 check("normal dimensions "+[w,h,preview,data,dpr].join("/")+" preserve exact draw path and pixel output",()=>{const p=x.editor.copyCanvas(data,preview,true),q=y.editor.copyCanvas(data,preview,true);assert.deepEqual(a.stats.draws,b.stats.draws);assert.deepEqual([p.width,p.height,p.imageData.width,p.imageData.height,p.imageData.data],[q.width,q.height,q.imageData.width,q.imageData.height,q.imageData.data]);assert(b.stats.temps.every(v=>v.closed))});
}
console.log("TOTAL "+n+" pass 0 fail");
