const vm=require('node:vm'),assert=require('node:assert/strict'),fs=require('node:fs')
const code=fs.readFileSync('web/feder.js','utf8')
const first=code.indexOf('let fedActivationKey=null'),last=code.indexOf("window.addEventListener('blur',()=>fedActivationKey=null)",first)
assert(first>=0&&last>first)
const handlers=new Map(),window={addEventListener:(kind,fn)=>handlers.set(kind,fn)}
const doc={activeElement:null,dialog:false,querySelector:()=>doc.dialog?{}:null}
let clicks=0
const button={disabled:false,closest:sel=>sel==='#fed button'?button:null,click:()=>{clicks++;doc.activeElement=other}}
const other={closest:()=>null}
doc.activeElement=button
vm.runInNewContext(code.slice(first,last)+"window.addEventListener('blur',()=>fedActivationKey=null)",{window,document:doc})
function event(kind,opts={}){
 const e={key:'Enter',target:doc.activeElement,defaultPrevented:false,isComposing:false,ctrlKey:false,altKey:false,metaKey:false,shiftKey:false,repeat:false,...opts,preventDefault(){this.defaultPrevented=true},stopImmediatePropagation(){this.stopped=true}}
 handlers.get(kind)(e);return e
}
assert(event('keydown').stopped);assert.equal(clicks,1)
assert(event('keyup').stopped);assert.equal(clicks,1)
doc.activeElement=button
assert(event('keydown',{key:' ',repeat:true}).stopped);assert.equal(clicks,1)
assert(!event('keydown',{ctrlKey:true}).stopped)
assert(!event('keydown',{shiftKey:true}).stopped)
assert(!event('keydown',{isComposing:true}).stopped)
doc.dialog=true;assert(!event('keydown').stopped);doc.dialog=false
button.disabled=true;assert(!event('keydown').stopped);button.disabled=false
assert(event('keydown',{key:' '}).stopped);assert.equal(clicks,2)
assert(event('keyup',{key:' '}).stopped);assert.equal(clicks,2)
assert(!event('keyup',{key:'Enter'}).stopped)
console.log('ACCESSKEY source logic PASS: focus-scoped Enter and Space, no repeat or matching keyup activation, modifiers/IME/modal/disabled bypass')
