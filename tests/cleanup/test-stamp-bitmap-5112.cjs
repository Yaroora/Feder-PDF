"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
function harness(file){
 const src=fs.readFileSync(file,"utf8").replace(/\r\n/g,'\n'),start=src.indexOf("  copyCanvas(maxDataDimension, maxPreviewDimension, createImageData = false) {"),end=src.indexOf("  #serializeBitmap(toUrl) {",start);
 const stats={temps:[],draws:[],closes:[],failure:null,transfers:0,drawCount:0};
 class Bitmap {constructor(w,h,content,owned=false){this.width=w;this.height=h;this.content=content;this.owned=owned;this.closed=false;}close(){assert(this.owned,"shared image must not close");assert(!this.closed,"must not close twice");this.closed=true;this.width=this.height=0;stats.closes.push(this)}}
 class Canvas {
  constructor(w=300,h=150){this.width=w;this.height=h;this.content=null;this.kind="offscreen"}
  getContext(){return {fillStyle:null,filter:null,fillRect(){},createPattern(){return "pattern"},drawImage:(im,...a)=>{assert(!im.closed,"must not read a closed bitmap");stats.draws.push([this.kind,this.width,this.height,im.width,im.height,im.content,...a]);stats.drawCount++;if(stats.failure?.draw===stats.drawCount)throw Error("injected draw failure");this.content=im.content},getImageData:()=>({data:this.content})}}
  transferToImageBitmap(){stats.transfers++;if(stats.failure?.transfer===stats.transfers)throw Error("injected transfer failure");const b=new Bitmap(this.width,this.height,this.content,true);stats.temps.push(b);return b}
 }
 const context={OffscreenCanvas:Canvas,document:{createElement:()=>{const c=new Canvas();c.kind="display";return c}},OutputScale:class{constructor(){this.sx=1;this.sy=1;this.symmetric=true}},ColorScheme:{isDarkMode:false}};
 const construct=vm.runInNewContext(`class StampEditor{#bitmap;#isSvg;#canvas;constructor(bitmap,canvas,isSvg,dim,width,height){this.#bitmap=bitmap;this.#isSvg=isSvg;this.#canvas=canvas;this.parentDimensions=dim;this.width=width;this.height=height;this._uiManager={hcmFilter:"none"}}draw(){this.#drawBitmap()} ${src.slice(start,end)} }(args=>new StampEditor(...args))`,context);
 function create(w=4096,h=3072,isSvg=false,drawW=250,drawH=175){const original=new Bitmap(w,h,"synthetic red-blue"),display=new Canvas(1,1);display.kind="display";const editor=construct([original,display,isSvg,[1000,1000],drawW/1000,drawH/1000]);return {original,display,editor}}
 function result(){return {draws:stats.draws,created:stats.temps.length,closed:stats.closes.length,live:stats.temps.filter(x=>!x.closed).length}}
 return {create,result,stats}
}
const paths=[process.argv[2]||"qa-site/build/pdf.mjs",process.argv[3]||"pdf-stamp-bitmap-candidate.mjs"];
let n=0;function check(label,fn){fn();console.log("PASS",label);n++}
function run(label,action,expectTemps=true,failure=null){
 const pair=paths.map((path,i)=>{const h=harness(path),e=h.create();h.stats.failure=failure;let value,error;try{value=action(e,h)}catch(ex){error=String(ex)}const result=h.result();assert(!e.original.closed);return {...result,value,error,display:[e.display.width,e.display.height,e.display.content]}});
 check(label+" identical output geometry, pixels and draw sequence",()=>{assert.deepEqual(pair[0].draws,pair[1].draws);assert.deepEqual(pair[0].display,pair[1].display);assert.deepEqual(pair[0].value,pair[1].value);assert.equal(pair[0].error,pair[1].error);assert.equal(pair[0].created,pair[1].created);if(expectTemps)assert(pair[0].created>0)});
 check(label+" all owned temporary bitmaps closed, shared source remains usable",()=>{assert.equal(pair[0].live,pair[0].created);assert.equal(pair[1].live,0);assert.equal(pair[1].closed,pair[1].created)});
 console.log(" resources",label,"created",pair[0].created,"baseline remaining",pair[0].live,"candidate remaining",pair[1].live)
}
run("4096x3072 -> 250x175 draw",({editor})=>editor.draw());
run("preview only",({editor})=>{const v=editor.copyCanvas(256,180,false);return [v.width,v.height,v.canvas.content]});
run("preview bitmap reused for data",({editor})=>{const v=editor.copyCanvas(512,180,true);return [v.width,v.height,v.canvas.content,v.imageData.width,v.imageData.height,v.imageData.data]});
run("separate preview/data scaling",({editor})=>{const v=editor.copyCanvas(128,320,true);return [v.width,v.height,v.canvas.content,v.imageData.width,v.imageData.height,v.imageData.data]});
run("data only",({editor})=>{const v=editor.copyCanvas(128,null,true);return [v.width,v.height,v.imageData.width,v.imageData.height,v.imageData.data]});
run("intermediate transfer failure",({editor})=>editor.draw(),true,{transfer:2});
run("intermediate draw failure",({editor})=>editor.draw(),true,{draw:2});
run("final display draw failure",({editor})=>editor.draw(),true,{draw:5});
run("preview display draw failure",({editor})=>editor.copyCanvas(256,180,false),true,{draw:5});
run("data image draw failure after preview",({editor})=>editor.copyCanvas(128,320,true),true,{draw:7});
for(const [label,svg] of [["small raster shared source",false],["SVG shared source",true]]){
 const h=harness(paths[1]),e=h.create(100,80,svg,200,160);
 check(label+" does not close original and no scale allocation",()=>{e.editor.draw();const r=e.editor.copyCanvas(300,200,true);assert.equal(r.canvas.content,"synthetic red-blue");assert.equal(r.imageData.data,"synthetic red-blue");assert(!e.original.closed);assert.equal(h.result().created,0)})
}
{
 const h=harness(paths[1]),e=h.create();
 check("same dimension draw is retained no-op, subsequent resize can still use source",()=>{e.editor.draw();const n=h.result().created;e.editor.draw();assert.equal(h.result().created,n);e.editor.width=.45;e.editor.height=.35;e.editor.draw();assert(h.result().created>n);assert.equal(h.result().live,0);assert.equal(e.display.content,"synthetic red-blue")})
}
console.log("TOTAL "+n+" pass 0 fail");
