#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestHistoryOwner5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="history-owner-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic history-owner-5112.pdf");
  async Task Need(string js,string label,int timeout=10000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS HISTORYOWNER "+label);pass++;return;}await Task.Delay(50);}while(Environment.TickCount64<end);
   throw new Exception("FAIL HISTORYOWNER "+label+" "+await t.Run("JSON.stringify({mode:hoV.annotationEditorMode,selected:hoU().firstSelectedEditor?.id,active:document.activeElement?.className,a:window.hoA&&hoSize(hoA),b:window.hoB&&hoSize(hoB),geometry:window.hoB&&hoGeo(hoB),expected:window.hoGeom,meta:window.hoMeta,errors:window.errors})"));
  }
  async Task MouseMode(){
   await t.Run("document.getElementById('mouse').click()");
   await Need("hoV.annotationEditorMode===0&&hoU().getMode()===0&&!hoU().hasSelection","Mouse tool settles");
  }
  async Task Click(double[] xy){
   foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
  }
  async Task NewAt(double x,double y,string key,string text){
   await MouseMode();await t.Run("document.getElementById('textTool').click()");
   await Need("hoV.annotationEditorMode===3&&hoU().getMode()===3&&hoU().getLayer(0)?.federTextReady()","Text tool ready");
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=hoV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   await Click(xy);
   await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual pointer creates text "+key);
   await t.Run("window."+key+"=document.activeElement.closest('.freeTextEditor').federEditor");
   await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
   await Need(key+".editorDiv.innerText==="+JsonSerializer.Serialize(text)+"&&"+key+".isInEditMode()","actual typed field "+key);
  }
  async Task Select(string key){
   await MouseMode();
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r="+key+".div.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()"))!;
   await Click(xy);
   await Need("hoV.annotationEditorMode===3&&hoU().getMode()===3&&hoU().firstSelectedEditor==="+key+"&&"+key+".isSelected&&!"+key+".isInEditMode()","actual selection "+key+" without editing");
  }
  async Task Size(string key,int value,string label){
   await t.Run("document.getElementById('fontPt').value='"+value+"';document.getElementById('fontPt').dispatchEvent(new Event('change',{bubbles:true}))");
   await Need("hoSize("+key+")==="+value,label);
  }
  await t.Run("window.hoV=PDFViewerApplication.pdfViewer;window.hoU=()=>hoV._layerProperties.annotationEditorUIManager;window.hoSize=e=>e.propertiesToUpdate.find(v=>v[0]===11)[1];window.hoGeo=e=>JSON.stringify([e.x,e.y,e.width,e.height]);localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));localStorage.textSize='14';window.dispatchEvent(new StorageEvent('storage',{key:'textSize'}));hoV.currentScaleValue='page-fit';hoV.currentPageNumber=1;hoV.update()");
  await Need("hoV.currentPageNumber===1&&hoV.getPageView(0).renderingState===3","synthetic PDF ready");await Task.Delay(300);
  await NewAt(.18,.2,"hoA","Owner A");await NewAt(.18,.4,"hoB","Owner B");
  await Need("hoA!==hoB&&hoSize(hoA)===14&&hoSize(hoB)===14","independent original fields same size");
  await Select("hoA");await Size("hoA",18,"first adjustment A to 18");await Size("hoA",20,"continuous adjustment A to 20");
  await Select("hoB");await Size("hoB",26,"same parameter B to 26");
  await Need("hoSize(hoA)===20&&hoSize(hoB)===26","different owners sizes before undo");
  await t.Run("hoU().undo()");
  await Need("hoSize(hoA)===20&&hoSize(hoB)===14","first Undo affects B only");
  await t.Run("hoU().undo()");
  await Need("hoSize(hoA)===14&&hoSize(hoB)===14","second Undo coalesces A continuous adjustment to original");
  await t.Run("hoU().redo()");
  await Need("hoSize(hoA)===20&&hoSize(hoB)===14","first Redo affects A only");
  await t.Run("hoU().redo()");
  await Need("hoSize(hoA)===20&&hoSize(hoB)===26","second Redo affects B only");
  // Branch from B's size command: a different real action must be discarded
  // when the user undoes it and changes the font size again.
  await t.Run("window.hoGeom=hoGeo(hoB)");
  foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key="ArrowRight",code="ArrowRight",windowsVirtualKeyCode=39}));
  await Need("hoGeo(hoB)!==hoGeom&&hoSize(hoB)===26","actual movement creates distinct later history action");
  await t.Run("hoU().undo()");
  await Need("hoGeo(hoB)===hoGeom&&hoSize(hoB)===26","movement undone before new branch");
  await Size("hoB",30,"new adjustment after undo sets B 30");
  await t.Run("window.hoBranchGeom=hoGeo(hoB);hoU().redo()");
  await Need("hoGeo(hoB)===hoBranchGeom&&hoSize(hoA)===20&&hoSize(hoB)===30","obsolete redo cannot mutate abandoned movement");
  await t.Run("hoU().undo()");
  await Need("hoSize(hoB)===26&&hoSize(hoA)===20","new branch Undo retains previous owner size");
  await t.Run("hoU().redo()");
  await Need("hoSize(hoB)===30&&hoSize(hoA)===20&&hoGeo(hoB)===hoBranchGeom","new branch Redo replaces only B adjustment");
  await MouseMode();await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.hoOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==hoOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.page .annotationLayer')","actual saved PDF bytes reopened",20000);
  await t.Run("window.hoMeta=null;void(async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();window.hoMeta=a.filter(x=>x.subtype==='FreeText').map(x=>({text:x.contentsObj?.str,size:x.defaultAppearanceData?.fontSize}))})()");
  await Need("hoMeta?.length===2&&hoMeta.some(e=>e.text==='Owner A'&&e.size===20)&&hoMeta.some(e=>e.text==='Owner B'&&e.size===30)","saved independent fields and correct final font sizes");
  await Need("window.errors.length===0","no runtime errors");
  Log("HISTORYOWNER TOTAL "+pass+" pass 0 fail");
 }
}
#endif
