#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestSaveOwner5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string a=Path.GetFullPath("save-owner-a.pdf"),b=Path.GetFullPath("save-owner-b.pdf"),c=Path.GetFullPath("save-owner-c.pdf");
  MakeResourceFixture(a,2048);MakeResourceFixture(b,4096);MakeResourceFixture(c,8192);
  File.SetLastWriteTimeUtc(a,new DateTime(2000,1,2,3,4,5,DateTimeKind.Utc));
  File.SetLastWriteTimeUtc(b,new DateTime(2001,1,2,3,4,5,DateTimeKind.Utc));
  File.SetLastWriteTimeUtc(c,new DateTime(2002,1,2,3,4,5,DateTimeKind.Utc));
  Open(a);await Ready(active!);await active!.TestSaveOwner5112(a,b,c);
 }
}
partial class FederWindow{
 internal async Task TestSaveOwner5112(string a,string b,string c){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" SAVE OWNER "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=15000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(25);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  string hashA=Hash(a),hashB=Hash(b),hashC=Hash(c);
  string? heldTicket=null;
  void Arm(){
   heldTicket=null;
   suppressTestReply=json=>{
    using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
    if(!root.TryGetProperty("action",out var action)||action.GetString()!="saved")return false;
    string? ticket=root.GetProperty("ticket").GetString();heldTicket??=ticket;
    return ticket==heldTicket;
   };
  }
  string Deliver(){
   string ticket=heldTicket!;suppressTestReply=null;Reply(saveReceipts[ticket]);return ticket;
  }
  // Delay only the exact terminal retry callback in this TEST fixture, so slow
  // hosted WebView startup cannot settle the stale job via its watchdog before
  // we deliver the actual saved receipt retained by the native receiver.
  await Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));window.qaOwnerTimeout=window.setTimeout;window.setTimeout=function(fn,ms,...a){return qaOwnerTimeout.call(window,fn,ms===3000&&typeof fn==='function'&&String(fn).includes('owner.receiptTimer')?60000:ms,...a)};window.qaOwnerDownload=PDFViewerApplication.downloadManager.download;window.qaOwnerCopies=0;PDFViewerApplication.downloadManager.download=function(){qaOwnerCopies++};window.qaOwnerAcks=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='saved')qaOwnerAcks.push(e.data.ticket)})");
  try{
   Arm();await Run("window.federModified();void window.federSave();window.qaSavePriorDoc=PDFViewerApplication.pdfDocument");
   await Wait(async()=>heldTicket!=null&&!writing&&await Js("window.federBusy()"),"first actual native save completes but its saved ACK deliberately held");
   int before=saveReceipts.Count;
   await Run("void window.federSave(true);void window.federSave(false,true)");
   await HandleRequest("reset");desk.Open(b);
   await Wait(async()=>current==b&&FilePath==b&&baseline==hashB&&await Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==qaSavePriorDoc&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&window.federBusy()"),"actual tagged replacement B renders while obsolete save ACK remains pending");
   await Run("window.federModified();window.qaExpectedStatus=document.getElementById('status').title;window.qaExpectedState=document.getElementById('status').dataset.state");
   string obsolete=Deliver();
   await Wait(async()=>!writing&&await Js("qaOwnerAcks.includes("+JsonSerializer.Serialize(obsolete)+")&&!window.federBusy()&&window.federDirty(false)"),"actual obsolete ACK settles old job but replacement remains dirty");
   Check(saveReceipts.Count==before&&current==b&&FilePath==b&&desk.active==this&&!IsDisposed&&await Js("qaOwnerCopies===0&&document.getElementById('status').title===qaExpectedStatus&&document.getElementById('status').dataset.state===qaExpectedState"),"old queued close/save/copy and old saved timestamp cannot affect replacement");
   // A second held old receipt with real, explicit requests queued for its
   // replacement. Those new-document intents must not be globally discarded.
   Arm();await Run("window.qaSavePriorDoc=PDFViewerApplication.pdfDocument;void window.federSave()");
   await Wait(async()=>heldTicket!=null&&!writing&&await Js("window.federBusy()"),"legitimate B save completes with second actual held ACK");
   await Run("void window.federSave(true);void window.federSave(false,true)");
   await HandleRequest("reset");desk.Open(c);
   await Wait(async()=>current==c&&FilePath==c&&baseline==hashC&&await Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==qaSavePriorDoc&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&window.federBusy()"),"actual replacement C loads before old B ACK release");
   await Run("window.federModified();void window.federSave();void window.federSave(false,true)");
   int beforeNew=saveReceipts.Count;string obsoleteB=Deliver();
   await Wait(async()=>!writing&&saveReceipts.Count==beforeNew+1&&await Js("qaOwnerAcks.includes("+JsonSerializer.Serialize(obsoleteB)+")&&!window.federBusy()&&!window.federDirty(false)&&qaOwnerCopies===1"),"new C queued save and copy execute exactly once after old B settlement");
   Check(desk.active==this&&!IsDisposed&&current==c&&FilePath==c&&baseline==hashC&&Hash(a)==hashA&&Hash(b)==hashB&&Hash(c)==hashC,"no stale close or wrong-path save; all actual native bytes exact");
  }finally{
   suppressTestReply=null;
   if(!IsDisposed)try{await Run("window.setTimeout=qaOwnerTimeout;PDFViewerApplication.downloadManager.download=qaOwnerDownload");}catch{}
  }
  File.AppendAllText("qa32.log","SAVE OWNER NATIVE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
