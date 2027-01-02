const fs=require('node:fs'),assert=require('node:assert/strict'),vm=require('node:vm'),cp=require('node:child_process')
const path=require('node:path')
const base=process.argv[2]||path.join(__dirname,'../../site.zip')
const src=base.endsWith('.zip')?cp.execFileSync('python',['-c','import sys,zipfile;sys.stdout.buffer.write(zipfile.ZipFile(sys.argv[1]).read("build/pdf.mjs"))',base],{encoding:'utf8',maxBuffer:16*1024*1024}):fs.readFileSync(base,'utf8')
function between(start,end){const a=src.indexOf(start);assert(a>=0,start);const b=src.indexOf(end,a+start.length);assert(b>a,end);return src.slice(a,b)}
const focus=between('  focus() {\n    if (this.div && !this.div.contains(document.activeElement)) {','  unselect() {')
const move=between('  moveInDOM() {','  _setParentAndPosition(')
const layer=between('  moveEditorInDOM(editor','  addOrRebuild(editor)')
let intent=1,serial=0,timers=new Map(),reorders=0,focuses=0
const outside={id:'toolbar',isConnected:true}
const document={activeElement:outside}
const signal={}
const ctx=vm.createContext({document,federModeIntent:()=>intent,setTimeout(fn){timers.set(++serial,fn);return serial},clearTimeout(i){timers.delete(i)},reorder(){reorders++;document.activeElement=outside}})
vm.runInContext('class Editor{#moveInDOMTimeout=null;'+focus+move+'};class Layer{#editorFocusTimeoutId=null;#uiManager={_signal:{}};#accessibilityManager={moveElementInDOM(){reorder();return 42}};'+layer+'};globalThis.Editor=Editor;globalThis.Layer=Layer',ctx)
function fixture(){
 timers.clear();reorders=focuses=0;intent=1;document.activeElement=outside
 const ed=new ctx.Editor(),l=new ctx.Layer()
 const handlers=[]
 const focusNode={isConnected:true,focus(){focuses++;document.activeElement=this;handlers.splice(0).forEach(fn=>fn())}}
 Object.assign(ed,{editorType:'ink',isAttachedToDOM:true,parent:l,_focusEventsAllowed:true,div:{isConnected:true,contains(n){return n===this||n===focusNode},addEventListener(type,fn){assert.equal(type,'focusin');handlers.push(fn)},focus(){focuses++;document.activeElement=this;handlers.splice(0).forEach(fn=>fn())}}})
 return {ed,l,focusNode}
}
function one(){const next=timers.entries().next().value;assert(next);timers.delete(next[0]);next[1]()}
let pass=0
function test(name,fn){fn();pass++;console.log('PASS FOCUS INTENT '+name)}
test('ordinary editor focus preserved',()=>{const {ed}=fixture();ed.focus();one();assert.equal(focuses,1);assert.equal(document.activeElement,ed.div)})
test('stale editor focus cannot select previous tool',()=>{const {ed}=fixture();ed.focus();intent++;one();assert.equal(focuses,0);assert.equal(document.activeElement,outside)})
test('disconnected editor ignored',()=>{const {ed}=fixture();ed.focus();ed.div.isConnected=false;one();assert.equal(focuses,0)})
test('replaced editor node ignored',()=>{const {ed}=fixture();ed.focus();ed.div={isConnected:true};one();assert.equal(focuses,0)})
test('stale outer reorder still updates accessibility without restoring focus',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();intent++;one();assert.equal(reorders,1);assert.equal(ed._structTreeParentId,42);assert.equal(timers.size,0);assert.equal(ed._focusEventsAllowed,true);assert.equal(focuses,0)})
test('same-intent reorder restores editor focus and event flag',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();one();assert.equal(ed._focusEventsAllowed,false);one();assert.equal(focuses,1);assert.equal(document.activeElement,focusNode);assert.equal(ed._focusEventsAllowed,true)})
test('stale inner reorder does not steal focus and resets suppression',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();one();assert.equal(ed._focusEventsAllowed,false);intent++;one();assert.equal(focuses,0);assert.equal(ed._focusEventsAllowed,true);assert.equal(document.activeElement,outside)})
test('reparent after reorder cannot restore obsolete focus',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();one();ed.parent=new ctx.Layer();one();assert.equal(focuses,0);assert.equal(ed._focusEventsAllowed,true)})
test('disconnected focus node after reorder resets suppression',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();one();focusNode.isConnected=false;one();assert.equal(focuses,0);assert.equal(ed._focusEventsAllowed,true)})
test('multiple movement timers coalesce without losing geometry',()=>{const {ed,focusNode}=fixture();document.activeElement=focusNode;ed.moveInDOM();ed.moveInDOM();assert.equal(timers.size,1);one();one();assert.equal(reorders,1);assert.equal(focuses,1)})
console.log('FOCUS INTENT TOTAL '+pass+' pass 0 fail')
