import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'mixed-stamp-paste-5112.json'),'utf8'))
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
const packed=fs.existsSync(path.join(root,'site.zip'))?entry(fs.readFileSync(path.join(root,'site.zip')),'build/pdf.mjs'):fs.readFileSync(path.join(root,'build/pdf.mjs'),'utf8')
const main=fs.readFileSync(path.join(root,'web/feder.js'),'utf8').replace(/\r\n/g,'\n')
function versions(s,file){let original=s,fixed=s;for(const p of manifest.filter(x=>x.file===file)){
 // Mixed inserts a standalone detached-resource method immediately before
 // Stamp.remove; the independent raw-decode patch subsequently changes
 // that existing remove body. Reconstruct only the exact insertion, never
 // revert the later raw ownership fix while building the comparator.
 if(file==='build/pdf.mjs'&&p.new.includes('federDiscardDetached()')&&p.new.endsWith(p.old)){
  const insertion=p.new.slice(0,-p.old.length)
  if(s.includes(insertion)){assert.equal(s.split(insertion).length-1,1);original=original.replace(insertion,'');continue}
  if(!s.includes(p.old)){const start=fixed.indexOf('class StampEditor extends AnnotationEditor {'),at=fixed.indexOf('  remove() {',start);assert.ok(start>=0&&at>start);fixed=fixed.slice(0,at)+insertion+fixed.slice(at);continue}
 }
 // Later internal CropBox geometry marker is orthogonal to Stamp predecode.
 // Reconstruct only the earlier Stamp behavior, retaining that Symbol in
 // both models rather than silently dropping the new coordinate correction.
 if(file==='web/feder.js'&&p.new.includes('if(d.annotationType===13)d.federBatch=true')){
  const cropFile=path.join(root,'crop-origin-editor-rect-5112.json')
  if(fs.existsSync(cropFile)){
   const crop=JSON.parse(fs.readFileSync(cropFile,'utf8')).find(c=>c.file===file)
   const combined=p.new.replace(crop.old,crop.new)
   assert.notEqual(combined,p.new)
   if(s.includes(combined)){
    assert.equal(s.split(combined).length-1,1)
    const marker=crop.new.slice('   if(d.annotationType===13)d.federBatch=true\n'.length,-'   const ed=await layer.deserialize(d)'.length)
    assert.ok(marker.includes('Symbol.for("feder.batchPageOrigin")'))
    const originalWithMarker=p.old.replace('   const ed=await layer.deserialize(d)',marker+'   const ed=await layer.deserialize(d)')
    assert.notEqual(originalWithMarker,p.old)
    original=original.replace(combined,originalWithMarker);continue
   }
  }
 }
 const was=s.split(p.old).length-1,now=s.split(p.new).length-1;assert.ok(now===1&&(was===0||p.new.includes(p.old)&&was===1)||now===0&&was===1,'one exact old/new anchor');if(now)original=original.replace(p.new,p.old);else fixed=fixed.replace(p.old,p.new)
 }return [original,fixed]}
