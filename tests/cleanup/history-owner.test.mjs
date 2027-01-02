import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'history-owner-5112.json'),'utf8'))
function entry(zip,name){
 let e=zip.length-22;while(e>=Math.max(0,zip.length-65557)&&zip.readUInt32LE(e)!==0x06054b50)e--
 assert.ok(e>=0&&zip.readUInt32LE(e)===0x06054b50)
 let at=zip.readUInt32LE(e+16)
 for(let i=0;i<zip.readUInt16LE(e+10);i++){
  assert.equal(zip.readUInt32LE(at),0x02014b50)
  const m=zip.readUInt16LE(at+10),size=zip.readUInt32LE(at+20),n=zip.readUInt16LE(at+28),x=zip.readUInt16LE(at+30),c=zip.readUInt16LE(at+32),o=zip.readUInt32LE(at+42)
  if(zip.toString('utf8',at+46,at+46+n)===name){const start=o+30+zip.readUInt16LE(o+26)+zip.readUInt16LE(o+28),data=zip.subarray(start,start+size);assert.ok(m===0||m===8);return(m===8?inflateRawSync(data):data).toString('utf8')}
  at+=46+n+x+c
 }
 throw Error('Missing ZIP entry '+name)
}
const packed=entry(fs.readFileSync(path.join(root,'site.zip')),'build/pdf.mjs')
let original=packed,fixed=packed
for(const p of manifest){
 const was=packed.split(p.old).length-1,now=packed.split(p.new).length-1;assert.equal(was+now,1,'exact manifest anchor')
 if(was)fixed=fixed.replace(p.old,p.new);else original=original.replace(p.new,p.old)
}
function model(s){
 const i=s.indexOf('class CommandManager {'),j=s.indexOf('\nclass ',i+1);assert.ok(i>=0&&j>i)
 const m=new (vm.runInNewContext(s.slice(i,j)+'\nCommandManager'))()
 const a=s.indexOf('  addCommands(params) {\n    this._uiManager.addCommands(params'),b=s.indexOf('  get currentLayer()',a)
 assert.ok(a>=0&&b>a)
 const E=vm.runInNewContext('class E {constructor(manager){this._uiManager={addCommands:p=>manager.add(p)};}'+s.slice(a,b)+'}\nE')
 function editor(){return Object.assign(new E(m),{size:14,color:'black'})}
 function set(e,k,val,type){const old=e[k];e.addCommands({cmd:()=>e[k]=val,undo:()=>e[k]=old,type,mustExec:true,overwriteIfSameType:true,keepUndo:true})}
 return {m,editor,set}
}
let pass=0;function test(name,f){f();console.log('PASS',name);pass++}
test('same-type operations on distinct actual editor owners remain individually undoable',()=>{
 for(const s of [original,fixed]){
  const {m,editor,set}=model(s),a=editor(),b=editor()
  set(a,'size',20,11);set(b,'size',26,11);m.undo()
  if(s===original){assert.deepEqual([a.size,b.size],[14,26]);assert.equal(m.hasSomethingToUndo(),false);continue}
  assert.deepEqual([a.size,b.size],[20,14]);m.undo();assert.deepEqual([a.size,b.size],[14,14])
  m.redo();assert.deepEqual([a.size,b.size],[20,14]);m.redo();assert.deepEqual([a.size,b.size],[20,26])
 }
})
test('real new adjustment after undo clears stale redo and preserves previous state as separate step',()=>{
 for(const s of [original,fixed]){
  const {m,editor,set}=model(s),e=editor()
  set(e,'size',20,11);set(e,'color','red',12);m.undo();set(e,'size',26,11)
  if(s===original){assert.equal(m.hasSomethingToRedo(),true);m.redo();assert.equal(e.color,'red');continue}
  assert.equal(m.hasSomethingToRedo(),false);m.redo();assert.deepEqual([e.size,e.color],[26,'black'])
  m.undo();assert.deepEqual([e.size,e.color],[20,'black']);m.undo();assert.deepEqual([e.size,e.color],[14,'black'])
  m.redo();m.redo();assert.deepEqual([e.size,e.color],[26,'black'])
 }
})
test('continuous linear same-editor adjustment still coalesces to one undo and redo',()=>{
 for(const s of [original,fixed]){
  const {m,editor,set}=model(s),e=editor();set(e,'size',18,11);set(e,'size',22,11);set(e,'size',25,11)
  m.undo();assert.equal(e.size,14);assert.equal(m.hasSomethingToUndo(),false);m.redo();assert.equal(e.size,25);assert.equal(m.hasSomethingToRedo(),false)
 }
})
test('same editor different type and distinct drawing property targets remain separate',()=>{
 const {m,editor,set}=model(fixed),a=editor(),b=editor()
 set(a,'size',20,11);set(a,'color','red',12);set(b,'color','blue',12)
 m.undo();assert.deepEqual([a.size,a.color,b.color],[20,'red','black'])
 m.undo();assert.deepEqual([a.size,a.color,b.color],[20,'black','black'])
 m.undo();assert.equal(a.size,14)
})
test('owner absent cannot accidentally coalesce commands from non-editor direct caller',()=>{
 const {m}=model(fixed),e={size:14}
 function set(val){const old=e.size;m.add({cmd:()=>e.size=val,undo:()=>e.size=old,type:11,mustExec:true,overwriteIfSameType:true,keepUndo:true})}
 set(20);set(26);m.undo();assert.equal(e.size,20);m.undo();assert.equal(e.size,14)
})
console.log('TOTAL',pass,'actual packed history owner/branch checks.')
