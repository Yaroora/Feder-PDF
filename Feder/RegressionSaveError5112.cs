#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 async Task TestSaveError5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string path=Path.GetFullPath("save-error-5112.pdf");MakeResourceFixture(path,0);
  Open(path);await Ready(active!);await active!.TestSaveError5112(path);
 }
}
partial class FederWindow{
 internal async Task TestSaveError5112(string path){
  if(current!=path||Path.GetDirectoryName(path)!=Path.GetFullPath(Environment.CurrentDirectory))throw new Exception("Synthetic save-error fixture only");
  var original=File.ReadAllBytes(path);var foreign=original.Concat(Encoding.ASCII.GetBytes("\n% synthetic external race\n")).ToArray();
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" SAVE ERROR DETAIL "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Need(string js,string label,int timeout=12000){
   long end=Environment.TickCount64+timeout;
   do{if(await Run("Boolean("+js+")")=="true"){Check(true,label);return;}await Task.Delay(40);}while(Environment.TickCount64<end);
   throw new Exception("FAIL SAVE ERROR DETAIL "+label+" "+await Run("JSON.stringify({card:!!document.getElementById('federSaveError'),focus:document.activeElement?.id,busy:federBusy(),dirty:federDirty(false),count:window.seMessages?.length,mode:PDFViewerApplication.pdfViewer.annotationEditorMode,errors:window.errors})"));
  }
  async Task Key(string type,string key,string code,int vk,bool repeat=false)=>await Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,autoRepeat=repeat}));
  async Task Press(string key,string code,int vk){await Key("rawKeyDown",key,code,vk);await Key("keyUp",key,code,vk);}
  await Run("""
   window.seV=PDFViewerApplication.pdfViewer;window.seU=()=>seV._layerProperties.annotationEditorUIManager;
   window.seMessages=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='save-error')seMessages.push(e.data)});
   localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));seV.currentScaleValue='page-fit';seV.currentPageNumber=1;
   """);
  await Need("seV.getPageView(0).renderingState===3","one synthetic PDF ready");
  await Run("document.getElementById('textTool').click()");
  await Need("seV.annotationEditorMode===3&&seU().getMode()===3&&seU().getLayer(0)?.federTextReady()","Text mode ready");
  var xy=JsonSerializer.Deserialize<double[]>(await Run("(()=>{const r=seV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.25,r.top+r.height*.25]})()"))!;
  foreach(var type in new[]{"mousePressed","mouseReleased"})await Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real text editor focused");
  await Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Feder recovery test"}));
  await Run("document.getElementById('mouse').click()");
  await Need("seV.annotationEditorMode===0&&federDirty(false)&&!federBusy()","actual unsaved annotation remains");
  await Run("document.getElementById('pageNumber').focus()");
  var swap=Path.Combine(Environment.CurrentDirectory,"save-error-swap.pdf");
  async Task Conflict(int count){
   afterFinalReplaceCheck=()=>{File.WriteAllBytes(swap,foreign);File.Replace(swap,path,null);};
   try{
    await Run("void window.federSave()");
    await Need("seMessages.length==="+count+"&&!federBusy()&&federDirty(false)&&document.getElementById('federSaveErrorDetail')?.value===seMessages.at(-1).message","real native matching save-error shown, edits remain dirty",20000);
   }finally{afterFinalReplaceCheck=null;}
  }
  try{
   await Conflict(1);
   var recoveries=Directory.GetFiles(Environment.CurrentDirectory,".Feder-recovery-*.pdf");
   var recovery=recoveries.Single();
   Check(File.ReadAllBytes(recovery).SequenceEqual(foreign)&&!File.ReadAllBytes(path).SequenceEqual(original)&&!File.ReadAllBytes(path).SequenceEqual(foreign)&&baseline==HashBytesForTest(original),"conflict retains actual exact preimage and intended native output");
   await Need("document.getElementById('federSaveErrorDetail').value.includes("+JsonSerializer.Serialize(recovery)+")&&document.getElementById('federSaveErrorDetail').readOnly&&document.activeElement.id==='pageNumber'&&!document.querySelector('dialog[open]')","full exact local recovery path selectable and no autofocus");
   await Task.Delay(3700);
   await Need("document.getElementById('federSaveErrorDetail')?.value===seMessages[0].message&&document.getElementById('federSaveError').checkVisibility()","details survive ordinary toast expiration");
   Reply(new{action="notice",text="Synthetic separate notice"});
   await Need("document.getElementById('notice').textContent==='Synthetic separate notice'&&!document.getElementById('notice').hidden&&document.getElementById('federSaveErrorDetail').value===seMessages[0].message","unrelated ordinary toast is unchanged and does not replace recovery detail");
   // Invalid/stale terminal replies must never clear the real matching message.
   Reply(new{action="saved",ticket=Guid.NewGuid().ToString("D")});
   await Need("document.getElementById('federSaveErrorDetail').value===seMessages[0].message&&federDirty(false)","stale saved receipt cannot clear error");
   await Core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride","{\"width\":420,\"height\":480,\"deviceScaleFactor\":1,\"mobile\":false}");
   try{await Need("(()=>{const p=document.getElementById('federSaveError').getBoundingClientRect(),c=document.getElementById('federSaveErrorClose').getBoundingClientRect();return p.left>=0&&p.right<=innerWidth&&p.top>=0&&p.bottom<=innerHeight&&c.width>0&&c.height>0&&c.bottom<=innerHeight})()","small viewport contains detail and dismiss control");}
   finally{await Core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");}
   // Exercise actual WebView button and keyboard; replace only the clipboard
   // writer with a synthetic capture, so no system clipboard is read or written.
   await Run("window.seClipboard=Object.getOwnPropertyDescriptor(navigator.clipboard,'writeText');window.seCopied=[];Object.defineProperty(navigator.clipboard,'writeText',{configurable:true,value:async value=>{seCopied.push(value)}});document.getElementById('pageNumber').focus();document.getElementById('federSaveErrorCopy').focus()");
   try{
    await Key("rawKeyDown","Enter","Enter",13);await Key("rawKeyDown","Enter","Enter",13,true);await Key("keyUp","Enter","Enter",13);
    await Need("seCopied.length===1&&seCopied[0]===seMessages[0].message&&document.activeElement.id==='federSaveErrorCopy'","explicit trusted keyboard copy acts exactly once with complete text");
    await Run("Object.defineProperty(navigator.clipboard,'writeText',{configurable:true,value:async()=>{throw Error('synthetic denied clipboard')}})");
    await Press(" ","Space",32);
    await Need("document.activeElement.id==='federSaveErrorDetail'&&document.activeElement.selectionStart===0&&document.activeElement.selectionEnd===seMessages[0].message.length","denied explicit copy falls back to selecting exact text");
   }finally{await Run("if(seClipboard)Object.defineProperty(navigator.clipboard,'writeText',seClipboard);else delete navigator.clipboard.writeText");}
   await Run("document.getElementById('federSaveErrorClose').focus()");
   await Press("Enter","Enter",13);
   await Need("!document.getElementById('federSaveError')&&document.activeElement.id==='pageNumber'&&federDirty(false)","trusted dismiss removes details and restores focus, never discards edits");
   // Restore only the isolated synthetic input for the next deliberate race.
   File.WriteAllBytes(path,original);
   await Conflict(2);
   Check(Directory.GetFiles(Environment.CurrentDirectory,".Feder-recovery-*.pdf").Length==2,"second deliberate conflict retains both recovery copies");
   File.WriteAllBytes(path,original);
   await Run("void window.federSave()");
   await Need("!federBusy()&&!federDirty(false)&&!document.getElementById('federSaveError')&&document.getElementById('status').dataset.state==='saved'","successful actual matching retry clears persistent detail",20000);
   Check(baseline==Hash(path)&&File.ReadAllBytes(recovery).SequenceEqual(foreign),"successful retry preserves prior named recovery");
   var bytes=Convert.ToBase64String(File.ReadAllBytes(path));
   await Run("window.seOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
   await Need("PDFViewerApplication.pdfDocument!==seOld&&PDFViewerApplication.pagesCount===1","native saved bytes reopen");
   await Run("window.seMeta=null;void(async()=>seMeta=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations())()");
   await Need("seMeta?.filter(a=>a.subtype==='FreeText'&&a.contentsObj?.str==='Feder recovery test').length===1&&window.errors.length===0","real original annotation preserved exactly and no runtime errors");
  }finally{afterFinalReplaceCheck=null;}
  File.AppendAllText("qa32.log","SAVE ERROR DETAIL TOTAL "+pass+" pass 0 fail\n");
 }
 static string HashBytesForTest(byte[] data)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
}
#endif
