// Real bundled parser and worker in Node (PDF.js fake-worker transport).
// Native WebView2 raster gate is separate; this intentionally checks text +
// viewport + proxy identity, not rendered pixels.
import assert from 'node:assert/strict';
import {readFile,mkdtemp,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {execFileSync} from 'node:child_process';
const [baseline,candidate]=process.argv.slice(2);assert(baseline&&candidate);
if(!globalThis.DOMMatrix)globalThis.DOMMatrix=class{};
if(!Uint8Array.prototype.toHex)Uint8Array.prototype.toHex=function(){return Buffer.from(this).toString('hex')};
if(!Math.sumPrecise)Math.sumPrecise=values=>Array.from(values).reduce((sum,n)=>sum+n,0);
if(!Map.prototype.getOrInsertComputed)Map.prototype.getOrInsertComputed=function(k,f){if(!this.has(k))this.set(k,f(k));return this.get(k)};
const native=await readFile(new URL('./transport-page-map-native.js',import.meta.url),'utf8');
async function run(zip,fixed){
 const tmp=await mkdtemp(path.join(tmpdir(),'feder-transport-worker-'));
 try{
  execFileSync(process.env.PYTHON||'python',['-c','import zipfile,sys;z=zipfile.ZipFile(sys.argv[1]);[z.extract(x,sys.argv[2]) for x in z.namelist() if x.startswith(("build/","web/standard_fonts/","web/cmaps/"))]',zip,tmp]);
  const moduleURL=pathToFileURL(path.join(tmp,'build/pdf.mjs')).href,m=await import(moduleURL);
  m.GlobalWorkerOptions.workerSrc=pathToFileURL(path.join(tmp,'build/pdf.worker.mjs')).href;
  const factoryPath=name=>path.join(tmp,'web',name).split(path.sep).join('/')+'/';
  let s=native;
  const replace=(old,next)=>{assert.equal(s.split(old).length,2,'unique source anchor '+old.slice(0,60));s=s.replace(old,next)};
  const canvasStart=s.indexOf('  const canvas=document.createElement'),canvasEnd=s.indexOf('  row(name,',canvasStart);
  assert(canvasStart>=0&&canvasEnd>canvasStart);s=s.slice(0,canvasStart)+s.slice(canvasEnd);
  replace('&&color.every((x,i)=>Math.abs(x-rgb[id][i])<=2)','');
  replace(',color,expectedColor:rgb[id]','');
  replace("new URL('../build/pdf.mjs',location.href)",JSON.stringify(moduleURL));
  replace("new URL('standard_fonts/',location.href).href",JSON.stringify(factoryPath('standard_fonts')));
  replace("new URL('cmaps/',location.href).href",JSON.stringify(factoryPath('cmaps')));
  globalThis.window={};globalThis.PDFViewerApplication={pdfDocument:{numPages:3}};
  // Dynamic import needs caller scope; eval only executes our fixed test source.
  eval(s);
  const end=Date.now()+30000;while(!window.transportMapQA.done&&Date.now()<end)await new Promise(r=>setTimeout(r,10));
  const report=window.transportMapQA;assert(report.done);assert.equal(report.error,null,report.error);
  assert.equal(report.results.length,16);
  const failures=report.results.filter(x=>!x.pass).map(x=>x.name);
  const expected=fixed?[]:['cold destination after move','moved proxy retained at new slot','same-physical cold copied slot','same-physical distinct logical proxies','cold destination after delete','deleted page slot distinct'];
  assert.deepEqual(failures,expected,JSON.stringify(report));
  console.log((fixed?'CANDIDATE':'BASELINE')+' REAL WORKER '+JSON.stringify({passes:16-failures.length,failures,details:report.results.filter(x=>!x.pass)}));
 }finally{await rm(tmp,{recursive:true,force:true})}
}
await run(path.resolve(baseline),false);await run(path.resolve(candidate),true);
console.log('TRANSPORT REAL WORKER TOTAL 32 verified checks, 6 expected baseline failures');
