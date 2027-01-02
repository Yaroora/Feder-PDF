(()=>{
 const app=PDFViewerApplication,v=app.pdfViewer,u=()=>v._layerProperties.annotationEditorUIManager;
 const out=window.modeIntentQA={done:false,error:null,results:[]},ids=['mouse','pen','mark','rub','cut','shapes','rule','textTool','sign'];
 const wait=ms=>new Promise(r=>setTimeout(r,ms));
 async function need(f,label,ms=5000){const end=performance.now()+ms;do{if(f())return;await wait(40)}while(performance.now()<end);throw Error(label+' '+JSON.stringify(state()))}
 const el=id=>document.getElementById(id),click=id=>el(id).click(),pressed=()=>ids.filter(id=>el(id).getAttribute('aria-pressed')==='true');
 const state=()=>({mode:v.annotationEditorMode,pressed:pressed(),guide:!!el('guide'),erase:document.body.classList.contains('erase'),inking:document.body.classList.contains('inking'),selection:!!document.querySelector('.federChosen,#objectBox,#multiBox'),busy:federBusy(),page:v.currentPageNumber});
 const selected=(id,mode)=>v.annotationEditorMode===mode&&pressed().length===1&&pressed()[0]===id;
 const record=(name,detail={})=>out.results.push({name,pass:true,detail:{...state(),...detail}});
 async function page(id){v.currentPageNumber=id;v.scrollPageIntoView({pageNumber:id});v.update();await need(()=>v.getPageView(id-1).renderingState===3,'page ready '+id)}
 function evt(target,type,id,button,buttons,pointerType='mouse'){const r=target.getBoundingClientRect(),q=el('viewerContainer').getBoundingClientRect(),x=(Math.max(r.left,q.left)+Math.min(r.right,q.right))/2,y=(Math.max(r.top,q.top)+Math.min(r.bottom,q.bottom))/2;target.dispatchEvent(new PointerEvent(type,{bubbles:true,cancelable:true,pointerId:id,pointerType,button,buttons,clientX:x,clientY:y,isPrimary:true}))}
 async function freezeLayer(){await need(()=>!!u().getLayer(0)?.div?.isConnected,'editor layer ready');const layer=u().getLayer(0),own=Object.hasOwn(layer,'federReady'),orig=layer.federReady;let calls=0;layer.federReady=()=>{calls++;return false};return {calls:()=>calls,release(){if(own)layer.federReady=orig;else delete layer.federReady}}}
 async function rightPending(id){click('pen');await need(()=>selected('pen',15),'pen before selection');await page(1);const freeze=await freezeLayer(),target=v.getPageView(0).div;evt(target,'pointerdown',id,2,2);evt(target,'pointerup',id,2,0);await need(()=>freeze.calls()>0&&federBusy()&&pressed()[0]==='mouse'&&!document.body.classList.contains('inking'),'right selection awaits layer');return freeze}
 async function erasePending(id){click('mouse');await need(()=>selected('mouse',0),'mouse before eraser');click('textTool');await need(()=>selected('textTool',3),'text before barrel eraser');await page(1);const freeze=await freezeLayer();evt(v.getPageView(0).div,'pointerdown',id,5,32,'pen');await need(()=>freeze.calls()>0,'barrel erase awaiting layer');return freeze}
 async function run(){
  if(v.pagesCount!==2)throw Error('Requires mode fixture 2 pages');await v.pagesPromise;await need(()=>!el('editorInkButton').disabled&&el('federLoad').hidden,'initial viewer ready');
  localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));
  await need(()=>selected('mouse',0),'startup default Mouse');record('startup mouse');
  click('rule');await need(()=>selected('rule',15)&&!!el('guide'),'ruler on');record('ruler active');
  click('pen');await need(()=>selected('pen',15)&&!el('guide'),'pen leaves ruler');record('explicit pen leaves ruler');
  click('rule');await need(()=>selected('rule',15)&&!!el('guide'),'ruler on again');click('rule');await need(()=>selected('mouse',0)&&!el('guide'),'ruler off -> mouse');record('ruler off returns mouse');
  click('rub');await need(()=>selected('rub',15)&&document.body.classList.contains('erase'),'rub active');record('rub active');
  click('rub');await need(()=>selected('mouse',0)&&!document.body.classList.contains('erase'),'rub off -> mouse');record('rub off returns mouse');
  click('textTool');await need(()=>selected('textTool',3),'text active');record('text active');
  await page(1);await need(()=>!!u().getLayer(0)?.federTextReady(),'text layer ready');const layer=u().getLayer(0),ed=layer.createAndAddNewEditor({offsetX:layer.div.clientWidth*.52,offsetY:layer.div.clientHeight*.4},false,{color:'#2549ce',fontSize:14});if(!ed?.editorDiv)throw Error('text insertion failed');ed.enterInEditMode();ed.editorDiv.focus();document.execCommand('insertText',false,'Mode QA draft');await need(()=>ed.isInEditMode()&&ed.editorDiv.innerText.includes('Mode QA draft'),'active draft');
  const r=ed.div.getBoundingClientRect();v.updateScale({drawingDelay:500,scaleFactor:1.1,origin:[r.left+r.width/2,r.top+r.height/2]});await wait(650);await need(()=>ed.isInEditMode()&&ed.editorDiv.innerText.includes('Mode QA draft')&&selected('textTool',3),'zoom preserves text edit');record('text draft survives zoom');
  click('textTool');await need(()=>selected('mouse',0)&&!ed.isInEditMode()&&(ed.editorDiv.innerText.includes('Mode QA draft')||ed.serialize(true)?.value?.includes('Mode QA draft')),'text toggle commits content');record('text off commits to mouse');
  click('pen');await need(()=>selected('pen',15),'pen before nav');await page(2);await need(()=>selected('pen',15),'deliberate pen remains after page nav');record('pen survives page navigation');await page(1);
  click('shapes');await need(()=>selected('shapes',15)&&!el('shapeBar').hidden,'shape mode');click('pen');await need(()=>selected('pen',15)&&el('shapeBar').hidden,'shape to pen');record('shape to pen');
  let f=await rightPending(71);try{click('textTool')}finally{f.release()}await need(()=>selected('textTool',3)&&!federBusy()&&!document.querySelector('.federChosen,#multiBox,#objectBox'),'new text wins stale selection');record('new tool cancels pending selection');
  f=await rightPending(72);try{evt(v.getPageView(0).div,'pointerdown',73,0,1);evt(v.getPageView(0).div,'pointerup',73,0,0)}finally{f.release()}await need(()=>selected('mouse',0)&&!federBusy()&&!document.querySelector('.federChosen,#multiBox,#objectBox'),'click away pending selection');record('outside click cancels pending selection');
  f=await erasePending(74);try{click('mark')}finally{f.release()}await wait(500);await need(()=>selected('mark',9),'new marker wins stale erase');record('new tool cancels pending barrel erase');
  f=await erasePending(75);try{evt(v.getPageView(0).div,'pointercancel',75,-1,0,'pen')}finally{f.release()}await need(()=>selected('mouse',0),'barrel erase cancellation returns mouse');record('pointercancel cancels pending barrel erase');
  const annotations=await(await app.pdfDocument.getPage(1)).getAnnotations();if(!annotations.some(a=>a.subtype==='Ink'))throw Error('fixture ink missing');if(window.errors?.length)throw Error('runtime errors '+JSON.stringify(window.errors));record('fixture ink retained and runtime error free');
 }
 run().catch(e=>out.error=String(e.stack||e)).finally(()=>out.done=true);return true;
})()
