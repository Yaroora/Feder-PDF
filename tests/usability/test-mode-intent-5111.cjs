const fs=require('fs'),vm=require('vm'),assert=require('assert');
const s=fs.readFileSync('web/feder.js','utf8').replace(/\r\n/g,'\n');
const take=(a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i+1);assert(i>=0&&j>i,a);return s.slice(i,j)};
const methods=take('function invalidateModeIntent(){','bar.addEventListener(\'click\',e=>{')+take('async function sessionLayer(index,','function groupStart(e){')+take('async function startPenErase(e,page){','for(const type of [\'pointermove\',\'pointerup\',\'pointercancel\'])window.addEventListener(type,e=>{')+take('function endTextGesture(g){','window.addEventListener(\'pointerdown\',e=>{\n if(e.ctrlKey||e.button!==0||cutting||shapeKind');
let pass=0;const good=name=>{pass++;console.log('PASS '+name)};
const wait=ms=>new Promise(r=>setTimeout(r,ms));
function fixture(){
 const calls={mark:0,remove:0,mouse:0,notice:0,cancelDrag:0,endTextDrag:0,clearMovingText:0},doc={},layer={div:{isConnected:true,classList:{contains:()=>false}},ready:false,federReady(){return this.ready}};
 const ed={pageIndex:0,editorType:'ink',div:{getBoundingClientRect:()=>({left:0,right:50,top:0,bottom:50,width:50,height:50})}};
 const manager={getLayer:()=>layer,getMode:()=>15,getEditors:()=>[ed],firstSelectedEditor:null,endDragSession(){calls.endTextDrag++}};
 const ctx={performance,setTimeout,app:{pdfDocument:doc,pdfViewer:{annotationEditorMode:15}},ui:()=>manager,document:{body:{classList:{remove(name){assert.equal(name,'movingText');calls.clearMovingText++}}}},textGesture:null,modeIntent:0,pendingAreaIntent:0,insertJob:0,ctrlTap:{},ctrlPress:{},rubId:8,eraserSession:null,batchBusy:0,members:[],picked:null,auxiliary:null,focusEditor:null,erase:false,state(){},cancelSelectionDrag(){calls.cancelDrag++},hide(){},stopShapes(){},clearGuide(){},clearPick(){},editable:()=>true,markMany(items){calls.mark++;calls.items=items},removeAt(){calls.remove++},mouseMode(){calls.mouse++},tell(){calls.notice++}};
 vm.runInNewContext(methods,ctx);return {ctx,calls,layer,ed,doc,manager};
}
(async()=>{
 {const f=fixture(),p=f.ctx.selectArea({index:0,x:20,y:20,add:false},true);await wait(5);assert(f.ctx.pendingAreaIntent>0&&f.ctx.batchBusy===1);f.ctx.invalidateModeIntent();f.layer.ready=true;await p;assert.equal(f.calls.mark,0);assert.equal(f.ctx.batchBusy,0);assert.equal(f.ctx.pendingAreaIntent,0);assert.equal(f.calls.notice,0);assert.equal(f.ctx.rubId,null);assert.equal(f.ctx.insertJob,2);good('manual mode cancels stale pending selection with no delayed notice or ink')}
 {const f=fixture(),g={doc:f.doc,manager:f.manager,moved:false,cancel:false,done:false};f.ctx.textGesture=g;f.ctx.invalidateModeIntent();assert.equal(f.ctx.textGesture,null);assert.equal(g.cancel,true);assert.equal(g.done,true);assert.equal(f.calls.endTextDrag,0);assert.equal(f.calls.clearMovingText,1);good('explicit tool choice clears pending text gesture without committing an absent drag')}
 {const f=fixture(),g={doc:f.doc,manager:f.manager,moved:true,cancel:false,done:false};f.ctx.textGesture=g;f.ctx.invalidateModeIntent();f.ctx.invalidateModeIntent();assert.equal(f.ctx.textGesture,null);assert.equal(f.calls.endTextDrag,1);assert.equal(f.calls.clearMovingText,1);good('explicit tool choice settles a real prior text drag exactly once')}
 {const f=fixture();f.layer.ready=true;await f.ctx.selectArea({index:0,x:20,y:20,add:false},true);assert.equal(f.calls.mark,1);assert.equal(f.calls.items[0],f.ed);assert.equal(f.ctx.pendingAreaIntent,0);good('valid selection survives and resolves normally')}
 {const f=fixture(),p=f.ctx.selectArea({index:0,x:20,y:20,add:false},true);await wait(5);f.ctx.app.pdfDocument={};f.layer.ready=true;await p;assert.equal(f.calls.mark,0);assert.equal(f.ctx.batchBusy,0);good('document replacement cancels pending selection')}
 const page={dataset:{pageNumber:'1'},hasPointerCapture:()=>false},event={pointerId:9,isTrusted:false};
 {const f=fixture(),p=f.ctx.startPenErase(event,page);await wait(5);f.ctx.invalidateModeIntent();f.layer.ready=true;await p;assert.equal(f.calls.remove,0);assert.equal(f.calls.mouse,0);good('tool choice cancels unconsumed barrel erasure without stealing mode')}
 {const f=fixture(),p=f.ctx.startPenErase(event,page);await wait(5);f.ctx.cancelPenErase(true);f.layer.ready=true;await p;assert.equal(f.calls.remove,0);assert.equal(f.calls.mouse,1);good('pointer cancellation discards unconsumed erasure and returns mouse')}
 {const f=fixture(),p=f.ctx.startPenErase(event,page);await wait(5);f.ctx.finishPenErase();f.layer.ready=true;await p;assert.equal(f.calls.remove,1);assert.equal(f.calls.mouse,1);good('completed buffered erasure still applies once')}
 {const f=fixture(),p=f.ctx.startPenErase(event,page);await wait(5);f.ctx.app.pdfDocument={};f.layer.ready=true;await p;assert.equal(f.calls.remove,0);good('document replacement prevents stale erase')}
 const buttons={};let mouse=0,guide=1,select=0,hide=0;const dom=id=>(buttons[id]??={});
 const toolCtx={$:dom,markSelected:()=>false,ink:()=>true,marker:()=>false,erase:false,guide:1,clearGuide(){toolCtx.guide=null;guide--},hide(){hide++},select(){select++},state(){},mouseMode(){mouse++},panel:{hidden:true},tool:'pen',cutting:false,isText:()=>true};
 vm.runInNewContext(take("for(const id of ['pen','mark'])$(id).onclick=()=>{",'new MutationObserver(state)')+take("$('textTool').onclick=()=>{","$('rotate').onclick=e=>{"),toolCtx);
 buttons.pen.onclick();assert.equal(guide,0);assert.equal(hide,1);assert.equal(select,0);good('explicit Pen exits ruler despite underlying ink mode');
 toolCtx.erase=true;buttons.rub.onclick();assert.equal(mouse,1);assert.equal(select,0);good('explicit eraser off returns Mouse');
 buttons.textTool.onclick();assert.equal(mouse,2);good('explicit Text off returns Mouse');
 const flags=new Set(),els={},classes={contains:x=>flags.has(x),toggle(k,v){if(v)flags.add(k);else flags.delete(k)}};
 const stateCtx={app:{pdfViewer:{annotationEditorMode:15}},document:{body:{classList:classes},getElementById:()=>null},$:id=>els[id]??=(id==='palette'?{querySelector:()=>({style:{}})}:{getAttribute:()=>'',setAttribute(){},disabled:false}),members:[],pendingAreaIntent:0,cutting:false,erase:false,ink:()=>true,pens:()=>['#000'],params:{pen:[0,1]},tool:'pen',lastPaletteColor:null};
 vm.runInNewContext(take('function state(){','function apply(){'),stateCtx);stateCtx.state();assert(flags.has('inking'));stateCtx.pendingAreaIntent=1;stateCtx.state();assert(!flags.has('inking'));stateCtx.pendingAreaIntent=0;stateCtx.members=[{}];stateCtx.state();assert(!flags.has('inking'));good('pending/group Mouse state never exposes pen cursor; deliberate Pen still inking');
 let handler,cleared=0,returned=0;const waitCtx={window:{addEventListener(n,f){handler=f}},viewer:{contains:()=>true},ui:()=>({}),pickingMode:()=>true,picked:null,auxiliary:null,waiting:{},pendingAreaIntent:0,app:{pdfViewer:{annotationEditorMode:15}},findObject:()=>null,stop(){},clearPick(){cleared++;waitCtx.waiting=null},mouseMode(){returned++}};
 vm.runInNewContext(take("window.addEventListener('pointerdown',e=>{\n if(e.button!==0||e.ctrlKey||e.shiftKey||!viewer.contains(e.target)||!ui()||!pickingMode())return","window.addEventListener('contextmenu',e=>{"),waitCtx);
 handler({button:0,ctrlKey:false,shiftKey:false,target:{closest:()=>null}});assert.equal(cleared,1);assert.equal(returned,1);good('outside click cancels waiting asynchronous single-object pick');
 console.log('MODE INTENT TOTAL '+pass+' pass 0 fail');
})().catch(e=>{console.error(e);process.exitCode=1});
