"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict"),{performance}=require("node:perf_hooks");
function env(file){
 const src=fs.readFileSync(file,"utf8"),storage=src.slice(src.indexOf("const SEED = 0xc3d2e1f0;"),src.indexOf(";// ./src/display/api_utils.js"));
 const worker=src.slice(src.indexOf("  saveDocument(printToPDF = null)",src.indexOf("class WorkerTransport")),src.indexOf("  waitForGPU()",src.indexOf("class WorkerTransport")));
 const e={json:0,serializations:0,requests:[],warnings:[],images:[],hashMs:0};
 const ctx={e,structuredClone,ArrayBuffer,Float32Array,Uint8Array,JSON:{stringify(...a){e.json++;return JSON.stringify(...a)}},globalThis:null,shadow:(o,k,v)=>{Object.defineProperty(o,k,{value:v});return v},unreachable:m=>{throw Error(m)},warn:m=>e.warnings.push(m)};
 ctx.globalThis=ctx;
 class Bitmap {constructor(id){this.id=id;this.data=new ArrayBuffer(64)}}ctx.ImageBitmap=Bitmap;
 const api=vm.runInNewContext(storage+`
 class AnnotationEditor{
 constructor(i,unchanged=false,fail=false){this.id="pdfjs_internal_editor_"+i;this.annotationElementId=unchanged?"orig"+i:null;this.index=i;this.unchanged=unchanged;this.fail=fail}
 serialize(copy,context){e.serializations++;if(this.fail)throw Error("actual editor serialization failure");if(this.unchanged)return null;
 const v={annotationType:this.index%50===0?13:15,pageIndex:this.index%3,rect:[1,2,3,4],paths:{points:[new Float32Array(Array.from({length:256},(_,j)=>this.index+j/10))]},color:[2,3,4],federStyle:[{text:"synthetic",sup:true}]};
 if(this.index%50===0){context.stamps||=new Map();if(!context.stamps.has(this.index)){context.stamps.set(this.index,v);v.bitmap=new ArrayBuffer(65536)}}return v}
 }
 class Transport {
 #printToPDF=null;#fullReader={filename:"qa.pdf"};
 constructor(s,mapping){this.annotationStorage=s;this._numPages=3;this.pagesMapper={getMapping:()=>mapping};this.messageHandler={sendWithPromise:(name,params,transfer)=>{e.requests.push({name,params,transfer});return Promise.resolve({ok:true})}}}
 ${worker}
 }
 ({Storage:AnnotationStorage,Editor:AnnotationEditor,Transport})
 `,ctx);
 function make(count,unchanged=false){const s=new api.Storage();for(let i=0;i<count;i++){const ed=new api.Editor(i,unchanged);s.setValue(ed.id,ed)}return s}
 return {e,...api,make,Bitmap}
}
function canonical(map){return map&&JSON.stringify([...map],(k,v)=>ArrayBuffer.isView(v)?Array.from(v):v instanceof ArrayBuffer?{byteLength:v.byteLength}:v)}
function transferred(req){const values=req.transfer||[];return Array.from(values,v=>v instanceof ArrayBuffer?v.byteLength:v.id)}
(async()=>{
 const base=env(process.argv[2]||"baseline-pdf.mjs"),candidate=env(process.argv[3]||"build/pdf.mjs");let n=0;
 function check(label,f){f();console.log("PASS "+label);n++}
 // Exact dense save payload from the actual extracted WorkerTransport + storage.
 let b,c;
 for(const [h,label] of [[base,"baseline"],[candidate,"candidate"]]){const s=h.make(2000),t=new h.Transport(s,null);h.e.json=h.e.serializations=0;const at=performance.now();await t.saveDocument();const ms=performance.now()-at;if(label==="baseline")b=h.e.requests.at(-1);else c=h.e.requests.at(-1);console.log(label,"dense save ms",ms.toFixed(1),"hash JSON calls",h.e.json,"serialized editors",h.e.serializations);assert.equal(h.e.serializations,2000);assert.equal(h.e.json,label==="baseline"?2000:0)}
 check("exact SaveDocument payload/map and 40 image transfers equal",()=>{assert.equal(b.name,c.name);assert.equal(b.params.filename,c.params.filename);assert.equal(b.params.numPages,c.params.numPages);assert.equal(b.params.isPureXfa,c.params.isPureXfa);assert.equal(b.params.supportsPrintToPDF,c.params.supportsPrintToPDF);assert.equal(canonical(b.params.annotationStorage),canonical(c.params.annotationStorage));assert.deepEqual(transferred(b),transferred(c));assert.equal(c.transfer.length,40);for(const bitmap of c.transfer)assert([...c.params.annotationStorage.values()].some(v=>v.bitmap===bitmap))});
 // Live storage display and immutable print snapshot cache retain the same hash.
 {
 const s1=base.make(20),s2=candidate.make(20),a=s1.serializable,z=s2.serializable;check("display render cache hash and map unchanged",()=>{assert.equal(a.hash,z.hash);assert(a.hash.length>0);assert.equal(canonical(a.map),canonical(z.map))});
 const p1=s1.print.serializable,p2=s2.print.serializable;check("print snapshot hash, cloned map and no transfer list unchanged",()=>{assert.equal(p1.hash,p2.hash);assert.equal(canonical(p1.map),canonical(p2.map));assert.equal(p2.transfer.length,0)})
 }
 {
 const s1=base.make(4),s2=candidate.make(4),t1=new base.Transport(s1,[2,1,3]),t2=new candidate.Transport(s2,[2,1,3]);const img1=new base.Bitmap("page"),img2=new candidate.Bitmap("page");
 const infos1=[{document:null,includePages:[0,1],pageIndices:[1,0]},{image:img1}],infos2=[{document:null,includePages:[0,1],pageIndices:[1,0]},{image:img2}];const copyLevels=[1,0,0];base.e.json=candidate.e.json=0;await t1.extractPages(infos1,copyLevels);await t2.extractPages(infos2,copyLevels);const a=base.e.requests.at(-1),b=candidate.e.requests.at(-1);
 check("exact extract map page remap/copyLevels and image page+annotation transfer parity",()=>{assert.equal(a.name,"ExtractPages");assert.equal(b.name,a.name);assert.equal(canonical(a.params.annotationStorage),canonical(b.params.annotationStorage));assert.deepEqual(transferred(a),transferred(b));assert.deepEqual(transferred(b),["page",65536]);assert.equal(b.params.annotationStorage.get("pdfjs_internal_editor_0").pageIndex,1);assert.equal(b.params.annotationStorage.get("pdfjs_internal_editor_0").copyLevel,1);assert.equal(candidate.e.json,0);assert.equal(base.e.json,4)});
 }
 {
 const s1=base.make(3,true),s2=candidate.make(3,true),t1=new base.Transport(s1,[2,1,3]),t2=new candidate.Transport(s2,[2,1,3]);assert.equal(s1.size,3);assert.equal(s1.serializable.map,null);assert.throws(()=>t1.extractPages([{document:null}]),/not iterable/);await t2.extractPages([{document:null}]);
 check("nonempty live storage containing only unchanged imported editors extracts with worker null map",()=>{assert.equal(candidate.e.requests.at(-1).params.annotationStorage,null);assert.equal(s2.size,3)});
 }
 {
 const s=candidate.make(0),t=new candidate.Transport(s,null);await t.saveDocument();check("empty storage payload unchanged accepted by worker",()=>assert.equal(candidate.e.requests.at(-1).params.annotationStorage,null));
 }
 {
 const s1=base.make(0),s2=candidate.make(0),v1={value:"field",page:{_pageIndex:2}},v2={value:"field",page:{_pageIndex:2}};s1.setValue("field",v1);s2.setValue("field",v2);const a=s1.serializable,z=s2.serializableForSave;check("form page-index normalization stays exact",()=>{assert.equal(canonical(a.map),canonical(z.map));assert.equal(v2.page,undefined);assert.equal(v2.pageIndex,2)})
 }
 {
 const s=candidate.make(0),ed=new candidate.Editor(1,false,true);s.setValue(ed.id,ed);const t=new candidate.Transport(s,null);check("real editor serialization failure still fails save, never silently drops",()=>assert.throws(()=>t.saveDocument(),/actual editor serialization failure/));
 }
 console.log("TOTAL "+n+" pass 0 fail")
})().catch(e=>{console.error(e);process.exitCode=1});
