import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'history-lock-5112.json'),'utf8'))[0]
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
const was=packed.split(manifest.old).length-1,now=packed.split(manifest.new).length-1;assert.equal(was+now,1)
const original=was?packed:packed.replace(manifest.new,manifest.old),fixed=was?packed.replace(manifest.old,manifest.new):packed
function manager(s){
 const i=s.indexOf('class CommandManager {'),j=s.indexOf('\nclass ',i+1);assert.ok(i>=0&&j>i)
 return new (vm.runInNewContext(s.slice(i,j)+'\nCommandManager'))()
}
let pass=0;function test(name,f){f();console.log('PASS',name);pass++}
function failedUndo(s){
 const m=manager(s);let fail=true,n=0
 m.add({cmd:()=>{n++},undo:()=>{if(fail)throw Error('undo failed');n--},mustExec:true})
 assert.equal(n,1);assert.throws(()=>m.undo(),/undo failed/)
 assert.equal(m.hasSomethingToUndo(),true);assert.equal(m.hasSomethingToRedo(),false)
 fail=false;m.undo();assert.equal(n,0);m.redo();assert.equal(n,1)
 // A new legitimate command must not be silently dropped after failed history.
 m.add({cmd:()=>{n+=10},undo:()=>{n-=10},mustExec:true});m.undo()
 assert.equal(n,1)
}
test('failed undo preserves cursor and unlocks: retry, redo and new command work',()=>{
 failedUndo(fixed)
 // Baseline recovers if a later undo itself succeeds; reproduce corruption when
 // user makes another command directly after failing, before retrying undo.
 function immediate(s){const m=manager(s);let n=0;m.add({cmd:()=>n++,undo:()=>{throw Error('undo failure')},mustExec:true});assert.throws(()=>m.undo());m.add({cmd:()=>n+=10,undo:()=>n-=10,mustExec:true});m.undo();return n}
 assert.throws(()=>immediate(original),/undo failure/);assert.equal(immediate(fixed),1)
})
test('failed redo restores cursor and unlocks: command can be retried or replaced',()=>{
 for(const s of [original,fixed]){
  const m=manager(s);let fail=false,n=0
  m.add({cmd:()=>{if(fail)throw Error('redo failed');n++},undo:()=>n--,mustExec:true});m.undo()
  fail=true;assert.throws(()=>m.redo(),/redo failed/);assert.equal(n,0)
  if(s===original){assert.equal(m.hasSomethingToRedo(),false);assert.equal(m.hasSomethingToUndo(),true);continue}
  assert.equal(m.hasSomethingToRedo(),true);assert.equal(m.hasSomethingToUndo(),false)
  fail=false;m.redo();assert.equal(n,1);m.undo();assert.equal(n,0)
  m.add({cmd:()=>n+=10,undo:()=>n-=10,mustExec:true});assert.equal(m.hasSomethingToRedo(),false);m.undo();assert.equal(n,0)
 }
})
test('post failure after successful undo updates cursor and reports error without retrying mutation',()=>{
 const m=manager(fixed);let n=0,fail=true;m.add({cmd:()=>n++,undo:()=>n--,post:()=>{if(fail)throw Error('post failed')},mustExec:true})
 assert.throws(()=>m.undo(),/post failed/);assert.equal(n,0);assert.equal(m.hasSomethingToUndo(),false);assert.equal(m.hasSomethingToRedo(),true)
 fail=false;m.redo();assert.equal(n,1)
})
test('post failure after successful redo retains applied cursor and reports error',()=>{
 const m=manager(fixed);let n=0,fail=false;m.add({cmd:()=>n++,undo:()=>n--,post:()=>{if(fail)throw Error('post failed')},mustExec:true});m.undo()
 fail=true;assert.throws(()=>m.redo(),/post failed/);assert.equal(n,1);assert.equal(m.hasSomethingToUndo(),true);assert.equal(m.hasSomethingToRedo(),false)
 fail=false;m.undo();assert.equal(n,0)
})
test('ordinary command/post cursor timing and cap behavior unchanged',()=>{
 function ordinary(s){const m=manager(s),trace=[];for(let i=0;i<3;i++)m.add({cmd:()=>trace.push('c'+i),undo:()=>trace.push('u'+i),post:()=>trace.push(['p'+i,m.hasSomethingToUndo(),m.hasSomethingToRedo()]),mustExec:true});m.undo();m.undo();m.redo();m.redo();return trace}
 assert.deepEqual(ordinary(fixed),ordinary(original))
})
test('command that mutates then throws is not falsely declared rolled back',()=>{
 const m=manager(fixed);let n=0;m.add({cmd:()=>n++,undo:()=>{n--;throw Error('partial failure')},mustExec:true})
 assert.throws(()=>m.undo(),/partial failure/);assert.equal(n,0);assert.equal(m.hasSomethingToUndo(),true)
 // Caller owns operation rollback; manager only preserves cursor and releases lock.
 m.add({cmd:()=>n+=10,undo:()=>n-=10,mustExec:true});m.undo();assert.equal(n,0)
})
console.log('TOTAL',pass,'source-level CommandManager exception/history checks.')
