#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestStampDecodeOwner5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="save-serialize-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic save-serialize-5112.pdf");
  async Task Need(string js,string label,int timeout=18000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS STAMPDECODE "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL STAMPDECODE "+label+" "+await t.Run("JSON.stringify({page:window.doV?.currentPageNumber,mode:window.doV?.annotationEditorMode,visible:window.doV?._getVisiblePages()?.views?.map(v=>v.id),stage:window.doStage,requests:window.doRequests,releases:window.doReleases,held:window.doHeld,editor:window.doEd&&{id:doEd.id,attached:doEd.isAttachedToDOM,parent:!!doEd.parent,pending:doEd.federPendingImage},err:window.doError,errors:window.errors})"));}
  await t.Run("window.doApp=PDFViewerApplication;window.doV=doApp.pdfViewer;window.doU=()=>doV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();doV.currentScaleValue='page-fit';doV.currentPageNumber=1;doV.scrollPageIntoView({pageNumber:1});doV.update();window.doPdf=null;void import('../build/pdf.mjs').then(m=>doPdf=m);window.doOldDoc=doApp.pdfDocument;void doOldDoc.getData().then(b=>window.doBytes=b.slice());window.doNewStamps=()=>[...doU().getEditors(0)].filter(e=>e.editorType==='stamp'&&!e.annotationElementId&&!e.deleted&&!e.isEmpty());window.doPixels=e=>{const c=e?.div?.querySelector('canvas');return c?.width&&c.height?Array.from(c.getContext('2d').getImageData(c.width>>1,c.height>>1,1,1).data):null};window.doMagenta=p=>p?.[0]>200&&p[1]<60&&p[2]>130&&p[2]<220;window.doRun=(fn,key)=>{doError=null;window[key]=null;void(async()=>{try{window[key]=await fn()}catch(e){doError=e.stack||String(e);console.error(e)}})()};window.doPaste=async name=>{const c=document.createElement('canvas');c.width=128;c.height=96;const ctx=c.getContext('2d');ctx.fillStyle='rgb(231,31,171)';ctx.fillRect(0,0,128,96);const blob=await new Promise(r=>c.toBlob(r));c.width=c.height=0;await doU().getLayer(0).pasteEditor({mode:13},{bitmapFile:new File([blob],name,{type:'image/png'})});return true};window.doHold=(manager,method)=>{const imageManager=manager.imageManager,old=imageManager[method].bind(imageManager);window.doRequests=0;window.doHeld=true;const gate=new Promise(r=>window.doRelease=()=>{doHeld=false;r()});imageManager[method]=async(...a)=>{doRequests++;await gate;return old(...a)};window.doRestore=()=>imageManager[method]=old};window.doStage='initial'");
  await Need("doPdf&&doBytes?.length>0&&doV.pagesCount===2&&doV.pageViewsReady&&doV.getPageView(0).renderingState===3&&doU()?.getLayer(0)?.federReady()","actual two-page PDF and editor layer ready");
  await t.Run("window.doManager=doU();doHold(doManager,'getFromFile');doRun(()=>doPaste('eviction-image.png'),'doPasteResult')");
  await Need("doPasteResult===true&&doRequests===1&&doHeld&&doV.annotationEditorMode===13&&doNewStamps().length===1&&federBusy()","actual raw image decoder held and registered editor busy");
  await t.Run("window.doEd=doNewStamps()[0];window.doStage='evict';doV.currentScaleValue='2';doV.currentPageNumber=2;doV.scrollPageIntoView({pageNumber:2});doV.update()");
  await Need("doV.currentPageNumber===2&&doV._getVisiblePages().views.every(v=>v.id!==1)&&doV.getPageView(1).renderingState===3","actual first page is offscreen and visible second page raster settled");
  // Freeze only automatic queue dispatch while forcing the actual offscreen
  // reset, so prefetch cannot reattach the editor before the held decode.
  await t.Run("window.doQueue=doApp.pdfRenderingQueue;window.doQueueRender=doQueue.renderHighestPriority;doQueue.renderHighestPriority=()=>{};if(doEd.parent)doV.getPageView(0).reset()");
  await Need("doEd.parent===null&&!doEd.isAttachedToDOM&&doManager.getEditor(doEd.id)===doEd&&doHeld","actual page reset evicts editor layer but retains owning document editor");
  await t.Run("doRestore();doRelease()");
  await Need("!doManager.federHasPendingImage&&!federBusy()&&doEd.parent===null&&doManager.getEditor(doEd.id)===doEd&&doApp.pdfDocument.annotationStorage.has(doEd.id)&&!!doEd.serialize()?.bitmapId&&doManager.federCan(false)&&window.errors.length===0","actual offscreen decode completes exact owned image and one undoable edit without null parent failure");
  await t.Run("doQueue.renderHighestPriority=doQueueRender;doV.currentScaleValue='page-fit';doV.currentPageNumber=1;doV.scrollPageIntoView({pageNumber:1});doV.update()");
  await Need("doEd.parent===doManager.getLayer(0)&&doEd.isAttachedToDOM&&doEd.div.isConnected&&doMagenta(doPixels(doEd))","actual returning to page reattaches decoded image with correct pixels");
  await t.Run("window.doStage='redo';window.doIM=doManager.imageManager;window.doDel=doIM.deleteId.bind(doIM);window.doReleases=[];doIM.deleteId=function(id){doReleases.push(id);return doDel(id)};doManager.undo();window.doInitialRelease=doReleases.length;doHold(doManager,'getFromId');doManager.redo()");
  await Need("doInitialRelease===1&&doRequests===1&&doHeld&&doManager.getEditor(doEd.id)===doEd&&doEd.federPendingImage&&federBusy()","real Undo releases owned image; real Redo begins held ref acquisition");
  await t.Run("doEd.rebuild();doEd.rebuild()");
  await Need("doRequests===1&&doHeld","rebuild/reattach while actual getFromId pending does not issue duplicate decode");
  await t.Run("doManager.undo()");
  await Need("!doManager.getEditor(doEd.id)&&doReleases.length===doInitialRelease&&!federBusy()&&doManager.federCan(true)","real Undo before redo acquisition does not release unacquired cache or leave pending busy");
  await t.Run("doRestore();doRelease()");
  await Need("doReleases.length===doInitialRelease+1&&!doManager.getEditor(doEd.id)&&!federBusy()&&window.errors.length===0","actual stale redo acquisition releases precisely its one acquired reference");
  await t.Run("doManager.redo()");
  await Need("doManager.getEditor(doEd.id)===doEd&&!doManager.federHasPendingImage&&!federBusy()&&doMagenta(doPixels(doEd))&&doManager.federCan(false)&&!doManager.federCan(true)","normal subsequent redo restores real image and no nested undo command");
  await t.Run("doIM.deleteId=doDel;document.getElementById('mouse').click()");
  await Need("doV.annotationEditorMode===0&&doU()?.getMode()===0&&!federBusy()","ordinary editor mode settles before actual PDF save");
  await t.Run("doRun(async()=>{const bytes=await doApp.pdfDocument.saveDocument(),load=doPdf.getDocument({data:bytes.slice()});try{const doc=await load.promise,p=await doc.getPage(1),a=await p.getAnnotations();return {stamp:a.filter(x=>x.subtype==='Stamp'&&x.hasAppearance).length,ink:a.filter(x=>x.subtype==='Ink').length}}finally{await load.destroy()}},'doSaved')");
  await Need("doSaved?.stamp===1&&doSaved.ink===1","real PDF save/reparse retains offscreen-restored image and original Ink",25000);
  await t.Run("window.doStage='replace';doHold(doManager,'getFromFile');doRun(()=>doPaste('replacement-stale-image.png'),'doPasteResult')");
  await Need("doPasteResult===true&&doHeld&&doRequests===1&&doNewStamps().length===2&&federBusy()","second actual raw decode held before same-WebView document replacement");
  await t.Run("window.doStale=doNewStamps().find(e=>e!==doEd);window.doOldIM=doManager.imageManager;window.doOldDelete=doOldIM.deleteId.bind(doOldIM);window.doStaleReleases=0;doOldIM.deleteId=function(id){doStaleReleases++;return doOldDelete(id)};void doApp.open({data:doBytes.slice()})");
  await Need("doApp.pdfDocument!==doOldDoc&&doV.pagesCount===2&&doV.getPageView(0).renderingState===3&&doU()!==doManager&&!doManager.getEditor(doStale.id)&&!doStale.isAttachedToDOM","actual same-WebView replacement clears old editor ownership before decode returns",25000);
  await t.Run("window.doNewStorage=doApp.pdfDocument.annotationStorage;window.doNewSize=doNewStorage.size;window.doBeforeStaleRelease=doStaleReleases;doRestore();doRelease()");
  await Need("doStaleReleases===doBeforeStaleRelease+1&&doApp.pdfDocument.annotationStorage===doNewStorage&&doNewStorage.size===doNewSize&&!doU().federHasPendingImage&&!federBusy()&&window.errors.length===0","stale actual decode releases only old acquired ref, new PDF storage unchanged and no runtime error");
  await t.Run("doOldIM.deleteId=doOldDelete;window.doStage='done'");
  Log("STAMPDECODE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
