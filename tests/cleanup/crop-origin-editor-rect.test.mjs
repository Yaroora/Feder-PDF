import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'crop-origin-editor-rect-5112.json'),'utf8'))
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
const p=manifest.find(c=>c.file==="build/pdf.mjs"),was=packed.split(p.old).length-1,now=packed.split(p.new).length-1;assert.equal(was+now,1)
const original=was?packed:packed.replace(p.new,p.old),fixed=was?packed.replace(p.old,p.new):packed
function cut(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i,[a,b]);return s.slice(i,j)}
function model(s){
 assert.equal((s.match(/getRectInCurrentCoords\(/g)||[]).length,2,'actual only definition and deserialize caller')
 return vm.runInNewContext(`class Geo {
 #accessibilityData;
 constructor(params){this.parent=params.parent;this._uiManager=params.uiManager;this.annotationElementId=params.annotationElementId;this.id=params.id;this.pageDimensions=params.parent.pageDimensions;this.pageTranslation=params.parent.pageTranslation;this.parentScale=1}
 ${cut(s,'  getRect(tx, ty, rotation = this.rotation','  getPDFRect()')}
 ${cut(s,'  static async deserialize(data, parent, uiManager) {\n    const editor = new this.prototype.constructor','  get hasBeenModified()')}
 }\nGeo`)
}
const near=(a,b)=>{assert.equal(a.length,b.length);for(let i=0;i<a.length;i++)assert.ok(Math.abs(a[i]-b[i])<1e-9,[i,a[i],b[i]])}
async function round(s,origin,rotation,relative,imported,internal=true){
 const G=model(s),parent={pageDimensions:[300,400],pageTranslation:origin},ui={getId:()=> 'editor'},rect=relative.map((n,i)=>n+origin[i%2]),snapshot=rect.slice()
 const data={rect,rotation,annotationElementId:imported?'existing-id':undefined,isCopy:!imported}
 if(internal)data[Symbol.for("feder.batchPageOrigin")]=true;
 else data["feder.batchPageOrigin"]=true; // JSON cannot manufacture a Symbol key.
 const ed=await G.deserialize(data,parent,ui);assert.deepEqual(rect,snapshot)
 assert.equal(ed.annotationElementId,imported?'existing-id':undefined);assert.equal(ed._isCopy,!imported)
 return {rect,recovered:Array.from(ed.getRect(0,0))}
}
let pass=0
async function test(label,f){await f();console.log('PASS',label);pass++}
await test('released actual deserialize/getRect round trip double-adds nonzero origin for all four rotations',async()=>{
 for(const rotation of [0,90,180,270]){const {rect,recovered}=await round(original,[50,70],rotation,[30,30,90,75],false);near(recovered,rect.map((n,i)=>n+[50,70][i%2]))}
})
await test('candidate actual internal batch deserialize/getRect preserves absolute rects under all rotations and signed CropBox origins',async()=>{
 for(const origin of [[50,70],[-25,-40],[0,0]])for(const rotation of [0,90,180,270])for(const relative of [[30,30,90,75],[0,0,300,400],[240,320,300,400]]){const {rect,recovered}=await round(fixed,origin,rotation,relative,false);near(recovered,rect)}
})
await test('zero-origin existing behavior unchanged in actual caller for all rotations',async()=>{
 for(const rotation of [0,90,180,270])for(const imported of [true,false]){const a=await round(original,[0,0],rotation,[80,100,140,145],imported),b=await round(fixed,[0,0],rotation,[80,100,140,145],imported);near(a.recovered,b.recovered)}
})
await test('ordinary import and externally supplied JSON cannot opt into internal batch geometry',async()=>{
 for(const origin of [[50,70],[-25,-40],[0,0]])for(const rotation of [0,90,180,270])for(const imported of [true,false]){
  const a=await round(original,origin,rotation,[30,30,90,75],imported,false),b=await round(fixed,origin,rotation,[30,30,90,75],imported,false)
  near(a.recovered,b.recovered)
  if(imported)near(a.recovered,(await round(fixed,origin,rotation,[30,30,90,75],true,true)).recovered)
 }
 const web=fs.readFileSync(path.join(root,'web/feder.js'),'utf8').replace(/\r\n/g,'\n'),w=manifest.find(c=>c.file==='web/feder.js')
 assert.equal(web.split(w.new).length-1,1)
 assert.equal((web.match(/Symbol\.for\("feder\.batchPageOrigin"\)/g)||[]).length,1)
 const sanitize=cut(web,'function remapData(', 'async function replaceMany(')
 assert.ok(sanitize.includes('delete d.id;delete d.annotationElementId')&&sanitize.includes('d.pageIndex=index;d.isCopy=true'))
 assert.ok(w.new.indexOf('Symbol.for')<w.new.indexOf('layer.deserialize(d)'))
})
await test('persisted FreeText, Stamp and drawing subclasses use the same absolute rectangle caller; no hidden normalization',async()=>{
 const base=fixed.indexOf('  static async deserialize(data, parent, uiManager) {\n    const editor = new this.prototype.constructor')
 assert.ok(base>=0)
 for(const name of ['FreeTextEditor','StampEditor','DrawingEditor']){
  const start=fixed.indexOf('class '+name+' extends '),end=fixed.indexOf('\nclass ',start+1);assert.ok(start>=0)
  const body=fixed.slice(start,end<0?fixed.length:end)
  assert.ok(body.includes('await super.deserialize(data, parent, uiManager)'),name+' absolute caller')
  if(name!=='DrawingEditor')assert.ok(body.includes('rect: rect.slice(0)')||body.includes('rect: rect.slice()')||body.includes('rect,'),name+' original annotation rect')
 }
})
console.log('TOTAL',pass,'actual packed rotated CropBox rectangle checks (36 exact mapped round trips, import/ordinary-copy parity separate).')
