import assert from 'node:assert/strict'
import fs from 'node:fs'
import {execFileSync} from 'node:child_process'
import {fileURLToPath} from 'node:url'
const root=fileURLToPath(new URL('../..',import.meta.url))
const text=process.argv[2]?fs.readFileSync(process.argv[2],'utf8'):execFileSync('python',['-c','from zipfile import ZipFile;import sys;z=ZipFile(sys.argv[1]);sys.stdout.buffer.write(z.read(next(n for n in z.namelist() if n.endswith("/viewer.mjs"))))',root+'/site.zip'],{encoding:'utf8',maxBuffer:32*1024*1024})
function block(start,end,from=0){let i=text.indexOf(start,from),j=text.indexOf(end,i+1);assert.ok(i>=0&&j>i,[start,end].join(' -> '));return text.slice(i,j).trim()}
const open=block('  async open(args) {','  async download() {')
const docError=block('  async _documentError(key,','  async _otherError(key,')
const loadAt=text.indexOf('  load(pdfDocument) {',text.indexOf('  async open(args) {'))
let pagesAt=text.indexOf('    pagesPromise.then(() => {',loadAt)
const pageGuard=text.lastIndexOf('    const isCurrent = () => pdfDocument === this.pdfDocument;',pagesAt)
if(pageGuard>loadAt&&pagesAt-pageGuard<120)pagesAt=pageGuard
const pageCallbacks=text.slice(pagesAt,text.indexOf('    onePageRendered.then(',pagesAt))
const slots=[]
const deferred=()=>{let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}}
const methods=Function('AppOptions','OptionKind','GlobalWorkerOptions','isPdfFile','getDocument','InvalidPDFException','ResponseException','return ({'+open+'\n'+docError+'})')(
 {getAll:()=>({})},{WORKER:1,API:2},{},()=>true,()=>{const task=deferred();slots.push(task);return task},Error,Error)
const attachPages=Function('pdfDocument','pagesPromise','openActionPromise',pageCallbacks)
let pass=0
const check=(label,f)=>{f();console.log('PASS DOC OWNER '+label);pass++}
const tick=()=>new Promise(r=>setImmediate(r))
function app(){
 const a={...methods,pdfLoadingTask:null,pdfDocument:null,loadingBar:{percent:0},pdfLinkService:{},passwordPrompt:{setUpdateCallback(){a.passwords++;return true},open(){a.passwordOpens++}},events:[],loaded:[],progressed:[],passwords:0,passwordOpens:0,unblocked:0,localized:0,printed:0,
  async close(){this.pdfLoadingTask=null;this.pdfDocument=null},
  load(doc){this.loaded.push(doc);this.pdfDocument=doc},
  progress(p){this.progressed.push(p)},
  _unblockDocumentLoadEvent(){this.unblocked++},
  async _otherError(){this.localized++;return 'localized'},
  _initializeAutoPrint(){this.printed++},
  eventBus:{dispatch(name,event){a.events.push([name,event])}}
 }
 return a
}
const a=app(),d1={},d2={}
const first=a.open({data:new Uint8Array([1]),filename:'a.pdf'}),t1=slots.at(-1)
t1.onProgress({percent:3});t1.onPassword(()=>{},1);t1.resolve(d1);await first
check('current load progress password and document still handled',()=>{assert.deepEqual(a.loaded,[d1]);assert.deepEqual(a.progressed,[3]);assert.equal(a.passwords,1);assert.equal(a.passwordOpens,1)})
const stale=a.open({data:new Uint8Array([2]),filename:'stale.pdf'});await tick();const ts=slots.at(-1)
const current=a.open({data:new Uint8Array([3]),filename:'current.pdf'});await tick();const tc=slots.at(-1)
ts.onProgress({percent:99});ts.onPassword(()=>{},1);ts.resolve({});await stale
tc.resolve(d2);await current
check('stale success/progress/password never touch replacement',()=>{assert.deepEqual(a.loaded,[d1,d2]);assert.deepEqual(a.progressed,[3]);assert.equal(a.passwords,1);assert.equal(a.passwordOpens,1)})
const pre=app(),op=pre.open({data:new Uint8Array([1])}),p=slots.at(-1);pre.pdfLoadingTask={};p.reject(Error('old'));await op
check('already stale task rejection not localized/reported',()=>{assert.equal(pre.localized,0);assert.equal(pre.events.length,0)})
const b=app(),loc=deferred(),began=deferred()
b._otherError=()=>{b.localized++;began.resolve();return loc.promise}
const obsolete=b.open({data:new Uint8Array([1])}),to=slots.at(-1)
to.reject(Error('old task failed'));await began.promise
const fresh=b.open({data:new Uint8Array([2])});await tick();const tn=slots.at(-1);tn.resolve(d2);await fresh
loc.resolve('obsolete localized message');await obsolete
check('task becomes stale during localization; no reset or caller rejection',()=>{assert.deepEqual(b.loaded,[d2]);assert.equal(b.events.length,0)})
const c=app(),bad=c.open({data:new Uint8Array([1])}),tb=slots.at(-1);tb.reject(Error('actual current failure'));await assert.rejects(bad,/actual current failure/)
check('actual current task failure not suppressed',()=>{assert.equal(c.events.length,1);assert.equal(c.events[0][0],'documenterror');assert.equal(c.events[0][1].reason,'actual current failure')})
const d=app(),stalePages=deferred();d.pdfDocument=d1;attachPages.call(d,d1,stalePages.promise,Promise.resolve());d.pdfDocument=d2;stalePages.resolve();await tick()
check('old page completion cannot unblock or trigger printing',()=>{assert.equal(d.unblocked,0);assert.equal(d.printed,0)})
const e=app(),failedPages=deferred();e.pdfDocument=d1;attachPages.call(e,d1,failedPages.promise,Promise.resolve());e.pdfDocument=d2;failedPages.reject(Error('old pages'));await tick()
check('old page failure does not localize or dispatch',()=>{assert.equal(e.localized,0);assert.equal(e.events.length,0)})
const f=app(),pageLoc=deferred(),pageBegan=deferred(),latePages=deferred();f.pdfDocument=d1;f._otherError=()=>{pageBegan.resolve();return pageLoc.promise};attachPages.call(f,d1,latePages.promise,Promise.resolve());latePages.reject(Error('late pages'));await pageBegan.promise;f.pdfDocument=d2;pageLoc.resolve('obsolete page error');await tick()
check('page failure becomes stale during localization; no reset',()=>assert.equal(f.events.length,0))
const g=app(),livePages=deferred();g.pdfDocument=d1;attachPages.call(g,d1,livePages.promise,Promise.resolve());livePages.reject(Error('current pages'));await tick()
check('actual current page failure still reported',()=>{assert.equal(g.events.length,1);assert.equal(g.events[0][1].reason,'current pages')})
console.log('DOC OWNER TOTAL '+pass+' pass 0 fail')
