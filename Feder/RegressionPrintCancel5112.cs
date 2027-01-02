#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestPrintCancel5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="print-cancel-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic print-cancel-5112.pdf");
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS PRINTCANCEL "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL PRINTCANCEL "+label+" "+await t.Run("JSON.stringify({done:window.pcDone,error:window.pcError,renderCalls:window.pcRenderCalls,cancels:window.pcCancels,heldBlob:window.pcBlob?.size,urls:window.pcURLs,revoked:window.pcRevoked,pages:window.pcService?.pagesOverview,current:window.pcService?.currentPage,active:window.pcService?.active,entries:window.pcService?.printContainer?.childElementCount,errors:window.errors})"));}
  await t.Run("window.pcApp=PDFViewerApplication;window.pcV=pcApp.pdfViewer;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();pcV.pagesRotation=90;pcV.currentScaleValue='page-fit';pcV.update();window.pcMeta=async()=>Promise.all([1,2].map(async i=>(await(await pcApp.pdfDocument.getPage(i)).getAnnotations()).map(a=>({id:a.id,type:a.subtype,text:a.contentsObj?.str,rect:a.rect}))));void pcMeta().then(v=>window.pcOriginal=v)");
  await Need("pcV.pagesCount===2&&pcV.pageViewsReady&&pcV.pagesRotation===90&&pcOriginal?.every(a=>a.length===1)","two actual mixed-size, intrinsic-rotation pages and original annotations ready");
  // Exercise real custom preview, never press the button that opens native printing.
  await t.Run("window.print()");
  await Need("document.getElementById('printDesk').open&&document.querySelector('#pdPaper canvas')&&!document.getElementById('pdGo').disabled","custom print preview renders first page without physical printing");
  await t.Run("const r=document.getElementById('pdRange');r.focus();r.value='2';r.dispatchEvent(new InputEvent('input',{bubbles:true}))");
  await Need("document.querySelector('#pdPaper canvas')?.width===1300&&document.querySelector('#pdPaper canvas')?.height===867&&document.getElementById('pdPage').textContent.includes('2')&&!document.getElementById('pdGo').disabled","real range preview honors second page intrinsic and viewer rotation");
  await t.Run("document.getElementById('pdClose').click()");
  await Need("!document.getElementById('printDesk').open&&!pcApp.printService","preview closed without opening printer or active service");
  await t.Run("window.pcURLs=[];window.pcRevoked=[];window.pcOrigURL=URL.createObjectURL;window.pcOrigRevoke=URL.revokeObjectURL;URL.createObjectURL=function(blob){const url=pcOrigURL.call(this,blob);pcURLs.push(url);return url};URL.revokeObjectURL=function(url){pcRevoked.push(url);return pcOrigRevoke.call(this,url)};window.pcStart=(pages)=>{window.federPrintPages=pages;window.federPrintRotation=pcV.pagesRotation;try{pcApp.beforePrint()}finally{window.federPrintPages=null;window.federPrintRotation=null}window.pcService=pcApp.printService;if(!pcService)throw Error('actual print service was not initialized');pcDone=false;pcError=null;pcRenderCalls=pcCancels=0;pcBlob=null;pcHeldContinue=null;pcURLBase=pcURLs.length;pcRevBase=pcRevoked.length};window.pcRun=()=>{void pcService.renderPages().then(()=>pcDone=true,e=>{pcError=e.stack||String(e);pcDone=true})};window.pcStop=()=>{if(pcApp.printService)pcApp.afterPrint()};window.pcRestoreRender=()=>{if(window.pcPage&&window.pcOriginalRender)pcPage.render=pcOriginalRender;pcOriginalRender=null};window.pcWatchRender=()=>{window.pcPage=pcService.federPageViews[0];const original=window.pcOriginalRender=pcPage.render;pcPage.render=function(...args){pcRenderCalls++;const task=original.apply(this,args),cancel=task.cancel;task.cancel=function(...c){pcCancels++;return cancel.apply(this,c)};window.pcTask=task;task.onContinue=cont=>{pcHeldContinue=cont};return task}}");
  try {
   // Real service waits for annotation-storage print snapshot. Cancel before restoring it.
   await t.Run("pcStart([1]);pcWatchRender();const real=pcService._printAnnotationStoragePromise;let release;pcService._printAnnotationStoragePromise=new Promise(r=>release=r);window.pcReleaseStorage=()=>void real.then(release);pcRun()");
   await Need("pcService.active&&pcService.currentPage===0&&pcRenderCalls===0&&!pcDone","real print service waiting for held snapshot");
   await t.Run("pcStop();pcReleaseStorage()");
   await Need("pcDone&&!!pcError&&pcRenderCalls===0&&!pcService.active&&!pcApp.printService","cancel before snapshot resolves starts no raster and settles job");
   await t.Run("pcRestoreRender()");
   // Real PDFPage render task with a held onContinue callback.
   await t.Run("pcStart([1]);pcWatchRender();pcRun()");
   await Need("pcRenderCalls===1&&typeof pcHeldContinue==='function'&&!pcDone&&pcService.active","actual PDF render task held before continuing");
   await t.Run("pcStop()");
   await Need("pcCancels===1&&pcDone&&!!pcError&&!pcService.active&&!pcApp.printService","Cancel aborts real active print RenderTask and settles job");
   await t.Run("pcRestoreRender()");
   // Hold actual canvas encoder completion, not a fake map/would-be image.
   await t.Run("pcStart([1]);const canvas=pcService.scratchCanvas,encode=canvas.toBlob;canvas.toBlob=function(callback,...args){return encode.call(this,blob=>{window.pcBlob=blob;window.pcReleaseBlob=()=>callback(blob)},...args)};pcRun()");
   await Need("pcBlob?.size>0&&!pcDone&&pcService.active&&pcURLs.length===pcURLBase","real encoded print page ready with toBlob callback held");
   await t.Run("pcStop()");
   await Need("pcDone&&!!pcError&&!pcApp.printService&&!pcService.active&&pcService.scratchCanvas===null","cancel while image pending settles and releases scratch canvas");
   await t.Run("pcReleaseBlob();window.pcReleaseBlob=null");await Task.Delay(200);
   await Need("pcURLs.length===pcURLBase&&pcRevoked.length===pcRevBase&&!pcApp.printService&&window.errors.length===0","late real blob callback cannot allocate orphan URL or render another page");
   // Completed service uses the real page pipeline, but never performPrint().
   await t.Run("pcStart([2,1]);pcRun()");
   await Need("pcDone&&!pcError&&pcService.active&&pcService.printContainer.querySelectorAll('.printedPage img').length===2","normal real mixed-size print service renders both pages",25000);
   await t.Run("window.pcPrinted=[...pcService.printContainer.querySelectorAll('.printedPage')].map(el=>({w:el.querySelector('img').naturalWidth,h:el.querySelector('img').naturalHeight,page:el.style.page,width:el.style.width,height:el.style.height}))");
   Log("PRINTCANCEL COMPLETED "+await t.Run("JSON.stringify({images:pcPrinted,overview:pcService.pagesOverview,urls:pcURLs.slice(pcURLBase)})"));
   await Need("pcPrinted.length===2&&pcPrinted[0].w===875&&pcPrinted[0].h===583&&pcPrinted[1].w===850&&pcPrinted[1].h===637&&pcPrinted[0].page!==pcPrinted[1].page&&pcURLs.length===pcURLBase+2","selected order, intrinsic/global rotation, physical 150dpi mixed sizes and both encoded pages preserved");
   await t.Run("pcStop()");
   await Need("!pcApp.printService&&pcURLs.slice(pcURLBase).every(u=>pcRevoked.slice(pcRevBase).includes(u))&&!pcService.printContainer.childElementCount&&pcService.scratchCanvas===null","completed service revokes every image URL and releases canvas");
   await t.Run("void pcMeta().then(a=>window.pcAfter=a)");
   await Need("pcAfter&&JSON.stringify(pcAfter)===JSON.stringify(pcOriginal)&&!federDirty(false)","original annotation metadata unchanged and document remains clean");
   await Need("window.errors.length===0","no runtime errors");
   Log("PRINTCANCEL TOTAL "+pass+" pass 0 fail");
  }finally{await t.Run("pcStop();pcRestoreRender();window.pcReleaseStorage?.();window.pcReleaseBlob?.();URL.createObjectURL=pcOrigURL;URL.revokeObjectURL=pcOrigRevoke");}
 }
}
#endif
