import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'modal-pdfjs-clipboard-5112.json'),'utf8'))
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
const packed=(fs.existsSync(path.join(root,'site.zip'))?entry(fs.readFileSync(path.join(root,'site.zip')),'build/pdf.mjs'):fs.readFileSync(path.join(root,'build/pdf.mjs'),'utf8')).replace(/\r\n/g,'\n')
let original=packed,fixed=packed
for(const p of manifest){const was=packed.split(p.old).length-1,now=packed.split(p.new).length-1;assert.equal(was+now,1);if(was)fixed=fixed.replace(p.old,p.new);else original=original.replace(p.new,p.old)}
function model(s,modal){
 const start=s.indexOf('  copy(event) {\n'),end=s.indexOf('  keydown(event) {',start);assert.ok(start>=0&&end>start)
 const events=[]
 const M=vm.runInNewContext(`class M {
 #activeEditor={commitOrRemove:()=>events.push('commit')};#selectedEditors=[{serialize:()=>({annotationType:3,value:'source'})}];
 #editorTypes=[{isHandlingMimeForPasting:t=>t==='image/png',paste:()=>events.push('image paste')}];
 hasSelection=true;currentLayer={deserialize:async d=>{events.push('deserialize');return d}};
 delete(){events.push('delete')}unselectAll(){events.push('unselect')}addCommands(c){c.cmd()}
 #addEditorToLayer(){events.push('attach')}#selectEditors(){events.push('select')}
 ${s.slice(start,end)}
 }\nM`,{events,document:{querySelector:q=>{assert.equal(q,'dialog[open]');return modal?{}:null}},warn:msg=>events.push(msg)})
 const m=new M
 async function event(kind,format='pdfjs'){
  const data=new Map([['text/plain','native text'],['application/pdfjs',JSON.stringify([{annotationType:3,value:'source'}])]])
  const e={preventDefault(){events.push('prevent')},clipboardData:{items:format==='image'?[{type:'image/png'}]:[],getData(k){events.push(['get',k]);return data.get(k)||''},setData(k,v){events.push(['set',k]);data.set(k,v)}}}
  await m[kind](e);return [...data]
 }
 return {event,events}
}
let pass=0;async function test(label,f){await f();console.log('PASS',label);pass++}
await test('actual packed PDF.js fallback can cut and paste behind modal; guard returns before default suppression, delete, deserialize or image insertion',async()=>{
 const old=model(original,true);await old.event('cut');await old.event('paste');await old.event('paste','image')
 assert.ok(old.events.includes('delete')&&old.events.includes('attach')&&old.events.includes('image paste'))
 for(const [kind,fmt] of [['copy','pdfjs'],['cut','pdfjs'],['paste','pdfjs'],['paste','image']]){const a=model(fixed,true);await a.event(kind,fmt);assert.deepEqual(a.events,[])}
})
await test('ordinary PDF.js document clipboard outside modal remains exactly unchanged',async()=>{
 for(const [kind,fmt] of [['copy','pdfjs'],['cut','pdfjs'],['paste','pdfjs'],['paste','image']]){const a=model(original,false),b=model(fixed,false);assert.deepEqual(await a.event(kind,fmt),await b.event(kind,fmt));assert.deepEqual(a.events,b.events);assert.ok(b.events.includes('prevent'))}
})
console.log('TOTAL',pass,'actual packed modal clipboard fallback checks.')
