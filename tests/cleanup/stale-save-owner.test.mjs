import fs from 'node:fs'
import assert from 'node:assert/strict'
const source=fs.readFileSync(process.argv[2]||new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const start=source.indexOf('let structureSaveLock=null,restorePending=null'),end=source.indexOf('window.federSave=save',start)
assert.ok(start>=0&&end>start)
const methods=source.slice(start,end)
const tstart=source.indexOf(" case 'saved':{",end),tend=source.indexOf(" case 'load-error':",tstart)
assert.ok(tstart>=0&&tend>tstart)
const terminal=source.slice(tstart,tend)
const create=Function(`
 let dirty=false,rev=0,busy=false,again=false,queuedCopy=false,closing=false,manualSave=false,manualSaveDoc=null,manualSaveGeneration=null,delay=null,job=null,docName='test.pdf',lastSaved=0,autoDue=0,cutting=false,composingText=false,batchBusy=false,multiDrag=null,textMove=null,textWidthDrag=null,objectDrag=null,focusEditor=null,timer=null,fileOpenGeneration=0,activeFileGeneration=0,fileOpenPending=null,activeFileTicket=null,cutUndo=null,cutRedo=null,resumeSpot=null
 const taggedFileOwner=true,fileOriginalReady=()=>fileOpenPending===null&&activeFileGeneration===fileOpenGeneration
 const document={body:{inert:false}},toast={textContent:'',hidden:true}
 let structural=false,hold=null,nextDoc=0,rebaseFailure=false
 const observations={sends:[],status:[],loading:[],notices:[],downloads:0,schedules:0,feedback:0,errors:[]}
 const app={pdfDocument:null,pdfThumbnailViewer:{hasStructuralChanges:()=>structural},pdfViewer:{firstPagePromise:Promise.resolve()},downloadManager:{download(){observations.downloads++}},setTitle(){},async open(){this.pdfDocument={id:'rebase-'+(++nextDoc)};structural=false;if(rebaseFailure)throw Error('synthetic same-file reopen failure')}}
 const window={federDirty:()=>dirty||structural},crypto={randomUUID:()=>String(++nextDoc)},performance={now:()=>0}
 const tr=x=>x,trace=()=>{},tell=m=>observations.notices.push(m),status=m=>observations.status.push(m),loading=v=>observations.loading.push(v),schedule=()=>observations.schedules++,savedFeedback=()=>observations.feedback++,send=m=>observations.sends.push(m),finishEdit=()=>{},ui=()=>null,autoSaveBlocked=()=>false,spot=()=>({}),mouseMode=()=>{},releaseActiveFileUrl=()=>{},clearSaveError=()=>{},showSaveError=(doc,m)=>{if(doc===app.pdfDocument){observations.errors.push(m);return true}return false}
 const setTimeout=()=>0,clearTimeout=()=>{}
 async function original(){const pending=hold;hold=null;if(pending)await pending;return new Uint8Array([1,2,3])}
 ${methods}
 async function terminal(m){switch(m.action){${terminal}}}
 return {save,terminal,observations,replace(id,d=true,stamp=100,structure=false){app.pdfDocument={id};dirty=d;rev++;lastSaved=stamp;structural=structure;fileOpenGeneration++;activeFileGeneration=fileOpenGeneration;activeFileTicket="file-"+fileOpenGeneration;fileOpenPending=null;return app.pdfDocument},
    end(){job.endSent=true;return job.ticket},state(){return {doc:app.pdfDocument,dirty,busy,again,queuedCopy,closing,lastSaved,job,manualSave,manualSaveDoc,owner:typeof saveIntentDoc==='undefined'?null:saveIntentDoc}},hold(p){hold=p},manual(){manualSave=true;manualSaveDoc=app.pdfDocument;manualSaveGeneration=fileOpenGeneration},pendingFile(){fileOpenGeneration++;fileOpenPending=fileOpenGeneration;activeFileTicket="file-"+fileOpenGeneration},failedFile(){fileOpenPending=null;activeFileGeneration=null},failRebase(){rebaseFailure=true}}
`)
const flush=()=>new Promise(r=>setImmediate(r))
let pass=0
const check=(label,f)=>{f();console.log('PASS SAVE OWNER '+label);pass++}
const h=create(),a=h.replace('A')
await h.save();const old=h.end();await h.save(true);await h.save(false,true)
const b=h.replace('B',true,222);let sends=h.observations.sends.length,status=h.observations.status.length
await h.terminal({action:'saved',ticket:old,saved:'2000-01-01T00:00:00Z'});await flush()
check('obsolete actual-style saved receipt cannot change new dirty/status/date or drain old close/save/copy',()=>{
 const s=h.state();assert.equal(s.doc,b);assert.equal(s.dirty,true);assert.equal(s.lastSaved,222);assert.equal(s.busy,false);assert.equal(h.observations.sends.length,sends);assert.equal(h.observations.status.length,status);assert.equal(h.observations.downloads,0);assert.equal(s.closing,false)
})
await h.save();const fresh=h.end();await h.terminal({action:'saved',ticket:fresh,saved:'2001-01-01T00:00:00Z'})
check('subsequent legitimate new document save still settles',()=>{assert.equal(h.state().dirty,false);assert.equal(h.state().busy,false);assert.equal(h.observations.sends.some(s=>s.startsWith('close:')),false)})
const j=create();j.replace('A');await j.save();const old2=j.end();await j.save(true);await j.save(false,true);const c=j.replace('C',true,333);await j.save();await j.save(false,true)
await j.terminal({action:'saved',ticket:old2,saved:'2000-01-01T00:00:00Z'});await flush()
check('valid new-document queued save survives obsolete settlement, old close not inherited',()=>{assert.equal(j.state().job.sourceDoc,c);assert.equal(j.state().closing,false);assert.equal(j.state().lastSaved,333);assert.equal(j.observations.downloads,0)})
const new2=j.end();await j.terminal({action:'saved',ticket:new2,saved:'2002-01-01T00:00:00Z'});await flush()
check('valid new-document queued copy executes once after its own save',()=>{assert.equal(j.observations.downloads,1);assert.equal(j.observations.sends.some(s=>s.startsWith('close:')),false);assert.equal(j.state().busy,false);assert.equal(j.state().dirty,false)})
const k=create();k.replace('old');await k.save();const err=k.end();await k.save(true);const d=k.replace('new',true,444);let ls=k.observations.loading.length,ss=k.observations.status.length
await k.terminal({action:'save-error',ticket:err,message:'old conflict'});await flush()
check('stale error cannot hide replacement loader/change status or close; notice retained',()=>{assert.equal(k.state().doc,d);assert.equal(k.state().dirty,true);assert.equal(k.state().lastSaved,444);assert.equal(k.observations.loading.length,ls);assert.equal(k.observations.status.length,ss);assert.equal(k.observations.notices.at(-1),'old conflict');assert.equal(k.state().busy,false);assert.equal(k.observations.sends.some(s=>s.startsWith('close:')),false)})
const m=create();m.replace('before serialize');let release;m.hold(new Promise(r=>release=r));const pending=m.save();const e=m.replace('after serialize');await m.save();release();await pending;await flush()
check('stale serialization cannot start old native write; valid queued replacement save starts',()=>{assert.equal(m.state().job.sourceDoc,e);assert.equal(m.observations.sends.length,1);assert.equal(m.state().busy,true)})
const mTicket=m.end();await m.terminal({action:'saved',ticket:mTicket,saved:'2003-01-01T00:00:00Z'})
check('replacement save after stale serialization completes normally',()=>{assert.equal(m.state().dirty,false);assert.equal(m.state().busy,false)})
const n=create(),sourceDoc=n.replace('structural',true,100,true);await n.save(true);const rebase=n.end();await n.terminal({action:'saved',ticket:rebase,saved:'2004-01-01T00:00:00Z'});await flush()
check('intentional same-file structural rebase carries authorized queue/close to new proxy',()=>{assert.notEqual(n.state().doc,sourceDoc);assert.equal(n.state().dirty,false);assert.equal(n.state().busy,false);assert.equal(n.observations.sends.filter(s=>s.startsWith('close:')).length,1)})
const o=create();o.replace('current');await o.save();const own=o.end();await o.save(true);await o.terminal({action:'save-error',ticket:own,message:'current conflict'})
check('actual current failure remains visible and dirty without draining close',()=>{assert.equal(o.state().dirty,true);assert.equal(o.state().busy,false);assert.equal(o.observations.errors.at(-1),'current conflict');assert.equal(o.observations.sends.some(s=>s.startsWith('close:')),false);assert.equal(o.observations.loading.at(-1),false)})
const u=create(),uOld=u.replace('old manual');u.manual();await u.save();const uTicket=u.end();const uNew=u.replace('new automatic');await u.save();await u.terminal({action:'saved',ticket:uTicket,saved:'2000-01-01T00:00:00Z'});await flush()
check('old manual visual intent never belongs to valid new automatic queue',()=>{assert.equal(u.state().job.sourceDoc,uNew);assert.equal(u.state().manualSave,false);assert.equal(u.state().manualSaveDoc,null)})
const v=create();v.replace('old job');await v.save();const vTicket=v.end();const vNew=v.replace('new manual');v.manual();await v.save();await v.terminal({action:'saved',ticket:vTicket,saved:'2000-01-01T00:00:00Z'});await flush()
check('new explicit manual feedback remains owned by its queued document',()=>{assert.equal(v.state().job.sourceDoc,vNew);assert.equal(v.state().manualSaveDoc,vNew);assert.equal(v.state().manualSave,true)})
const w=create();w.replace('saved structural',true,100,true);w.failRebase();await w.save(true);const wTicket=w.end();await w.terminal({action:'saved',ticket:wTicket,saved:'2004-01-01T00:00:00Z'});await flush()
check('acknowledged same-file reopen failure is visible without closing or repeating write',()=>{assert.equal(w.state().busy,false);assert.equal(w.observations.errors.at(-1),'PDF gespeichert, konnte aber nicht erneut geöffnet werden.');assert.equal(w.observations.loading.at(-1),false);assert.equal(w.observations.sends.some(s=>s.startsWith('close:')),false);assert.equal(w.observations.sends.length,1)})
const f=create();const same=f.replace('same proxy');await f.save();const fTicket=f.end();await f.save(true);f.pendingFile();const prior=f.observations.sends.length;await f.terminal({action:'saved',ticket:fTicket,saved:'2000-01-01T00:00:00Z'});await flush()
check('new accepted File generation blocks obsolete same-proxy ACK and close',()=>{assert.equal(f.state().doc,same);assert.equal(f.state().dirty,true);assert.equal(f.state().busy,false);assert.equal(f.observations.sends.length,prior);assert.equal(f.observations.sends[0].endsWith(':begin:file-1'),true)})
await f.save();f.failedFile();await f.save()
check('pending or failed new native File cannot serialize visible old proxy to original',()=>assert.equal(f.observations.sends.length,prior))
await f.save(false,true)
check('failed association preserves explicit rescue Save Copy of visible document',()=>assert.equal(f.observations.downloads,1))
const g=create();g.replace('same proxy serialize');let resume;g.hold(new Promise(r=>resume=r));const pendingG=g.save();g.pendingFile();resume();await pendingG
check('same-proxy newer File generation during serialization prevents stale begin',()=>{assert.equal(g.observations.sends.length,0);assert.equal(g.state().dirty,true);assert.equal(g.state().busy,false)})
console.log('SAVE OWNER TOTAL '+pass+' pass 0 fail')
