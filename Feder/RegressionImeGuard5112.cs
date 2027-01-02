#if TEST
using System.Text.Json;
using System.Security.Cryptography;
partial class Desk{
 async Task TestImeGuard5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="ime-save-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic ime-save-5112.pdf");
  var original=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)));
  async Task Need(string js,string label,int timeout=12000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS IMEGUARD "+label);pass++;return;}await Task.Delay(50);}while(Environment.TickCount64<end);
   throw new Exception("FAIL IMEGUARD "+label+" "+await t.Run("JSON.stringify({trace:window.imeTrace,live:window.imeEd?.isInEditMode(),connected:window.imeBox?.isConnected,text:window.imeBox?.innerText,focus:document.activeElement?.className,busy:federBusy(),dirty:federDirty(false),notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  await t.Run("window.imeV=PDFViewerApplication.pdfViewer;window.imeU=()=>imeV._layerProperties.annotationEditorUIManager;window.imeTrace=[];window.imeAbort=new AbortController();for(const k of ['compositionstart','compositionupdate','compositionend','input'])window.addEventListener(k,e=>{if(e.target?.closest?.('.freeTextEditor .internal'))imeTrace.push({kind:k,composing:e.isComposing??null,data:e.data??null,trusted:e.isTrusted})},{capture:true,signal:imeAbort.signal});localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));imeV.currentScaleValue='page-fit';imeV.currentPageNumber=1;document.getElementById('textTool').click()");
  await Need("imeV.annotationEditorMode===3&&imeU().getMode()===3&&imeU().getLayer(0)?.federTextReady()&&imeV.getPageView(0).renderingState===3","synthetic editor ready");
  var p=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=imeV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.25,r.top+r.height*.25]})()"))!;
  foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=p[0],y=p[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual pointer creates text editor");
  await t.Run("window.imeBox=document.activeElement;window.imeEd=imeBox.closest('.freeTextEditor').federEditor");
  async Task Type(string text)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
  await Type("H");
  // CDP emits real Chromium composition events, not a synthetic DOM flag.
  await t.Core.CallDevToolsProtocolMethodAsync("Input.imeSetComposition",JsonSerializer.Serialize(new{text="e",selectionStart=1,selectionEnd=1}));
  await Need("imeTrace.some(e=>e.kind==='compositionstart'&&e.trusted)&&!imeTrace.some(e=>e.kind==='compositionend')&&imeEd.isInEditMode()&&document.activeElement===imeBox&&federBusy()","actual Chromium IME candidate active and host busy gate set");
  await t.Run("window.imeDuring=imeBox.innerText;window.imeDirtyProbe=federDirty();void federSave()");
  await Need("imeDirtyProbe&&imeEd.isInEditMode()&&document.activeElement===imeBox&&imeBox.innerText===imeDuring&&federBusy()&&!imeTrace.some(e=>e.kind==='compositionend')&&!document.querySelector('#notice').hidden","host dirty query and manual Save do not end or discard real composition");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)))!=original)throw new Exception("Composition guard unexpectedly wrote the PDF");
  // Chromium's insertText commits the current IME candidate. Use an actual
  // supported accented character to verify exact PDF persistence.
  await Type("é");
  await Need("imeTrace.some(e=>e.kind==='compositionend'&&e.data==='é')&&imeTrace.some(e=>e.kind==='input'&&e.data==='é'&&e.trusted)&&imeBox.innerText==='Hé'&&imeEd.isInEditMode()&&!federBusy()","actual IME commit produces exact H accented-e and releases busy gate");
  Log("IMEGUARD CDP END EVENT "+await t.Run("JSON.stringify(imeTrace.filter(e=>e.kind==='compositionend'))"));
  // The isolated Windows runner may not deliver real external window blur.
  // Exercise the same null-related-target WebView focus contract without
  // Alt-Tabbing a person's desktop; actual typing and Save are still CDP.
  await t.Run("window.imeRange={a:getSelection().anchorNode,o:getSelection().anchorOffset,f:getSelection().focusNode,p:getSelection().focusOffset};window.dispatchEvent(new FocusEvent('blur'));imeBox.dispatchEvent(new FocusEvent('focusout',{bubbles:true,relatedTarget:null}));getSelection().removeAllRanges();window.dispatchEvent(new FocusEvent('focus'))");
  await Need("imeEd.isInEditMode()&&document.activeElement===imeBox&&getSelection().anchorNode===imeRange.a&&getSelection().anchorOffset===imeRange.o&&getSelection().focusNode===imeRange.f&&getSelection().focusOffset===imeRange.p","simulated external focus boundary restores exact committed IME caret");
  await Type(" O");
  await Need("imeBox.innerText==='Hé O'&&imeEd.isInEditMode()","actual typing continues after focus return");
  foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key="s",code="KeyS",windowsVirtualKeyCode=83,nativeVirtualKeyCode=83,modifiers=2}));
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","actual Ctrl+S works after compositionend",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.imeOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==imeOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.annotationLayer')","actual saved PDF bytes reopened",20000);
  await t.Run("window.imeV=PDFViewerApplication.pdfViewer;window.imeMeta=null;void(async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();imeMeta=a.filter(x=>x.subtype==='FreeText').map(x=>x.contentsObj?.str)})()");
  await Need("imeMeta?.length===1&&imeMeta[0]==='Hé O'","native saved PDF preserves exact committed composed text and subsequent input");
  await t.Run("imeAbort.abort()");await Need("window.errors.length===0","no runtime errors");
  Log("IMEGUARD TOTAL "+pass+" pass 0 fail");
 }
}
#endif
