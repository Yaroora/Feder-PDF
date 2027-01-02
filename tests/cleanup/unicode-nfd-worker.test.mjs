// Real packed PDF.js worker save/reopen, not a mocked appearance function.
// No external PDFs, dependencies or network. Optional extracted bundle directory
// is for a developer's candidate; CI default reads the exact shipped site.zip.
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import assert from 'node:assert/strict'
import {fileURLToPath,pathToFileURL} from 'node:url'
import {inflateRawSync,inflateSync} from 'node:zlib'
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..')
const temp=fs.mkdtempSync(path.join(os.tmpdir(),'feder-nfd-'))
const extracted=process.argv[2]
let pass=0
const check=(x,msg)=>{assert.ok(x,msg);console.log('PASS',msg);pass++}
function extract(zip){
 let e=zip.length-22
 while(e>=Math.max(0,zip.length-65557)&&zip.readUInt32LE(e)!==0x06054b50)e--
 assert.ok(e>=0&&zip.readUInt32LE(e)===0x06054b50,'ZIP end record')
 let at=zip.readUInt32LE(e+16)
 for(let i=0;i<zip.readUInt16LE(e+10);i++){
  assert.equal(zip.readUInt32LE(at),0x02014b50)
  const method=zip.readUInt16LE(at+10),size=zip.readUInt32LE(at+20),n=zip.readUInt16LE(at+28),x=zip.readUInt16LE(at+30),c=zip.readUInt16LE(at+32),o=zip.readUInt32LE(at+42),name=zip.toString('utf8',at+46,at+46+n)
  if(name==='build/pdf.mjs'||name==='build/pdf.worker.mjs'||/^web\/standard_fonts\/[a-zA-Z0-9_.-]+$/.test(name)){
   assert.equal(zip.readUInt32LE(o),0x04034b50);assert.ok(method===0||method===8)
   const start=o+30+zip.readUInt16LE(o+26)+zip.readUInt16LE(o+28),data=zip.subarray(start,start+size),out=path.join(temp,name)
   fs.mkdirSync(path.dirname(out),{recursive:true});fs.writeFileSync(out,method===8?inflateRawSync(data):data)
  }
  at+=46+n+x+c
 }
}
function fixture(){
 const objects=['','<< /Type /Catalog /Pages 2 0 R >>','<< /Type /Pages /Count 1 /Kids [3 0 R] >>','<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << >> /Contents 4 0 R >>','<< /Length 0 >>\nstream\n\nendstream']
 let pdf='%PDF-1.7\n',offsets=[]
 for(let i=1;i<objects.length;i++){offsets.push(Buffer.byteLength(pdf));pdf+=i+' 0 obj\n'+objects[i]+'\nendobj\n'}
 const start=Buffer.byteLength(pdf)
 pdf+='xref\n0 '+objects.length+'\n0000000000 65535 f \n'+offsets.map(x=>String(x).padStart(10,'0')+' 00000 n \n').join('')+'trailer\n<< /Size '+objects.length+' /Root 1 0 R >>\nstartxref\n'+start+'\n%%EOF\n'
 return new Uint8Array(Buffer.from(pdf,'ascii'))
}
// Node's PDF.js compatibility only, never loaded by the production WebView.
if(!Promise.try)Object.defineProperty(Promise,'try',{value(fn,...args){return new Promise(resolve=>resolve(fn(...args)))}})
if(!Promise.withResolvers)Object.defineProperty(Promise,'withResolvers',{value(){let resolve,reject;const promise=new Promise((r,j)=>{resolve=r;reject=j});return {promise,resolve,reject}}})
if(!Uint8Array.fromBase64)Object.defineProperty(Uint8Array,'fromBase64',{value(s){return new Uint8Array(Buffer.from(s,'base64'))}})
if(!Uint8Array.prototype.toHex)Object.defineProperty(Uint8Array.prototype,'toHex',{value(){return Buffer.from(this).toString('hex')}})
if(!Uint8Array.prototype.toBase64)Object.defineProperty(Uint8Array.prototype,'toBase64',{value(){return Buffer.from(this).toString('base64')}})
for(const C of [Map,WeakMap]){
 if(!C.prototype.getOrInsertComputed)Object.defineProperty(C.prototype,'getOrInsertComputed',{value(key,compute){if(!this.has(key))this.set(key,compute(key));return this.get(key)}})
 if(!C.prototype.getOrInsert)Object.defineProperty(C.prototype,'getOrInsert',{value(key,value){if(!this.has(key))this.set(key,value);return this.get(key)}})
}
if(!Math.sumPrecise)Math.sumPrecise=items=>{let t=0,c=0;for(const v of items){const y=v-c,n=t+y;c=(n-t)-y;t=n}return t}
function cMaps(bytes){
 // Read exact generated stream lengths before decompressing. Search only
 // ordinary direct-length Flate streams from this synthetic save.
 const raw=Buffer.from(bytes),s=raw.toString('latin1'),maps=[]
 for(const m of s.matchAll(/<< \/Filter \/FlateDecode \/Length (\d+)>> stream\r?\n/g)){
  const start=m.index+m[0].length,len=Number(m[1])
  try{const data=inflateSync(raw.subarray(start,start+len)).toString('latin1');if(data.includes('begincmap'))maps.push(data)}catch{}
 }
 return maps.join('\n')
}
try{
 if(extracted){fs.cpSync(path.join(extracted,'build'),path.join(temp,'build'),{recursive:true});fs.cpSync(path.join(extracted,'web','standard_fonts'),path.join(temp,'web','standard_fonts'),{recursive:true})}
 else extract(fs.readFileSync(path.join(root,'site.zip')))
 const {getDocument}=await import(pathToFileURL(path.join(temp,'build','pdf.mjs')).href)
 const options={standardFontDataUrl:path.join(temp,'web','standard_fonts').replaceAll('\\','/')+'/',useWorkerFetch:false,disableFontFace:true,isEvalSupported:false}
 async function save(value,runs=[]){
  const loading=getDocument({data:fixture(),...options});let reopened=null
  try{
   const doc=await loading.promise
   doc.annotationStorage.setValue('pdfjs_internal_editor_0',{annotationType:3,value,rect:[40,650,250,700],color:[0,0,0],fontSize:14,pageIndex:0,rotation:0,federWrap:true,federStyle:runs,federWidth:0,federPageBounds:[0,0,595,842]})
   const bytes=await doc.saveDocument()
   reopened=getDocument({data:new Uint8Array(bytes),...options})
   const pdf=await reopened.promise,p=await pdf.getPage(1)
   const anns=(await p.getAnnotations()).filter(a=>a.subtype==='FreeText')
   assert.equal(anns.length,1);assert.equal(anns[0].contentsObj.str,value)
   assert.deepEqual(anns[0].federStyle||[],runs)
   return {bytes,maps:cMaps(bytes)}
  }finally{if(reopened)await reopened.destroy();await loading.destroy()}
 }
 const nfc=await save('Café',[[4,1]])
 check(/<00E9>/i.test(nfc.maps),'NFC native PDF appearance ToUnicode unchanged')
 const nfd=await save('Cafe\u0301',[[5,1]])
 check(/<00650301>/i.test(nfd.maps),'NFD original code units saved/reopened with exact bold run and ToUnicode')
 const umlaut=await save('A\u0308')
 check(/<00410308>/i.test(umlaut.maps),'decomposed umlaut plain FreeText saved/reopened exactly')
 const mixed=await save('NFD e\u0301\nA\u0308',[[4,0],[6,0x40000000],[8,1]])
 check(/<00650301>/i.test(mixed.maps)&&/<00410308>/i.test(mixed.maps),'multiline cluster with uniform per-cluster script/bold style preserved')
 await assert.rejects(save('e\u0301',[[1,1],[2,0]]),/U\+301/);check(true,'mixed style inside composed cluster fails safely rather than losing accent style')
 await assert.rejects(save('q\u0301'),/U\+301/);check(true,'noncomposable mark still fails safely')
 await assert.rejects(save('\u0301'),/U\+301/);check(true,'standalone combining mark still fails safely')
 // Canonical negation overlays must not select the original un-negated
 // arrow's custom fallback. These composed scalars lack bundled glyphs.
 await assert.rejects(save('⇒\u0338'),/U\+21CF/i);check(true,'unsupported negated right arrow cannot silently render unnegated arrow')
 await assert.rejects(save('⇔\u0338'),/U\+21CE/i);check(true,'unsupported negated double arrow cannot silently render unnegated arrow')
 console.log('TOTAL '+pass+' real packed worker save/reopen checks')
}finally{fs.rmSync(temp,{recursive:true,force:true,maxRetries:5,retryDelay:50})}
