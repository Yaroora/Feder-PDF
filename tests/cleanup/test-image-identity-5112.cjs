"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{File}=require("node:buffer");
function harness(path){
 const src=fs.readFileSync(path,"utf8").replace(/\r\n/g,"\n");
 const klass=src.slice(src.indexOf("class ImageManager {"),src.indexOf("class CommandManager {"));
 const stats={decode:0,close:0,fetch:0,warning:[]};
 const context={Blob,File,getUuid:()=>"synthetic",warn:e=>stats.warning.push(String(e)),fetchData:async()=>{stats.fetch++;return new Blob(["url-value"],{type:"image/png"})},createImageBitmap:async f=>{stats.decode++;return {pixels:await f.text(),closed:false,close(){assert(!this.closed);this.closed=true;stats.close++}}}};
 const create=vm.runInNewContext(klass+"\n(()=>new ImageManager())",context);
 return {manager:create(),stats};
}
let n=0;async function check(label,fn){await fn();n++;console.log("PASS",label)}
const make=x=>new File([x],"clipboard.png",{type:"image/png",lastModified:123456789});
(async()=>{
 for(const [path,label,fixed] of [[process.argv[2],"baseline",false],[process.argv[3],"candidate",true]]){
  const {manager:m,stats:s}=harness(path),a=make("red1"),b=make("blue");
  await check(label+" same metadata collision reproduces or is corrected",async()=>{
   assert.deepEqual([a.lastModified,a.name,a.size,a.type],[b.lastModified,b.name,b.size,b.type]);
   const x=await m.getFromFile(a),y=await m.getFromFile(b);
   assert.equal(x.bitmap.pixels,"red1");assert.equal(y.bitmap.pixels,fixed?"blue":"red1");
   assert.equal(x===y,!fixed);assert.equal(s.decode,fixed?2:1);
  });
  await check(label+" same exact File object retains reference-counted cache",async()=>{
   const x=await m.getFromFile(a),y=await m.getFromFile(a);assert.equal(x,y);
   assert.equal(x.refCounter,fixed?3:4);m.deleteId(x.id);m.deleteId(x.id);
   assert.equal(x.refCounter,fixed?1:2);assert(!x.bitmap.closed);
  });
  await check(label+" release and getFromId reload retain original bytes and id",async()=>{
   const x=await m.getFromFile(a),y=await m.getFromFile(b),first=x.id,second=y.id;
   for(let i=0;i<(fixed?2:4);i++)m.deleteId(first);
   assert.equal(x.bitmap,null);
   if(fixed){for(let i=0;i<2;i++)m.deleteId(second);assert.equal(y.bitmap,null)}
   const reloaded=await m.getFromId(first),reloaded2=await m.getFromId(second);
   assert.equal(reloaded.id,first);assert.equal(reloaded2.id,second);
   assert.equal(reloaded.bitmap.pixels,"red1");assert.equal(reloaded2.bitmap.pixels,fixed?"blue":"red1");
  });
  await check(label+" URL and Blob paths keep their existing key semantics",async()=>{
   const url="clipboard.png",x=await m.getFromUrl(url),y=await m.getFromUrl(url);
   assert.equal(x,y);assert.equal(x.bitmap.pixels,"url-value");assert.equal(s.fetch,1);
   const z=await m.getFromBlob("external-id",Promise.resolve(new Blob(["blob-value"],{type:"image/png"})));
   const z2=await m.getFromBlob("external-id",Promise.resolve(new Blob(["ignored"],{type:"image/png"})));
   assert.equal(z,z2);assert.equal(z.bitmap.pixels,"blob-value");assert.equal(s.warning.length,0);
  });
 }
 console.log("TOTAL "+n+" pass 0 fail");
})().catch(e=>{console.error(e);process.exitCode=1});
