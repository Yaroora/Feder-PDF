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
 const link={page:start,get pagesCount(){return doc.numPages},isPageVisible:()=>true,isPageCached:()=>true};
 const bus={on(n,f){const a=listeners.get(n)||[];a.push(f);listeners.set(n,a)},dispatch(n,d){events.push({n,state:d?.state,count:d?.matchesCount?{...d.matchesCount}:null,page:fc?.selected.pageIdx,match:fc?.selected.matchIdx,done:completed.length,elapsed:performance.now()-started});for(const f of listeners.get(n)||[])f(d)}};
 const fc=new r.FindController({linkService:link,eventBus:bus,delay:0});fc.setDocument(doc);
 // Preserve real page proxy and worker text operations; just count requests,
 // completed text reads, and selected page notifications.
 doc.getPage=async n=>{calls.push(n);const p=await originalGet(n);if(!pages.has(p)){const get=p.getTextContent.bind(p);pages.set(p,get);p.getTextContent=async options=>{const text=await get(options);if(options?.disableNormalization)completed.push(p.pageNumber);return text}}return p};
 const find=(query='NeedleAlpha',previous=false)=>bus.dispatch('find',{query,type:'again',findPrevious:previous,caseSensitive:false,matchDiacritics:false,entireWord:true,highlightAll:true});
 const indexed=()=>fc.pageMatches.length===doc.numPages&&Array.from({length:doc.numPages},(_,i)=>Array.isArray(fc.pageMatches[i])).every(Boolean)&&fc._pendingFindMatches.size===0;
 const selected=(n,m)=>fc.selected.pageIdx===n-1&&fc.selected.matchIdx===m;
 const snapshot=()=>({matches:JSON.parse(JSON.stringify(fc.pageMatches)),lengths:JSON.parse(JSON.stringify(fc.pageMatchesLength)),selected:[fc.selected.pageIdx,fc.selected.matchIdx],total:fc._matchesCountTotal});
 return {fc,bus,link,find,indexed,selected,snapshot,events,completed,calls,pages,originalGet};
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
   const before=await Promise.all(Array.from({length:doc.numPages},(_,i)=>doc.getPage(i+1)));
   const applyCurrent=old=>{const current=[];for(let n=1;n<=m.pagesNumber;n++){const prev=m.getPrevPageNumber(n);let page;if(prev<0)page=old[-prev-1].clone(n-1);else{page=old[prev-1];page.pageNumber=n}current.push(page)}return current};
   m.copyPages(Uint32Array.of(1));f.bus.dispatch('pagesedited',{type:'copy',pagesMapper:m});
   m.pastePages(0);const pasted=applyCurrent(before);f.bus.dispatch('pagesedited',{type:'paste',pagesMapper:m});
   await wait(f.indexed,'pasted mapping indexed');assert.equal(f.snapshot().total,6);assert.equal(f.snapshot().matches[0].length,2);assert.equal(f.snapshot().matches[1].length,2);assert.equal(f.completed.length,completed);
   m.deletePages([1]);applyCurrent(pasted);f.bus.dispatch('pagesedited',{type:'delete',pagesMapper:m});
   await wait(f.indexed,'deleted mapping indexed');assert.equal(f.snapshot().total,4);assert.equal(f.completed.length,completed);
   m.cancelDelete();for(let i=0;i<pasted.length;i++)pasted[i].pageNumber=i+1;f.bus.dispatch('pagesedited',{type:'cancelDelete',pagesMapper:m});
   await wait(f.indexed,'undo mapping indexed');assert.equal(f.snapshot().total,6);assert.equal(f.completed.length,completed);assert.equal(b.errors.length,0);
   console.log('REAL SEARCH WORKER held old physical900 response ignored; new page999 selected; paste/delete/undo matches 4->6->4->6, no extra text retrieval',completed);
  }finally{release()}
 });
 console.log('SEARCH REAL WORKER TOTAL 3 scenario groups verified; UI and native timing separate');
}finally{await rm(tmp,{recursive:true,force:true})}
