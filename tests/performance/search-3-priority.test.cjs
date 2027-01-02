const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
function zipEntry(zip){return cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("web/viewer.mjs"))',zip],{encoding:'utf8',maxBuffer:16*1024*1024})}
function part(s,a,b){const x=s.indexOf(a),y=s.indexOf(b,x+a.length);assert(x>=0&&y>x,a);return s.slice(x,y)}
function load(zip){
 const s=zipEntry(zip),utils=part(s,';// ./web/pdf_find_utils.js',';// ./web/'),controller=part(s,';// ./web/pdf_find_controller.js',';// ./web/'),binary=part(s,'function binarySearchFirstItem(','function approximateFraction(')
 const errors=[];const c=vm.createContext({setTimeout,clearTimeout,queueMicrotask,console:{error:(...a)=>errors.push(a.map(String).join(' ')),warn:(...a)=>errors.push(a.map(String).join(' '))},Intl})
 vm.runInContext(`
 const internalOpt={};
 if(!Iterator.prototype.join)Iterator.prototype.join=function(sep){return Array.from(this).join(sep)};
 if(!Map.prototype.getOrInsertComputed)Map.prototype.getOrInsertComputed=function(k,f){if(!this.has(k))this.set(k,f(k));return this.get(k)};
 ${binary}
 ${utils}
 ${controller}
 globalThis.FindController=PDFFindController;
 `,c)
 return {FindController:c.FindController,errors}
}
const delay=ms=>new Promise(r=>setTimeout(r,ms)),turn=()=>new Promise(r=>setImmediate(r))
async function wait(fn,label,timeout=12000){const end=Date.now()+timeout;do{if(fn())return;await turn()}while(Date.now()<end);throw Error('timeout '+label)}
function deferred(){let resolve;const promise=new Promise(r=>resolve=r);return {promise,resolve}}
function fixture(runtime,values,start=1,hold=null){
 const mapping=values.map((_,i)=>i+1),calls=[],completed=[],events=[],listeners=new Map();let previous=mapping.slice()
 const mapper={get pagesNumber(){return mapping.length},getPageId:n=>mapping[n-1],getPrevPageNumber:n=>previous[n-1]};
 const doc={get numPages(){return mapping.length},pagesMapper:mapper,getPage:async n=>{
   const id=mapping[n-1];calls.push(id);assert(id, 'invalid page request '+n);
   return {pageNumber:n,getTextContent:async ()=>{if(hold)await hold(id,calls.length);completed.push(id);let value=values[id-1];return {items:Array.isArray(value)?value.map(str=>typeof str==='string'?{str,hasEOL:false}:str):[{str:value,hasEOL:false}]}}}
 }};
 const link={page:start,get pagesCount(){return mapping.length}},bus={on(n,fn){const arr=listeners.get(n)||[];arr.push(fn);listeners.set(n,arr)},dispatch(n,d){events.push({n,state:d?.state,count:d?.matchesCount?{...d.matchesCount}:null,page:fc?.selected?.pageIdx,match:fc?.selected?.matchIdx,done:completed.length,calls:calls.length});for(const f of listeners.get(n)||[])f(d)}}
 const fc=new runtime.FindController({linkService:link,eventBus:bus,delay:0});fc.setDocument(doc)
 const find=(query='needle',previous=false,extra={})=>bus.dispatch('find',{query,type:'again',findPrevious:previous,caseSensitive:false,matchDiacritics:false,entireWord:false,highlightAll:true,...extra})
 const searchDone=()=>fc.pageMatches.length>=mapping.length&&Array.from({length:mapping.length},(_,i)=>!!fc.pageMatches[i]).every(Boolean)&&fc._pendingFindMatches.size===0
 const snapshot=()=>({matches:JSON.parse(JSON.stringify(fc.pageMatches)),lengths:JSON.parse(JSON.stringify(fc.pageMatchesLength)),selected:[fc.selected.pageIdx,fc.selected.matchIdx],total:fc._matchesCountTotal,current:events.filter(x=>x.count).at(-1)?.count?.current})
 function rearrange(ids,prev,type='move'){mapping.splice(0,mapping.length,...ids);previous=prev;link.page=Math.min(mapping.length,Math.max(1,link.page));bus.dispatch('pagesedited',{type,pagesMapper:mapper})}
 return {fc,link,bus,doc,mapper,mapping,calls,completed,events,find,searchDone,snapshot,rearrange}
}
const [baseZip,candidateZip]=process.argv.slice(2);assert(baseZip&&candidateZip,'Usage: node tests/performance/search-3-priority.test.cjs baseline-site.zip candidate-site.zip')
let passed=0
async function test(name,fn){await fn();passed++;console.log('PASS SEARCH3 '+name)}
async function compare(values,page,query,previous=false,extra={}){
 const a=fixture(load(baseZip),values,page),b=fixture(load(candidateZip),values,page)
 a.find(query,previous,extra);b.find(query,previous,extra)
 await wait(()=>a.searchDone()&&b.searchDone(),'match parity')
 return {a,b}
}
;(async()=>{
 await test('1000-page current-page first match needs one completed page instead of 900, eventual full matching identical',async()=>{
  const values=Array.from({length:1000},(_,i)=>i===899?'needle needle':i===98||i===998?'needle':'other')
  const {a,b}=await compare(values,900,'needle')
  const first=x=>x.events.find(e=>e.n==='updatefindcontrolstate'&&e.page===899&&e.match===0)
  const aa=first(a),bb=first(b);assert(aa&&bb);assert.equal(aa.done,900);assert.equal(bb.done,1);assert.equal(a.calls[0],1);assert.equal(b.calls[0],900);assert.deepEqual(a.snapshot(),b.snapshot());console.log('FIRST RESULT',JSON.stringify({baselineCompletedPages:aa.done,candidateCompletedPages:bb.done,allMatches:b.snapshot().total}))
 })
 await test('backward extraction starts current then previous, selects last match on page, exact wrap/counts',async()=>{
  const values=['needle alpha','needle','other','needle needle','other','needle'];const {a,b}=await compare(values,4,'needle',true)
  assert.equal(b.calls[0],4);assert.equal(b.calls[1],3);assert.deepEqual(a.snapshot(),b.snapshot());assert.deepEqual(b.snapshot().selected,[3,1])
  for(let i=0;i<7;i++){a.find('needle',true);b.find('needle',true);await turn();assert.deepEqual(a.snapshot(),b.snapshot())}
 })
 await test('forward next wraps through multiple matches, exact current/total and indices',async()=>{
  const {a,b}=await compare(['needle','other','needle needle','needle','other'],3,'needle')
  for(let i=0;i<7;i++){a.find();b.find();await turn();assert.deepEqual(a.snapshot(),b.snapshot())}
 })
 await test('query options, diacritics/case, normalization, multi-word/no matches parity',async()=>{
  const values=['Café cafe CAFÉ cafè','a caféteria cafe','α needle needle',['broken-',{str:'word',hasEOL:true}],'alpha beta alpha'];
  for(const [query,opts] of [['cafe',{entireWord:true}],['Café',{caseSensitive:true,matchDiacritics:true}],['needle',{entireWord:true}],[['alpha','beta'],{}],['absent',{}]]){
   const {a,b}=await compare(values,4,query,false,opts);assert.deepEqual(a.snapshot(),b.snapshot())
  }
 })
 await test('pending page zero and find-bar close do not select/scroll hidden old match',async()=>{
  const run=async runtime=>{const gate=deferred(),f=fixture(runtime,['needle','other'],1,async id=>{if(id===1)await gate.promise});f.find();await wait(()=>f.fc._resumePageIdx===0,'initial pending0');f.bus.dispatch('findbarclose',{});await turn();gate.resolve();await wait(()=>f.searchDone(),'close settle');return {selected:f.snapshot().selected,highlight:f.fc.highlightMatches}}
  const a=await run(load(baseZip)),b=await run(load(candidateZip));assert.deepEqual(a.selected,[0,0]);assert.deepEqual(b.selected,[-1,-1]);assert.equal(b.highlight,false)
 })
 await test('stale search promise from replaced document cannot create a false match or delete current pending index',async()=>{
  const run=async runtime=>{const old=deferred(),fresh=deferred(),f=fixture(runtime,['needle'],1,async()=>old.promise);f.find('needle');await wait(()=>f.fc._resumePageIdx===0,'old pending');f.fc.setDocument(null);f.fc.setDocument({numPages:1,pagesMapper:{getPageId:n=>n},getPage:async()=>({pageNumber:1,getTextContent:async()=>{await fresh.promise;return {items:[{str:'real contents'}]}}})});f.find('undefined');await wait(()=>f.fc._resumePageIdx===0,'new pending');old.resolve();await turn();await turn();const interim=f.snapshot().selected;fresh.resolve();await wait(()=>f.searchDone(),'replacement settled');return {interim,total:f.snapshot().total,selected:f.snapshot().selected}}
  const a=await run(load(baseZip)),b=await run(load(candidateZip));console.log('STALE DOC',JSON.stringify({baseline:a,candidate:b}));assert.deepEqual(b.interim,[-1,-1]);assert.equal(b.total,0);assert.deepEqual(b.selected,[-1,-1])
 })
 await test('page reorder during delayed extraction cannot assign wrong text by obsolete index',async()=>{
  const run=async runtime=>{const gate=deferred();let first=true;const f=fixture(runtime,['alpha','needle','needle needle'],1,async id=>{if(id===1&&first){first=false;await gate.promise}});f.find();await wait(()=>f.fc._resumePageIdx===0,'old mapping pending');f.rearrange([2,1,3],[2,1,3],'move');await delay(10);gate.resolve();await wait(()=>f.searchDone(),'reordered search');return {snap:f.snapshot(),calls:f.calls}}
  const a=await run(load(baseZip)),b=await run(load(candidateZip));console.log('REORDER',JSON.stringify({baseline:a,candidate:b}));assert.deepEqual(b.snap.matches,[[0],[],[0,7]]);assert.equal(b.snap.total,3);assert.deepEqual(b.snap.selected,[0,0]);assert.notDeepEqual(a.snap.matches,b.snap.matches)
 })
 await test('completed original-page cache reuses text across copy/paste/move/delete/undo without re-extraction',async()=>{
  const f=fixture(load(candidateZip),['needle','other','needle needle'],3);f.find();await wait(()=>f.searchDone(),'first index');assert.equal(f.calls.length,3)
  f.bus.dispatch('pagesedited',{type:'copy',pageNumbers:[3],pagesMapper:f.mapper});f.rearrange([1,2,3,3],[1,2,3,-3],'paste');await wait(()=>f.searchDone(),'paste');assert.deepEqual(f.snapshot().matches,[[0],[],[0,7],[0,7]]);assert.equal(f.snapshot().total,5);assert.equal(f.calls.length,3)
  f.rearrange([3,1,2,3],[3,1,2,4],'move');await wait(()=>f.searchDone(),'move');assert.deepEqual(f.snapshot().matches,[[0,7],[0],[],[0,7]]);assert.equal(f.calls.length,3)
  f.rearrange([3,2,3],[1,3,4],'delete');await wait(()=>f.searchDone(),'delete');assert.equal(f.snapshot().total,4);assert.equal(f.calls.length,3)
  f.rearrange([3,1,2,3],[1,2,3,4],'cancelDelete');await wait(()=>f.searchDone(),'undo');assert.equal(f.snapshot().total,5);assert.equal(f.calls.length,3)
 })
 await test('new search jump during indexing prioritizes requested high page after at most one in-flight page',async()=>{
  const gate=deferred(),f=fixture(load(candidateZip),Array.from({length:100},(_,i)=>i===89?'jump':'other'),1,async id=>{if(id===1)await gate.promise});
  f.find('absent');await wait(()=>f.fc._resumePageIdx===0,'first pending');
  f.link.page=90;f.find('jump');await wait(()=>f.fc._resumePageIdx===89,'new pending');gate.resolve();await wait(()=>f.fc.selected.pageIdx===89,'jump first result');assert.deepEqual(f.calls.slice(0,2),[1,90]);await wait(()=>f.searchDone(),'jump complete');assert.equal(f.snapshot().total,1)
 })
 await test('wrong logical proxy fails closed without poisoning normalized physical cache; structural retry recovers',async()=>{
  const runtime=load(candidateZip),f=fixture(runtime,['needle','other'],1),get=f.doc.getPage;let wrong=true,readWrong=0;
  f.doc.getPage=async n=>n===1&&wrong?{pageNumber:2,getTextContent:async()=>{readWrong++;return {items:[{str:'WRONG needle'}]}}}:get(n);
  f.find();await wait(()=>f.searchDone(),'invalid proxy settles fail closed');assert.equal(f.snapshot().total,0);assert.equal(readWrong,0);assert(runtime.errors.some(x=>x.includes('Search page mapping changed')));
  wrong=false;f.rearrange([1,2],[1,2],'move');await wait(()=>f.searchDone(),'mapping retry');assert.equal(f.snapshot().total,1);assert.deepEqual(f.snapshot().matches,[[0],[]]);
 })
 console.log('SEARCH3 TOTAL '+passed+' pass 0 fail')
})().catch(e=>{console.error(e);process.exitCode=1})
