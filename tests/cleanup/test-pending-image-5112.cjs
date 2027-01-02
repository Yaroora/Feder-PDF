"use strict";
const fs=require("node:fs"),vm=require("node:vm"),assert=require("node:assert/strict");
const msg=/Bild wird noch geladen/;
function harness(file){
 const s=fs.readFileSync(file,"utf8").replace(/\r\n/g,"\n"),start=s.indexOf("class StampEditor extends AnnotationEditor {");
 const getter=s.indexOf("  get federPendingImage() {",start),empty=s.slice(getter<0?s.indexOf("  isEmpty() {",start):getter,s.indexOf("  get toolbarButtons()",start));
 const bmp=s.slice(s.indexOf("  #serializeBitmap(toUrl) {",start),s.indexOf("  static async deserialize(data, parent, uiManager) {",start));
 const serial=s.slice(s.indexOf("  serialize(isForCopying = false, context = null) {",start),s.indexOf("  renderAnnotationElement(annotation) {",start));
 const managerGetter=s.includes("  get federHasPendingImage() {")?s.slice(s.indexOf("  get federHasPendingImage() {"),s.indexOf("  get imageManager() {")):"";
 const store=s.slice(s.indexOf("const SEED = 0xc3d2e1f0;"),s.indexOf(";// ./src/display/api_utils.js"));
 const context={structuredClone,ArrayBuffer,Uint8Array,Uint32Array,console,unreachable:s=>{throw Error(s)},shadow:(o,k,v)=>{Object.defineProperty(o,k,{value:v});return v}};
 return vm.runInNewContext(`
 class AnnotationEditor{
 constructor(opts={}){Object.assign(this,{annotationElementId:null,deleted:false,pageIndex:0,editorType:"stamp",_initialData:{pageIndex:0,accessibilityData:{altText:""}},...opts})}
 serialize(){return {annotationType:13,pageIndex:this.pageIndex,rect:[40,650,250,700],rotation:0,deleted:this.deleted}}
 serializeDeleted(){return {id:this.annotationElementId,deleted:true,pageIndex:0}}
 addComment(){}serializeAltText(){return {decorative:false,altText:""}}
 }
 class StampEditor extends AnnotationEditor {
 #bitmap=null;#bitmapId=null;#bitmapPromise=null;#bitmapUrl=null;#bitmapFile=null;#missingCanvas=false;#isSvg=false;
 constructor(kind,opts={}){super(opts);switch(kind){case"promise":this.#bitmapPromise=Promise.resolve();break;case"file":this.#bitmapFile={name:"clipboard.png"};break;case"url":this.#bitmapUrl="data:image/png;base64,x";break;case"id":this.#bitmapId="reload_id";break;case"missing":this.#missingCanvas=true;break;case"ready":this.#bitmap=new ArrayBuffer(8);this.#bitmapId="ready_id";break}}
 ${empty}
 ${bmp}
 ${serial}
 }
 class Manager{#allEditors;constructor(editors){this.#allEditors=new Map(editors.map((e,i)=>[i,e]))} ${managerGetter}}
 ${store}
 ({StampEditor,Manager,AnnotationStorage})
 `,context);
}
const base=harness(process.argv[2]||"qa-site/build/pdf.mjs"),c=harness(process.argv[3]||"pdf-pending-image-candidate.mjs");
let n=0;function check(label,fn){fn();console.log("PASS",label);n++}
{
 const e=new base.StampEditor("promise"),v=e.serialize(false,Object.create(null));
 check("baseline actual pending serializer reproduces null bitmap/ID",()=>{assert(!e.isEmpty());assert.equal(v.bitmap,null);assert.equal(v.bitmapId,null)});
}
for(const kind of ["promise","file","url","id"]){
 const e=new c.StampEditor(kind),m=new c.Manager([e]);
 check(kind+" pending state is detected without changing editor's nonempty lifecycle",()=>{assert.equal(e.federPendingImage,true);assert.equal(m.federHasPendingImage,true);assert(!e.isEmpty());assert.equal(e.serialize(),null);assert.throws(()=>e.serialize(false,{}),msg);assert.throws(()=>e.serialize(true),msg)});
}
{
 const e=new c.StampEditor("promise"),s=new c.AnnotationStorage();s.setValue("pdfjs_internal_editor_1",e);
 check("actual annotation storage keeps pending registration but refuses snapshot/print, modified IDs safe",()=>{
  assert.equal(s.size,1);assert.equal(s.modifiedIds.ids.size,0);assert.equal(s.modifiedIds.hash,"");
  assert.throws(()=>s.serializable,msg);assert.throws(()=>s.print,msg);if("serializableForSave" in s)assert.throws(()=>s.serializableForSave,msg);
 });
}
{
 const e=new c.StampEditor("ready");const m=new c.Manager([e]),s=new c.AnnotationStorage();s.setValue("pdfjs_internal_editor_1",e);
 check("actual completed image can still serialize and print snapshot with transferable geometry",()=>{
  assert.equal(m.federHasPendingImage,false);const v=s.serializable;assert.equal(v.map.size,1);assert.equal(v.transfer.length,1);assert.equal(v.map.values().next().value.bitmapId,"ready_id");
  const p=s.print;assert.equal(p.serializable.map.size,1);assert.equal(p.serializable.map.values().next().value.bitmap.byteLength,8);
 });
}
for(const kind of ["missing","promise","id"]){
 const e=new c.StampEditor(kind,{annotationElementId:"11R"}),m=new c.Manager([e]);
 check("imported "+kind+" image retains original AP semantics, unrelated image not blocked",()=>{assert.equal(e.federPendingImage,false);assert.equal(m.federHasPendingImage,false);assert.equal(e.serialize(false,{}),null);
  e._hasBeenMoved=true;const v=e.serialize(false,{});assert.equal(v.id,"11R");assert.equal("bitmapId" in v,false);
 });
}
{
 const e=new c.StampEditor("id",{deleted:true}),m=new c.Manager([e]);
 check("deleted new stamp and empty canceled input do not hold busy gate",()=>{assert.equal(m.federHasPendingImage,false);assert.equal(new c.Manager([new c.StampEditor("none")]).federHasPendingImage,false)});
}
const js=fs.readFileSync(process.argv[4]||"candidate-source/web/feder-pending-image.js","utf8").replace(/\r\n/g,"\n");
const autosave=js.slice(js.indexOf("function autoSaveBlocked(){"),js.indexOf("let lastStatus=",js.indexOf("function autoSaveBlocked(){")));
const orig=js.slice(js.indexOf("const original=async(live=false)=>{"),js.indexOf("let structureSaveLock",js.indexOf("const original=async(live=false)=>{")));
const save=js.slice(js.indexOf("async function save(close=false,copy=false,live=false){"),js.indexOf("window.federSave=save"));
const busy=js.match(/^window\.federBusy=.*$/m)[0];
const print=js.slice(js.indexOf(" window.print=()=>{"),js.indexOf("\n }\n}",js.indexOf(" window.print=()=>{"))+3);
const owner={pending:true,finish:0,schedules:0,tell:[],ownership:0,saveCall:0,printOpen:0};
const context={owner,window:{},console,document:{querySelector:()=>null},tr:x=>x,ui:()=>({federHasPendingImage:owner.pending}),app:{pdfDocument:{annotationStorage:{size:1},saveDocument:()=>{owner.saveCall++;return "saved bytes"}},pdfViewer:{printingAllowed:true}},schedule:()=>owner.schedules++,tell:x=>owner.tell.push(x),ownSaveIntents:()=>{owner.ownership++;throw Error("stop at owner gate")},fileOpenGeneration:1,fileOpenPending:null,fileOriginalReady:()=>true,activeFileTicket:"file-1",restorePending:false,active:false,cutting:false,objectDrag:false,batchBusy:false,multiDrag:false,textMove:false,textWidthDrag:false,textGesture:false,straight:false,moveGuide:false,ctrlPress:false,marquee:false,draft:false,eraserSession:false,rubId:null,busy:false,block:false,composingText:false,focusEditor:null,finishEdit:()=>owner.finish++};
const guard=vm.runInNewContext(`let manualSave=true,manualSaveDoc=app.pdfDocument,manualSaveGeneration=1;
${autosave}\n${orig}\n${save}\n${busy}\n${print}
({autoSaveBlocked,save,original,busy:window.federBusy,print:window.print,manual:()=>[manualSave,manualSaveDoc]})`,context);
(async()=>{
 check("actual integrated UI auto save and close busy gates share pending image guard",()=>{assert.equal(guard.autoSaveBlocked(),true);assert.equal(guard.busy(),true)});
 await guard.save();await guard.save(false,true);await guard.save(true,false);await guard.save(false,false,true);
 check("manual save, save-copy, close-save and autosave never acquire transaction or call bytes while pending",()=>{assert.equal(owner.ownership,0);assert.equal(owner.saveCall,0);assert.equal(owner.schedules,1);assert.equal(owner.tell.length,3);assert.deepEqual(Array.from(guard.manual()),[false,null])});
 await assert.rejects(guard.original(),msg);check("actual original export guard rejects before edit settlement or save",()=>{assert.equal(owner.finish,0);assert.equal(owner.saveCall,0)});
 guard.print();check("actual custom print entry denies pending image before mode/preview",()=>{assert.equal(owner.tell.length,4);assert.match(owner.tell.at(-1),msg)});
 owner.pending=false;check("busy and autosave release immediately after image readiness",()=>{assert.equal(guard.autoSaveBlocked(),false);assert.equal(guard.busy(),false)});
 assert.equal(await guard.original(),"saved bytes");check("actual original save proceeds once image ready",()=>{assert.equal(owner.finish,1);assert.equal(owner.saveCall,1)});
 await assert.rejects(guard.save(),/owner gate/);check("actual manual save resumes ordinary transaction acquisition after image settles",()=>assert.equal(owner.ownership,1));
 console.log("TOTAL "+n+" pass 0 fail")
})().catch(e=>{console.error(e);process.exitCode=1});
