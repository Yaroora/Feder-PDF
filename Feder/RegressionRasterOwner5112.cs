#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestRasterOwner5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="tool-through-control-5111.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic tool-through-control-5111.pdf");
  async Task Need(string js,string label,int timeout=18000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RASTEROWNER "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL RASTEROWNER "+label+" "+await t.Run("JSON.stringify({kind:window.roKind,view:window.roView?.renderingId,state:window.roView?.renderingState,events:window.roEvents,records:window.roRows?.map(r=>({ready:r.ready,error:r.error,canvas:[r.canvas?.width,r.canvas?.height],released:r.released})),callbacks:window.roCallbacks,owned:window.roView?.renderTask===window.roRows?.at(-1)?.task,page:roV.getPageView(0)?.renderingState,detail:roV.getPageView(0)?.detailView?.renderingState,errors:window.errors})"));}
  await t.Run("window.roV=PDFViewerApplication.pdfViewer;window.roU=()=>roV._layerProperties.annotationEditorUIManager;window.roQueue=roV.renderingQueue;window.roPriority=roQueue.renderHighestPriority;window.roReady=()=>{const p=roV.getPageView(0);return p?.renderingState===3&&p.annotationLayer?.div?.isConnected&&p.annotationEditorLayer?.div?.isConnected&&roU()?.getLayer(0)?.div?.isConnected};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();roV.currentScaleValue='page-fit';roV.update();window.roMeta=async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();return a.map(e=>({id:e.id,type:e.subtype,text:e.contentsObj?.str,rect:e.rect,ink:e.inkLists,quad:e.quadPoints}))};void roMeta().then(a=>window.roOriginal=a)");
  await Need("roReady()&&roOriginal?.length===3","actual PDF page and three original annotations ready");
  await t.Run("window.roEvents=[];window.roEvent=e=>{if(e.source===window.roView&&!e.cssTransform)roEvents.push({detail:e.isDetailView,error:!!e.error})};PDFViewerApplication.eventBus.on('pagerendered',roEvent);window.roStart=kind=>{roKind=kind;const p=roV.getPageView(0),v=window.roView=kind==='detail'?p.detailView:p;if(!v)throw Error('actual target view missing');roQueue.renderHighestPriority=()=>{};window.roPage=v.pdfPage;const original=window.roOriginalRender=roPage.render;window.roRows=[];roEvents.length=0;roPage.render=function(opts){const task=original.call(this,opts),real=task.promise,gate=Promise.withResolvers(),row={task,canvas:opts.canvas,ready:false,released:false,release(){if(this.released)return;this.released=true;gate.resolve()}};roRows.push(row);Object.defineProperty(task,'promise',{value:gate.promise,configurable:true});real.then(()=>row.ready=true,error=>{row.error=error.stack||String(error);gate.reject(error)});return task};v.reset();roQueue.renderView(v)};window.roRestore=()=>{for(const r of window.roRows||[])if(r.ready&&!r.released)r.release();if(window.roPage&&window.roOriginalRender)roPage.render=roOriginalRender;window.roOriginalRender=null;roQueue.renderHighestPriority=roPriority;roV.update();roPriority.call(roQueue)};window.roCancelClass=null;void import('../build/pdf.mjs').then(m=>roCancelClass=m.RenderingCancelledException)");
  await Need("typeof roCancelClass==='function'","real PDF.js cancellation class available for late-callback control");
  async Task Exercise(string kind){
   await t.Run("roStart("+JsonSerializer.Serialize(kind)+")");
   await Need("roRows.length===1&&roRows[0].ready&&!roRows[0].released&&roView.renderTask===roRows[0].task&&roView.renderingState!==3&&roEvents.length===0","real "+kind+" raster completed while Base continuation held");
   // Resolve the old promise and synchronously cancel/start replacement before
   // its microtask can continue. Uses the actual WebView PDF.js RenderTask.
   await t.Run("roRows[0].release();roView.reset();roQueue.renderView(roView)");
   await Need("roRows.length===2&&roRows[1].ready&&!roRows[1].released&&roView.renderTask===roRows[1].task&&roView.renderingState!==3&&roEvents.length===0","stale fulfilled "+kind+" task cannot finish replacement or dispatch page event");
   await t.Run("window.roCallbacks=(()=>{const canvas=roView.canvas,state=roView.renderingState,old=roRows[0].task;let continued=0;old.onFrame?.();old.onContinue?.(()=>continued++);old.onError?.(new roCancelClass('QA stale callback'));return {continued,sameCanvas:roView.canvas===canvas,sameState:roView.renderingState===state,owned:roView.renderTask===roRows[1].task}})()");
   await Need("roCallbacks.continued===0&&roCallbacks.sameCanvas&&roCallbacks.sameState&&roCallbacks.owned&&roEvents.length===0","delayed old "+kind+" frame, continue and cancel callbacks ignored");
   await t.Run("roRows[1].release()");
   await Need("roView.renderingState===3&&!roView.renderTask&&roEvents.length===1&&roEvents[0].detail===(roKind==='detail')&&!roEvents[0].error&&roView.canvas?.isConnected&&roView.canvas.width>0&&roView.canvas.height>0","replacement "+kind+" completes exactly once with actual visible raster");
   await t.Run("roRestore()");
  }
  try{
   await Exercise("page");
   await Need("roReady()","normal text, draw and annotation layer tail still ready");
   // Synthetic fixture only: lower base canvas cap to force real high-resolution
   // detail view at high zoom even on the hosted CI display, without global tuning.
   await t.Run("window.roCap=roV.getPageView(0).maxCanvasPixels;roV.getPageView(0).maxCanvasPixels=120000;roV.getPageView(0).enableDetailCanvas=true;roV.currentScale=2.5;roV.update();roPriority.call(roQueue)");
   await Need("roV.getPageView(0).renderingState===3&&roV.getPageView(0).detailView?.renderingState===3&&roV.getPageView(0).detailView.canvas?.isConnected","actual restricted base raster produces high-resolution detail view",25000);
   await Exercise("detail");
   await t.Run("roV.getPageView(0).maxCanvasPixels=roCap;roV.currentScaleValue='page-fit';roV.update();roPriority.call(roQueue);void roMeta().then(a=>window.roAfter=a)");
   await Need("roReady()&&roAfter&&JSON.stringify(roAfter)===JSON.stringify(roOriginal)","all original annotations and ordinary page geometry preserved after detail test");
   await Need("window.errors.length===0","no runtime errors");
   Log("RASTEROWNER TOTAL "+pass+" pass 0 fail");
  }finally{await t.Run("roRestore();if(window.roCap!=null&&roV.getPageView(0))roV.getPageView(0).maxCanvasPixels=roCap;PDFViewerApplication.eventBus.off('pagerendered',roEvent)");}
 }
}
#endif
