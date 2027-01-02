"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
function harness(pdf,viewer){
 const s=fs.readFileSync(pdf,"utf8").replace(/\r\n/g,"\n"),v=fs.readFileSync(viewer,"utf8").replace(/\r\n/g,"\n"),vp=s.slice(s.indexOf("class PageViewport {"),s.indexOf(";// ./src/display/xfa_text.js")),fn=s.slice(s.indexOf("function setLayerDimensions("),s.indexOf("const SupportedImageMimeTypes",s.indexOf("function setLayerDimensions(")));
 const fstart=v.indexOf("    setLayerDimensions(div, viewport, true, false);"),flow=v.slice(fstart,v.indexOf("\n  }\n  updatePageNumber(",fstart));
 return vm.runInNewContext(vp+"\n"+fn+"\n({PageViewport,setLayerDimensions,flow:(div,viewport)=>{\n"+flow+"\n}})",{shadow:(o,k,val)=>{Object.defineProperty(o,k,{value:val});return val}})
}
function div(canonical=false){
 const writes=[],attrs=new Map,vals=new Map,priorities=new Map;
 const normalize=(v)=>canonical?v.replace("round(down, ","round(down, calc("):v;
 const style={get width(){return vals.get("width")||""},set width(v){writes.push(["style","width",v]);vals.set("width",normalize(v));priorities.delete("width")},get height(){return vals.get("height")||""},set height(v){writes.push(["style","height",v]);vals.set("height",normalize(v));priorities.delete("height")},getPropertyPriority(k){return priorities.get(k)||""},getPropertyValue(k){return vals.get(k)||""},setProperty(k,v,p=""){writes.push(["style",k,v]);vals.set(k,v);p?priorities.set(k,p):priorities.delete(k)}};
 function fail(){throw Error("layout read forbidden")}
 const el={style,setAttribute(k,v){writes.push(["attr",k,String(v)]);attrs.set(k,String(v))},getAttribute(k){return attrs.get(k)??null},getBoundingClientRect:fail,get clientWidth(){return fail()},get clientHeight(){return fail()},get offsetWidth(){return fail()},get offsetHeight(){return fail()}};
 return {el,writes,vals,attrs,priorities,state:()=>JSON.stringify([Array.from(vals),Array.from(attrs),Array.from(priorities)])}
}
const b=harness(process.argv[2],process.argv[4]),c=harness(process.argv[3],process.argv[5]);let n=0;function check(label,f){f();console.log("PASS "+label);n++}
const vp=(h,r=0,box=[20,10,620,810],u=1)=>new h.PageViewport({viewBox:box,userUnit:u,scale:2.5,rotation:r});
for(const rotation of [0,90,180,270]){
 for(const flip of [false,true]){
  const a=div(),z=div();b.setLayerDimensions(a.el,vp(b,rotation,[20,10,620,810],2),flip);c.setLayerDimensions(z.el,vp(c,rotation,[20,10,620,810],2),flip);
  check("mixed userUnit/nonzero origin rotation "+rotation+" flip "+flip+" exact CSS/attribute",()=>assert.equal(a.state(),z.state()));
 }
}
{
 const a=div(),z=div();for(let i=0;i<32;i++){b.setLayerDimensions(a.el,vp(b),true);c.setLayerDimensions(z.el,vp(c),true)}
 check("32 exact repeated full viewport calls reduce actual assignments 96→3",()=>{assert.equal(a.state(),z.state());assert.equal(a.writes.length,96);assert.equal(z.writes.length,3)})
}
{
 const a=div(),z=div();for(let i=0;i<32;i++){b.setLayerDimensions(a.el,{rotation:90});c.setLayerDimensions(z.el,{rotation:90})}
 check("32 exact same rotation-only layer updates reduce attribute assignments 32→1, no dimensions touched",()=>{assert.equal(a.state(),z.state());assert.equal(a.writes.length,32);assert.equal(z.writes.length,1);assert.equal(z.vals.size,0)})
}
{
 const a=div(),z=div();for(const r of [0,90,180,270,0]){b.setLayerDimensions(a.el,vp(b,r),true);c.setLayerDimensions(z.el,vp(c,r),true);assert.equal(a.state(),z.state())}
 check("real rotation changes still write each attribute and swap mixed dimension styles",()=>{assert.equal(z.writes.filter(w=>w[0]==="attr").length,5);assert.equal(z.writes.filter(w=>w[0]==="style").length,10)})
}
{
 const a=div(),z=div();b.setLayerDimensions(a.el,vp(b),true,false);c.setLayerDimensions(z.el,vp(c),true,false);
 check("mustRotate false still preserves absence of data-main-rotation attribute",()=>{assert.equal(a.state(),z.state());assert.equal(z.attrs.size,0)})
}
{
 const a=div(),z=div();for(const h of [a,z]){h.el.style.width="round(down, var(--total-scale-factor) * 600px, var(--scale-round-x))";h.priorities.set("width","important")}
 b.setLayerDimensions(a.el,vp(b));c.setLayerDimensions(z.el,vp(c));
 check("same inline important priority still cleared as original",()=>{assert.equal(a.state(),z.state());assert.equal(z.priorities.size,0)})
}
{
 const a=div(true),z=div(true);for(let i=0;i<4;i++){b.setLayerDimensions(a.el,vp(b));c.setLayerDimensions(z.el,vp(c))}
 check("CSSOM canonical string mismatch safely retains original writes, identical final geometry",()=>{assert.equal(a.state(),z.state());assert.equal(z.writes.filter(w=>w[0]==="style").length,8)})
}
{
 const a=div(),z=div();for(let i=0;i<1000;i++){b.flow(a.el,vp(b));c.flow(z.el,vp(c))}
 check("1000 identical placeholder flow dimension calls produce 3000→3 assignments, no layout reads",()=>{assert.equal(a.state(),z.state());assert.equal(a.writes.length,3000);assert.equal(z.writes.length,3)});
 z.priorities.set("--flow-page-height","important");a.priorities.set("--flow-page-height","important");b.flow(a.el,vp(b,90));c.flow(z.el,vp(c,90));
 check("real rotated flow-height geometry and prior inline priority still updated",()=>{assert.equal(a.state(),z.state());assert.equal(z.priorities.size,0)})
}
console.log("TOTAL "+n+" pass 0 fail");
