// Real bundled PDF.js parser/worker plus actual extracted PDFFindController.
// DOM/UI independent. Native WebView2 highlight/navigation benchmark remains
// separate. Baseline and candidate share identical deterministic PDF bytes.
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFile,mkdtemp,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {pathToFileURL,fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
import {performance} from 'node:perf_hooks';
const [baseline,candidate,baselineMode]=process.argv.slice(2);assert(baseline&&candidate);
const transportFixedBaseline=baselineMode==='--transport-fixed-baseline';
if(!globalThis.DOMMatrix)globalThis.DOMMatrix=class{};
if(!Uint8Array.prototype.toHex)Uint8Array.prototype.toHex=function(){return Buffer.from(this).toString('hex')};
if(!Math.sumPrecise)Math.sumPrecise=values=>Array.from(values).reduce((sum,n)=>sum+n,0);
if(!Map.prototype.getOrInsertComputed)Map.prototype.getOrInsertComputed=function(k,f){if(!this.has(k))this.set(k,f(k));return this.get(k)};
function part(s,a,b){const x=s.indexOf(a),y=s.indexOf(b,x+a.length);assert(x>=0&&y>x,a);return s.slice(x,y)}
const turn=()=>new Promise(r=>setImmediate(r));
async function wait(fn,name,limit=30000){const end=performance.now()+limit;do{if(fn())return;await turn()}while(performance.now()<end);throw Error('Timeout '+name)}
async function runtime(zip,dir){
 execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;z=zipfile.ZipFile(sys.argv[1]);[z.extract(x,sys.argv[2]) for x in z.namelist() if x.startswith(("build/","web/standard_fonts/","web/cmaps/")) or x=="web/viewer.mjs"]',path.resolve(zip),dir]);
 const m=await import(pathToFileURL(path.join(dir,'build/pdf.mjs')).href);
 m.GlobalWorkerOptions.workerSrc=pathToFileURL(path.join(dir,'build/pdf.worker.mjs')).href;
 const s=await readFile(path.join(dir,'web/viewer.mjs'),'utf8'),errors=[];
 const c=vm.createContext({setTimeout,clearTimeout,queueMicrotask,console:{error:(...a)=>errors.push(a.map(String).join(' ')),warn:(...a)=>errors.push(a.map(String).join(' '))},Intl});
 vm.runInContext(`
 const internalOpt={};if(!Iterator.prototype.join)Iterator.prototype.join=function(sep){return Array.from(this).join(sep)};
 if(!Map.prototype.getOrInsertComputed)Map.prototype.getOrInsertComputed=function(k,f){if(!this.has(k))this.set(k,f(k));return this.get(k)};
 ${part(s,'function binarySearchFirstItem(','function approximateFraction(')}
 ${part(s,';// ./web/pdf_find_utils.js',';// ./web/')}
 ${part(s,';// ./web/pdf_find_controller.js',';// ./web/')}
 globalThis.FindController=PDFFindController;`,c);
 return {m,FindController:c.FindController,errors,dir};
}
async function withDoc(r,data,f){const task=r.m.getDocument({data:new Uint8Array(data),disableFontFace:true,standardFontDataUrl:path.join(r.dir,'web','standard_fonts').split(path.sep).join('/')+'/',cMapUrl:path.join(r.dir,'web','cmaps').split(path.sep).join('/')+'/',cMapPacked:true});try{return await f(await task.promise)}finally{await task.destroy()}}
function controller(r,doc,start){
 const events=[],listeners=new Map(),completed=[],calls=[],pages=new Map();const originalGet=doc.getPage.bind(doc);let started=performance.now();
 let linkDoc=doc;const link={page:start,get pagesCount(){return linkDoc?.pagesMapper.pagesNumber??0},isPageVisible:()=>true,isPageCached:()=>true};
 const bus={on(n,f){const a=listeners.get(n)||[];a.push(f);listeners.set(n,a)},dispatch(n,d){events.push({n,state:d?.state,count:d?.matchesCount?{...d.matchesCount}:null,page:fc?.selected.pageIdx,match:fc?.selected.matchIdx,done:completed.length,elapsed:performance.now()-started});for(const f of listeners.get(n)||[])f(d)}};
 const fc=new r.FindController({linkService:link,eventBus:bus,delay:0});fc.setDocument(doc);
 // Preserve real page proxy and worker text operations; just count requests,
 // completed text reads, and selected page notifications.
 doc.getPage=async n=>{calls.push(n);const p=await originalGet(n);if(!pages.has(p)){const get=p.getTextContent.bind(p);pages.set(p,get);p.getTextContent=async options=>{const text=await get(options);if(options?.disableNormalization)completed.push(p.pageNumber);return text}}return p};
 const find=(query='NeedleAlpha',previous=false)=>bus.dispatch('find',{query,type:'again',findPrevious:previous,caseSensitive:false,matchDiacritics:false,entireWord:true,highlightAll:true});
 const indexed=()=>fc.pageMatches.length===link.pagesCount&&Array.from({length:link.pagesCount},(_,i)=>Array.isArray(fc.pageMatches[i])).every(Boolean)&&fc._pendingFindMatches.size===0;
 const selected=(n,m)=>fc.selected.pageIdx===n-1&&fc.selected.matchIdx===m;
 const snapshot=()=>({matches:JSON.parse(JSON.stringify(fc.pageMatches)),lengths:JSON.parse(JSON.stringify(fc.pageMatchesLength)),selected:[fc.selected.pageIdx,fc.selected.matchIdx],total:fc._matchesCountTotal});
 const setDocument=d=>{linkDoc=d;fc.setDocument(d)};
 return {fc,bus,link,find,indexed,selected,snapshot,events,completed,calls,pages,originalGet,setDocument};
}
const tmp=await mkdtemp(path.join(tmpdir(),'feder-search-worker-'));
try{
 execFileSync(process.execPath,[fileURLToPath(new URL('./make-search-1000.cjs',import.meta.url))],{cwd:tmp});
 const data=await readFile(path.join(tmp,'search-1000.pdf'));
 const a=await runtime(baseline,path.join(tmp,'baseline')),b=await runtime(candidate,path.join(tmp,'candidate'));
 const run=async r=>withDoc(r,data,async doc=>{
  const f=controller(r,doc,900);f.find();await wait(()=>f.selected(900,0),'current-page first match');const first=f.events.find(x=>x.n==='updatefindcontrolstate'&&x.page===899&&x.match===0);assert(first);
  await wait(f.indexed,'full index');const initial=f.snapshot();assert.equal(initial.total,4);assert.equal(f.completed.length,1000);
  for(const [page,idx,prev] of [[900,1,false],[999,0,false],[100,0,false],[999,0,true],[900,1,true],[900,0,true]]){f.find('NeedleAlpha',prev);await wait(()=>f.selected(page,idx),'next/prev wrap '+page+'/'+idx)}
  f.find('AbsentFederSynthetic');await wait(()=>f.indexed()&&f.snapshot().total===0,'no matches');assert.equal(f.completed.length,1000);assert.equal(r.errors.length,0);
  return {first,initial,requests:f.calls.length,finished:f.completed.length}
 });
 const aa=await run(a),bb=await run(b);
 assert.equal(aa.first.done,900);assert.equal(bb.first.done,1);assert.deepEqual(aa.initial,bb.initial);
 console.log('REAL SEARCH WORKER 1000 first completed',aa.first.done,'->',bb.first.done,'elapsed indicative only',aa.first.elapsed.toFixed(1),'->',bb.first.elapsed.toFixed(1),'ms; identical 4 matches and wrap');
 // Real structural cache bug: the loaded original page900 moves to page1.
 // The old logical900 must now be original physical899, never the moved proxy.
 const reorder=async r=>withDoc(r,data,async doc=>{
  const loaded=await doc.getPage(900),m=doc.pagesMapper;
  m.movePages(new Set([900]),[900],0);loaded.pageNumber=1;
  const f=controller(r,doc,900);f.find('Synthetic search page 899');await wait(f.indexed,'cold reordered index');
  return {total:f.snapshot().total,selected:f.snapshot().selected,page900:f.snapshot().matches[899],matches:f.snapshot().matches.flat().length};
 });
 const ar=await reorder(a),br=await reorder(b);
 assert.equal(ar.total,transportFixedBaseline?1:0,JSON.stringify(ar));if(transportFixedBaseline)assert.deepEqual(ar.selected,[899,0]);assert.equal(br.total,1,JSON.stringify(br));assert.deepEqual(br.selected,[899,0]);assert.equal(br.page900.length,1);
 console.log('REAL SEARCH WORKER cold reorder baseline',JSON.stringify(ar),'candidate',JSON.stringify(br));
 // Pending physical page900 text from the old index may arrive after move.
 // Hold the actual worker response (not generated text) across the edit, then
 // verify new matches and the immutable text cache through paste/delete/undo.
 await withDoc(b,data,async doc=>{
  const originalGet=doc.getPage.bind(doc);let loaded=null,release,oldReturned=false;
  const gate=new Promise(r=>release=r);
  doc.getPage=async n=>{
   const page=await originalGet(n);
   if(n===900&&!loaded){loaded=page;const realText=page.getTextContent.bind(page);let once=true;
    page.getTextContent=async options=>{
     const result=await realText(options);
     if(once&&options?.disableNormalization){once=false;oldReturned=true;await gate}
     return result;
    }
   }
   return page;
  };
  const f=controller(b,doc,900),m=doc.pagesMapper;f.find();
  try{
   await wait(()=>oldReturned&&f.fc._resumePageIdx===899,'old physical900 worker response held');
   m.movePages(new Set([900]),[900],0);loaded.pageNumber=1;
   f.link.page=900;f.bus.dispatch('pagesedited',{type:'move',pagesMapper:m});
   await wait(()=>f.selected(999,0),'new mapping search selects next actual match');
   assert.equal(f.snapshot().matches[899]?.length,0);
   release();await wait(()=>f.indexed()&&f.completed.length===1001,'new generation complete and obsolete worker settled');
   assert.equal(f.snapshot().total,4);assert.equal(f.snapshot().matches[0].length,2);assert.equal(f.snapshot().matches[100].length,1);assert.equal(f.snapshot().matches[998].length,1);assert.equal(f.snapshot().matches[899].length,0);
   const completed=f.completed.length;
   const before=await Promise.all(Array.from({length:m.pagesNumber},(_,i)=>doc.getPage(i+1)));
   const applyCurrent=old=>{const current=[];for(let n=1;n<=m.pagesNumber;n++){const prev=m.getPrevPageNumber(n);let page;if(prev<0)page=old[-prev-1].clone(n-1);else{page=old[prev-1];page.pageNumber=n}current.push(page)}return current};
   m.copyPages(Uint32Array.of(1));f.bus.dispatch('pagesedited',{type:'copy',pagesMapper:m});
   m.pastePages(0);const pasted=applyCurrent(before);f.bus.dispatch('pagesedited',{type:'paste',pagesMapper:m});
   await wait(f.indexed,'pasted mapping indexed');assert.equal(f.snapshot().matches.length,1001);assert.equal(f.snapshot().total,6);assert.equal(f.snapshot().matches[0].length,2);assert.equal(f.snapshot().matches[1].length,2);assert.equal(f.completed.length,completed);
   m.deletePages([1]);applyCurrent(pasted);f.bus.dispatch('pagesedited',{type:'delete',pagesMapper:m});
   await wait(f.indexed,'deleted mapping indexed');assert.equal(f.snapshot().matches.length,1000);assert.equal(f.snapshot().total,4);assert.equal(f.completed.length,completed);
   m.cancelDelete();for(let i=0;i<pasted.length;i++)pasted[i].pageNumber=i+1;f.bus.dispatch('pagesedited',{type:'cancelDelete',pagesMapper:m});
   await wait(f.indexed,'undo mapping indexed');assert.equal(f.snapshot().matches.length,1001);assert.equal(f.snapshot().total,6);assert.equal(f.completed.length,completed);assert.equal(b.errors.length,0);
   console.log('REAL SEARCH WORKER held old physical900 response ignored; new page999 selected; paste/delete/undo matches 4->6->4->6, no extra text retrieval',completed);
   // Actually serialize the structural mapping with the production worker and
   // reopen its bytes in a new PDFDocumentProxy. Numeric physical IDs are now
   // different, so normalized text MUST be re-indexed rather than reused.
   const mapping=m.getPageMappingForSaving(),saved=await doc.extractPages(mapping.pageInfos,mapping.copyLevels);
   assert(saved instanceof Uint8Array&&saved.byteLength>0);
   await withDoc(b,saved,async reopened=>{
    assert.equal(reopened.numPages,1001);let reads=0;const get=reopened.getPage.bind(reopened),wrapped=new Set();
    reopened.getPage=async n=>{const p=await get(n);if(!wrapped.has(p)){wrapped.add(p);const text=p.getTextContent.bind(p);p.getTextContent=async options=>{const result=await text(options);if(options?.disableNormalization)reads++;return result}}return p};
    f.setDocument(null);f.setDocument(reopened);f.link.page=1;f.find();
    await wait(()=>f.indexed()&&reads===1001,'saved/reopened document fully re-indexed');
    assert.equal(f.snapshot().total,6);assert.equal(f.snapshot().matches[0].length,2);assert.equal(f.snapshot().matches[1].length,2);assert.equal(f.snapshot().matches[101].length,1);assert.equal(f.snapshot().matches[999].length,1);assert.deepEqual(f.snapshot().selected,[0,0]);assert.equal(b.errors.length,0);
    console.log('REAL SEARCH WORKER actual structural saved bytes reopened',saved.byteLength,'bytes, 1001 fresh page reads, same6 matches with new physical IDs');
   });

  }finally{release()}
 });
 // A replacement PDF with the same page counts/physical ID positions must
 // not inherit old normalized text or queued matches, even if an actual old
 // getTextContent worker response is delivered after the controller reset.
 const freshData=Buffer.from(data.toString('latin1').replaceAll('NeedleAlpha','FreshSearch'),'latin1');
 assert.equal(freshData.length,data.length);
 await withDoc(b,data,async old=>withDoc(b,freshData,async fresh=>{
  const original=old.getPage.bind(old);let oldReturned=false,release,once=true;
  const pending=new Promise(r=>release=r);old.getPage=async n=>{const p=await original(n);if(n===900&&once){once=false;const text=p.getTextContent.bind(p);p.getTextContent=async options=>{const result=await text(options);oldReturned=true;await pending;return result}}return p};
  const f=controller(b,old,900),get=fresh.getPage.bind(fresh),wrapped=new Set();let freshReads=0;
  fresh.getPage=async n=>{const p=await get(n);if(!wrapped.has(p)){wrapped.add(p);const text=p.getTextContent.bind(p);p.getTextContent=async options=>{const result=await text(options);if(options?.disableNormalization)freshReads++;return result}}return p};
  try{
   f.find();await wait(()=>oldReturned&&f.fc._resumePageIdx===899,'old worker text held before replacement');
   f.setDocument(null);f.setDocument(fresh);f.find('NeedleAlpha');release();
   await wait(()=>f.indexed()&&freshReads===1000,'new physical pages indexed despite old delayed response');
   assert.equal(f.snapshot().total,0);assert.deepEqual(f.snapshot().selected,[-1,-1]);assert(!f.events.some(e=>e.n==='updatefindcontrolstate'&&e.page===899&&e.match===0));
   f.find('FreshSearch');await wait(()=>f.indexed()&&f.snapshot().total===4,'fresh text found');
   assert.deepEqual(f.snapshot().selected,[899,0]);assert.equal(f.snapshot().matches[99].length,1);assert.equal(f.snapshot().matches[899].length,2);assert.equal(f.snapshot().matches[998].length,1);assert.equal(freshReads,1000);assert.equal(b.errors.length,0);
   console.log('REAL SEARCH WORKER different replacement PDF identical numeric IDs: old delayed token zero matches, fresh4, 1000 fresh reads');
  }finally{release()}
 }));
 console.log('SEARCH REAL WORKER TOTAL 4 scenario groups verified; UI and native timing separate');
}finally{await rm(tmp,{recursive:true,force:true})}
