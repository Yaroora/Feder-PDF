import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
import {performance} from 'node:perf_hooks'

const src=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const before=process.argv[2]?fs.readFileSync(process.argv[2],'utf8').replace(/\r\n/g,'\n'):null
const extract=(s,a,b)=>{
 const i=s.indexOf(a),j=s.indexOf(b,i)
 assert.ok(i>=0&&j>i,'exact production source anchors')
 return s.slice(i,j)
}
const plain=x=>JSON.parse(JSON.stringify(x))
let pass=0
function check(name,fn){fn();console.log('PASS',name);pass++}

const paletteSource=extract(src,'function loadPenParams(raw){','let tool=')
function palette(raw){
 const ctx={localStorage:{federPens:raw},colors:Array(16),pastels:Array(16)}
 return plain(vm.runInNewContext(paletteSource+';params',ctx))
}
check('malformed and missing palette load the default startup state',()=>{
 for(const raw of [undefined,'','{','null','"foo"','[]','{"pen":null,"mark":{}}','{"pen":[],"mark":[99,1]}'])
  assert.deepEqual(palette(raw),{pen:[0,2],mark:[6,12]},String(raw))
})
check('valid preferences preserve exact colors, widths and independent fields',()=>{
 assert.deepEqual(palette('{"pen":[15,8],"mark":[0,24]}'),{pen:[15,8],mark:[0,24]})
 assert.deepEqual(palette('{"pen":[7,2.5],"mark":[1,10]}'),{pen:[7,2.5],mark:[1,10]})
 assert.deepEqual(palette('{"pen":[2,99],"mark":[-1,19]}'),{pen:[2,2],mark:[6,19]})
 assert.deepEqual(palette('{"pen":[1,null],"mark":["3",8]}'),{pen:[1,2],mark:[6,8]})
 assert.deepEqual(palette('{"pen":[1,1e309],"mark":[3,1e309]}'),{pen:[1,2],mark:[3,12]})
})
if(before)check('released malformed palette fails its actual startup expression; candidate recovers',()=>{
 const line=before.match(/^const params=JSON.parse\(.+$/m)?.[0];assert.ok(line)
 assert.throws(()=>vm.runInNewContext(line,{localStorage:{federPens:'{'}}),{name:'SyntaxError'})
 assert.throws(()=>vm.runInNewContext(line+';params.pen[0]',{localStorage:{federPens:'null'}}),{name:'TypeError'})
 assert.equal(palette('{').pen[0],0)
})

function panelScenario(s,{opened=false,anchor=false,pending=null,action=false,restore=false,attached=true,disabled=false,repeat=1,history=false,paged=false}={}){
 let writes=0,focus=0,messages=[]
 const b={isConnected:attached,disabled,setAttribute(k,v){assert.equal(k,'aria-expanded');assert.equal(v,'false');writes++},focus(o){assert.equal(o.preventScroll,true);focus++}}
 const panel={_hidden:!opened,get hidden(){return this._hidden},set hidden(v){this._hidden=v;writes++},removeAttribute(){writes++}}
 const historyButton=history&&anchor?b:{}
 const ctx={panel,panelAnchor:anchor?b:null,panelKeyAction:action?()=>{}:null,pendingHistory:pending?{...pending}:null,FEDER_HISTORY_PAGES:paged,$:id=>{assert.equal(id,'history');return historyButton},send:m=>messages.push(m)}
 vm.runInNewContext(extract(s,'function cancelHistory(){','function requestHistory(')+extract(s,'function hide(restoreFocus=false){',"panel.addEventListener('focusout'"),ctx)
 for(let n=0;n<repeat;n++)ctx.hide(restore)
 return {writes,focus,hidden:panel.hidden,anchor:!!ctx.panelAnchor,action:!!ctx.panelKeyAction,pending:plain(ctx.pendingHistory),messages}
}
check('already closed popup performs zero DOM writes even with repeated page pointerdowns',()=>{
 const a=panelScenario(src,{repeat:10000});assert.equal(a.writes,0)
 if(before){const b=panelScenario(before,{repeat:10000});assert.equal(b.writes,30000);console.log('CLOSED POPUP DOM writes',b.writes,'→',a.writes,'for 10000 calls')}
})
check('open toolbar/context popup still closes and focus is restored only when requested and valid',()=>{
 for(const anchor of [false,true])for(const restore of [false,true])for(const attached of [false,true])for(const disabled of [false,true]){
  const opts={opened:true,anchor,restore,attached,disabled,action:true};const a=panelScenario(src,opts)
  assert.deepEqual(a,{writes:anchor?4:3,focus:anchor&&restore&&attached&&!disabled?1:0,hidden:true,anchor:false,action:false,pending:null,messages:[]})
  if(before)assert.deepEqual(a,panelScenario(before,opts))
 }
})
check('hidden pending history token and legacy response are still cancelled, not ignored',()=>{
 for(const tagged of [false,true]){
  const o={pending:{tagged,wanted:true,id:'1'},repeat:1},a=panelScenario(src,o)
  assert.deepEqual(a.pending,tagged?null:{tagged,wanted:false,id:'1'})
  if(before)assert.deepEqual(a,panelScenario(before,o))
 }
})

if(src.includes("send('history-close')"))check('paged History sends close once for its own anchor, never a closed panel or unrelated popup',()=>{
 const opts={opened:true,anchor:true,history:true,paged:true,pending:{tagged:true,wanted:true,id:'1'},repeat:100}
 const a=panelScenario(src,opts);assert.equal(a.writes,4);assert.equal(a.pending,null);assert.deepEqual(a.messages,['history-close'])
 assert.deepEqual(panelScenario(src,{...opts,history:false}).messages,[])
 assert.deepEqual(panelScenario(src,{...opts,paged:false}).messages,[])
 assert.deepEqual(panelScenario(src,{opened:false,anchor:false,history:true,paged:true,repeat:100}).messages,[])
})

const eventKinds=['pointermove','pointerup','pointercancel']
const header="for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{\n"
function getListeners(s){
 const merged=s.indexOf(header+' const d=textWidthDrag?.id')
 if(merged>=0)return [extract(s,header+' const d=textWidthDrag?.id','async function rulerStroke')]
 return [
  extract(s,header+' const d=textWidthDrag\n',"window.addEventListener('pointerdown',e=>{\n const grip=e.target.closest?.('.federTextEdge')"),
  extract(s,header+' const g=textMove\n','async function rulerStroke')
 ]
}
function runDrag(s,gesture,events,{stale=false,deleted=false,missing=false,vertical=false,direction=1}={}){
 const listeners={},trace=[],doc={}
 const ed={deleted,div:missing?null:{},federWidth:0,x:10,y:20,
   federSetWidth(w){trace.push(['width',w]);this.federWidth=w},
   screenToPageTranslation(x,y){return [x/2,y/2]},drag(x,y){trace.push(['move',x,y]);this.x+=x;this.y+=y}}
 const g={id:7,doc:stale?{}:doc,ed,x:100,y:100,old:0,initial:80,scale:2,max:160,vertical,direction}
 const ctx={app:{pdfDocument:doc},textWidthDrag:gesture==='width'?g:null,textMove:gesture==='move'?g:null,
   textHover:e=>e.type==='pointermove'&&e.pointerType==='mouse'&&!(e.buttons&1),
   stop:e=>{trace.push(['stop']);e.stop=true},
   clamp:(v,min,max)=>Math.max(min,Math.min(max,v)),
   finishTextWidth(...a){trace.push(['finishWidth',...a]);ctx.textWidthDrag=null},
   finishTextMove(...a){trace.push(['finishMove',...a]);ctx.textMove=null},
   window:{addEventListener(type,fn,capture){assert.equal(capture,true);(listeners[type]??=[]).push(fn)}}}
 for(const piece of getListeners(s))vm.runInNewContext(piece,ctx)
 let invokes=0
 for(const e of events){const ev={pointerId:7,clientX:100,clientY:100,pointerType:'mouse',buttons:1,...e};for(const fn of listeners[ev.type]){invokes++;fn(ev);if(ev.stop)break}}
 return {trace,invokes,registrations:Object.values(listeners).reduce((n,x)=>n+x.length,0),width:ed.federWidth,x:ed.x,y:ed.y}
}
const same=(a,b)=>{const {invokes:i,registrations:r,...x}=a,{invokes:j,registrations:q,...y}=b;assert.deepEqual(x,y)}
const move={type:'pointermove',clientX:140,clientY:120},up={type:'pointerup',clientX:150,clientY:125,buttons:0}
check('unified text drag listeners preserve actual width, position, release and exact settlement',()=>{
 const w=runDrag(src,'width',[move,up]);assert.deepEqual(w.trace,[['stop'],['width',100],['stop'],['width',105],['finishWidth',false,true]])
 const m=runDrag(src,'move',[move,up]);assert.deepEqual(m.trace,[['stop'],['move',20,10],['stop'],['move',5,2.5],['finishMove',false,true]])
 if(before){same(w,runDrag(before,'width',[move,up]));same(m,runDrag(before,'move',[move,up]))}
})
check('mouse/pen hover, cancellation, wrong pointer and stale/deleted/removed editors retain interaction semantics',()=>{
 for(const gesture of ['width','move'])for(const options of [{},{stale:true},{deleted:true},{missing:true},{vertical:true,direction:-1}]){
  for(const events of [[move,up],[move,{type:'pointercancel'}],[{...move,buttons:0}],[{...move,buttons:0,pointerType:'pen'}],[{...move,pointerId:8},up]]){
   const a=runDrag(src,gesture,events,options);assert.equal(a.registrations,3)
   if(before)same(a,runDrag(before,gesture,events,options))
  }
 }
})
check('idle pointer stream has one text handler per event, not two',()=>{
 const events=Array.from({length:10000},()=>move),start=performance.now(),a=runDrag(src,null,events),elapsed=performance.now()-start
 assert.equal(a.registrations,3);assert.equal(a.invokes,10000);assert.deepEqual(a.trace,[])
 if(before){const b=runDrag(before,null,events);assert.equal(b.registrations,6);assert.equal(b.invokes,20000);console.log('IDLE text drag registrations',b.registrations,'→',a.registrations,'callbacks',b.invokes,'→',a.invokes,'(10000 model events)')}
 console.log('Synthetic dispatch only; elapsed',elapsed.toFixed(2),'ms, not end-to-end app latency.')
})
check('text width/move capture loss settles only the matching released grip',()=>{
 const source=extract(src,"window.addEventListener('lostpointercapture',e=>{\n if(textWidthDrag?.id","window.addEventListener('pointerdown',e=>{\n const grip=e.target.closest?.('.federTextWidth')")
 for(const gesture of ['width','move']){
  let listener,finish=0
  const grip={isConnected:true,hasPointerCapture:()=>true}
  const g={id:7,grip},ctx={textWidthDrag:gesture==='width'?g:null,textMove:gesture==='move'?g:null,
    finishTextWidth(){finish++;ctx.textWidthDrag=null},finishTextMove(){finish++;ctx.textMove=null},
    window:{addEventListener(type,fn,capture){assert.equal(type,'lostpointercapture');assert.equal(capture,true);listener=fn}}}
  vm.runInNewContext(source,ctx)
  listener({pointerId:8,target:grip});listener({pointerId:7,target:{}});assert.equal(finish,0)
  listener({pointerId:7,target:grip});assert.equal(finish,1)
  listener({pointerId:7,target:grip});assert.equal(finish,1)
 }
})
if(src.includes("if(e.target===viewer&&textGesture?.id===e.pointerId&&!textGesture.done)cancelTextGesture()")){
 check('new selected-text lostcapture handler preserves completed early release and cancels only pending matching gesture',()=>{
  const source=extract(src,"window.addEventListener('lostpointercapture',e=>{\n if(e.target===viewer&&textGesture?.id","window.addEventListener('blur',()=>cancelTextGesture())")
  let listener,cancel=0;const viewer={},ctx={viewer,textGesture:{id:7,done:false},cancelTextGesture(){cancel++;ctx.textGesture=null},window:{addEventListener(type,fn,capture){assert.equal(type,'lostpointercapture');assert.equal(capture,true);listener=fn}}}
  vm.runInNewContext(source,ctx);listener({target:viewer,pointerId:8});listener({target:{},pointerId:7});assert.equal(cancel,0)
  ctx.textGesture.done=true;listener({target:viewer,pointerId:7});assert.equal(cancel,0)
  ctx.textGesture.done=false;listener({target:viewer,pointerId:7});assert.equal(cancel,1);assert.equal(ctx.textGesture,null)
 })
}
check('unused transformObject parameter and Ctrl state are gone, all production callers use two coordinates',()=>{
 assert.ok(src.includes('function transformObject(x,y){'))
 const settlement=src.includes('function settleObjectDrag(){')
 assert.equal((src.match(/\btransformObject\(/g)||[]).length,settlement?4:3)
 if(settlement)assert.ok(src.includes('transformObject(...g.last)'),'capture-loss settlement reuses the exact two-coordinate transform')
 assert.ok(!src.includes('objectDrag.ctrl'))
 assert.ok(src.includes('transformObject(e.clientX,e.clientY)')&&src.includes('transformObject(p.clientX,p.clientY)'))
 assert.ok(src.includes('const factor=clamp(1+(dx*vx+dy*vy)/(vx*vx+vy*vy)'))
})
console.log('TOTAL',pass,'source-level input cleanup checks; native WebView QA separate.')
