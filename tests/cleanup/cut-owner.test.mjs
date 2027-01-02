import fs from 'node:fs'
import assert from 'node:assert/strict'
import vm from 'node:vm'
const source=fs.readFileSync(process.argv[2]||new URL('../../web/feder.js',import.meta.url),'utf8')
const a=source.indexOf('let frame,box,origin,drag,cutPage,preview,cutData,cutbar'),b=source.indexOf("$('cut').onclick",a),c=source.indexOf('async function reloadBytes(bytes,num'),d=source.indexOf("$('undo').onclick",c)
assert.ok(a>=0&&b>a&&c>b&&d>c)
const code=source.slice(a,b)+source.slice(c,d)
function engine(){
 const opened=[],notices=[],counts={releaseUrl:0,changed:0,schedule:0,state:0,editorUndo:0},elements=new Map()
 function element(){return {inert:false,disabled:false,remove(){this.removed=true},dataset:{pageNumber:'1'},classList:{add(){},remove(){}}}}
 const $=id=>{if(!elements.has(id))elements.set(id,element());return elements.get(id)}
 const doc={id:'A'},app={pdfDocument:doc,pdfViewer:{currentScaleValue:'page-fit',pagesRotation:0,firstPagePromise:Promise.resolve(),getPageView:()=>({viewport:{width:600,height:800}})},page:1,async open({data}){opened.push(Array.from(data));this.pdfDocument={id:opened.length}}}
 const ctx=vm.createContext({app,$,document:{body:{classList:{remove(){}}},createElement:()=>element()},fileOpenGeneration:1,docName:'A.pdf',cutting:false,batchBusy:false,busy:false,members:[],tell:m=>notices.push(m),tr:x=>x,state:()=>counts.state++,schedule:()=>counts.schedule++,changed:()=>counts.changed++,releaseActiveFileUrl:()=>counts.releaseUrl++,clearMulti(){},clearPick(){},mouseMode(){},ui:()=>({federCan:()=>false,undo:()=>counts.editorUndo++,redo:()=>counts.editorUndo++}),original:async()=>new Uint8Array([1]),shiftPdf:async()=>new Uint8Array([2]),pdfBox:x=>x,place(){},icons:{check:'ok'},opened,notices,counts})
 vm.runInContext(code,ctx)
 return {ctx,run:s=>vm.runInContext(s,ctx),opened,notices,counts,elements,$}
}
let pass=0
const check=(label,f)=>{f();console.log('PASS CUT OWNER '+label);pass++}
const stale=engine()
stale.run("cutUndo={before:new Uint8Array([1]),after:new Uint8Array([2]),num:1,owner:fileOpenGeneration,document:app.pdfDocument};fileOpenGeneration++;app.pdfDocument={id:'B'}")
await stale.run('historyStep(false)')
check('old crop snapshot cannot open unrelated replacement File bytes',()=>{assert.equal(stale.opened.length,0);assert.equal(stale.ctx.app.pdfDocument.id,'B');assert.equal(stale.run('cutUndo===null&&cutRedo===null'),true)})
const normal=engine();normal.run("cutUndo={before:new Uint8Array([1]),after:new Uint8Array([2]),num:1,owner:fileOpenGeneration,document:app.pdfDocument}")
await normal.run('historyStep(false)')
check('intentional same-File cutter undo reopens exact before bytes and transfers proxy owner',()=>{assert.deepEqual(normal.opened,[[1]]);assert.equal(normal.run('cutRedo.document===app.pdfDocument&&cutRedo.owner===fileOpenGeneration'),true)})
await normal.run('historyStep(true)')
check('intentional same-File cutter redo reopens exact after bytes',()=>{assert.deepEqual(normal.opened,[[1],[2]]);assert.equal(normal.run('cutUndo.document===app.pdfDocument&&cutUndo.owner===fileOpenGeneration'),true)})
const late=engine();let release
late.ctx.app.open=async()=>await new Promise(r=>release=r)
const old=late.run('reloadBytes(new Uint8Array([9]),1,fileOpenGeneration)')
late.run("fileOpenGeneration++;app.pdfDocument={id:'B'}");release()
const oldResult=await old
check('late reload after actual File generation change does not release new URL/change view or mark dirty',()=>{assert.equal(oldResult,false);assert.equal(late.counts.releaseUrl,0);assert.equal(late.counts.changed,0);assert.equal(late.ctx.app.pdfDocument.id,'B')})
const preview=engine();let finish
preview.ctx.original=async()=>await new Promise(r=>finish=r)
preview.run("cutting=true;frame=$('frame');box={x:0,y:0,w:.2,h:.2};cutPage=$('page');cutbar=$('cutbar')")
const pending=preview.run('advance()')
preview.run("fileOpenGeneration++;abortCutForFileOpen();app.pdfDocument={id:'B'}")
finish(new Uint8Array([1,2,3]));await pending
check('held actual crop serialization completion after replacement cannot create preview or leave inert tool state',()=>{assert.equal(preview.run('!cutting&&!block&&cutWork===null&&frame===null&&cutData===null'),true);assert.equal(preview.$('outerContainer').inert,false);assert.equal(preview.opened.length,0);assert.equal(preview.counts.changed,0)})
console.log('CUT OWNER TOTAL '+pass+' pass 0 fail')
