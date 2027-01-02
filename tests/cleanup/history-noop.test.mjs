import assert from 'node:assert/strict'
import fs from 'node:fs'
import vm from 'node:vm'
const original=fs.readFileSync(process.argv[2],'utf8').replace(/\r\n/g,'\n')
const candidate=fs.readFileSync(process.argv[3],'utf8').replace(/\r\n/g,'\n')
function engine(src){
 const ci=src.indexOf('class CommandManager {'),ce=src.indexOf('\nclass ',ci+1)
 const ui=src.indexOf('class AnnotationEditorUIManager {'),a=src.indexOf('  undo() {',ui),b=src.indexOf('  addCommands(params) {',a)
 assert(ci>=0&&ce>ci&&ui>ce&&a>ui&&b>a)
 const marks=[],states=[],hidden=[]
 const M=vm.runInNewContext(src.slice(ci,ce)+'\nCommandManager')
 const UI=vm.runInNewContext('class Ui { #commandManager; constructor(m){this.#commandManager=m;this._editorUndoBar={hide:()=>hidden.push(true)}} #dispatchUpdateStates(s){states.push({...s})} #isEmpty(){return false} '+src.slice(a,b)+'}\nUi',{federModified:()=>marks.push('dirty'),hidden,states})
 const m=new M(),u=new UI(m)
 return {m,u,marks,states,hidden}
}
let pass=0;const test=(label,f)=>{f();console.log('PASS HISTORY NOOP '+label);pass++}
test('baseline actual manager empty undo and redo incorrectly mark PDF dirty',()=>{const e=engine(original);e.u.undo();e.u.redo();assert.equal(e.marks.length,2);assert.equal(e.m.hasSomethingToUndo(),false);assert.equal(e.m.hasSomethingToRedo(),false)})
test('candidate empty undo and redo still dispatch/hide but never dirty',()=>{const e=engine(candidate);e.u.undo();e.u.redo();assert.equal(e.marks.length,0);assert.equal(e.hidden.length,1);assert.equal(e.states.length,2);for(const s of e.states){assert.equal(s.hasSomethingToUndo,false);assert.equal(s.hasSomethingToRedo,false)}})
test('actual successful undo/redo still mutate exact values and mark dirty once',()=>{const e=engine(candidate);let x=0;e.m.add({cmd:()=>x=12,undo:()=>x=0,mustExec:true});assert.equal(x,12);e.u.undo();assert.equal(x,0);assert.equal(e.marks.length,1);e.u.undo();assert.equal(e.marks.length,1);e.u.redo();assert.equal(x,12);assert.equal(e.marks.length,2);e.u.redo();assert.equal(e.marks.length,2)})
test('actual throwing undo/redo remain conservatively dirty and recover cursor',()=>{const e=engine(candidate);let fail=true,x=12;e.m.add({cmd:()=>{if(fail)throw Error('redo');x=12},undo:()=>{if(fail)throw Error('undo');x=0}});assert.throws(()=>e.u.undo(),/undo/);assert.equal(e.marks.length,1);assert(e.m.hasSomethingToUndo());fail=false;e.u.undo();assert.equal(x,0);fail=true;assert.throws(()=>e.u.redo(),/redo/);assert.equal(e.marks.length,3);assert(e.m.hasSomethingToRedo());fail=false;e.u.redo();assert.equal(x,12);assert.equal(e.marks.length,4)})
console.log('HISTORY NOOP TOTAL '+pass+' pass 0 fail')
