const assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process');
const [baseline,candidate]=process.argv.slice(2);assert(baseline&&candidate,'usage: node test baseline.zip candidate.zip');
function load(zip){
 const s=cp.execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("build/pdf.mjs"))',zip],{encoding:'utf8',maxBuffer:16*1024*1024});
 const extractClass=name=>{const a=s.indexOf('class '+name+' {'),b=s.indexOf('\n}',a);assert(a>=0&&b>a);return s.slice(a,b+2)};
 const transportStart=s.indexOf('class WorkerTransport {');assert(transportStart>=0);
 const extractMethod=(name,end)=>{const a=s.indexOf(name,transportStart),b=s.indexOf(end,a);assert(a>=0&&b>a);return s.slice(a,b)};
 const c=vm.createContext({setTimeout,console});
 vm.runInContext(`
 const MathClamp=(n,lo,hi)=>Math.max(lo,Math.min(n,hi));
 class PDFObjects{}
 class PageViewport{constructor({viewBox}){this.width=viewBox[2];this.height=viewBox[3]}}
 ${extractClass('PagesMapper')}
 ${extractClass('PDFPageProxy')}
 class Transport{
  #pageCache=new Map();#pagePromises=new Map();#pageRefCache=new Map();_params={pdfBug:false};commonObjs={};destroyed=false;
  constructor(){this.pagesMapper=new PagesMapper();this.pagesMapper.pagesNumber=3;this.requests=[];this.textRequests=[];
   this.messageHandler={sendWithPromise:(n,{pageIndex})=>new Promise((resolve,reject)=>this.requests.push({pageIndex,resolve,reject})),sendWithStream:(name,data)=>{this.textRequests.push(data);return data.pageId}};
  }
  resolve(index){const r=this.requests[index],id=r.pageIndex;r.resolve({rotate:0,userUnit:1,view:[0,0,[200,330,410][id],[300,220,290][id]],refStr:String(id),ref:{num:id+1}})}
  ${extractMethod('  updatePage(page) {','  #cacheSimpleMethod(')}
  ${extractMethod('  getPage(pageNumber) {','  async getPageIndex(')}
 }
 globalThis.t=new Transport();`,c);
 return c.t;
}
async function hydrate(t,n){let j=t.requests.length,p=t.getPage(n);if(t.requests.length>j)t.resolve(j);return p}
const move=t=>t.pagesMapper.movePages(new Set([1]),[1],2);
let pass=0;
async function test(name,fn){await fn();pass++;console.log('PASS TRANSPORT '+name)}
(async()=>{
 await test('baseline cold destination returns moved proxy and wrong text/viewport; candidate correct physical B',async()=>{
  for(const [zip,fixed] of [[baseline,false],[candidate,true]]){
   const t=load(zip),a=await hydrate(t,1);move(t);a.pageNumber=2;const b=await hydrate(t,1);
   assert.equal(b===a,!fixed);assert.equal(b.pageNumber,fixed?1:2);assert.equal(b.streamTextContent(),fixed?1:0);assert.equal(b.getViewport({scale:1}).width,fixed?330:200);assert.equal(await t.getPage(2),a);assert.equal(t.requests.length,fixed?2:1);
  }
 });
 await test('same logical and physical pending request is deduplicated; old completion cannot replace new owner',async()=>{
  const t=load(candidate),old=t.getPage(1);assert.equal(t.getPage(1),old);move(t);
  const next=t.getPage(1);assert.notEqual(next,old);assert.equal(t.requests.length,2);assert.equal(t.requests[1].pageIndex,1);t.resolve(1);const b=await next;t.resolve(0);const stale=await old;assert.notEqual(stale,b);assert.equal(await t.getPage(1),b);assert.equal(b.ref.num,2);assert.equal(b.streamTextContent(),1);
 });
 await test('copy/paste keeps distinct logical proxies even when physical IDs equal, stale alias not reused',async()=>{
  for(const [zip,fixed] of [[baseline,false],[candidate,true]]){
   const t=load(zip),a=await hydrate(t,1);t.pagesMapper.copyPages(Uint32Array.of(1));t.pagesMapper.pastePages(0);a.pageNumber=2;let copy=await hydrate(t,1);
   assert.equal(copy===a,!fixed);assert.equal(copy.pageNumber,fixed?1:2);assert.equal(copy.streamTextContent(),0);assert.equal(await t.getPage(2),a);
  }
 });
 await test('actual clone() owns pasted slot; next move preserves distinct instances',async()=>{
  const t=load(candidate),a=await hydrate(t,1);t.pagesMapper.copyPages(Uint32Array.of(1));t.pagesMapper.pastePages(0);a.pageNumber=2;const c=a.clone(0);assert.equal(await t.getPage(1),c);assert.notEqual(c,a);assert.equal(c.streamTextContent(),0);
  t.pagesMapper.movePages(new Set([2]),[2],3);a.pageNumber=3;const b=await hydrate(t,2);assert.equal(b.ref.num,2);assert.equal(await t.getPage(3),a);assert.equal(await t.getPage(1),c);
 });
 await test('delete and undo map cold destinations to correct physical page and restore loaded original',async()=>{
  for(const [zip,fixed] of [[baseline,false],[candidate,true]]){
   const t=load(zip),a=await hydrate(t,1),b=await hydrate(t,2);t.pagesMapper.deletePages([1]);b.pageNumber=1;const c=await hydrate(t,2);assert.equal(c===b,!fixed);assert.equal(c.ref.num,fixed?3:2);assert.equal(c.streamTextContent(),fixed?2:1);
   t.pagesMapper.cancelDelete();b.pageNumber=2;a.pageNumber=1;if(fixed)c.pageNumber=3;assert.equal(await t.getPage(1),a);assert.equal(await t.getPage(2),b);if(fixed)assert.equal(await t.getPage(3),c);
  }
 });
 await test('invalid requests and destroyed transport rejection preserved',async()=>{
  const t=load(candidate);for(const n of [0,4,1.5,NaN])await assert.rejects(t.getPage(n),/Invalid page request/);assert.equal(t.requests.length,0);const p=t.getPage(1);t.destroyed=true;t.resolve(0);await assert.rejects(p,/Transport destroyed/);
 });
 console.log('TRANSPORT PAGE MAP TOTAL '+pass+' pass 0 fail');
})().catch(e=>{console.error(e);process.exitCode=1});
