#if TEST
using System.Text.Json;

partial class Desk {
 async Task TestTextSafety5111(){
  var t=active!;
  int pass=0;
  async Task Need(string js,string label,int timeout=8000){
   var end=Environment.TickCount64+timeout;
   do{
    if(await t.Run("Boolean("+js+")")=="true"){Log("PASS TEXT SAFETY "+label);pass++;return;}
    await Task.Delay(60);
   }while(Environment.TickCount64<end);
   throw new Exception("FAIL TEXT SAFETY "+label+"; "+await t.Run("JSON.stringify({errors:window.errors,dirty:federDirty(false),busy:federBusy(),notice:document.querySelector('#notice')?.textContent})"));
  }
  await Need("PDFViewerApplication.pagesCount>=2","requires a disposable two-page PDF");
  await t.Run("window.safetyV=PDFViewerApplication.pdfViewer;window.safetyUi=()=>safetyV._layerProperties.annotationEditorUIManager;localStorage.federAuto='on';localStorage.saveDelay='120';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));safetyV.currentScaleValue='page-fit';safetyV.currentPageNumber=1;");
  await Task.Delay(500);
  async Task NewAt(double x,double y){
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=safetyV.getPageView(safetyV.currentPageNumber-1).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   for(int i=1;i<=2;i++)foreach(var type in new[]{"mousePressed","mouseReleased"})
    await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,modifiers=2,clickCount=i}));
   await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","new focused field");
  }
  async Task Type(string text)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
  await NewAt(.18,.25);
  await Type("Earlier saved text");
  await t.Run("window.safetyPrior=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await NewAt(.18,.55);
  await t.Run("window.safetyEmpty=document.activeElement.closest('.freeTextEditor').federEditor");
  await Need("safetyEmpty!==safetyPrior&&safetyEmpty.isInEditMode()&&safetyEmpty.isEmpty()&&!safetyEmpty.annotationElementId&&!PDFViewerApplication.pdfDocument.annotationStorage.has(safetyEmpty.id)&&federDirty(false)","fresh empty field coexists with prior dirty edit");
  await t.Run("void federSave(false,false,true)");
  await Need("!federBusy()&&!federDirty(false)&&safetyEmpty.div.isConnected&&safetyEmpty.isInEditMode()&&safetyEmpty.isEmpty()","earlier edits live-save without closing untouched empty box",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pagesCount>=2&&!!document.querySelector('.page .annotationLayer')","saved PDF reopens",15000);
  await t.Run("window.safetyV=PDFViewerApplication.pdfViewer;void(async()=>window.safetyAnn=(await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations()).filter(a=>a.subtype==='FreeText').map(a=>a.contentsObj?.str))()");
  await Need("window.safetyAnn?.length===1&&safetyAnn[0]==='Earlier saved text'","earlier text persisted; empty box not serialized");
  // Clearing a persisted annotation is not the same as an untouched blank
  // draft. Do not let a live save implicitly mark that deletion committed.
  await t.Run("document.getElementById('textTool').click()");
  await Need("safetyV.annotationEditorMode===3&&safetyUi().getLayer(0)?.federTextReady()&&[...safetyUi().getEditors(0)].some(e=>e.editorType==='freetext'&&e.annotationElementId)","persisted text promoted");
  await t.Run("window.safetyPersisted=[...safetyUi().getEditors(0)].find(e=>e.editorType==='freetext'&&e.annotationElementId);safetyPersisted.enterInEditMode();let r=document.createRange();r.selectNodeContents(safetyPersisted.editorDiv);let sel=getSelection();sel.removeAllRanges();sel.addRange(r);document.execCommand('delete')");
  await Need("safetyPersisted.isInEditMode()&&safetyPersisted.isEmpty()&&!!safetyPersisted.annotationElementId&&federDirty(false)","persisted field explicitly emptied");
  await t.Run("void federSave(false,false,true)");
  await Task.Delay(250);
  await Need("!federBusy()&&federDirty(false)&&safetyPersisted.isInEditMode()&&safetyPersisted.isEmpty()","live save does not silently commit persisted-empty deletion");
  await Type("Earlier saved text");
  await t.Run("document.getElementById('mouse').click()");
  // Re-enter a text tool and create a known field on page 1. Deliberately
  // evict its page view to simulate the same off-page path used by undo/redo.
  await t.Run("safetyV.currentPageNumber=1;safetyV.currentScaleValue='page-fit'");
  await Task.Delay(500);
  await NewAt(.18,.67);
  await Type("A longer line, measure it on its own page.");
  await t.Run("window.safetyDetached=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await Need("!safetyDetached.isInEditMode()&&safetyDetached.pageIndex===0","page-one field committed");
  await t.Run("safetyV.currentScale=Math.max(1.25,safetyV.currentScale);safetyV.currentPageNumber=2;safetyV.scrollPageIntoView({pageNumber:2});safetyV.update()");
  await Need("safetyV.currentPageNumber===2&&safetyUi().getLayer(1)?.div?.isConnected&&safetyV.getPageView(1).renderingState===3&&!safetyV._getVisiblePages().ids.has(1)","page two active");
  // Simulate actual eviction deterministically: background prefetch must not
  // reattach the deliberately evicted offscreen layer before the assertions.
  // The production renderer is restored even if an assertion fails.
  await t.Run("window.safetyQueue=safetyV.renderingQueue;window.safetyOriginalRender=safetyQueue.renderView;safetyQueue.renderView=function(view){if(view===safetyV.getPageView(0))return true;return safetyOriginalRender.call(this,view)}");
  try{
  await t.Run("window.safetyDims=[safetyDetached.width,safetyDetached.height];window.safetyOther=safetyUi().getLayer(1).div;window.safetyOtherHidden=safetyOther.hidden;safetyV.getPageView(0).reset()");
  await Need("!safetyUi().getLayer(0)&&!safetyDetached.div.isConnected","page one's editor layer evicted");
  Log(await t.Run("(()=>{try{safetyDetached.federSetWidth(105);federModified();return JSON.stringify({parent:safetyDetached.parent?.pageIndex,wrong:safetyOther.contains(safetyDetached.div),hidden:safetyOther.hidden,expectedHidden:safetyOtherHidden,dimensions:[safetyDetached.width,safetyDetached.height],old:safetyDims,layer0:!!safetyUi().getLayer(0),connected:safetyDetached.div.isConnected,pending:safetyUi().federUnmeasuredTextPages(),empty:safetyDetached.isEmpty(),id:safetyDetached.id})}catch(e){return String(e.stack)}})()"));
  await Need("!safetyOther.contains(safetyDetached.div)&&safetyOther.hidden===safetyOtherHidden&&safetyDetached.width===safetyDims[0]&&safetyDetached.height===safetyDims[1]&&safetyUi().federUnmeasuredTextPages().includes(1)","off-page width change never mounts/measures on page two");
  await t.Run("void federSave()");
  await Need("federDirty(false)&&!federBusy()&&document.querySelector('#notice')?.textContent.includes('Textfeldabmessungen')","save refuses stale geometry rather than writing a clipped field");
  }finally{await t.Run("if(window.safetyOriginalRender){safetyQueue.renderView=safetyOriginalRender;safetyOriginalRender=null}");}
  await t.Run("safetyV.currentPageNumber=1;safetyV.scrollPageIntoView({pageNumber:1});safetyV.update()");
  await Need("safetyUi().getLayer(0)?.div?.contains(safetyDetached.div)&&safetyUi().federUnmeasuredTextPages().length===0&&safetyDetached.serialize(true).federWidth===105","own page restores and remeasures pending width",12000);
  await t.Run("void federSave()");
  await Need("!federDirty(false)&&!federBusy()","save succeeds once own-page dimensions are available",20000);
  Log("TEXT SAFETY TOTAL "+pass+" pass 0 fail");
 }
}
#endif