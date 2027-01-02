#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestFileTicket5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
  var a=Path.GetFullPath("file-ticket-a.pdf");var b=Path.GetFullPath("file-ticket-b.pdf");var c=Path.GetFullPath("file-ticket-c.pdf");
  MakeResourceFixture(a,0);MakeResourceFixture(b,2048);MakeResourceFixture(c,4096);
  await active!.TestOverlappingFileTickets5112(a,b,c);
 }
}
partial class FederWindow {
 internal async Task TestOverlappingFileTickets5112(string a,string b,string c){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" FILE TICKET "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=15000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task PageHash(FederWindow t,string expected,string name){
   await Wait(async()=>t.ready&&t.current!=null&&t.baseline==expected&&await t.Run("Boolean(PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument.numPages===1)")=="true",name+" renderer document loaded");
   await t.Run("window.qaFileHash=null;void(async()=>{const b=await PDFViewerApplication.pdfDocument.getData();window.qaFileHash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',b)),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()})()");
   await Wait(async()=>await t.Run("window.qaFileHash")==JsonSerializer.Serialize(expected),name+" exact browser PDF byte hash");
  }
  var hashA=Hash(a);var hashB=Hash(b);var hashC=Hash(c);
  Check(hashA!=hashB&&hashB!=hashC,"three distinguishable synthetic file hashes");
  Check(await Run("window.FEDER_FILE_TOKENS===true")=="true","native capability advertised");
  await Run("window.fileTicketMsgs=[];chrome.webview.addEventListener('message',e=>{if(['load','file-forwarded','load-error'].includes(e.data.action))fileTicketMsgs.push(e.data)})");
  var firstHold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  holdBeforeFileHash=()=>firstHold.Task;
  FederWindow? second=null;
  try{
   desk.Open(a);
   await Wait(()=>Task.FromResult(current==a&&pendingFileTicket!=null&&baseline==null),"first native file hash deliberately held");
   string ticket=pendingFileTicket!;
   // A real second WebView File object arrives while the first native path
   // and baseline transaction is pending. It must be routed elsewhere.
   await Pick(b);
   await Wait(()=>Task.FromResult(desk.tabs.Any(t=>t!=this&&t.FilePath==b)),"second actual File routed to separate native tab");
   second=desk.tabs.Single(t=>t!=this&&t.FilePath==b);
   await Wait(async()=>await Run("fileTicketMsgs.some(m=>m.action==='file-forwarded'&&m.ticket!=="+JsonSerializer.Serialize(ticket)+")")=="true","second file receives its own forwarded receipt");
   string stale=Guid.NewGuid().ToString("D");
   Reply(new{action="load-error",ticket=stale,message="synthetic stale load error"});
   Reply(new{action="load",ticket=stale,spot=(string?)null,saved=DateTime.UtcNow});
   await Task.Delay(80);
   Check(await Run("PDFViewerApplication.pdfDocument===null")=="true"&&current==a&&pendingFileTicket==ticket,"foreign load/error cannot consume first pending File");
   firstHold.TrySetResult(true);
   await Wait(async()=>await Run("fileTicketMsgs.some(m=>m.action==='load'&&m.ticket==="+JsonSerializer.Serialize(ticket)+")")=="true","first native load ACK retains original ticket");
   await PageHash(this,hashA,"first overlapping File");
   await PageHash(second,hashB,"second forwarded File");
  }finally{holdBeforeFileHash=null;firstHold.TrySetResult(true);}
  Check(current==a&&FilePath==a&&baseline==hashA&&second!.current==b&&second.FilePath==b&&second.baseline==hashB,"native file identities agree with exact loaded bytes");
  desk.Open(a.ToUpperInvariant());
  Check(desk.active==this&&desk.tabs.Count==2,"case-insensitive path reuses exact existing native tab");
  await Run("window.federModified();void window.federSave()");
  await Wait(async()=>!writing&&saving==0&&await Run("!window.federBusy()&&!window.federDirty(false)")=="true","real native save of first correctly correlated File");
  Check(Hash(a)==hashA&&Hash(b)==hashB,"saving first tab leaves both native files byte-identical");
  // A third accepted selection is deliberately disposed while hashing is
  // held. A late native continuation cannot load into another document.
  desk.AddBlank();var third=desk.active!;
  await Wait(()=>Task.FromResult(third.ready),"third disposable renderer ready");
  var closeHold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  third.holdBeforeFileHash=()=>closeHold.Task;
  try{
   desk.Open(c);
   await Wait(()=>Task.FromResult(third.current==c&&third.pendingFileTicket!=null),"third file accepted with held hash");
   desk.CloseOne(third);
   await Wait(()=>Task.FromResult(third.IsDisposed&&!desk.tabs.Contains(third)),"third tab disposed before load ACK");
  }finally{third.holdBeforeFileHash=null;closeHold.TrySetResult(true);}
  await Task.Delay(200);
  Check(Hash(a)==hashA&&Hash(b)==hashB&&Hash(c)==hashC&&desk.tabs.All(t=>t.FilePath!=c),"disposed source cannot load or rewrite another path");
  File.AppendAllText("qa32.log","FILE TICKET TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
