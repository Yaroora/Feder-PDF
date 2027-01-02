#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestFailedBatchAttach5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="failed-batch-attach-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic failed-batch-attach-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS FAILEDATTACH "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);
   throw new Exception("FAIL FAILEDATTACH "+label+" "+await t.Run("JSON.stringify({mode:faV.annotationEditorMode,busy:federBusy(),all:faAll().map(e=>({id:e.id,attached:e.isAttachedToDOM,empty:e.isEmpty()})),failed:window.faFailed&&{id:faFailed.id,attached:faFailed.isAttachedToDOM,connected:faFailed.div?.isConnected},first:window.faFirst?.id,prepared:window.faPrepared,releases:window.faReleases,notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  await t.Run("window.faV=PDFViewerApplication.pdfViewer;window.faU=()=>faV._layerProperties.annotationEditorUIManager;window.faAll=()=>[...faU().getEditors(0)];window.faPaste=()=>{const d=new DataTransfer();d.setData('application/x-feder-pdf',JSON.stringify(faData));document.body.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));faV.currentScaleValue='page-fit';faV.currentPageNumber=1;document.getElementById('textTool').click()");
  await Need("faV.annotationEditorMode===3&&faV.getPageView(0).renderingState===3&&faU().getLayer(0)?.federTextReady()","synthetic PDF Text ready");
  var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=faV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.18,r.top+r.height*.2]})()"))!;
  foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual original text created");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Original H₂O"}));
  await t.Run("window.faOriginal=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await Need("faV.annotationEditorMode===0&&faAll().length===1&&!faOriginal.isInEditMode()","original committed");
  await t.Run("document.getElementById('pen').click()");
  await Need("faV.annotationEditorMode===15&&faU().getLayer(0)?.federReady()&&faAll().length===1","ordinary editable layer ready");
  await t.Run("""
    window.faGeometry=JSON.stringify(faOriginal.getPDFRect());window.faUndo=faU().federCan(false);window.faRedo=faU().federCan(true);window.faLayer=faU().getLayer(0);window.faImages=faU().imageManager;window.faDeserialize=faLayer.deserialize;window.faGet=faImages.getFromUrl;window.faDelete=faImages.deleteId;window.faData=(()=>{const a=faOriginal.serialize(true),c=document.createElement('canvas');c.width=64;c.height=40;const ctx=c.getContext('2d');ctx.fillStyle='#ef2020';ctx.fillRect(0,0,c.width,c.height);return[a,{annotationType:13,pageIndex:0,rect:[250,400,314,440],rotation:0,isSvg:false,bitmapUrl:c.toDataURL()}]})();faImages.getFromUrl=async function(url){const d=await faGet.call(this,url);faPrepared=d?.id;return d};faImages.deleteId=function(id){if(id===faPrepared)faReleases++;return faDelete.call(this,id)}
    """);
  try{
   foreach(var stage in new[]{"before","after"}){
    await t.Run("window.faStage="+JsonSerializer.Serialize(stage)+";window.faFailed=null;window.faFirst=null;window.faPrepared=null;window.faReleases=0;faLayer.deserialize=async function(data){const ed=await faDeserialize.call(this,data);if(data.annotationType===13){faFailed=ed;const render=ed.render;ed.render=function(){if(faStage==='after')render.call(this);throw Error('Injected batch clone render failure '+faStage)}}else faFirst=ed;return ed};faPaste()");
    await Need("!!faFailed&&!!faFirst&&!!faPrepared&&!federBusy()&&faReleases===1&&faAll().length===1&&faAll()[0]===faOriginal","actual injected "+stage+" render fails atomically and releases one predecoded image reference");
    await Need("faU().getEditor(faFailed.id)!==faFailed&&faU().getEditor(faFirst.id)!==faFirst&&faLayer.getEditorByUID(faFailed.uid)!==faFailed&&faLayer.getEditorByUID(faFirst.uid)!==faFirst&&!faFailed.isAttachedToDOM&&!faFailed.div?.isConnected&&!faFirst.isAttachedToDOM&&!PDFViewerApplication.pdfDocument.annotationStorage.has(faFailed.id)&&!PDFViewerApplication.pdfDocument.annotationStorage.has(faFirst.id)&&JSON.stringify(faOriginal.getPDFRect())===faGeometry&&faU().federCan(false)===faUndo&&faU().federCan(true)===faRedo","no partial manager/layer/storage/DOM or history registration remains: "+stage);
   }
  }finally{await t.Run("faLayer.deserialize=faDeserialize;faImages.getFromUrl=faGet;faImages.deleteId=faDelete");}
  await t.Run("faPaste()");
  await Need("!federBusy()&&faAll().length===3&&faAll().some(e=>e.editorType==='stamp'&&e.div?.querySelector('canvas')?.width>0)","valid actual mixed paste works after failure");
  await t.Run("faU().undo()");
  await Need("!federBusy()&&faAll().length===1&&faAll()[0]===faOriginal&&JSON.stringify(faOriginal.getPDFRect())===faGeometry","one Undo removes both successful copies after recovery");
  await t.Run("document.getElementById('mouse').click();document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed without phantom editor",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.faOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==faOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.page .annotationLayer')","native saved bytes reopened",20000);
  await t.Run("window.faMeta=null;void(async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();faMeta=a.map(x=>({type:x.subtype,text:x.contentsObj?.str}))})()");
  await Need("faMeta?.length===1&&faMeta[0].type==='FreeText'&&faMeta[0].text==='Original H₂O'&&window.errors.length===0","only original exact PDF annotation persisted, no uncaught runtime error");
  Log("FAILEDATTACH TOTAL "+pass+" pass 0 fail");
 }
}
#endif
