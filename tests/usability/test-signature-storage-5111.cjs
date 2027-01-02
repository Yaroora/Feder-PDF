"use strict";
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const source=require('node:child_process').execFileSync('python',['-c','import sys,zipfile;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("build/pdf.mjs"))',require('node:path').join(__dirname,'../../site.zip')],{encoding:'utf8',maxBuffer:16*1024*1024});
const add=source.slice(source.indexOf('  addToAnnotationStorage(editor) {'),source.indexOf('  a11yAlert(messageId',source.indexOf('  addToAnnotationStorage(editor) {')));
const start=source.indexOf('class SignatureEditor extends DrawingEditor');
const sig=source.slice(source.indexOf('  serialize(isForCopying = false)',start),source.indexOf('  static deserializeDraw(',start));
const {Storage,Signature}=vm.runInNewContext(`(()=>{
 class Storage{
 #annotationStorage;
 constructor(map){this.#annotationStorage=map}
 ${add}
 }
 class DrawingEditor {
 constructor(o){Object.assign(this,o);this._drawingOptions={"stroke-width":2}}
 isEmpty(){return this.empty??false}
 serialize(isForCopying){return {rect:[1,2,3,4],pageIndex:0}}
 serializeDraw(isForCopying){if(!this._drawOutlines)throw new Error("missing outlines");return {lines:[[1,2,3,4]],points:[[1,2,3,4]]}}
 addComment(){}
 }
 class SignatureEditor extends DrawingEditor{
 #isExtracted=false;#signatureUUID="qa";#description="synthetic";
 ${sig}
 }
 return {Storage,Signature:SignatureEditor};
})()`);
let count=0;function test(label,f){f();console.log('PASS '+label);count++}
const map=new Map;map.setValue=(key,value)=>map.set(key,value);const manager=new Storage(map),pending=new Signature({id:"p",editorType:"signature",annotationElementId:null,_drawId:null,_drawOutlines:null});
test('pending dialog placeholder is not registered',()=>{manager.addToAnnotationStorage(pending);assert.equal(map.has("p"),false)});
test('pending placeholder serialization returns null in both modes',()=>{assert.equal(pending.serialize(),null);assert.equal(pending.serialize(true),null)});
test('unrelated Ink still registers',()=>{const e={id:"ink",editorType:"ink",isEmpty:()=>false};manager.addToAnnotationStorage(e);assert.equal(map.get("ink"),e)});
test('ordinary empty editor still omitted',()=>{const e={id:"empty",editorType:"freetext",isEmpty:()=>true};manager.addToAnnotationStorage(e);assert.equal(map.has("empty"),false)});
test('same placeholder after geometry creation registers',()=>{pending._drawId=42;pending._drawOutlines={};manager.addToAnnotationStorage(pending);assert.equal(map.get("p"),pending)});
test('completed signature serializes actual lines',()=>{const s=pending.serialize();assert.equal(s.isSignature,true);assert.equal(s.lines.length,1);assert.equal(s.thickness,2)});
test('completed copy preserves points and template UUID',()=>{const s=pending.serialize(true);assert.equal(s.paths.points.length,1);assert.equal(s.uuid,"qa");assert.equal(s.isCopy,true)});
test('imported populated signature is registered and serializable',()=>{const e=new Signature({id:"persisted",editorType:"signature",annotationElementId:"1R",_drawId:43,_drawOutlines:{}});manager.addToAnnotationStorage(e);assert.equal(map.get("persisted"),e);assert.equal(e.serialize().isSignature,true)});
test('missing geometry with persisted identity is not silently dropped',()=>{const e=new Signature({id:"bad",editorType:"signature",annotationElementId:"2R",_drawId:null,_drawOutlines:null});manager.addToAnnotationStorage(e);assert.equal(map.get("bad"),e);assert.throws(()=>e.serialize(),/missing outlines/)});
test('partially materialized missing geometry is not silently dropped',()=>{const e=new Signature({id:"partial",editorType:"signature",annotationElementId:null,_drawId:15,_drawOutlines:null});manager.addToAnnotationStorage(e);assert.equal(map.get("partial"),e);assert.throws(()=>e.serialize(),/missing outlines/)});
test('actual addSignature still registers after _addOutlines',()=>{const a=source.slice(source.indexOf('  addSignature(data,',start),source.indexOf('  getFromImage(bitmap)',start));assert(a.indexOf('this._addOutlines')>=0);assert(a.indexOf('this._uiManager.addToAnnotationStorage(this)')>a.indexOf('this._addOutlines'))});
console.log(`TOTAL ${count} pass 0 fail`);
