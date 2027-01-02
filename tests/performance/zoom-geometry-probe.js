(()=>{
 // TEST-only diagnostic, installed after zoom-profiler.js. No new geometry
 // reads: time the real calls already made by the PDF.js/Feder zoom path.
 if(window.zpGeometryProbe)return false;
 const app=PDFViewerApplication,v=app.pdfViewer;
 if(typeof window.zpBegin!=='function'||typeof window.zpFinish!=='function'||typeof window.federZoomAnchor!=='function')throw Error('Install zoom-profiler.js before geometry probe');
 let active=false,stack=[],anchorDepth=0,visibleDepth=0,rows=new Map(),overflow=0;
 const missing=[],restore=[];
 const cap=100000;
 function record(name,ms,depth,parent){
  let row=rows.get(name);if(!row){row={samples:[],n:0,total:0,max:0,maxDepth:0,parents:{}};rows.set(name,row)}
  row.n++;row.total+=ms;row.max=Math.max(row.max,ms);row.maxDepth=Math.max(row.maxDepth,depth);row.parents[parent]=(row.parents[parent]||0)+1;
  if(row.samples.length<cap)row.samples.push(ms);else overflow++;
 }
 function measure(name,fn,scope){
  if(!active)return fn();
  const depth=stack.length,parent=stack.at(-1)||'top',start=performance.now();
  stack.push(name);if(scope==='anchor')anchorDepth++;if(scope==='visible')visibleDepth++;
  try{return fn()}finally{
   const ms=performance.now()-start;
   if(scope==='anchor')anchorDepth--;if(scope==='visible')visibleDepth--;stack.pop();
   record(name,ms,depth,parent);
  }
 }
 const scopeName=()=>anchorDepth?'anchor':visibleDepth?'visible':null;
 function replace(obj,name,wrapper){
  const descriptor=Object.getOwnPropertyDescriptor(obj,name),original=obj[name];
  if(typeof original!=='function'){missing.push(name);return}
  obj[name]=wrapper(original);
  restore.push(()=>{if(descriptor)Object.defineProperty(obj,name,descriptor);else delete obj[name]})
 }
 replace(window,'federZoomAnchor',original=>function(...args){
  const self=this,result=measure('anchor.before',()=>original.apply(self,args),'anchor');
  if(typeof result!=='function')return result;
  return function(...later){const self=this;return measure('anchor.after',()=>result.apply(self,later),'anchor')}
 });
 replace(v,'refresh',original=>function(...args){const self=this;return measure('viewer.refresh',()=>original.apply(self,args))});
 replace(v,'_getVisiblePages',original=>function(...args){const self=this;return measure('viewer.visiblePages',()=>original.apply(self,args),'visible')});
 replace(document,'elementFromPoint',original=>function(...args){
  if(!active||!anchorDepth)return original.apply(this,args);
  const self=this;return measure('anchor.elementFromPoint',()=>original.apply(self,args));
 });
 replace(Element.prototype,'getBoundingClientRect',original=>function(...args){
  const scope=active&&scopeName();if(!scope)return original.apply(this,args);
  const self=this;return measure(scope+'.getBoundingClientRect',()=>original.apply(self,args));
 });
 // Scoped getter/setter timings catch the first layout-forcing browser read
 // after scale mutation. Non-scoped calls use the original descriptor directly.
 function instrumentProperty(proto,key){
  const d=Object.getOwnPropertyDescriptor(proto,key);
  if(!d?.configurable||typeof d.get!=='function'){missing.push(key);return}
  const next={...d,get:function(){
   const scope=active&&scopeName();if(!scope)return d.get.call(this);
   const self=this;return measure(scope+'.get.'+key,()=>d.get.call(self));
  }};
  if(d.set)next.set=function(value){
   const scope=active&&scopeName();if(!scope)return d.set.call(this,value);
   const self=this;return measure(scope+'.set.'+key,()=>d.set.call(self,value));
  };
  Object.defineProperty(proto,key,next);restore.push(()=>Object.defineProperty(proto,key,d))
 }
 for(const key of ['clientTop','clientLeft','clientWidth','clientHeight','scrollLeft','scrollTop','scrollWidth','scrollHeight'])instrumentProperty(Element.prototype,key);
 for(const key of ['offsetTop','offsetLeft','offsetWidth','offsetHeight'])instrumentProperty(HTMLElement.prototype,key);
 function snapshot(){
  const result={};
  for(const [name,r] of rows){
   const s=r.samples.slice().sort((a,b)=>a-b);
   result[name]={n:r.n,total:r.total,p50:s[Math.floor(s.length*.5)]??null,p95:s[Math.min(s.length-1,Math.floor(s.length*.95))]??null,max:r.max,maxDepth:r.maxDepth,parents:{...r.parents},sampled:s.length};
  }
  return {diagnosticOnly:true,inclusiveTimes:true,missing:[...missing],overflow,scopes:result};
 }
 replace(window,'zpBegin',original=>function(...args){
  rows=new Map();stack=[];anchorDepth=visibleDepth=overflow=0;const result=original.apply(this,args);active=true;return result;
 });
 replace(window,'zpFinish',original=>function(...args){
  const result=original.apply(this,args);result.geometryTrace=snapshot();if(args[1]!==false)active=false;return result;
 });
 window.zpGeometryProbe={snapshot,restore(){active=false;for(const fn of restore.reverse())fn();delete window.zpGeometryProbe}};
 return true;
})()
