import fs from 'node:fs'
import assert from 'node:assert/strict'
import {execFileSync} from 'node:child_process'
import {fileURLToPath} from 'node:url'
const root=fileURLToPath(new URL('../..',import.meta.url))
const text=process.argv[2]?fs.readFileSync(process.argv[2],'utf8'):execFileSync('python',['-c','from zipfile import ZipFile;import sys;z=ZipFile(sys.argv[1]);sys.stdout.buffer.write(z.read(next(n for n in z.namelist() if n.endswith("/viewer.mjs"))))',root+'/site.zip'],{encoding:'utf8',maxBuffer:32*1024*1024})
const i=text.indexOf('  async open(args) {'),a=text.lastIndexOf('  async close(',i),b=text.indexOf('  async download() {',i);assert.ok(a>=0&&i>a&&b>i)
const methods=text.slice(a,b)
const deferred=()=>{let resolve,reject;const promise=new Promise((x,y)=>{resolve=x;reject=y});return {promise,resolve,reject}}
const tick=()=>new Promise(r=>setImmediate(r))
function fixture(){
 const slots=[],loaded=[],g=deferred()
 const getDocument=args=>{const task={...deferred(),destroy:()=>Promise.resolve()};slots.push({args,task});return task}
 const f=Function('AppOptions','OptionKind','GlobalWorkerOptions','isPdfFile','getDocument','InvalidPDFException','ResponseException','return ({'+methods+'})')({getAll:()=>({})},{WORKER:1,API:2},{},()=>true,getDocument,Error,Error)
 let destroyed=0,prints=0
 const noop=()=>{}
 const app={...f,pdfLoadingTask:{destroy(){destroyed++;return g.promise}},pdfDocument:{old:true},pdfViewer:{setDocument:noop},pdfLinkService:{setDocument:noop},pdfScriptingManager:{destroyPromise:Promise.resolve()},passwordPrompt:{close:()=>Promise.resolve(),setUpdateCallback:()=>true,open:noop},_unblockDocumentLoadEvent:noop,_hideViewBookmark:noop,setTitle:noop,_documentError:async()=>{},load(doc){this.pdfDocument=doc;loaded.push(doc)},pdfRenderingQueue:{printing:true},printService:{destroy(){prints++}}}
 return {app,slots,loaded,g,destroyed:()=>destroyed,prints:()=>prints}
}
let pass=0
function check(label,fn){fn();console.log('PASS OPEN GENERATION '+label);pass++}
const f=fixture(),older=f.app.open({data:new Uint8Array([1]),filename:'older.pdf'}),newer=f.app.open({data:new Uint8Array([2]),filename:'newer.pdf'})
await tick()
check('latest open waits same actual in-flight close rather than creating competing task',()=>{assert.equal(f.slots.length,0);assert.equal(f.destroyed(),1)})
f.g.resolve();await tick()
check('only latest invocation creates new loading task after slow close settles',()=>{assert.equal(f.slots.length,1);assert.equal(f.slots[0].args.filename,'newer.pdf')})
const d={name:'newest'};f.slots[0].task.resolve(d);await Promise.all([older,newer])
check('older completion cannot replace new PDF or leave close barrier',()=>{assert.deepEqual(f.loaded,[d]);assert.equal(f.app.pdfDocument,d);assert.equal(f.app._federClosingPromise,null);if(methods.includes('this.printService.destroy'))assert.equal(f.prints(),1)})
const g=fixture(),pending=g.app.open({data:new Uint8Array([1]),filename:'canceled.pdf'}),explicit=g.app.close()
g.g.resolve();await Promise.all([pending,explicit])
check('explicit close invalidates pending open intent',()=>{assert.equal(g.slots.length,0);assert.equal(g.app.pdfLoadingTask,null);assert.equal(g.app.pdfDocument,null)})
const h=fixture();let reentrant
h.app.pdfViewer.setDocument=()=>{reentrant=h.app.open({data:new Uint8Array([2]),filename:'reentrant.pdf'})}
const first=h.app.open({data:new Uint8Array([1]),filename:'first.pdf'})
await tick();assert.equal(h.slots.length,0);h.g.resolve();await tick()
check('synchronous cleanup event reentry shares preinstalled barrier and wins latest intent',()=>{assert.equal(h.slots.length,1);assert.equal(h.slots[0].args.filename,'reentrant.pdf')})
h.slots[0].task.resolve({name:'reentrant'});await Promise.all([first,reentrant])
const j=fixture(),jOlder=j.app.open({data:new Uint8Array([1])}),jNewer=j.app.open({data:new Uint8Array([2])}),states=Promise.allSettled([jOlder,jNewer])
j.g.reject(Error('synthetic close failed'));const [stale,current]=await states
check('actual newest close failure propagated while stale invocation settles harmlessly',()=>{assert.equal(stale.status,'fulfilled');assert.equal(current.status,'rejected');assert.equal(j.slots.length,0);assert.equal(j.app._federClosingPromise,null)})
const k=fixture();k.app.pdfLoadingTask=null;k.app.pdfDocument=null
const direct=k.app.open({data:new Uint8Array([3]),filename:'direct.pdf'});assert.equal(k.slots.length,1);const kd={name:'direct'};k.slots[0].task.resolve(kd);await direct
check('ordinary empty-view open remains synchronous task creation, current result loaded',()=>assert.equal(k.app.pdfDocument,kd))
await k.app.close()
check('ordinary direct close clears document/task and completes normally',()=>{assert.equal(k.app.pdfDocument,null);assert.equal(k.app.pdfLoadingTask,null)})
console.log('OPEN GENERATION TOTAL '+pass+' pass 0 fail')
