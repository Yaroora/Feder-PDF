import fs from 'node:fs'
import vm from 'node:vm'
import assert from 'node:assert/strict'
const src=fs.readFileSync(new URL('../../web/feder.js',import.meta.url),'utf8').replace(/\r\n/g,'\n')
const before=process.argv[2]?fs.readFileSync(process.argv[2],'utf8').replace(/\r\n/g,'\n'):null
const cut=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);assert.ok(i>=0&&j>i,[a,b]);return s.slice(i,j)}
const plain=x=>JSON.parse(JSON.stringify(x))
const gate=()=>{let release;const promise=new Promise(r=>release=r);return{promise,release}}
let n=0;async function test(label,fn){await fn();console.log('PASS',label);n++}
function objectModel(s,{endpoint=false,grip=''}={}){
 const listeners={},trace=[],doc={},manager={},viewer={}
 const a=endpoint?[10,10,50,20]:[10,10,40,30,50,15]
 const paths={points:[Float32Array.from(a)],lines:[Float32Array.from(a)]},ed={div:{isConnected:true},deleted:false,federPaths(p){trace.push(['paths',Array.from(p.points[0])]);this.points=Array.from(p.points[0])},addCommands(c){trace.push(['command']);this.command=c}}
 const el={clientWidth:200,clientHeight:200,clientLeft:0,clientTop:0,getBoundingClientRect:()=>({left:0,top:0})},coord={el,toScreen:(x,y)=>[x,y],toPdf:(x,y)=>[x,y]}
 const ctx={app:{pdfDocument:doc,pdfViewer:{currentScale:1,pagesRotation:0}},ui:()=>manager,viewer,objectDrag:null,waiting:null,clamp:(v,l,r)=>Math.max(l,Math.min(r,v)),placeBox:()=>{},changed:()=>trace.push(['dirty']),syncPicked:()=>{},tell:e=>trace.push(['notice',e]),stop:e=>{},textHover:e=>e.type==='pointermove'&&e.pointerType==='mouse'&&!(e.buttons&1),window:{addEventListener(k,fn){listeners[k]=fn}}}
 vm.createContext(ctx)
 vm.runInContext(cut(s,'function inkBounds(paths,coords){','function placeBox('),ctx)
 const b=ctx.inkBounds(paths,coord)
 ctx.objectDrag={id:7,doc,manager,scale:1,rotation:0,ed,paths,c:coord,rect:b,x:100,y:100,grip,preview:{move(...args){trace.push(['preview',...args])},clear(){trace.push(['clear'])}}}
 vm.runInContext(cut(s,s.includes('function currentObjectDrag(g){')?'function currentObjectDrag(g){':'function transformObject(x,y', 'function findObject(e){'),ctx)
 function event(type,opts={}){listeners[type]?.({type,target:viewer,pointerId:7,pointerType:'mouse',buttons:type==='pointermove'?1:0,clientX:120,clientY:110,...opts})}
 return{ctx,ed,trace,event,paths:a}
}
await test('lost capture commits last preview exactly once, same paths as normal pointerup',()=>{
 const a=objectModel(src);a.event('pointermove');assert.equal(a.ed.points,undefined);assert.ok(a.ctx.objectDrag)
 a.event('lostpointercapture');assert.equal(a.ctx.objectDrag,null);assert.deepEqual(a.ed.points,[30,20,60,40,70,25]);assert.equal(a.trace.filter(x=>x[0]==='command').length,1)
 a.event('blur');a.event('lostpointercapture');assert.equal(a.trace.filter(x=>x[0]==='command').length,1)
 const b=objectModel(src);b.event('pointermove');b.event('pointerup');assert.deepEqual(b.ed.points,a.ed.points)
 a.ed.command.undo();assert.deepEqual(a.ed.points,a.paths);a.ed.command.cmd();assert.deepEqual(a.ed.points,b.ed.points)
 if(before){const old=objectModel(before);old.event('pointermove');old.event('lostpointercapture');assert.ok(old.ctx.objectDrag);assert.equal(old.ed.points,undefined)}
})
await test('external blur and observed release preserve last resize/move, explicit cancel rolls back',()=>{
 const m=objectModel(src,{grip:'se'});m.event('pointermove');m.event('blur')
 assert.equal(m.ctx.objectDrag,null);assert.ok(m.ed.command);assert.notDeepEqual(m.ed.points,m.paths)
 const c=objectModel(src,{grip:'se'});c.event('pointermove');c.event('pointercancel');assert.equal(c.ctx.objectDrag,null);assert.equal(c.ed.command,undefined);assert.equal(c.ed.points,undefined)
 const e=objectModel(src,{endpoint:true,grip:'A'});e.event('pointermove');assert.notDeepEqual(e.ed.points,e.paths);e.event('pointercancel');assert.deepEqual(e.ed.points,e.paths);assert.equal(e.ed.command,undefined)
 const h=objectModel(src);h.event('pointermove');h.event('pointermove',{buttons:0,clientX:190,clientY:190});assert.deepEqual(h.ed.points,[30,20,60,40,70,25])
 if(before){const old=objectModel(before,{grip:'se'});old.event('pointermove');old.event('blur');assert.equal(old.ctx.objectDrag,null);assert.equal(old.ed.points,undefined)}
})
await test('stale document/zoom cannot apply old preview, pending capture loss cannot promote a drag',()=>{
 const a=objectModel(src);a.event('pointermove');a.ctx.app.pdfDocument={};a.event('lostpointercapture');assert.equal(a.ctx.objectDrag,null);assert.equal(a.ed.command,undefined)
 const z=objectModel(src,{endpoint:true,grip:'A'});z.event('pointermove');z.ctx.app.pdfViewer.currentScale=2;z.event('blur');assert.deepEqual(z.ed.points,z.paths);assert.equal(z.ed.command,undefined)
 const p=objectModel(src);p.ctx.objectDrag=null;p.ctx.waiting={gesture:{origin:{pointerId:7},done:false,cancel:false}};p.event('lostpointercapture');assert.equal(p.ctx.waiting.gesture.done,true);assert.equal(p.ctx.waiting.gesture.cancel,true)
 const q=objectModel(src);q.ctx.objectDrag=null;q.ctx.waiting={gesture:{origin:{pointerId:7},done:true,cancel:false}};q.event('lostpointercapture');assert.equal(q.ctx.waiting.gesture.cancel,false)
})
function textModel(s){
 const listeners={},doc={},manager={endDragSession(){manager.ended++},ended:0},viewer={}
 const g={id:7,doc,manager,ed:null,done:false,cancel:false,x:0,y:0}
 const ctx={textGesture:g,app:{pdfDocument:doc},ui:()=>manager,viewer,document:{body:{classList:{remove(){}}}},stop(){},textHover:e=>e.type==='pointermove'&&e.pointerType==='mouse'&&!(e.buttons&1),window:{addEventListener(k,fn){listeners[k]=fn}},modeIntent:0,pendingAreaIntent:0,insertJob:0,ctrlTap:null,ctrlPress:null,rubId:null,cancelSelectionDrag(){},cancelPenErase(){}}
 vm.createContext(ctx)
 vm.runInContext(cut(s,'function moveText(g,x,y){',"window.addEventListener('pointerdown',e=>{\n if(e.ctrlKey||e.button!==0||cutting||shapeKind"),ctx)
 vm.runInContext(cut(s,"for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{\n const g=textGesture","$('textTool').onclick"),ctx)
 vm.runInContext(cut(s,'function invalidateModeIntent(){',"bar.addEventListener('click',e=>{"),ctx)
 return{ctx,g,manager,event:(k,opts={})=>listeners[k]?.({type:k,target:viewer,pointerId:7,pointerType:'mouse',buttons:0,clientX:10,clientY:20,...opts})}
}
await test('explicit tool change or lost/cancelled pointer clears pending text promotion, normal early pointerup survives',()=>{
 for(const trigger of ['lostpointercapture','pointercancel','tool']){
  const a=textModel(src);if(trigger==='tool')a.ctx.invalidateModeIntent();else a.event(trigger)
  assert.equal(a.ctx.textGesture,null);assert.equal(a.g.cancel,true)
 }
 const n=textModel(src);n.event('pointerup');assert.equal(n.ctx.textGesture,n.g);assert.equal(n.g.done,true);n.event('lostpointercapture');assert.equal(n.ctx.textGesture,n.g);assert.equal(n.g.cancel,false)
 const b=textModel(src);b.g.moved=true;b.event('blur');assert.equal(b.manager.ended,1);assert.equal(b.ctx.textGesture,null)
 if(before){const old=textModel(before);old.ctx.invalidateModeIntent();assert.equal(old.ctx.textGesture,old.g)}
 assert.match(src,/if\(g\.doc!==app\.pdfDocument\|\|g\.manager!==ui\(\)\)\{cancelTextGesture\(g\);return\}/)
})
await test('normal shape release commits once; explicit cancel and released hover clear preview; waypoints survive',()=>{
 const listenerCode=cut(src,"for(const type of ['pointermove','pointerup','pointercancel'])window.addEventListener(type,e=>{\n const d=draft","window.addEventListener('keydown',e=>{\n if(!shapeKind)return")
 const listeners={},viewer={contains:()=>true}
 const newDraft=()=>({id:7,points:[[10,10]],last:[10,10],page:{clientWidth:200,clientHeight:200}})
 let commits=0
 const ctx={viewer,draft:newDraft(),shapeKind:'square',resetDraft(){ctx.draft=null},shapePoint:(_,e)=>[e.clientX,e.clientY],previewShape(){},stop(){},commitShape(){commits++;ctx.draft=null},window:{addEventListener(k,fn){listeners[k]=fn}}}
 vm.createContext(ctx);vm.runInContext(listenerCode,ctx)
 const held={target:viewer,pointerId:7,pointerType:'mouse',buttons:1,clientX:40,clientY:30}
 const release={...held,buttons:0}
 listeners.pointermove(held);assert.ok(ctx.draft);listeners.lostpointercapture?.(release);listeners.blur?.();assert.ok(ctx.draft)
 listeners.pointerup(release);listeners.lostpointercapture?.(release);assert.equal(commits,1);assert.equal(ctx.draft,null)
 ctx.draft=newDraft();listeners.pointercancel(release);assert.equal(ctx.draft,null);assert.equal(commits,1)
 ctx.draft=newDraft();listeners.pointermove(release);assert.equal(ctx.draft,null);assert.equal(commits,1)
 ctx.shapeKind='waypoints';ctx.draft=newDraft();listeners.pointercancel(release);listeners.pointerup(release);listeners.lostpointercapture?.(release);assert.ok(ctx.draft);assert.equal(commits,1)
})
async function shapeSnapshot(s){
 const h=gate(),doc={},manager={getLayer:()=>layer,unselectAll(){}},d={index:0,points:[[10,10]],last:[40,30],view:{width:100,height:100,convertToPdfPoint:(x,y)=>[x,y]},page:{clientWidth:100,clientHeight:100}}
 let data=null;const layer={div:{isConnected:true},deserialize:async x=>{data=plain(x);return{isAttachedToDOM:true}},add(){}}
 const ctx={draft:d,shapeWidth:2,shapeColor:0,shapeKind:'square',shapeGeneration:0,app:{pdfDocument:doc,pdfViewer:{annotationEditorMode:15,currentPageNumber:1}},ui:()=>manager,batchBusy:0,shapePoints:()=>[[10,10],[40,30]],resetDraft(){ctx.draft=null;ctx.shapeGeneration++},sessionLayer:()=>h.promise,validShapeWidth:v=>v,validShapeColor:v=>v,colors:['#123456','#abcdef'],changed(){},stopShapes(){},pickInk(){},tell(){},console}
 vm.createContext(ctx);vm.runInContext(cut(s,'async function commitShape(close=false){',"window.addEventListener('pointerdown',e=>{\n if(!shapeKind"),ctx)
 const done=ctx.commitShape();ctx.shapeWidth=8;ctx.shapeColor=1;h.release(layer);await done;assert.equal(ctx.batchBusy,0);return data
}
await test('completed shape captures thickness and color before asynchronous layer readiness',async()=>{
 const a=await shapeSnapshot(src);assert.equal(a.thickness,2);assert.deepEqual(a.color,[18,52,86]);assert.deepEqual(a.rect,[9,9,41,31])
 if(before){const b=await shapeSnapshot(before);assert.equal(b.thickness,8);assert.deepEqual(b.rect,[9,9,41,31]);assert.deepEqual(b.color,a.color)}
})
function keyboard(s,{dialog=false,composing=false,key='s',ctrl=true,meta=false,shift=false}={}){
 const events=[],listeners={},ctx={composingText:composing,cutting:false,erase:false,
 document:{querySelector:()=>dialog?{}:null},hide:()=>events.push('hide'),state:()=>events.push('state'),save:()=>events.push('copy'),$:(id)=>({click:()=>events.push(id)}),window:{addEventListener(k,fn){listeners[k]=fn}}}
 vm.createContext(ctx);vm.runInContext(cut(s,"window.addEventListener('keydown',e=>{\n"+(s.includes(' const fileShortcut=')?' const fileShortcut=':" if(e.key==='Escape'){hide();if(cutting)"),"let frame,box,origin,drag"),ctx)
 const e={key,ctrlKey:ctrl,metaKey:meta,shiftKey:shift,isComposing:composing,target:{closest:()=>false},preventDefault:()=>events.push('prevent'),stopImmediatePropagation:()=>events.push('stop')}
 listeners.keydown(e);return events
}
await test('modal keyboard blocks behind-dialog file actions, preserves Escape/ordinary keys and IME default',()=>{
 for(const key of ['o','s'])assert.deepEqual(keyboard(src,{dialog:true,key}),['prevent','stop'])
 assert.deepEqual(keyboard(src,{dialog:true,key:'Escape',ctrl:false}),[])
 assert.deepEqual(keyboard(src,{dialog:true,key:'Enter',ctrl:false}),[])
 assert.deepEqual(keyboard(src,{composing:true,key:'s'}),['stop'])
 assert.deepEqual(keyboard(src,{composing:true,key:'Escape',ctrl:false}),[])
 assert.deepEqual(keyboard(src),['prevent','stop','write']);assert.deepEqual(keyboard(src,{shift:true}),['prevent','stop','copy'])
 if(before)assert.deepEqual(keyboard(before,{dialog:true}),['prevent','stop','write'])
})
console.log('TOTAL',n,'source-level gesture/keyboard consistency checks; native real pointer separate.')
