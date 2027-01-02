import fs from 'node:fs'
import assert from 'node:assert/strict'
import {execFileSync} from 'node:child_process'
import {fileURLToPath} from 'node:url'
const root=fileURLToPath(new URL('../..',import.meta.url))
const text=process.argv[2]?fs.readFileSync(process.argv[2],'utf8'):execFileSync('python',['-c','from zipfile import ZipFile;import sys;z=ZipFile(sys.argv[1]);sys.stdout.buffer.write(z.read(next(n for n in z.namelist() if n.endswith("/viewer.mjs"))))',root+'/site.zip'],{encoding:'utf8',maxBuffer:32*1024*1024})
const a=text.indexOf('class OverlayManager {'),b=text.indexOf(';// ./web/base_tree_viewer.js',a);assert.ok(a>=0&&b>a)
const {OverlayManager,PasswordPrompt}=Function('PasswordResponses',text.slice(a,b)+'\nreturn {OverlayManager,PasswordPrompt}')({INCORRECT_PASSWORD:2})
class Element{
 handlers=new Map();attrs=new Map();value='';open=false;shows=0
 addEventListener(name,fn){const list=this.handlers.get(name)||[];list.push(fn);this.handlers.set(name,list)}
 fire(name,event={target:this,preventDefault(){}}){for(const fn of this.handlers.get(name)||[])fn(event)}
 setAttribute(k,v){this.attrs.set(k,v)}
 focus(){}
 showModal(){this.open=true;this.shows++}
 close(){this.open=false;queueMicrotask(()=>this.fire('close'))}
 click(){this.fire('click')}
}
function fixture(){
 const overlays=new OverlayManager()
 const dialog=new Element(),label=new Element(),input=new Element(),submitButton=new Element(),cancelButton=new Element()
 const prompt=new PasswordPrompt({dialog,label,input,submitButton,cancelButton},overlays)
 return {overlays,prompt,dialog,label,input,submitButton,cancelButton}
}
const tick=()=>new Promise(r=>setImmediate(r))
let pass=0
function check(label,fn){fn();console.log('PASS PASSWORD OWNER '+label);pass++}
const f=fixture();let alive=true,errors=0,strings=0
const owner=()=>alive
await f.prompt.setUpdateCallback(value=>{if(value instanceof Error)errors++;else strings++},1,owner)
const delayed=f.prompt.open(owner);alive=false;await delayed
check('stale owner after actual PasswordPrompt open await never displays a dialog',()=>{assert.equal(f.dialog.shows,0);assert.equal(f.dialog.open,false);assert.equal(strings,0);assert.equal(errors,1)})
const g=fixture();let got=[];const current=()=>true
await g.prompt.setUpdateCallback(x=>got.push(x),1,current);await g.prompt.open(current)
check('actual current password prompt still opens and labels normally',()=>{assert.equal(g.dialog.open,true);assert.equal(g.label.attrs.get('data-l10n-id'),'pdfjs-password-label')})
g.input.value='synthetic';g.submitButton.click();await tick()
check('actual current input invokes exact callback once and closes',()=>{assert.deepEqual(got,['synthetic']);assert.equal(g.dialog.open,false)})
await g.prompt.setUpdateCallback(x=>got.push(x),2,current);await g.prompt.open(current)
check('wrong-password retry still indicates incorrect password',()=>assert.equal(g.label.attrs.get('data-l10n-id'),'pdfjs-password-invalid'))
g.input.value='synthetic-retry';g.submitButton.click();await tick()
check('retry accepts current input once without old close callback',()=>assert.deepEqual(got,['synthetic','synthetic-retry']))
const h=fixture();let oldAlive=true,oldCallback=[],queued=[]
const oldOwner=()=>oldAlive
await h.prompt.setUpdateCallback(x=>oldCallback.push(x),1,oldOwner);await h.prompt.open(oldOwner)
const queuedSet=h.prompt.setUpdateCallback(x=>queued.push(x),2,oldOwner),queuedOpen=h.prompt.open(oldOwner)
oldAlive=false;await h.prompt.close();await queuedSet;await queuedOpen;await tick()
check('queued old callback/open waiting previous capability cannot reopen after replacement',()=>{assert.equal(h.dialog.shows,1);assert.equal(h.dialog.open,false);assert.equal(oldCallback.filter(x=>x instanceof Error).length,1);assert.equal(queued.length,0)})
const i=fixture(),other=new Element();await i.overlays.register(other);await i.overlays.open(other)
let canShow=true;const forcing=i.overlays.open(i.dialog,()=>canShow);canShow=false;await forcing
check('stale forced overlay cannot show after previous overlay close await',()=>{assert.equal(other.open,false);assert.equal(i.dialog.shows,0)})
const j=fixture();let owns=true,received=[];const ownerJ=()=>owns
await j.prompt.setUpdateCallback(x=>received.push(x),1,ownerJ);await j.prompt.open(ownerJ);owns=false
j.input.value='do-not-deliver-stale';j.submitButton.click();await tick()
check('stale active prompt string never reaches previous loading callback',()=>{assert.equal(received.length,0);assert.equal(j.dialog.open,false)})
const freshOwner=()=>true;await j.prompt.setUpdateCallback(x=>received.push(x),1,freshOwner);await j.prompt.open(freshOwner);j.input.value='fresh';j.submitButton.click();await tick()
check('new current prompt works after stale input cleanup',()=>assert.deepEqual(received,['fresh']))
const k=fixture(),overlayOwner=()=>true;let afterFailure=0
await k.prompt.setUpdateCallback(()=>afterFailure++,1,overlayOwner);k.overlays.open=async()=>{throw Error('synthetic overlay failure')}
await assert.rejects(k.prompt.open(overlayOwner),/synthetic overlay failure/);k.input.value='unused-synthetic';k.submitButton.click();await tick()
check('failed overlay clears exact callback instead of retaining stale loading owner',()=>assert.equal(afterFailure,0))
console.log('PASSWORD OWNER TOTAL '+pass+' pass 0 fail')
