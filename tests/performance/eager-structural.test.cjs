const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process');
const [base,candidate,mode]=process.argv.slice(2);assert(base&&candidate);
const reverseEager=mode==='--reverse-eager';if(reverseEager)assert.equal(require('node:path').resolve(base),require('node:path').resolve(candidate),'reverse only the exact candidate');
const turn=()=>new Promise(r=>setImmediate(r));
async function flush(){for(let i=0;i<4;i++)await turn()}
function runtime(zip,count,reverse=false){
 let s=cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("web/viewer.mjs"))',zip],{encoding:'utf8',maxBuffer:16*1024*1024});
 if(reverse){for(const p of require('../../eager-structural-patch.json').slice().reverse()){assert.equal(s.split(p.new).length,2,'unique reverse eager anchor');s=s.replace(p.new,p.old)}}
 const main=s.slice(s.indexOf('class PDFViewer {')),marker=main.includes('        // Initial geometry hydration follows')?'        // Initial geometry hydration follows':'        let getPagesLeft = pagesCount - 1;';
 const a=main.indexOf(marker),b=main.indexOf('      });\n      eventBus.dispatch("pagesinit"',a);assert(a>=0&&b>a);
 const loop=main.slice(a,b);
 const c=vm.createContext({console:{error:(...a)=>state.errors.push(a.map(String).join(' '))},AbortController});
 let state;
 vm.runInContext(`
 const PagesCountLimit={PAUSE_EAGER_PAGE_INIT:250};
 const requests=[],errors=[],resolutions=[];let mapper=Array.from({length:${count}},(_,i)=>i+1);
 const doc={getPage(n){
  if(n<1||n>mapper.length){requests.push({n,physical:null,invalid:true});return Promise.reject(Error('Invalid page request.'))}
  const physical=mapper[n-1];let resolve,reject;const promise=new Promise((r,j)=>{resolve=r;reject=j});requests.push({n,physical,resolve,reject,settled:false});return promise;
 }};
 const view=(physical,pdfPage=null)=>({physical,pdfPage,setPdfPage(page){this.pdfPage=page}});
 class Model{
  constructor(){this.pdfDocument=doc;this._pages=mapper.map((p,i)=>view(p,i===0?{physical:p,pageNumber:1}:null));this._pagesCapability={resolve:()=>resolutions.push('current')};this.ac=new AbortController()}
  async eager(){const pagesCount=${count},pdfDocument=this.pdfDocument,signal=this.ac.signal; ${loop}}
  shrink(keep){const byID=new Map(this._pages.map(p=>[p.physical,p]));mapper=keep.slice();this._pages=keep.map(id=>byID.get(id));}
  restore(views){mapper=views.map(p=>p.physical);this._pages=views}
  replace(){this.ac.abort();this.pdfDocument={};this._pages=[view(9999)];this._pagesCapability={resolve:()=>resolutions.push('new')}}
 }
 const model=new Model();
 function settleAll(rejectOne=null){for(const q of requests)if(q.resolve&&!q.settled){q.settled=true;if(q.n===rejectOne)q.reject(Error('worker error for '+q.n));else q.resolve({physical:q.physical,pageNumber:q.n})}}
 globalThis.obj={model,doc,requests,errors,resolutions,settleAll};
 `,c);
 state=c.obj;return state
}
async function finish(r,p){let done=false;p.then(()=>done=true);for(let i=0;i<20&&!done;i++){r.settleAll();await flush()}assert(done,'eager loop settled');await p;r.settleAll();await flush()}
let pass=0;async function test(name,fn){await fn();pass++;console.log('PASS EAGER '+name)}
(async()=>{
 await test('structural shrink after first 250-page barrier: baseline requests removed positions and misses all retained geometry; candidate loads only current missing views',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){
   const r=runtime(z,600,!fixed&&reverseEager),p=r.model.eager();assert.equal(r.requests.length,249);
   r.model.shrink(Array.from({length:151},(_,i)=>450+i));r.settleAll();await flush();
   await finish(r,p);
   const invalid=r.requests.filter(x=>x.invalid).length,missing=r.model._pages.filter(x=>!x.pdfPage||x.pdfPage.physical!==x.physical).length;
   console.log(fixed?'CANDIDATE':'BASELINE',JSON.stringify({invalid,missing,errors:r.errors.length,requests:r.requests.length}));
   if(fixed){assert.equal(invalid,0);assert.equal(missing,0);assert.equal(r.errors.length,0);assert.equal(r.requests.length,400)}
   else{assert.equal(invalid,350);assert.equal(missing,151);assert.equal(r.errors.length,350)}
   assert.deepEqual(Array.from(r.resolutions),['current'])
  }
 });
 await test('same-count move after all initial requests issued: old pending results cannot hydrate moved view; candidate restarts only missing geometry',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){
   const r=runtime(z,3,!fixed&&reverseEager),p=r.model.eager();r.model.shrink([1,3,2]);r.settleAll();await flush();await finish(r,p);
   assert.equal(r.model._pages.filter(x=>!x.pdfPage||x.pdfPage.physical!==x.physical).length,fixed?0:2);
   assert.equal(r.requests.length,fixed?4:2);assert.equal(r.errors.length,0);assert.deepEqual(Array.from(r.resolutions),['current'])
  }
 });
 await test('delete then undo restores same array object; a callback skipped during intervening view still hydrates restored cold slot',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){
   const r=runtime(z,3,!fixed&&reverseEager),old=r.model._pages,p=r.model.eager();r.model.shrink([1,3]);
   const q=r.requests.find(x=>x.n===2);q.settled=true;q.resolve({physical:2,pageNumber:2});await flush();
   assert.equal(old[1].pdfPage,null);r.model.restore(old);assert.equal(r.model._pages,old);
   r.settleAll();await flush();await finish(r,p);
   assert.equal(old[1].pdfPage?.physical??null,fixed?2:null);assert.equal(r.requests.length,fixed?3:2);assert.equal(r.errors.length,0);assert.deepEqual(Array.from(r.resolutions),['current'])
  }
 });
 await test('obsolete rejected page no longer current is not a genuine viewer error; actual surviving view rejection is still logged',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){
   const r=runtime(z,3,!fixed&&reverseEager),p=r.model.eager();r.model.shrink([1,3]);r.settleAll(2);await flush();await finish(r,p);assert.equal(r.errors.length,fixed?0:1);
   const q=runtime(z,3,!fixed&&reverseEager),work=q.model.eager();q.settleAll(2);await flush();await finish(q,work);assert.equal(q.errors.length,1);assert(q.errors[0].includes('worker error for 2'));assert.deepEqual(Array.from(q.resolutions),['current'])
  }
 });
 await test('full stable eager geometry same pages, same original worker batching, every valid view hydrated',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){const r=runtime(z,600,!fixed&&reverseEager),p=r.model.eager();assert.equal(r.requests.length,249);await finish(r,p);assert.equal(r.requests.length,599);assert.equal(r.model._pages.filter(x=>!x.pdfPage||x.pdfPage.physical!==x.physical).length,0);assert.equal(r.errors.length,0);assert.deepEqual(Array.from(r.resolutions),['current'])}
 });
 await test('document replacement aborts old eager sweep without touching new views or resolving new capability',async()=>{
  for(const [z,fixed] of [[base,false],[candidate,true]]){const r=runtime(z,600,!fixed&&reverseEager),p=r.model.eager();assert.equal(r.requests.length,249);r.model.replace();r.settleAll();await finish(r,p);assert.equal(r.requests.length,249);assert.equal(r.model._pages[0].pdfPage,null);assert.equal(r.resolutions.length,0);assert.equal(r.errors.length,0)}
 });
 console.log('EAGER STRUCTURAL TOTAL '+pass+' pass 0 fail')
})().catch(e=>{console.error(e);process.exitCode=1});
