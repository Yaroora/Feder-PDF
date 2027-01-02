#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestRenderQueue5112() {
  var t=active!;int pass=0;
  async Task Need(string js,string label,int timeout=10000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RQUEUE "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL RQUEUE "+label+" "+await t.Run("JSON.stringify({events:window.rqEvents,queued:window.rqQueued,pendingAtStart:window.rqPendingAtStart,scale:PDFViewerApplication.pdfViewer.currentScale,notice:document.querySelector('#notice')?.textContent})"));}
  await Need("PDFViewerApplication.pdfViewer.pagesCount>=10","multipage synthetic fixture");
  await t.Run("window.rqProxiesReady=false;void PDFViewerApplication.pdfViewer.pagesPromise.then(()=>window.rqProxiesReady=true)");
  await Need("rqProxiesReady","all synthetic page proxies loaded",30000);
  await t.Run("(()=>{const v=PDFViewerApplication.pdfViewer;document.getElementById('mouse').click();v.scrollMode=0;v.currentScaleValue='page-fit';v.currentPageNumber=1;v.scrollPageIntoView({pageNumber:1});v.update()})()");
  await Need("(()=>{const v=PDFViewerApplication.pdfViewer,vis=v._getVisiblePages().views;return v.currentPageNumber===1&&vis.length>0&&vis.every(p=>p.view.renderingState===3&&(!p.view.detailView||p.view.detailView.renderingState===3))})()","all initial visible pages fully rendered",15000);
  try {
   await t.Run("(()=>{const v=PDFViewerApplication.pdfViewer;window.rqEvents=[];window.rqQueued=null;window.rqPendingAtStart=false;window.rqV=v;window.rqQ=v.renderingQueue;window.rqProto=Object.getPrototypeOf(v.getPageView(0));window.rqDraw=rqProto.draw;rqProto.draw=function(...a){rqEvents.push({kind:'draw',id:this.id,pending:v.isScaleUpdatePending===true,visible:v._getVisiblePages().ids.has(this.id),scale:this.scale});return rqDraw.apply(this,a)};const vis=v._getVisiblePages();for(const p of v._pages){if(!vis.ids.has(p.id)&&(p.canvas||p.renderingState!==0))p.reset()}const orig=rqQ.getHighestPriority;rqQ.getHighestPriority=function(visible,...a){const selected=orig.call(this,visible,...a);rqQueued=selected?{id:selected.id,visible:visible.ids.has(selected.id),loaded:!!selected.pdfPage}:null;return selected};try{rqQ.renderHighestPriority(vis)}finally{rqQ.getHighestPriority=orig}v.updateScale({steps:1,drawingDelay:900});rqPendingAtStart=v.isScaleUpdatePending===true;rqQ.renderHighestPriority()})()");
   await Need("rqQueued!==null&&!rqQueued.visible&&rqQueued.loaded","actual offscreen prefetch selected before delayed zoom");
   await Need("rqPendingAtStart","zoom pending signal captured synchronously");
   await Task.Delay(200);
   await Need("!rqEvents.some(e=>e.pending&&!e.visible)","no speculative offscreen draws during zoom");
   await Need("rqV.isScaleUpdatePending===false","settled zoom clears gate",5000);
   await Need("(()=>{const vis=rqV._getVisiblePages().views;return vis.length>0&&vis.every(p=>p.view.renderingState===3)})()","visible pages fully rendered after settle",15000);
   await Need("rqEvents.some(e=>!e.pending&&!e.visible)","adjacent prefetch resumes after settle",15000);
   await Need("!rqEvents.some(e=>e.pending&&!e.visible)","entire delayed interval contains no speculative draws");
   Log("RQUEUE EVENTS "+await t.Run("JSON.stringify({queued:rqQueued,events:rqEvents})"));
   Log("RQUEUE TOTAL "+pass+" pass 0 fail");
  } finally {
   await t.Run("if(window.rqProto&&window.rqDraw)rqProto.draw=rqDraw");
  }
 }
}
#endif
