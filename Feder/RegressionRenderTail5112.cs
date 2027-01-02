#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestRenderTail5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="tool-through-control-5111.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic tool-through-control-5111.pdf");
  var fixture=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RTAIL "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL RTAIL "+label+" "+await t.Run("JSON.stringify({kind:window.rtKind,held:window.rtHeld,done:window.rtDone,error:window.rtError,events:window.rtEvents,oldDraw:!!window.rtOldPage?.drawLayer,oldEditor:!!window.rtOldPage?.annotationEditorLayer,connected:window.rtOldPage?.div?.isConnected,rendering:window.rtOldPage?.renderingState,newRendering:rtV.getPageView(0)?.renderingState,errors:window.errors})"));}
  await t.Run("window.rtV=PDFViewerApplication.pdfViewer;window.rtU=()=>rtV._layerProperties.annotationEditorUIManager;window.rtQueue=rtV.renderingQueue;window.rtPriority=rtQueue.renderHighestPriority;window.rtReady=()=>{const p=rtV.getPageView(0);return p?.renderingState===3&&p.annotationLayer?.div?.isConnected&&p.annotationEditorLayer?.div?.isConnected&&p.drawLayer?.getDrawLayer()&&p.textLayer?.div?.isConnected&&rtU()?.getLayer(0)?.div?.isConnected};window.rtMeta=async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();return a.map(x=>({id:x.id,type:x.subtype,text:x.contentsObj?.str,rect:x.rect,ink:x.inkLists,quad:x.quadPoints,color:x.color?Array.from(x.color):null}))};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();rtV.scrollMode=0;rtV.currentScaleValue='page-fit';rtV.currentPageNumber=1;rtV.scrollPageIntoView({pageNumber:1});rtV.update();void rtMeta().then(a=>window.rtOriginal=a)");
  await Need("rtReady()&&rtOriginal?.length===3","original real PDF layers and three imported annotations ready");
  await t.Run("window.rtEvents=[];window.rtEventFns=[];for(const name of ['annotationlayerrendered','annotationeditorlayerrendered','textlayerrendered']){const fn=e=>{if(e.source===window.rtOldPage)rtEvents.push([name,!!e.error])};rtEventFns.push([name,fn]);PDFViewerApplication.eventBus.on(name,fn)};window.rtStart=kind=>{const p=window.rtOldPage=rtV.getPageView(0);rtKind=kind;rtHeld=rtDone=false;rtError=null;rtEvents.length=0;rtQueue.renderHighestPriority=()=>{};p.reset({keepAnnotationLayer:true,keepAnnotationEditorLayer:kind==='draw',keepTextLayer:true,keepCanvasWrapper:true});const b=window.rtBuilder=kind==='draw'?p.drawLayer:p.annotationLayer;if(!b)throw Error('held builder missing');const original=window.rtBuilderOriginal=b.render;let release;const hold=new Promise(r=>release=r);window.rtRelease=release;b.render=async function(...args){const result=await original.apply(this,args);if(!rtHeld){rtHeld=true;await hold}return result};const draw=window.rtOriginalDraw=p.draw;p.draw=function(...args){const result=draw.apply(this,args);result.then(()=>rtDone=true,err=>{rtError=err.stack||String(err);rtDone=true});return result};rtQueue.renderView(p)};window.rtResume=()=>{if(window.rtBuilder&&window.rtBuilderOriginal)rtBuilder.render=rtBuilderOriginal;if(window.rtOldPage&&window.rtOriginalDraw)rtOldPage.draw=rtOriginalDraw;window.rtRelease?.();window.rtRelease=null};window.rtRestoreQueue=()=>{rtQueue.renderHighestPriority=rtPriority;rtV.update();rtPriority.call(rtQueue)}");
  async Task Hold(string kind){
   await t.Run("rtStart("+JsonSerializer.Serialize(kind)+")");
   await Need("rtHeld&&!rtDone&&rtOldPage.renderingState===3","actual raster finished with "+kind+" builder continuation held");
  }
  async Task Resume(){
   await t.Run("rtResume()");
   await Need("rtDone&&rtError===null","canceled old render tail settles without exception");
  }
  async Task Normal(){
   await t.Run("rtRestoreQueue()");
   await Need("rtReady()","real annotation, editor, text and draw layers rebuilt");
  }
  try {
   // Old page finishes pixels, but not its annotation-layer continuation.
   await Hold("annotation");
   await t.Run("rtEvents.length=0;rtOldPage.reset()");
   await Need("!rtOldPage.drawLayer&&!rtOldPage.annotationEditorLayer&&!rtOldPage.annotationLayer","reset removes old layer ownership before delayed completion");
   await Resume();
   await Need("!rtOldPage.drawLayer&&!rtOldPage.annotationEditorLayer&&!rtEvents.some(e=>e[0]==='annotationlayerrendered')","canceled annotation tail does not create orphan draw layer or emit stale event");
   await Normal();
   // The second await is real DrawLayerBuilder.render, held after it returns.
   await Hold("draw");
   await t.Run("rtEvents.length=0;rtOldPage.reset()");
   await Need("!rtOldPage.drawLayer&&!rtOldPage.annotationEditorLayer","reset cancels real draw-layer builder");
   await Resume();
   await Need("!rtOldPage.drawLayer&&!rtOldPage.annotationEditorLayer&&!rtEvents.some(e=>e[0]==='annotationeditorlayerrendered')","canceled draw-layer tail cannot re-parent missing layer or construct editor");
   await Normal();
   // Same builder can legally finish when kept by CSS/update cancellation.
   await Hold("annotation");
   await t.Run("rtEvents.length=0;rtOldPage.cancelRendering({keepAnnotationLayer:true,keepTextLayer:true})");
   await Need("rtOldPage.annotationLayer===rtBuilder&&!rtOldPage.drawLayer","retained annotation builder remains owned by page");
   await Resume();
   await Need("rtOldPage.annotationLayer===rtBuilder&&!rtOldPage.drawLayer&&rtEvents.filter(e=>e[0]==='annotationlayerrendered').length===1","retained annotation layer dispatches completion without stale draw work");
   await t.Run("rtOldPage.reset()");
   await Normal();
   // Same WebView, actual new document and manager while old annotation await lives.
   await Hold("annotation");
   await t.Run("window.rtOldDoc=PDFViewerApplication.pdfDocument;window.rtOldManager=rtU();rtEvents.length=0;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(fixture)+"),c=>c.charCodeAt(0))})");
   await Need("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==rtOldDoc&&rtU()&&rtU()!==rtOldManager&&rtV.getPageView(0)&&rtV.getPageView(0)!==rtOldPage&&!rtOldPage.div.isConnected","replacement document has new manager and old page detached",20000);
   await Normal();
   await Resume();
   await Need("rtReady()&&!rtOldPage.drawLayer&&!rtOldPage.annotationEditorLayer&&!rtEvents.some(e=>e[0]==='annotationlayerrendered')","late old-document tail creates no orphan layer and leaves new document ready");
   await t.Run("document.getElementById('pen').click()");
   await Need("rtV.annotationEditorMode===15&&rtU()?.getMode()===15&&[...rtU().getEditors(0)].filter(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected).length===3","new manager promotes all three original annotations normally");
   await t.Run("document.getElementById('mouse').click();void rtMeta().then(a=>window.rtAfter=a)");
   await Need("rtV.annotationEditorMode===0&&rtU()?.getMode()===0&&rtAfter&&JSON.stringify(rtAfter)===JSON.stringify(rtOriginal)","all original annotation metadata survives renderer interruption and reopened document");
   await Need("window.errors.length===0","no runtime errors");
   Log("RTAIL TOTAL "+pass+" pass 0 fail");
  }finally{await t.Run("rtResume();rtRestoreQueue();for(const [name,fn] of rtEventFns)PDFViewerApplication.eventBus.off(name,fn)");}
 }
}
#endif