const [beforePdf,afterPdf]=versions(packed,'build/pdf.mjs'),[beforeWeb,afterWeb]=versions(main,'web/feder.js')
function cut(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i,[a,b]);return s.slice(i,j)}
const settle=()=>new Promise(resolve=>setImmediate(resolve))
const validUrl='data:image/png;base64,sample',invalidUrl='data:image/png;base64,bad'
const text={annotationType:3,rect:[20,20,80,50],value:'H2O',fontSize:14,color:[0,0,0],federStyle:[[2,0x40000000]]}
const stamp={annotationType:13,rect:[100,100,140,130],bitmapUrl:validUrl,isSvg:false}
function model(pdf,web){
 const events=[],gates=[],refs=new Map(),registry=new Map(),attached=[],doc={},manager={},layer={div:{isConnected:true},drawLayer:{remove(){}},addUndoableEditor(ed){if(!ed.federBatch)events.push('ordinary undo')}}
 let nextId=0;const ui={getLayer:()=>layer,getEditor:id=>registry.get(id),register:e=>registry.set(e.id,e),addCommands:()=>events.push('ordinary undo'),imageManager:{getFromUrl:url=>{events.push(['decode',url]);return new Promise(resolve=>gates.push({url,resolve}))},deleteId(id){events.push(['release',id]);const n=refs.get(id);assert.ok(n>0,'release exactly one owned ref');refs.set(id,n-1)},isValidId:id=>refs.has(id)},enableWaiting(){},addShouldRescale(){},useNewAltTextWhenAddingImage:false,useNewAltTextFlow:false,a11yAlert(){},hcmFilter:'none'}
 Object.assign(manager,ui)
 class Base{
  static _l10nAlert={stamp:'stamp'}
  constructor(o){this.id='editor_'+(++nextId);this.parent=o.parent;this._uiManager=o.uiManager;this.pageDimensions=[595,842];this.parentDimensions=[595,842];this.isAttachedToDOM=false;this.div=null;this.deleted=false;this.width=0;this.height=0;this.x=0;this.y=0;this._isCopy=false}
  static async deserialize(data,parent,uiManager){const e=new this({parent,uiManager});e._isCopy=data.isCopy||false;return e}
  render(){this.div={hidden:false,isConnected:false,focus(){events.push('focus')},setAttribute(){}};return this.div}
  remove(){registry.delete(this.id);this.isAttachedToDOM=false;if(this.div)this.div.isConnected=false;this.deleted=true;const i=attached.indexOf(this);if(i>=0)attached.splice(i,1);events.push('removed')}
  createAltText(){} addContainer(){} setDims(){} fixAndSetPosition(){} _moveAfterPaste(){} _reportTelemetry(){} center(){}
 }
 const browser={createElement(tag){if(tag==='input')return{addEventListener(){},click(){events.push('file chooser')}};return{width:0,height:0,setAttribute(){},remove(){},getContext(){return{drawImage(){}}},toDataURL(){return validUrl}}}}
 const ctx={AnnotationEditor:Base,AnnotationEditorType:{STAMP:13},StampAnnotationElement:class{},document:browser,SupportedImageMimeTypes:{keys:()=>['image/png']},OutputScale:class{sx=1;sy=1},window:{},setTimeout,clearTimeout,console,ArrayBuffer,Float32Array,structuredClone}
 vm.createContext(ctx)
 vm.runInContext(cut(pdf,'class StampEditor extends AnnotationEditor {',';// ./src/display/editor/annotation_editor_layer.js')+'\nthis.StampEditor=StampEditor',ctx)
 layer.deserialize=async data=>data.annotationType===13?ctx.StampEditor.deserialize(data,layer,manager):{id:'editor_'+(++nextId),editorType:'freetext',data,isAttachedToDOM:false,deleted:false}
 manager.federReplace=(before,after)=>{events.push(['compound',after.length]);for(const e of after){registry.set(e.id,e);e.render?.();e.isAttachedToDOM=true;if(e.div)e.div.isConnected=true;attached.push(e)}}
 const app={pdfDocument:doc}
 Object.assign(ctx,{app,ui:()=>manager,batchBusy:0,sessionLayer:async()=>layer,clearMulti:()=>events.push('clearMulti'),clearPick:()=>events.push('clearPick'),markMany:eds=>events.push(['selected',eds.length]),changed:()=>events.push('changed'),tell:m=>events.push(['notice',m])})
 vm.runInContext(cut(web,'function validSelectionRect(','function selectedItems()'),ctx)
 function complete(ok=true){const gate=gates.shift();assert.ok(gate,'actual decoder pending');if(!ok){gate.resolve(null);return}const id='id_'+gate.url,n=refs.get(id)||0;refs.set(id,n+1);gate.resolve({id,bitmap:{width:12,height:8},isSvg:false})}
 const paste=data=>ctx.replaceMany([],data,0,1,0,0)
 return{ctx,app,events,gates,refs,attached,complete,paste,layer,manager}
}
let pass=0;async function test(name,f){await f();console.log('PASS',name);pass++}
await test('released mixed invalid decode attaches partial group; candidate waits and rejects before commit',async()=>{
 const old=model(beforePdf,beforeWeb);await old.paste([text,{...stamp,bitmapUrl:invalidUrl}]);assert.equal(old.attached.length,2);assert.ok(old.attached[1].div.hidden);old.complete(false);await settle();assert.equal(old.attached.length,1);assert.equal(old.attached[0].editorType,'freetext')
 const fixed=model(afterPdf,afterWeb),p=fixed.paste([text,{...stamp,bitmapUrl:invalidUrl}]);await settle();assert.equal(fixed.ctx.batchBusy,1);assert.equal(fixed.attached.length,0);assert.deepEqual(fixed.events,[['decode',invalidUrl]])
 fixed.complete(false);await p;assert.equal(fixed.ctx.batchBusy,0);assert.equal(fixed.attached.length,0);assert.equal(fixed.events.filter(e=>e==='changed'||e==='clearMulti'||e==='clearPick').length,0);assert.equal(fixed.events.filter(e=>e[0]==='notice').length,1)
})
await test('released missing Stamp URL opens chooser; candidate rejects malformed payload without chooser or partial text',async()=>{
 const {bitmapUrl,...missing}=stamp;const old=model(beforePdf,beforeWeb);await old.paste([text,missing]);assert.ok(old.events.includes('file chooser'));assert.equal(old.attached.length,2)
 const fixed=model(afterPdf,afterWeb);await fixed.paste([text,missing]);assert.equal(fixed.attached.length,0);assert.equal(fixed.gates.length,0);assert.ok(!fixed.events.includes('file chooser'));assert.equal(fixed.ctx.batchBusy,0)
})
await test('valid mixed paste decodes once before commit; visible Stamp and text enter one compound selection',async()=>{
 const fixed=model(afterPdf,afterWeb),p=fixed.paste([text,stamp]);await settle();assert.equal(fixed.attached.length,0);assert.equal(fixed.ctx.batchBusy,1);fixed.complete();await p
 assert.equal(fixed.attached.length,2);assert.equal(fixed.attached[1].div.hidden,false);assert.ok(fixed.attached[1].federBatch);assert.equal(fixed.refs.get('id_'+validUrl),1)
 assert.deepEqual(fixed.events.filter(e=>Array.isArray(e)),[['decode',validUrl],['compound',2],['selected',2]]);assert.ok(!fixed.events.includes('ordinary undo'));assert.equal(fixed.ctx.batchBusy,0)
})
await test('stale document during actual predecode releases detached image ref exactly once; never attaches',async()=>{
 const fixed=model(afterPdf,afterWeb),p=fixed.paste([text,stamp]);await settle();fixed.app.pdfDocument={};fixed.complete();await p
 assert.equal(fixed.attached.length,0);assert.equal(fixed.refs.get('id_'+validUrl),0);assert.deepEqual(fixed.events,[['decode',validUrl],['release','id_'+validUrl]]);assert.equal(fixed.ctx.batchBusy,0)
})
await test('later malformed image releases earlier decoded stamp without attaching any mixed member',async()=>{
 const fixed=model(afterPdf,afterWeb),p=fixed.paste([text,stamp,{...stamp,bitmapUrl:invalidUrl}]);await settle();fixed.complete();await settle();assert.equal(fixed.refs.get('id_'+validUrl),1);assert.equal(fixed.attached.length,0);fixed.complete(false);await p
 assert.equal(fixed.refs.get('id_'+validUrl),0);assert.equal(fixed.attached.length,0);assert.equal(fixed.events.filter(e=>e[0]==='release').length,1)
})
await test('ordinary nonbatch Stamp URL uses unchanged lazy decoder and ordinary undo',async()=>{
 const fixed=model(afterPdf,afterWeb),e=await fixed.ctx.StampEditor.deserialize(stamp,fixed.layer,fixed.manager);assert.equal(fixed.gates.length,0);fixed.manager.register(e);e.render();e.isAttachedToDOM=true;e.div.isConnected=true;assert.equal(e.div.hidden,true);assert.equal(fixed.gates.length,1);fixed.complete();await settle();assert.equal(e.div.hidden,false);assert.ok(fixed.events.includes('ordinary undo'));assert.equal(fixed.refs.get('id_'+validUrl),1)
 e.remove();assert.equal(fixed.refs.get('id_'+validUrl),0)
})
console.log('TOTAL',pass,'actual extracted mixed Stamp transaction/decode checks.')
