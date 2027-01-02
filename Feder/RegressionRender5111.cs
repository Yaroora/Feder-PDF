#if TEST
using System.Text.Json;

partial class Desk {
 async Task TestRender5111(){
  var t=active!;
  int pass=0;
  const string diagnostics="JSON.stringify({mode:renderV.annotationEditorMode,manager:renderUi()?.getMode(),page:renderV.currentPageNumber,visible:[...renderV._getVisiblePages().ids],states:[renderV.getPageView(0).renderingState,renderV.getPageView(1).renderingState],trace:window.renderTrace,held:window.renderHeld,injected:window.renderInjected,errors:window.errors})";
  async Task Need(string js,string label,int timeout=8000){
   var end=Environment.TickCount64+timeout;
   do{
    if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RENDER "+label);pass++;return;}
    await Task.Delay(50);
   }while(Environment.TickCount64<end);
   throw new Exception("FAIL RENDER "+label+"; "+await t.Run(diagnostics));
  }
  await t.Run("window.renderV=PDFViewerApplication.pdfViewer;window.renderUi=()=>renderV._layerProperties.annotationEditorUIManager;window.renderTrace=[];window.renderHeld=0;window.renderInjected=0;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));PDFViewerApplication.eventBus.on('annotationeditormodechanged',e=>renderTrace.push(['mode',e.mode]));PDFViewerApplication.eventBus.on('federannotationeditormodeerror',e=>renderTrace.push(['error',e.mode]));renderV.currentScaleValue='page-fit';renderV.currentPageNumber=1;renderV.scrollPageIntoView({pageNumber:1});renderV.update();window.renderSource=null;void(async()=>{renderSource=await Promise.all([1,2].map(async n=>(await(await PDFViewerApplication.pdfDocument.getPage(n)).getAnnotations()).filter(a=>a.subtype==='FreeText').map(a=>a.contentsObj?.str)))})()");
  await Need("PDFViewerApplication.pagesCount===2&&renderSource?.[0]?.[0]==='Existing page one'&&renderSource?.[1]?.[0]==='Existing page two'","synthetic pre-existing free-text on two pages");
  string Mode(string id,int mode)=>"renderV.annotationEditorMode==="+mode+"&&renderUi()?.getMode()==="+mode+"&&document.getElementById('"+id+"').getAttribute('aria-pressed')==='true'&&("+mode+"===0||renderUi().getLayer(renderV.currentPageNumber-1)?.div?.isConnected&&("+mode+"!==3||renderUi().getLayer(renderV.currentPageNumber-1).federTextReady()))";
  async Task Go(string id,int mode){
    await t.Run("document.getElementById('"+id+"').click()");
    await Need(Mode(id,mode),"tool ready "+id);
  }
  async Task Scroll(int page){
    await t.Run("renderV.currentPageNumber="+page+";renderV.scrollPageIntoView({pageNumber:"+page+"});renderV.update()");
    await Need("renderV.currentPageNumber==="+page+"&&renderUi()?.getLayer("+(page-1)+")?.div?.isConnected&&renderV.getPageView("+(page-1)+").renderingState===3&&renderV.getPageView("+(page-1)+").hasEditableAnnotations()","annotated page "+page+" fully rendered");
  }
  await Go("mouse",0);
  await Scroll(2);
  await Scroll(1);
  // Burst requests arrive before a previous async render/mode transition can settle.
  for(int page=1;page<=2;page++){
   await Scroll(page);
   await t.Run("for(const id of ['pen','textTool','mouse','mark','pen','mouse','textTool'])document.getElementById(id).click()");
   await Need(Mode("textTool",3)+"&&[...renderUi().getEditors("+(page-1)+")].some(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected)","rapid burst final Text preserves original annotation on page "+page);
   await Go("mouse",0);
  }
  await Scroll(1);
  await Need("renderV._getVisiblePages().ids.has(1)","page one visible before forced transition");
  try{
   // Hold page one's real repaint only; page two uses the genuine renderer.
   // This guarantees the timing race rather than relying on a slow fixture.
   await t.Run("window.renderQueue=renderV.renderingQueue;window.renderOriginal=renderQueue.renderView;renderQueue.renderView=function(view){if(view===renderV.getPageView(0)){renderHeld++;return true}return renderOriginal.call(this,view)};document.getElementById('textTool').click()");
   await Need("renderHeld>0&&renderV.getPageView(0).renderingState!==3&&renderUi().getMode()===0","transition is waiting for held first page");
   await t.Run("renderV.currentPageNumber=2;renderV.scrollPageIntoView({pageNumber:2});renderV.update()");
   await Need("!renderV._getVisiblePages().ids.has(1)&&renderV._getVisiblePages().ids.has(2)","first page leaves viewport while its repaint remains held");
   await Need(Mode("textTool",3)+"&&renderV.getPageView(1).renderingState===3&&renderV.getPageView(0).renderingState!==3&&[...renderUi().getEditors(1)].some(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected)","page two becomes Text-ready despite stalled offscreen page one",7000);
  }finally{
   await t.Run("if(window.renderOriginal){renderQueue.renderView=renderOriginal;renderOriginal=null;renderV.update()}");
  }
  await Go("mouse",0);
  await Scroll(2);
  try{
   // Fail exactly one real layer.enable invocation; restore immediately.
   await t.Run("window.renderFailLayer=renderUi().getLayer(1);window.renderEnable=renderFailLayer.enable;window.renderErrorCount=renderTrace.filter(x=>x[0]==='error').length;renderFailLayer.enable=function(...args){this.enable=renderEnable;renderInjected++;return Promise.reject(new Error('QA one-time layer.enable failure'))};document.getElementById('textTool').click()");
   await Need("renderInjected===1&&renderTrace.filter(x=>x[0]==='error').length===renderErrorCount+1&&"+Mode("mouse",0),"one enable rejection recovers to consistent Mouse mode",12000);
  }finally{
   await t.Run("if(window.renderEnable&&window.renderFailLayer){renderFailLayer.enable=renderEnable;renderEnable=null}");
  }
  await Go("textTool",3);
  await Need("[...renderUi().getEditors(1)].some(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected)","original second-page annotation survives recovery");
  // Exercise genuine WebView2 input after retry, not just tool flags.
  // Ctrl+double-click is a Mouse-mode shortcut, not Text mode's creation
  // gesture. The actual Text tool requires a plain click on its layer div.
  await t.Run("window.renderClickTrace=[];window.renderClickPoint=(()=>{const l=renderUi().getLayer(1).div,r=l.getBoundingClientRect();for(const fy of [.62,.55,.72,.42])for(const fx of [.30,.50,.70]){const x=r.left+r.width*fx,y=r.top+r.height*fy;if(document.elementFromPoint(x,y)===l)return [x,y]}return null})();for(const k of ['pointerdown','pointerup','focusin'])window.addEventListener(k,e=>renderClickTrace.push([k,e.target.className?.baseVal||e.target.className,e.ctrlKey,e.clientX,e.clientY,e.isTrusted]),true)");
  var hit=await t.Run("JSON.stringify({point:renderClickPoint,rect:renderUi().getLayer(1).div.getBoundingClientRect().toJSON(),cls:renderUi().getLayer(1).div.className,hidden:renderUi().getLayer(1).div.hidden,pointer:getComputedStyle(renderUi().getLayer(1).div).pointerEvents,active:document.activeElement?.className,editors:[...renderUi().getEditors(1)].map(e=>({id:e.id,empty:e.isEmpty(),editing:e.isInEditMode?.()}))})");
  Log("RENDER CLICK PRE "+hit);
  await Need("Array.isArray(renderClickPoint)","recovered editor layer accepts pointer hit");
  var xy=JsonSerializer.Deserialize<double[]>(await t.Run("renderClickPoint"))!;
  for(int i=1;i<=2;i++){
   foreach(var type in new[]{"mousePressed","mouseReleased"})
    await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,modifiers=0,clickCount=1}));
   await Task.Delay(200);
   if(await t.Run("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')")=="true")break;
  }
  Log("RENDER CLICK POST "+await t.Run("JSON.stringify({events:renderClickTrace,active:document.activeElement?.className,mode:renderV.annotationEditorMode,layer:renderUi().getLayer(1)?.div?.className,hit:document.elementFromPoint(...renderClickPoint)?.className,editors:[...renderUi().getEditors(1)].map(e=>({id:e.id,empty:e.isEmpty(),editing:e.isInEditMode?.()}))})"));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real text field opens after failed transition");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Retry works"}));
  await Need("document.activeElement.innerText==='Retry works'","typing works after recovered enable failure");
  await t.Run("window.renderNew=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await Need(Mode("mouse",0)+"&&renderNew&&!renderNew.isInEditMode()&&!renderNew.isEmpty()&&renderNew.pageIndex===1","new text commits on correct page");
  await Scroll(1);
  await Go("textTool",3);
  await Need("[...renderUi().getEditors(0)].some(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected)","first-page original remains after returning");
  await Go("mouse",0);
  Log("RENDER TOTAL "+pass+" pass 0 fail");
 }
}
#endif
