import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url))
const root=process.argv[2]||path.resolve(here,'../..')
const manifest=[path.join(here,'copy-all-identity-5112.json'),path.join(root,'copy-all-identity-5112.json')].find(p=>fs.existsSync(p))
assert.ok(manifest,'Copy All exact manifest required')
const patch=JSON.parse(fs.readFileSync(manifest,'utf8'))
// Dependency-free reader for this project's ordinary ZIP central-directory
// entries. Works on Windows and Linux without invoking an external unzip.
function entry(zip,name){
 let e=zip.length-22
 while(e>=Math.max(0,zip.length-65557)&&zip.readUInt32LE(e)!==0x06054b50)e--
 assert.ok(e>=0&&zip.readUInt32LE(e)===0x06054b50,'ZIP end record')
 let at=zip.readUInt32LE(e+16)
 for(let i=0;i<zip.readUInt16LE(e+10);i++){
  assert.equal(zip.readUInt32LE(at),0x02014b50)
  const method=zip.readUInt16LE(at+10),size=zip.readUInt32LE(at+20),n=zip.readUInt16LE(at+28),x=zip.readUInt16LE(at+30),c=zip.readUInt16LE(at+32),o=zip.readUInt32LE(at+42)
  if(zip.toString('utf8',at+46,at+46+n)===name){
   assert.equal(zip.readUInt32LE(o),0x04034b50)
   const start=o+30+zip.readUInt16LE(o+26)+zip.readUInt16LE(o+28),data=zip.subarray(start,start+size)
   assert.ok(method===0||method===8)
   return (method===8?inflateRawSync(data):data).toString('utf8')
  }
  at+=46+n+x+c
 }
 throw Error('Missing ZIP entry '+name)
}
const packed=entry(fs.readFileSync(path.join(root,'site.zip')),'web/viewer.mjs')
let original=packed,fixed=packed
for(const p of patch){
 const was=packed.split(p.old).length-1,now=packed.split(p.new).length-1
 assert.equal(was+now,1,'one exact old/new anchor')
 if(was)fixed=fixed.replace(p.old,p.new);else original=original.replace(p.new,p.old)
}
const extract=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i);return s.slice(i,j)}
function model(s){
 const extraction=extract(s,'  async getAllText(interruptSignal = null) {','  #copyCallback(')
 const callback=extract(s,'  #copyCallback(textLayerMode, event) {','  setDocument(pdfDocument) {')
 const writes=[],stops=[],classes=new Set(),listeners={}
 const ctx={AbortController,TextLayerMode:{ENABLE_PERMISSIONS:2},document:{getSelection:()=>({anchorNode:{},focusNode:{},containsNode:()=>true})},
  window:{addEventListener(t,fn){listeners[t]=fn}},
  navigator:{clipboard:{writeText:async text=>writes.push(text)}},console:{warn:()=>{}},
  stopEvent:e=>stops.push(e),removeNullCharacters:s=>s.replace(/\0/g,'')}
 vm.createContext(ctx)
 const Viewer=vm.runInContext('class V{#copyAllInProgress=false;#hiddenCopyElement={};constructor(doc){this.pdfDocument=doc;this.viewer={classList:{add:x=>this.classes.add(x),remove:x=>this.classes.delete(x)}};this.classes=new Set()}'+extraction+callback+'\ncopy(){this.#copyCallback(1,{})}};V',ctx)
 return {Viewer,writes,stops,listeners}
}
const text=(str,hasEOL=false)=>({str,hasEOL})
const page=(str)=>({getTextContent:async()=>({items:[text(str)]})})
const doc=(...pages)=>({numPages:pages.length,getPage:async n=>pages[n-1]})
const tick=()=>new Promise(r=>setImmediate(r))
function gate(){let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return {promise,resolve,reject}}
let pass=0;async function test(name,fn){await fn();console.log('PASS',name);pass++}
async function mixed(s){
 const {Viewer}=model(s),hold=gate(),old=doc({getTextContent:()=>hold.promise},page('OLD TWO')),next=doc(page('NEW ONE'),page('NEW TWO')),v=new Viewer(old)
 const result=v.getAllText();await tick();v.pdfDocument=next;hold.resolve({items:[text('OLD ONE')]});return result
}
await test('released same-WebView replacement demonstrably mixes old and new page text; candidate cancels',async()=>{
 assert.equal(await mixed(original),'OLD ONE\nNEW TWO')
 assert.equal(await mixed(fixed),null)
})
await test('Escape during final page extraction cannot return text',async()=>{
 for(const [s,want] of [[original,'LAST'],[fixed,null]]){
  const {Viewer}=model(s),h=gate(),ac=new AbortController(),v=new Viewer(doc({getTextContent:()=>h.promise}))
  const answer=v.getAllText(ac.signal);await tick();ac.abort();h.resolve({items:[text('LAST')]});assert.equal(await answer,want)
 }
})
await test('normal active document multiline/null-character extraction stays exact',async()=>{
 for(const s of [original,fixed]){
  const {Viewer}=model(s),v=new Viewer(doc({getTextContent:async()=>({items:[text('a\0',true),text('b'),{hasEOL:true}]})},page('c')))
  assert.equal(await v.getAllText(),'a\nb\n\nc')
 }
})
await test('replacement while getPage is pending avoids even starting stale text read',async()=>{
 const {Viewer}=model(fixed),h=gate();let started=0
 const v=new Viewer({numPages:1,getPage:()=>h.promise});const answer=v.getAllText();await tick();v.pdfDocument=doc(page('new'))
 h.resolve({getTextContent:async()=>{started++;return {items:[text('old')]}}})
 assert.equal(await answer,null);assert.equal(started,0)
})
await test('stale/aborted worker rejection cancels, genuine current document failure remains visible',async()=>{
 for(const kind of ['switch','abort','current']){
  const {Viewer}=model(fixed),h=gate(),ac=new AbortController(),v=new Viewer(doc({getTextContent:()=>h.promise}))
  const answer=v.getAllText(ac.signal);await tick()
  if(kind==='switch')v.pdfDocument=doc(page('new'));if(kind==='abort')ac.abort()
  h.reject(Error('worker failure'))
  if(kind==='current')await assert.rejects(answer,/worker failure/);else assert.equal(await answer,null)
 }
})
await test('no active PDF returns null without a null dereference',async()=>assert.equal(await new (model(fixed).Viewer)(null).getAllText(),null))
await test('clipboard continuation rechecks identity after extraction resolution and before writes',async()=>{
 for(const [s,want] of [[original,['OLD']],[fixed,[]]]){
  const m=model(s),v=new m.Viewer(doc(page('old'))),h=gate();v.getAllText=()=>h.promise
  v.copy();h.resolve('OLD');v.pdfDocument=doc(page('new'));await tick();assert.deepEqual(m.writes,want);assert.equal(v.classes.has('copyAll'),false)
 }
})
await test('clipboard continuation honors Escape, ordinary copy still writes once and resets state',async()=>{
 const m=model(fixed),v=new m.Viewer(doc(page('old'))),h=gate();v.getAllText=()=>h.promise
 v.copy();m.listeners.keydown({key:'Escape'});h.resolve('OLD');await tick();assert.deepEqual(m.writes,[])
 v.getAllText=async()=>'CURRENT';v.copy();await tick();assert.deepEqual(m.writes,['CURRENT']);assert.equal(v.classes.has('copyAll'),false)
})
console.log('COPY ALL TOTAL '+pass+' source-level checks; native actual PDF fixture separate.')
