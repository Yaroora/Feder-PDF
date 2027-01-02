import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {inflateRawSync} from 'node:zlib'
const here=path.dirname(fileURLToPath(import.meta.url)),root=process.argv[2]||path.resolve(here,'../..')
const manifest=JSON.parse(fs.readFileSync(path.join(root,'failed-batch-attach-5112.json'),'utf8'))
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
let original=packed,fixed=packed
for(const p of manifest){const was=packed.split(p.old).length-1,now=packed.split(p.new).length-1;assert.equal(was+now,1);if(was)fixed=fixed.replace(p.old,p.new);else original=original.replace(p.new,p.old)}
function cut(s,a,b){const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i,[a,b]);return s.slice(i,j)}
function model(s){
 const managerMethods=cut(s,'  federReplace(before,after){','    federDefaults(')+cut(s,'  #addEditorToLayer(editor) {','  setActiveEditor(editor)')
 const layerMethods=(s.includes('  federDiscardFailedBatch(editor) {')?cut(s,'  federDiscardFailedBatch(editor) {','  add(editor) {'):'')+cut(s,'  add(editor) {','  moveEditorInDOM(editor, restoreFocus = true)')
 const C=vm.runInNewContext(`class Manager {
 #allEditors=new Map();#allLayers=new Map();#annotationStorage=new (class extends Map{remove(id){this.delete(id)}})();#selectedEditors=new Set();#editorsToRescale=new Set();#activeEditor=null;
 constructor(){this.history=[]}
 setLayer(l){this.#allLayers.set(0,l)}
 addEditor(e){this.#allEditors.set(e.id,e)}
 addToAnnotationStorage(e){this.#annotationStorage.set(e.id,e)}
 removeEditor(e){this.#allEditors.delete(e.id);this.#annotationStorage.delete(e.id);this.#editorsToRescale.delete(e)}
 addShouldRescale(e){this.#editorsToRescale.add(e)}
 unselectAll(){}
 addCommands(c){c.cmd();this.history.push(c)}
 inspect(){return {ids:[...this.#allEditors.keys()],storage:[...this.#annotationStorage.keys()],rescale:[...this.#editorsToRescale].map(e=>e.id),history:this.history.length}}
 ${managerMethods}
 }
 class Layer {
 #uiManager;#editors=new Map();#isEnabling=false;#accessibilityManager={removePointerInTextLayer:e=>{if(!e)throw Error('null accessibility element')}};
 constructor(m){this.#uiManager=m;this.div={append(){}}}
 changeParent(e){e.parent=this}
 attach(e){this.#editors.set(e.id,e)}
 addOrRebuild(e){this.add(e)}
 remove(e){this.#editors.delete(e.id);this.#uiManager.removeEditor(e);e.div?.remove();e.isAttachedToDOM=false}
 inspect(){return [...this.#editors.keys()]}
 ${layerMethods}
 }
 [Manager,Layer]`,{console})
 const [M,L]=C,m=new M(),l=new L(m);m.setLayer(l)
 function editor(id,stage=null,existingId=null){
  const ed={id,pageIndex:0,federBatch:!existingId,annotationElementId:existingId,isAttachedToDOM:false,div:null,parent:l,
   render(){if(stage==='before')throw Error('injected render before DOM');this.div={removed:false,remove(){this.removed=true}};m.addShouldRescale(this);if(stage==='inside')throw Error('injected render after DOM');return this.div},
   get contentDiv(){return this.div},fixAndSetPosition(){},onceAdded(){},_reportTelemetry(){if(stage==='after')throw Error('injected render after storage')},remove(){l.remove(this)}}
  return ed
 }
 return {m,l,editor,inspect:()=>JSON.parse(JSON.stringify({manager:m.inspect(),layer:l.inspect()}))}
}
let pass=0;function test(name,f){f();console.log('PASS',name);pass++}
test('released initial clone render failure leaves phantom registered; fix removes exact partial clone and rolls back prior add',()=>{
 for(const stage of ['before','inside','after']){
  for(const s of [original,fixed]){
   const q=model(s),originalEd=q.editor('original',null,'source-pdf-id');q.l.add(originalEd);const good=q.editor('good'),bad=q.editor('bad',stage)
   assert.throws(()=>q.m.federReplace([], [good,bad]),/injected render/)
   if(s===original){assert.ok(q.inspect().manager.ids.includes('bad'));assert.ok(q.inspect().layer.includes('bad'));assert.equal(q.inspect().manager.history,0);continue}
   assert.deepEqual(q.inspect(),{manager:{ids:['original'],storage:['original'],rescale:['original'],history:0},layer:['original']})
   assert.equal(originalEd.isAttachedToDOM,true);assert.equal(bad.isAttachedToDOM,false);if(bad.div)assert.equal(bad.div.removed,true)
  }
 }
})
test('failed new replacement never removes original before all clone attachment succeeds',()=>{
 const q=model(fixed),old=q.editor('old',null,'existing-annotation-id');q.l.add(old)
 const bad=q.editor('bad','after');assert.throws(()=>q.m.federReplace([old],[bad]),/injected render/)
 assert.deepEqual(q.inspect(),{manager:{ids:['old'],storage:['old'],rescale:['old'],history:0},layer:['old']});assert.equal(old.annotationElementId,'existing-annotation-id')
})
test('successful compound add and ordinary undo/redo still preserve editor identities',()=>{
 const q=model(fixed),a=q.editor('a'),b=q.editor('b');q.m.federReplace([], [a,b]);assert.deepEqual(q.inspect().manager.ids,['a','b']);assert.equal(q.m.history.length,1)
 q.m.history[0].undo();assert.deepEqual(q.inspect().manager.ids,[]);q.m.history[0].cmd();assert.deepEqual(q.inspect().manager.ids,['a','b']);assert.equal(a.isAttachedToDOM,true);assert.equal(b.isAttachedToDOM,true)
})
test('already-existing PDF annotation ID is intentionally outside new-clone discard scope',()=>{
 const q=model(fixed),imported=q.editor('imported','inside','existing-id');assert.throws(()=>q.m.federReplace([],[imported]),/injected render/)
 assert.equal(imported.annotationElementId,'existing-id');assert.ok(q.inspect().manager.ids.includes('imported'))
})
console.log('TOTAL',pass,'actual extracted initial batch registration rollback checks.')
