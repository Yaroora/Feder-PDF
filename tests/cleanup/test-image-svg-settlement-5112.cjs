"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{File}=require("node:buffer");
const sleep=ms=>new Promise(r=>setTimeout(r,ms));const unhandled=[];process.on("unhandledRejection",e=>unhandled.push(String(e)));process.on("rejectionHandled",()=>{});
function model(file,failProbe,failSrc=false){
 const s=fs.readFileSync(file,"utf8"),cls=s.slice(s.indexOf("class ImageManager {"),s.indexOf("class CommandManager {"));const stats={warn:[],readers:0,loads:0};
 class C{getContext(){return{drawImage(){},getImageData:()=>({data:new Uint8ClampedArray(4)})}}}
 class Image{constructor(){this.width=1;this.height=1;}set src(v){if(this.onload){stats.loads++;if(failSrc)throw Error("SVG src assignment failed");queueMicrotask(()=>this.onload())}}async decode(){if(failProbe)throw Error("SVG capability decode failed")}}
 class Reader{readAsDataURL(blob){stats.readers++;void blob.arrayBuffer().then(b=>{this.result="data:"+blob.type+";base64,"+Buffer.from(b).toString("base64");this.onload()})}}
 const c={OffscreenCanvas:C,Image,FileReader:Reader,File,Blob,SVG_NS:"http://www.w3.org/2000/svg",getUuid:()=>"test",warn:e=>stats.warn.push(String(e)),fetchData:async url=>new Blob([url],{type:"image/svg+xml"}),shadow:(o,k,v)=>{Object.defineProperty(o,k,{value:v});return v}};
 const m=vm.runInNewContext(cls+"\nnew ImageManager()",c);return{m,stats}
}
(async()=>{
 const old=process.argv[2]||"pdf-image-shared-identity-candidate.mjs",next=process.argv[3]||"pdf-image-svg-settlement-candidate.mjs",url="data:image/svg+xml;base64,synthetic";
 const a=model(old,true);const oldResult=await Promise.race([a.m.getFromUrl(url),sleep(80).then(()=>"timeout")]);assert.equal(oldResult,"timeout");assert(unhandled.some(e=>/SVG capability decode failed/.test(e)));console.log("REPRO old rejected SVG capability probe leaves actual ImageManager pending and unhandled");
 const before=unhandled.length,b=model(next,true);const vals=await Promise.all([b.m.getFromUrl(url),b.m.getFromUrl(url)]);assert.deepEqual(vals,[null,null]);assert.equal(b.stats.warn.length,1);assert.equal(b.stats.readers,0);await sleep(20);assert.equal(unhandled.length,before);console.log("PASS coalesced failed SVG probe settles both callers promptly, negative cache warning no unhandled");
 const c=model(next,false,true);assert.equal(await c.m.getFromUrl(url),null);assert.equal(c.stats.warn.length,1);await sleep(20);assert.equal(unhandled.length,before);console.log("PASS synchronous SVG src assignment failure settles rather than hangs");
 const d=model(next,false);const [x,y]=await Promise.all([d.m.getFromUrl(url),d.m.getFromUrl(url)]);assert.equal(x,y);assert(x.isSvg);assert.equal(x.refCounter,2);assert.equal(d.stats.readers,1);assert.equal(d.stats.loads,1);assert.equal(d.stats.warn.length,0);console.log("PASS normal SVG coalesces and preserves actual resource");
 console.log("TOTAL 4 pass 0 fail");
})().catch(e=>{console.error(e);process.exitCode=1});
