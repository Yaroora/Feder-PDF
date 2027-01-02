import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const s=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8')
const baseline=process.argv[2]?fs.readFileSync(process.argv[2],'utf8'):null
const take=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i);return s.slice(i,j)}
function engine(s){
 const events=[],doc={}
 const ctx={window:{},app:{pdfDocument:doc,pdfThumbnailViewer:{hasStructuralChanges:()=>false}},restorePending:null,
 composingText:true,dirty:false,busy:false,block:false,batchBusy:0,objectDrag:null,multiDrag:null,straight:null,active:0,textMove:null,textWidthDrag:null,manualSave:true,manualSaveDoc:doc,manualSaveGeneration:1,pendingImage:false,ui:()=>({federHasPendingImage:ctx.pendingImage}),focusEditor:null,closing:false,cutting:false,rev:1,docName:'fixture.pdf',again:false,queuedCopy:false,autoSaveBlocked:()=>ctx.composingText||ctx.pendingImage,
 autoDue:0,delay:0,clearTimeout(){},schedule:()=>events.push('schedule'),tell:m=>events.push(['notice',m]),finishEdit:()=>events.push('finishEdit'),status:m=>events.push(['status',m]),
 savedFeedback:()=>events.push('feedback'),drainSaveRequests:()=>events.push('drain'),original:async()=>new Uint8Array([1,2]),crypto:{randomUUID:()=> 'ticket'},send:m=>events.push(['send',m]),
 fail:m=>events.push(['fail',m]),tr:m=>m,job:null,saveIntentDoc:null,saveOwnerDoc:null,saveIntentGeneration:null,saveOwnerGeneration:null,fileOpenGeneration:1,fileOpenPending:null,activeFileTicket:'file-1',fileOriginalReady:()=>true,taggedFileOwner:s.includes('function saveJobCurrent(owner)')}
 vm.createContext(ctx)
 // Extract the actual save ownership functions if present, rather than mock
 // them away. The release used no document-owned intent, so the comparator
 // remains valid for both versions.
 const ownership=s.includes('function ownSaveIntents(doc')?take(s,s.includes('function sameSaveDocument(')?'function sameSaveDocument(':'function resetSaveIntents(){','function settleObsoleteSave('):''
 vm.runInContext(ownership+take(s,'window.federDirty=(commit=true)=>','app.eventBus.on(\'pagesedited\'')+take(s,'async function save(close=false,copy=false,live=false){','window.federSave=save')+take(s,'window.federBusy=()=>','window.federTabState='),ctx)
 return{ctx,events}
}
const a=engine(s)
assert.equal(a.ctx.window.federDirty(),true)
assert.equal(a.ctx.window.federDirty(false),true)
assert.deepEqual(a.events,[])
assert.equal(a.ctx.window.federBusy(),true)
console.log('PASS composition-aware host dirty/idle queries do not finalize candidate text')
await a.ctx.save()
assert.deepEqual(a.events,[['notice','Bitte die Bearbeitung zuerst abschließen.']]);assert.equal(a.ctx.manualSave,false);assert.equal(a.ctx.job,null);assert.equal(a.ctx.saveIntentDoc,null);assert.equal(a.ctx.saveOwnerDoc,null);if(s.includes('manualSaveDoc=null'))assert.equal(a.ctx.manualSaveDoc,null)
console.log('PASS manual Save during composition notices and does not commit or send')
a.events.length=0;await a.ctx.save(false,false,true);assert.deepEqual(a.events,['schedule'])
console.log('PASS live auto-save remains deferred during composition')
a.events.length=0;a.ctx.composingText=false;a.ctx.dirty=true;assert.equal(a.ctx.window.federBusy(),false)
await a.ctx.save()
assert.deepEqual(a.events,['finishEdit','finishEdit',['status','Speichern …'],['send','save:ticket:begin'+(s.includes('function saveJobCurrent(owner)')?':file-1':'')]])
assert.equal(a.ctx.job.sourceDoc,a.ctx.app.pdfDocument)
if(s.includes('function ownSaveIntents(doc')){assert.equal(a.ctx.saveIntentDoc,a.ctx.app.pdfDocument);assert.equal(a.ctx.saveOwnerDoc,a.ctx.app.pdfDocument);if(s.includes('function saveJobCurrent(owner)')){assert.equal(a.ctx.saveOwnerGeneration,1);assert.equal(a.ctx.saveIntentGeneration,1);assert.equal(a.ctx.job.fileTicket,'file-1')}}
console.log('PASS ordinary Save after composition end resumes same native protocol')
let extra=0
if(s.includes('ui()?.federHasPendingImage')){
 const b=engine(s);b.ctx.pendingImage=true
 assert.equal(b.ctx.window.federBusy(),true)
 await b.ctx.save()
 assert.deepEqual(b.events,[['notice','Das Bild wird noch geladen. Bitte warte kurz.']])
 assert.equal(b.ctx.manualSave,false);assert.equal(b.ctx.manualSaveDoc,null);assert.equal(b.ctx.job,null);assert.equal(b.ctx.saveIntentDoc,null)
 b.events.length=0;await b.ctx.save(false,false,true);assert.deepEqual(b.events,['schedule'])
 b.ctx.pendingImage=false;b.events.length=0;assert.equal(b.ctx.window.federBusy(),true);await b.ctx.save()
 assert.deepEqual(b.events,[['notice','Bitte die Bearbeitung zuerst abschließen.']]);assert.equal(b.ctx.job,null)
 b.ctx.composingText=false;b.ctx.dirty=true;b.events.length=0;assert.equal(b.ctx.window.federBusy(),false);await b.ctx.save()
 assert.deepEqual(b.events,['finishEdit','finishEdit',['status','Speichern …'],['send','save:ticket:begin'+(s.includes('function saveJobCurrent(owner)')?':file-1':'')]])
 console.log('PASS image and IME overlap both block save without premature edit commit; ordinary save resumes only after both clear');extra++
}
if(baseline){
 const b=engine(baseline);assert.equal(b.ctx.window.federDirty(),false);assert.deepEqual(b.events,['finishEdit']);assert.equal(b.ctx.window.federBusy(),false)
 b.events.length=0;b.ctx.dirty=true;await b.ctx.save();assert.ok(b.events.includes('finishEdit')&&b.events.some(x=>Array.isArray(x)&&x[0]==='send'))
 console.log('PASS released code reproduces premature commit and send while composing')
}
console.log('TOTAL '+(4+extra)+' candidate source-level composition save checks; actual CDP IME separate.')
