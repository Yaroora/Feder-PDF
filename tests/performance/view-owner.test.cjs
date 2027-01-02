const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process');
const [base,candidate,mode]=process.argv.slice(2);assert(base&&candidate);
const reverseOwner=mode==='--reverse-view-owner';if(reverseOwner)assert.equal(require('node:path').resolve(base),require('node:path').resolve(candidate),'reverse only the exact candidate');
const turn=()=>new Promise(r=>setImmediate(r));
async function flush(){for(let i=0;i<4;i++)await turn()}
function runtime(zip,reverse=false){
 let s=cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("web/viewer.mjs"))',zip],{encoding:'utf8',maxBuffer:16*1024*1024});
 if(reverse){const patches=require('../../view-owner-patch.json');for(const p of [...patches].reverse()){assert.equal(s.split(p.new).length,2,'unique reverse view-owner anchor');s=s.replace(p.new,p.old)}}
 const a=s.indexOf('  load(pdfDocument) {'),b=s.indexOf('  async _scriptingDocProperties(',a);assert(a>=0&&b>a);
 const method=s.slice(a,b).trim().replace(/,\s*$/,'');
 const c=vm.createContext({console});
 vm.runInContext(`
 const records=[],docs=new Map(),defer=()=>{let resolve,reject;const promise=new Promise((r,j)=>{resolve=r;reject=j});return{resolve,reject,promise}};
 const AppOptions={get:n=>n==='viewOnLoad'?1:n==='defaultZoomValue'?'':-1}, ViewOnLoad={INITIAL:0,UNKNOWN:-1};
 const SidebarView={UNKNOWN:-1},ScrollMode={UNKNOWN:-1},SpreadMode={UNKNOWN:-1};
 const apiPageModeToSidebarView=()=>0,apiPageLayoutToViewerModes=()=>({spreadMode:0}),internalOpt={};
 const animationStarted=Promise.resolve(0),FORCE_PAGES_LOADED_TIMEOUT=5000,setTimeout=()=>0;
 class ViewHistory{constructor(id){this.id=id}getMultiple(){return docs.get(this.id).stored.promise}}
 function doc(id,len,page){
  const d={id,len,page,numPages:10,fingerprints:[id],download:defer(),first:defer(),rendered:defer(),pages:defer(),stored:defer(),
   getDownloadInfo(){return this.download.promise},getPageLayout(){return Promise.resolve(null)},getPageMode(){return Promise.resolve(null)},getOpenAction(){return Promise.resolve(null)},
   getOutline(){records.push(['outline-request',this.id]);return Promise.resolve([])}};
  docs.set(id,d);return d
 }
 class App{
  constructor(){
   this.appConfig={viewerContainer:{}};this.pdfLinkService={setDocument(){}};
   this.eventBus={on(){},dispatch:(n)=>records.push([n,this.pdfDocument.id])};
   this.loadingBar={hide:()=>records.push(['hide',this.pdfDocument.id]),setWidth:()=>records.push(['setWidth',this.pdfDocument.id])};
   this.externalServices={reportTelemetry:d=>records.push(['telemetry',this.pdfDocument.id,d.timestamp])};
   this.pdfViewer={hasEqualPageSizes:false,currentScaleValue:'page-width',setDocument:d=>{this.pdfViewer.firstPagePromise=d.first.promise;this.pdfViewer.onePageRendered=d.rendered.promise;this.pdfViewer.pagesPromise=d.pages.promise},update:()=>records.push(['update',this.pdfDocument.id])};
   this.pdfOutlineViewer={render:()=>records.push(['outline-render',this.pdfDocument.id])};
  }
  _initializeAnnotationStorageCallbacks(d){records.push(['storage-callback',this.pdfDocument.id,d.id])}
  _initializePdfHistory({fingerprint}){records.push(['history',this.pdfDocument.id,fingerprint])}
  setInitialView(hash,options){records.push(['view',this.pdfDocument.id,hash??null,options?.rotation??null]);this.currentView=hash}
  _unblockDocumentLoadEvent(){records.push(['unblock',this.pdfDocument.id])}
  _initializeAutoPrint(d){records.push(['autoprint',this.pdfDocument.id,d.id])}
  _documentError(n,d,owner){if(owner?.())records.push(['error',this.pdfDocument.id,d.message])}
  _initializePageLabels(){}
  _initializeMetadata(){}
  ${method}
 }
 const app=new App(),a=doc('A',111,8),b=doc('B',222,2);
 const history=d=>({page:d.page,zoom:'1.5',scrollLeft:'4',scrollTop:'60',rotation:d.id==='A'?90:0,sidebarView:0,scrollMode:0,spreadMode:0});
 const complete=d=>{d.download.resolve({length:d.len});d.first.resolve({});d.stored.resolve(history(d));d.pages.resolve();d.rendered.resolve({timestamp:d.id})};
 globalThis.state={app,a,b,records,history,complete};
 `,c);
 return c.state;
}
let pass=0;async function test(name,fn){await fn();pass++;console.log('PASS VIEW OWNER '+name)}
const viewRows=(r,id)=>r.records.filter(x=>x[0]==='view'&&x[1]===id),count=(r,key,id)=>r.records.filter(x=>x[0]===key&&x[1]===id).length;
async function pair(fn){for(const [z,fixed] of [[base,false],[candidate,true]])await fn(runtime(z,!fixed&&reverseOwner),fixed)}
(async()=>{
 await test('old download completion cannot overwrite replacement length or hide its loader or dispatch documentloaded',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.app.load(r.b);r.complete(r.b);await flush();r.a.download.resolve({length:r.a.len});r.a.first.resolve({});await flush();
  assert.equal(r.app._contentLength,fixed?222:111);assert.equal(count(r,'hide','B'),fixed?1:2);assert.equal(count(r,'documentloaded','B'),fixed?1:2)
 }));
 await test('old first page resolves after replacement; no old loader setup or initial view/history/event',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.app.load(r.b);r.complete(r.b);await flush();r.records.length=0;
  r.a.first.resolve({});r.a.stored.resolve(r.history(r.a));r.a.pages.resolve();await flush();
  assert.equal(count(r,'setWidth','B'),fixed?0:1);assert.equal(count(r,'history','B'),fixed?0:1);assert.equal(count(r,'documentinit','B'),fixed?0:1);assert.equal(viewRows(r,'B').length,fixed?0:2);
  if(!fixed)assert(viewRows(r,'B').every(x=>x[2].startsWith('page=8&')))
 }));
 await test('first page resolved while current, old stored history arrives only after replacement',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.a.first.resolve({});await flush();assert.equal(count(r,'setWidth','A'),1);
  r.app.load(r.b);r.complete(r.b);await flush();r.records.length=0;r.a.stored.resolve(r.history(r.a));r.a.pages.resolve();await flush();
  assert.equal(count(r,'history','B'),fixed?0:1);assert.equal(count(r,'documentinit','B'),fixed?0:1);assert.equal(viewRows(r,'B').length,fixed?0:2)
 }));
 await test('old delayed second initial view after pagesPromise cannot move replacement',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.a.first.resolve({});r.a.stored.resolve(r.history(r.a));await flush();assert.equal(viewRows(r,'A').length,1);
  r.app.load(r.b);r.complete(r.b);await flush();r.records.length=0;r.a.pages.resolve();await flush();
  assert.equal(viewRows(r,'B').length,fixed?0:1);assert.equal(count(r,'update','B'),fixed?0:1);if(!fixed)assert(viewRows(r,'B')[0][2].startsWith('page=8&'))
 }));
 await test('old page-load rejection cannot fallback/reset or update replacement viewer',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.a.first.resolve({});r.a.stored.resolve(r.history(r.a));await flush();
  r.app.load(r.b);r.complete(r.b);await flush();r.records.length=0;r.a.pages.reject(Error('old aborted'));await flush();
  assert.equal(viewRows(r,'B').length,fixed?0:1);assert.equal(count(r,'update','B'),fixed?0:1);if(!fixed)assert.equal(viewRows(r,'B')[0][2],null)
 }));
 await test('obsolete first render cannot launch old outline request or telemetry for replacement',()=>pair(async(r,fixed)=>{
  r.app.load(r.a);r.app.load(r.b);r.complete(r.b);await flush();r.records.length=0;r.a.rendered.resolve({timestamp:'A'});await flush();
  assert.equal(count(r,'telemetry','B'),fixed?0:1);assert.equal(count(r,'outline-request','A'),fixed?0:1);assert.equal(count(r,'outline-render','B'),0)
 }));
 await test('current document initial and second view, load events, outline and update stay exactly identical',async()=>{
  const a=runtime(base,reverseOwner),b=runtime(candidate);for(const r of [a,b]){r.app.load(r.a);r.complete(r.a);await flush();assert.equal(r.app._contentLength,111)}
  assert.equal(JSON.stringify(a.records),JSON.stringify(b.records));assert.equal(viewRows(b,'A').length,2);assert.equal(count(b,'documentloaded','A'),1);assert.equal(count(b,'documentinit','A'),1);assert.equal(count(b,'update','A'),1)
 });
 await test('current page-load rejection still resets fallback and reports error',async()=>{
  const a=runtime(base,reverseOwner),b=runtime(candidate);for(const r of [a,b]){r.app.load(r.a);r.a.first.resolve({});r.a.stored.resolve(r.history(r.a));await flush();r.a.pages.reject(Error('current failed'));await flush()}
  assert.equal(JSON.stringify(a.records),JSON.stringify(b.records));assert.equal(count(b,'error','A'),1);assert.equal(viewRows(b,'A').at(-1)[2],null);assert.equal(count(b,'update','A'),1)
 });
 console.log('VIEW OWNER TOTAL '+pass+' pass 0 fail')
})().catch(e=>{console.error(e);process.exitCode=1});
