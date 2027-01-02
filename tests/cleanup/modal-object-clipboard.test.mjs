import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const here=new URL('../..',import.meta.url),s=fs.readFileSync(new URL('web/feder.js',here),'utf8').replace(/\r\n/g,'\n')
const patch=JSON.parse(fs.readFileSync(new URL('modal-object-clipboard-5112.json',here),'utf8'))
let original=s,fixed=s
for(const p of patch){const was=s.split(p.old).length-1,now=s.split(p.new).length-1;assert.equal(was+now,1);if(was)fixed=fixed.replace(p.old,p.new);else original=original.replace(p.new,p.old)}
function model(s,{modal=false,text=false}={}){
 const a=s.indexOf("const clipboardType='application/x-feder-pdf'"),b=s.indexOf("window.addEventListener('keydown'",a);assert.ok(a>=0&&b>a)
 const events=[],listeners={},source={rect:[1,2,3,4],annotationType:3,value:'H2O',color:[0,0,0],fontSize:14},ed={}
 const ctx={typing:t=>!!t.text,app:{pdfDocument:{},pdfViewer:{currentPageNumber:1,getPageView:()=>({pdfPage:{view:[0,0,595,842]},viewport:{}})}},cutting:false,document:{querySelector:q=>{assert.equal(q,'dialog[open]');return modal?{}:null}},
  selectedItems:()=>[ed],serializeMany:list=>{assert.equal(list[0],ed);events.push('serialize');return[source]},deleteMany:list=>{assert.equal(list[0],ed);events.push('delete')},stop:e=>{e.stopped=true;events.push('stop')},tell:m=>events.push(m),validSelectionRect:()=>true,pastePlacement:()=>({f:1,tx:16,ty:-16}),occupiedPasteRects:()=>[],replaceMany:(before,data)=>{assert.equal(before.length,0);assert.equal(data[0].value,source.value);events.push('paste')},ArrayBuffer,
  window:{addEventListener(k,fn,capture){assert.equal(capture,true);listeners[k]=fn}}}
 vm.runInNewContext(s.slice(a,b),ctx)
 function event(kind){const data=new Map(kind==='paste'?[['application/x-feder-pdf',JSON.stringify([source])]]:[['text/plain','modal text']]),e={target:{text},clipboardData:{setData(k,v){events.push(['set',k]);data.set(k,v)},getData(k){events.push(['get',k]);return data.get(k)||''}}};listeners[kind](e);return{stopped:!!e.stopped,data}}
 return{events,event}
}
let pass=0
function test(label,f){f();console.log('PASS',label);pass++}
test('actual released custom clipboard can mutate behind modal, candidate consumes none of the modal events',()=>{
 const old=model(original,{modal:true})
 old.event('cut');old.event('paste');assert.ok(old.events.includes('delete')&&old.events.includes('paste'))
 for(const kind of ['copy','cut','paste']){const m=model(fixed,{modal:true}),e=m.event(kind);assert.equal(e.stopped,false);assert.deepEqual(m.events,[])}
})
test('ordinary editor object copy, cut and paste stay identical when no modal open',()=>{
 for(const kind of ['copy','cut','paste']){
  const a=model(original),b=model(fixed),x=a.event(kind),y=b.event(kind);assert.equal(x.stopped,true);assert.equal(y.stopped,true);assert.deepEqual(a.events,b.events);assert.deepEqual([...x.data],[...y.data])
 }
})
test('typing targets retain ordinary native clipboard default both inside and outside modal',()=>{
 for(const modal of [false,true])for(const kind of ['copy','cut','paste']){const m=model(fixed,{modal,text:true}),e=m.event(kind);assert.equal(e.stopped,false);assert.deepEqual(m.events,[])}
})
console.log('TOTAL',pass,'actual extracted modal object clipboard checks.')
