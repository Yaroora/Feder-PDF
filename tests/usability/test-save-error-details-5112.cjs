// Execute the actual isolated production helpers with a minimal DOM/clipboard.
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm')
const src=fs.readFileSync(process.argv[2]||require('path').join(__dirname,'../../web/feder.js'),'utf8').replace(/\r\n/g,'\n')
const helper=src.slice(src.indexOf('let saveErrorOwner=null'),src.indexOf('await app.initializedPromise'))
const combined=src.includes('function resetSaveIntents()')
const fail=src.slice(src.indexOf(combined?(src.includes('function sameSaveDocument(')?'function sameSaveDocument(':'function resetSaveIntents()'):'function fail(message,owner='),src.indexOf('// Save Copy has its own queued intent.'))
assert.ok(helper.startsWith('let saveErrorOwner=null')&&fail.includes('function fail('))
let document,events=[],clipboard=[]
class Element{
 constructor(tag){this.tagName=tag.toUpperCase();this.children=[];this.attrs={};this.handlers={};this.textContent='';this.value='';this.hidden=false;this.isConnected=true}
 setAttribute(k,v){this.attrs[k]=v}
 append(...nodes){for(const n of nodes){n.parent=this;this.children.push(n)}}
 contains(e){return this===e||this.children.some(c=>c.contains(e))}
 querySelector(s){if((s.startsWith('#')&&this.id===s.slice(1))||this.tagName.toLowerCase()===s)return this;for(const c of this.children){const r=c.querySelector(s);if(r)return r}return null}
 closest(s){return s==='dialog,[inert]'&&this.inert?this:null}
 addEventListener(k,f){this.handlers[k]=f}
 focus(){let before=document.activeElement;document.activeElement=this;for(let p=this;p;p=p.parent)p.handlers.focusin?.({relatedTarget:before})}
 select(){this.selectionStart=0;this.selectionEnd=this.value.length}
 remove(){this.isConnected=false;if(this.parent)this.parent.children=this.parent.children.filter(n=>n!==this);if(this.contains(document.activeElement))document.activeElement=document.body}
}
const docA={},docB={},app={pdfDocument:docA}
const body=new Element('body'),previous=new Element('input'),toast=new Element('aside')
body.append(previous,toast);document={body,activeElement:previous,createElement:t=>new Element(t),querySelector:s=>s==='dialog[open]'?null:body.querySelector(s)}
let context={document,app,toast,navigator:{clipboard:{writeText:async s=>clipboard.push(s)}},tr:s=>s,timer:1,delay:2,
 releaseStructureSave:()=>events.push('release'),trace:s=>events.push(s),clearSaveReceipt:()=>events.push('receipt'),status:s=>events.push(s),
 tell:s=>{toast.textContent=s;toast.hidden=false;events.push('tell')},clearTimeout:()=>{},
 job:{sourceDoc:docA,fileGeneration:1},fileOpenGeneration:1,fileOriginalReady:()=>true,saveOwnerGeneration:1,saveIntentGeneration:1,manualSaveGeneration:1,manualSaveDoc:docA,manualSave:true,busy:true,closing:true,again:true,queuedCopy:true,saveOwnerDoc:docA,saveIntentDoc:docA,
 schedule:()=>events.push('schedule'),drainSaveRequests:()=>{throw Error('Unexpected new-document intent')}}
vm.createContext(context);vm.runInContext(helper+fail,context)
const run=s=>vm.runInContext(s,context)
context.a=docA;context.b=docB
const card=()=>body.querySelector('#federSaveError'),detail=()=>card()?.querySelector('textarea'),copy=()=>card()?.querySelector('#federSaveErrorCopy'),close=()=>card()?.querySelector('#federSaveErrorClose')
const message='Exact private local recovery C:\\Synthetic\\.Feder-recovery-fff.pdf <not markup>'
context.message=message;let pass=0
function check(ok,label){assert.ok(ok,label);console.log('PASS',label);pass++}
;(async()=>{
 check(run('showSaveError(b,message)')===false&&!card(),'noncurrent source never creates details')
 run('fail(message)')
 check(card()&&detail().value===message&&detail().readOnly&&document.activeElement===previous,'matching native save error exact text and original focus')
 check(!context.busy&&!context.job&&!context.closing&&!context.again&&!context.queuedCopy&&events.includes('Dateiaktion fehlgeschlagen')&&!events.includes(message),'save settlement preserved; private detail not traced')
 check(toast.hidden&&clipboard.length===0,'no duplicate visible toast or automatic copy')
 run('clearSaveError(b)')
 check(card(),'unrelated save owner cannot clear details')
 context.tell('ordinary notice')
 check(!toast.hidden&&toast.textContent==='ordinary notice'&&detail().value===message,'ordinary transient notice independent')
 copy().focus();await copy().onclick()
 check(clipboard.length===1&&clipboard[0]===message&&copy().textContent==='Kopiert','explicit copy writes exact text only')
 context.navigator.clipboard.writeText=async()=>{throw Error('denied')};await copy().onclick()
 check(document.activeElement===detail()&&detail().selectionStart===0&&detail().selectionEnd===message.length,'denied clipboard selects entire readonly field')
 close().focus();close().onclick()
 check(!card()&&document.activeElement===previous&&toast.textContent==='ordinary notice','dismiss restores actual prior control and preserves unrelated notice')
 run('showSaveError(a,message)')
 context.toast.hidden=true;context.toast.textContent=message
 run('clearSaveError(a)')
 check(!card()&&toast.textContent==='','matching clear removes retained hidden error path')
 run('showSaveError(a,message)')
 let resolve;context.navigator.clipboard.writeText=()=>new Promise(r=>resolve=r)
 const pending=copy().onclick();run('clearSaveError(a)')
 context.app.pdfDocument=docB;run("showSaveError(b,'new error')")
 resolve();await pending
 check(detail().value==='new error'&&copy().textContent==='Kopieren','late clipboard completion cannot modify another error')
 run('clearSaveError(a)')
 check(detail().value==='new error','old save success cannot clear replacement document error')
 run('clearSaveError(b,false)')
 check(!card(),'document replacement leaves no stale details')
 context.job={sourceDoc:docA,fileGeneration:1};context.saveOwnerGeneration=1;context.saveIntentGeneration=1;context.fileOpenGeneration=2;context.saveOwnerDoc=docA;context.saveIntentDoc=docA;context.busy=true;run('fail(message)')
 check(!card()&&!toast.hidden&&toast.textContent===message&&!context.busy&&(!combined||context.saveOwnerDoc===null&&context.saveIntentDoc===null&&events.includes('schedule')),'stale failure settles exact old owner and retains legacy notice only, not wrong-document detail')
 console.log('SAVE ERROR DETAILS TOTAL',pass,'pass 0 fail')
})().catch(e=>{console.error(e);process.exitCode=1})
