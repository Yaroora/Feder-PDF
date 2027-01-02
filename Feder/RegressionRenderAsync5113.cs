#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestRenderAsync5113(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="render-async-5113.pdf"||!Path.GetFullPath(t.FilePath!).StartsWith(Path.GetFullPath(Environment.CurrentDirectory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic render-async-5113.pdf");
  var fixture=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RASYNC "+label);pass++;return;}await Task.Delay(35);}while(Environment.TickCount64<end);throw new Exception("FAIL RASYNC "+label+" "+await t.Run("JSON.stringify({mode:PDFViewerApplication.pdfViewer.annotationEditorMode,page:PDFViewerApplication.pdfViewer.currentPageNumber,held:!!window.raHeld,adds:window.raAdds,busy:federBusy(),errors:window.errors,notice:document.querySelector('#notice')?.textContent,attached:window.raHeld?.isAttachedToDOM,oldLayerConnected:window.raLayer?.div?.isConnected})"));}
  await t.Run("window.raV=PDFViewerApplication.pdfViewer;window.raU=()=>raV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();raV.scrollMode=0;raV.currentScaleValue='page-fit';raV.currentPageNumber=1;raV.scrollPageIntoView({pageNumber:1});raV.update()");
  await Need("raV.pagesCount===2&&raV.getPageView(0).renderingState===3","synthetic page loaded");
  async Task BeginShape(){
   await t.Run("document.getElementById('shapes').click();document.getElementById('draw_square').click()");
   await Need("raV.annotationEditorMode===15&&raU()?.getMode()===15&&raU().getLayer(0)?.div?.isConnected&&!raU().getLayer(0).div.classList.contains('nonEditing')","shape tool ready");
   await t.Run("(()=>{window.raHeld=null;window.raAdds=0;window.raLayer=raU().getLayer(0);window.raDeserialize=raLayer.deserialize;window.raAdd=raLayer.add;let release;window.raHold=new Promise(r=>release=r);window.raRelease=release;raLayer.deserialize=async function(...a){const ed=await raDeserialize.apply(this,a);window.raHeld=ed;await raHold;return ed};raLayer.add=function(ed){if(ed===raHeld)raAdds++;return raAdd.call(this,ed)}})()");
   var r=JsonDocument.Parse(await t.Run("raV.getPageView(0).div.getBoundingClientRect().toJSON()")).RootElement;
   double X(double f)=>r.GetProperty("left").GetDouble()+r.GetProperty("width").GetDouble()*f;double Y(double f)=>r.GetProperty("top").GetDouble()+r.GetProperty("height").GetDouble()*f;
   async Task Mouse(string type,double x,double y,int buttons)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y,button=type=="mouseMoved"?"none":"left",buttons,clickCount=1}));
   await Mouse("mousePressed",X(.3),Y(.35),1);for(int i=1;i<=5;i++){await Mouse("mouseMoved",X(.3+.05*i),Y(.35+.04*i),1);await Task.Delay(15);}await Mouse("mouseReleased",X(.55),Y(.55),0);
   await Need("raHeld&&!raHeld.isAttachedToDOM&&raAdds===0&&federBusy()","actual deserialized shape is held before attachment and marked busy");
  }
  async Task Restore(){await t.Run("if(window.raRelease)raRelease();if(window.raLayer&&window.raDeserialize)raLayer.deserialize=raDeserialize;if(window.raLayer&&window.raAdd)raLayer.add=raAdd");}
  try{
   await BeginShape();
   await t.Run("raRelease()");
   await Need("!federBusy()&&raAdds===1&&raHeld.isAttachedToDOM&&raHeld.isSelected&&document.body.classList.contains('objectSelected')","normal shape completion still attaches and selects exactly once");
   await Restore();
   await t.Run("document.getElementById('mouse').click();document.getElementById('undo').click()");
   await Need("![...raU().getEditors(0)].includes(raHeld)","normal completed shape remains undoable");
   await BeginShape();
   await t.Run("document.getElementById('mouse').click()");
   await Need("raV.annotationEditorMode===0&&raU()?.getMode()===0&&document.getElementById('mouse').getAttribute('aria-pressed')==='true'","newer Mouse mode selected while shape pending");
   await t.Run("raRelease()");
   await Need("!federBusy()&&raAdds===1&&raHeld.isAttachedToDOM&&!raHeld.deleted&&raHeld.pageIndex===0&&[...raU().getEditors(0)].includes(raHeld)","completed shape attaches once to original page");
   await Need("raV.annotationEditorMode===0&&document.getElementById('mouse').getAttribute('aria-pressed')==='true'&&!raHeld.isSelected","late completion preserves newer Mouse selection");
   await Restore();
   await t.Run("document.getElementById('undo').click()");
   await Need("![...raU().getEditors(0)].includes(raHeld)&&raU().federCan(true)","one undo removes completed shape");
   await t.Run("document.getElementById('redo').click()");
   await Need("[...raU().getEditors(0)].includes(raHeld)&&!raHeld.deleted","redo restores completed shape");
   await t.Run("document.getElementById('mouse').click()");
   await BeginShape();
   await t.Run("window.raOld=PDFViewerApplication.pdfDocument;window.raOldManager=raU();void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(fixture)+"),c=>c.charCodeAt(0))})");
   await Need("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==raOld&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&raU()&&raU()!==raOldManager","replacement synthetic document is ready before stale decode completes",20000);
   await t.Run("raRelease()");
   await Need("!federBusy()&&raAdds===0&&!raHeld.isAttachedToDOM","stale completion never attaches to original layer");
   await Need("[...raU().getEditors(0)].filter(e=>!e.deleted&&!e.isEmpty()).length===0&&!raU().federCan(false)","new document contains no stale shape or undo command");
   await Need("window.errors.length===0","no runtime errors");
   Log("RASYNC TOTAL "+pass+" pass 0 fail");
  }finally{await Restore();}
 }
}
#endif
