#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestFileAssociation5112(bool probe=false){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string a=Path.GetFullPath("file-association-a.pdf"),b=Path.GetFullPath("file-association-b.pdf"),c=Path.GetFullPath("file-association-c.pdf");
  MakeResourceFixture(a,2048);MakeResourceFixture(b,4096);MakeResourceFixture(c,8192);
  Open(a);await Ready(active!);await active!.TestFileAssociation5112(a,b,c,probe);
 }
}
partial class FederWindow{
 internal async Task TestFileAssociation5112(string a,string b,string c,bool probe){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" FILE ASSOCIATION "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=15000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(25);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  async Task<string> BrowserHash(){
   await Run("window.qaAssocHash=null;void(async()=>{qaAssocHash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await PDFViewerApplication.pdfDocument.getData())),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()})()");
   long until=Environment.TickCount64+10000;
   do{string value=await Run("qaAssocHash");if(value!="null")return JsonSerializer.Deserialize<string>(value)!;await Task.Delay(25);}while(Environment.TickCount64<until);
   throw new Exception("Browser hash failed");
  }
  string hashA=Hash(a),hashB=Hash(b),hashC=Hash(c);
  string? wrongTicket=null;
  async Task BeforeLoadAck(string nextPath,string nextHash,string visibleHash){
   JsonElement? heldLoad=null;wrongTicket=null;
   suppressTestReply=json=>{
    using var d=JsonDocument.Parse(json);var r=d.RootElement;string? action=r.GetProperty("action").GetString();
    if(action=="load"){heldLoad=r.Clone();return true;}
    if(action=="next"){wrongTicket=r.GetProperty("ticket").GetString();return true;}
    return false;
   };
   await HandleRequest("reset");desk.Open(nextPath);
   await Wait(()=>Task.FromResult(current==nextPath&&FilePath==nextPath&&baseline==nextHash&&heldLoad.HasValue),"actual new native path/hash ready while load ACK deliberately held");
   Check(await BrowserHash()==visibleHash,"renderer still genuinely displays previous exact bytes before new load ACK");
   int before=saveReceipts.Count;
   await Run("window.federModified();window.qaAssocSaveDone=false;void window.federSave().then(()=>qaAssocSaveDone=true)");
   await Wait(()=>Js("qaAssocSaveDone"),"old original save attempts begin before renderer learns new native association");
   await Task.Delay(200);
   bool wrong=wrongTicket!=null&&writeOperation?.Phase==WritePhase.Receiving&&writeOperation?.Path==nextPath;
   if(wrong){await HandleRequest("save:"+wrongTicket+":abort");ReplaySaveReceipt(wrongTicket!);}
   if(probe)File.AppendAllText("qa32.log","FILE ASSOCIATION PROBE wrong_path_before_load_ack="+wrong.ToString().ToLowerInvariant()+"\n");
   else await Wait(async()=>!wrong&&!writing&&saveReceipts.Count==before+1&&await Js("!federBusy()&&federDirty(false)"),"native exact File UUID rejects old begin before data and preserves dirty renderer");
   await Run("window.qaBeforeAckVisible=qaAssocApp.pdfDocument");
   suppressTestReply=null;Reply(heldLoad!.Value);
   await Wait(async()=>current==nextPath&&baseline==nextHash&&await Js("!federBusy()&&qaAssocApp.pdfDocument&&qaAssocApp.pdfDocument!==qaBeforeAckVisible&&qaAssocApp.pdfViewer.getPageView(0)?.renderingState===3"),"actual held new File ACK delivered and exact replacement renders");
   Check(await BrowserHash()==nextHash&&Hash(a)==hashA&&Hash(b)==hashB&&Hash(c)==hashC,"pre-ACK probe replacement exact and never transfers wrong old bytes or modifies fixtures");
  }
  await Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));window.qaAssocApp=PDFViewerApplication;window.qaAssocOld=qaAssocApp.pdfDocument;window.qaAssocRealOpen=qaAssocApp.open;window.qaAssocHeld=false;window.qaAssocTickets=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='load')qaAssocTickets.push(e.data.ticket)});qaAssocApp.open=function(args){if(!args.url)return qaAssocRealOpen.call(this,args);qaAssocHeld=true;return new Promise((resolve,reject)=>{let released=false;window.qaAssocRelease=()=>{if(released)return;released=true;Promise.resolve(qaAssocRealOpen.call(this,args)).then(resolve,reject)}})}");
  try{
   Check(await BrowserHash()==hashA&&hashA!=hashB,"actual visible A bytes distinct from B");
   await HandleRequest("reset");desk.Open(b);
   await Wait(async()=>current==b&&FilePath==b&&baseline==hashB&&await Js("qaAssocHeld&&qaAssocApp.pdfDocument===qaAssocOld"),"actual native tagged B accepted while browser still displays old A proxy");
   // Suppress native first next (before any PDF data crosses bridge) so the
   // baseline probe can prove wrong-path authorization without modifying B.
   suppressTestReply=json=>{
    using var d=JsonDocument.Parse(json);var r=d.RootElement;
    if(r.GetProperty("action").GetString()!="next")return false;
    wrongTicket=r.GetProperty("ticket").GetString();return true;
   };
   int receiptsBefore=saveReceipts.Count;
   await Run("window.federModified();window.qaAssocSaveDone=false;void window.federSave().then(()=>qaAssocSaveDone=true)");
   await Wait(()=>Js("qaAssocSaveDone"),"actual old-proxy original-save request settles its JS begin/guard");
   await Task.Delay(200);
   bool wrongPath=wrongTicket!=null&&writeOperation?.Phase==WritePhase.Receiving&&writeOperation?.Path==b;
   if(wrongPath){await HandleRequest("save:"+wrongTicket+":abort");suppressTestReply=null;ReplaySaveReceipt(wrongTicket!);}
   else suppressTestReply=null;
   if(probe){
    File.AppendAllText("qa32.log","FILE ASSOCIATION PROBE wrong_path_begin="+wrongPath.ToString().ToLowerInvariant()+"\n");
   }else{
    Check(!wrongPath&&!writing&&saveReceipts.Count==receiptsBefore&&await Js("!federBusy()"),"pending File generation blocks original write before native begin");
   }
   await Run("qaAssocApp.open=qaAssocRealOpen;qaAssocRelease()");
   await Wait(async()=>current==b&&FilePath==b&&baseline==hashB&&await Js("qaAssocApp.pdfDocument!==qaAssocOld&&qaAssocApp.pdfViewer.getPageView(0)?.renderingState===3&&!federBusy()"),"actual B genuinely opens after hold release");
   Check(await BrowserHash()==hashB&&Hash(a)==hashA&&Hash(b)==hashB,"both original fixture bytes untouched and B browser exact");
   if(probe){await BeforeLoadAck(c,hashC,hashB);File.AppendAllText("qa32.log","FILE ASSOCIATION PROBE TOTAL "+pass+" pass 0 fail\n");return;}
   await Run("window.federModified();void window.federSave()");
   await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)")&&Hash(b)==hashB,"legitimate original B save after actual File readiness");
   string oldTicket=JsonSerializer.Deserialize<string>(await Run("qaAssocTickets.at(-1)"))!;
   // An ordinary app.open rejection before old document close (not a
   // documenterror event) must not leave the accepted C path writable.
   await Run("window.qaAssocVisibleB=qaAssocApp.pdfDocument;qaAssocApp.open=function(args){if(args.url)return Promise.reject(Error('synthetic File open rejection'));return qaAssocRealOpen.call(this,args)};window.qaAssocRealDownload=qaAssocApp.downloadManager.download;window.qaAssocCopies=[];qaAssocApp.downloadManager.download=function(bytes,url,name){void crypto.subtle.digest('SHA-256',bytes).then(h=>qaAssocCopies.push({name,hash:Array.from(new Uint8Array(h),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()}))}");
   await HandleRequest("reset");desk.Open(c);
   await Wait(async()=>current==null&&FilePath==null&&baseline==null&&await Js("qaAssocApp.pdfDocument===qaAssocVisibleB&&document.getElementById('notice').textContent.includes('synthetic File open rejection')"),"failed new C File open clears exact accepted native association and preserves visible old B");
   int failedReceipts=saveReceipts.Count;
   await Run("window.federModified();void window.federSave()");await Task.Delay(100);
   Check(!writing&&saveReceipts.Count==failedReceipts&&Hash(c)==hashC,"failed File readiness cannot issue original save");
   await Run("void window.federSave(false,true)");
   await Wait(()=>Js("qaAssocCopies.length===1&&qaAssocCopies[0].hash==="+JsonSerializer.Serialize(hashB)+"&&qaAssocCopies[0].name==="+JsonSerializer.Serialize(Path.GetFileName(b))),"Save Copy remains safe for exact visible old B bytes and filename after failed C");
   await Run("qaAssocApp.open=qaAssocRealOpen;qaAssocApp.downloadManager.download=qaAssocRealDownload");
   desk.Open(c);
   await Wait(async()=>current==c&&FilePath==c&&baseline==hashC&&await Js("qaAssocApp.pdfDocument!==qaAssocVisibleB&&qaAssocApp.pdfViewer.getPageView(0)?.renderingState===3"),"actual legitimate C File retry opens and binds new association");
   await HandleRequest("reset:"+oldTicket);
   Check(current==c&&FilePath==c&&baseline==hashC,"obsolete B file-ticket reset cannot clear actual C");
   await Run("window.federModified();void window.federSave()");
   await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)")&&Hash(a)==hashA&&Hash(b)==hashB&&Hash(c)==hashC,"legitimate C original save exact; no unrelated file overwritten");
   await BeforeLoadAck(b,hashB,hashC);
  }finally{
   suppressTestReply=null;
   if(!IsDisposed)try{await Run("qaAssocApp.open=qaAssocRealOpen;window.qaAssocRelease?.();if(window.qaAssocRealDownload)qaAssocApp.downloadManager.download=qaAssocRealDownload");}catch{}
  }
  File.AppendAllText("qa32.log","FILE ASSOCIATION TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
