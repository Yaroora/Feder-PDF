#if TEST
using System.Text;
using System.Text.Json;
partial class FederWindow{
 internal async Task TestStorageBounty5113(){
  var path=current??throw new Exception("No storage bounty fixture");
  if(Path.GetFileName(path)!="storage-5113.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))
   throw new Exception("Use only isolated working-directory storage-5113.pdf");
  byte[] original=File.ReadAllBytes(path);
  if(original.Length>SaveChunkBuffer.MaximumBytes-1024)throw new Exception("Use a small synthetic fixture");
  string initialHash=Hash(path);
  int pass=0,initialSaving=saving;
  void Check(bool condition,string label){File.AppendAllText("qa32.log",(condition?"PASS":"FAIL")+" BOUNTY STORAGE "+label+"\n");if(!condition)throw new Exception(label);pass++;}
  string Ticket()=>Guid.NewGuid().ToString("D");
  Task Send(string ticket,string command)=>HandleRequest("save:"+ticket+":"+command);
  async Task BeginData(string ticket,byte[] bytes){await Send(ticket,"begin");await Send(ticket,"data:"+Convert.ToBase64String(bytes));}
  string Receipt(string ticket)=>saveReceipts.TryGetValue(ticket,out var msg)?JsonSerializer.Serialize(msg):"";
  bool IsReceipt(string ticket,string action){
   if(!saveReceipts.TryGetValue(ticket,out var response))return false;
   using var json=JsonDocument.Parse(JsonSerializer.Serialize(response));
   return json.RootElement.GetProperty("action").GetString()==action&&json.RootElement.GetProperty("ticket").GetString()==ticket;
  }
  async Task Wait(Func<Task<bool>> done,string label,int ms=12000){long until=Environment.TickCount64+ms;
   do{if(await done()){Check(true,label);return;}await Task.Delay(50);}while(Environment.TickCount64<until);Check(false,label);
  }
  int RecoveryCount()=>Directory.EnumerateFiles(Path.GetDirectoryName(path)!,".Feder-recovery-*.pdf").Count();
  int VersionsCount()=>Directory.Exists(Versions)?Directory.EnumerateFiles(Versions,"*.pdf").Count():0;
  Check(baseline==initialHash&&!writing&&saving==initialSaving,"initial fixture and baseline");
  await Run("window.bountyMsgs=[];chrome.webview.addEventListener('message',e=>bountyMsgs.push(e.data))");
  var failedScan=new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
  int scans=0;usageScanner=_=>{scans++;return failedScan.Task;};
  try{
   var u1=HandleRequest("usage");var u2=HandleRequest("usage");
   Check(scans==1&&!u1.IsCompleted&&!u2.IsCompleted,"failed usage waiters coalesced");
   failedScan.SetException(new IOException("synthetic bounty usage failure"));await Task.WhenAll(u1,u2);
   await Wait(async()=>await Run("bountyMsgs.filter(x=>x.action==='notice'&&x.text==='synthetic bounty usage failure').length===1")=="true","one failure notice for latest usage request");
   Check(usageScan==null,"failed scan released");
   usageScanner=_=>Task.FromResult(12345L);await HandleRequest("usage");
   await Wait(async()=>await Run("bountyMsgs.some(x=>x.action==='usage'&&x.bytes===12345)")=="true","next usage request recovers");
  }finally{failedScan.TrySetResult(0);usageScanner=null;}

  var aborted=Ticket();await Send(aborted,"begin");var abortedStage=writeOperation!.Staged;
  await Send(aborted,"abort");await Send(aborted,"begin");await Send(aborted,"end");
  Check(!writing&&saving==initialSaving&&!File.Exists(abortedStage)&&IsReceipt(aborted,"save-error"),"aborted ticket cannot reopen or report saved");
  var malformed=Ticket();await Send(malformed,"begin");await Send(malformed,"data:!");
  var malformedReceipt=Receipt(malformed);await Send(malformed,"begin");await Send(malformed,"end");
  Check(!writing&&IsReceipt(malformed,"save-error")&&Receipt(malformed)==malformedReceipt,"malformed terminal receipt exact and no reopen");

  var unchanged=Ticket();var versionCount=VersionsCount();
  await BeginData(unchanged,original);
  var heldCommit=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);holdBeforeCommit=()=>heldCommit.Task;
  var pending=Send(unchanged,"end");
  try{
   await Wait(()=>Task.FromResult(writeOperation?.Phase==WritePhase.Committing),"unchanged save enters commit");
   await Send(unchanged,"end");await Send(unchanged,"begin");
   Check(writing&&saving==initialSaving+1&&writeOperation?.Ticket==unchanged,"duplicate begin/end while committing cannot restart");
  }finally{holdBeforeCommit=null;heldCommit.TrySetResult(true);await pending;}
  var receipt=Receipt(unchanged);
  Check(IsReceipt(unchanged,"saved")&&!writing&&Hash(path)==initialHash&&VersionsCount()==versionCount,"unchanged save terminal and no redundant version");
  await Send(unchanged,"begin");await Send(unchanged,"end");
  Check(!writing&&saving==initialSaving&&Receipt(unchanged)==receipt,"completed begin/end replay exact terminal receipt without reopen");
  var fresh=Ticket();var rejected=Ticket();await Send(fresh,"begin");
  await Send(rejected,"begin");await Send(unchanged,"abort");await Send(unchanged,"data:!");await Send(unchanged,"end");
  Check(writeOperation?.Ticket==fresh&&saving==initialSaving+1&&IsReceipt(rejected,"save-error"),"stale and busy-rejected messages cannot affect fresh ticket");
  await Send(fresh,"abort");await Send(rejected,"begin");
  Check(!writing&&IsReceipt(rejected,"save-error"),"busy rejection cannot later start the stale ticket");

  int dropped=0;
  suppressTestReply=json=>{
   using var m=JsonDocument.Parse(json);
   return m.RootElement.TryGetProperty("action",out var a)&&a.GetString()=="saved"&&dropped++==0;
  };
  try{
   await Run("window.federModified();void window.federSave()");
   await Wait(async()=>dropped>=2&&!writing&&await Run("!window.federBusy()&&!window.federDirty(false)")=="true","real bridge recovers dropped terminal saved ACK",15000);
   Check(Hash(path)==initialHash&&VersionsCount()==versionCount&&saving==initialSaving,"ACK retry does not rewrite or duplicate version");
  }finally{suppressTestReply=null;}

  byte[] external=[..original,..Encoding.ASCII.GetBytes("\n% External edit 5113\n")];
  byte[] staged=[..original,..Encoding.ASCII.GetBytes("\n% Feder edit 5113\n")];
  int recoveryBefore=RecoveryCount();
  var before=Ticket();beforeFinalReplaceCheck=()=>File.WriteAllBytes(path,external);
  try{
   await BeginData(before,staged);await Send(before,"end");
   Check(!writing&&IsReceipt(before,"save-error")&&File.ReadAllBytes(path).SequenceEqual(external)&&baseline==initialHash,"late external in-place write rejected before replace");
   Check(RecoveryCount()==recoveryBefore,"precheck conflict does not create recovery");
  }finally{beforeFinalReplaceCheck=null;File.WriteAllBytes(path,original);}
  var after=Ticket();string swap=Path.Combine(Environment.CurrentDirectory,"external-swap-"+Guid.NewGuid().ToString("N")+".pdf");
  afterFinalReplaceCheck=()=>{File.WriteAllBytes(swap,external);File.Replace(swap,path,null);};
  try{
   await BeginData(after,staged);await Send(after,"end");
   var recoveries=Directory.EnumerateFiles(Environment.CurrentDirectory,".Feder-recovery-*.pdf").ToArray();
   var actual=recoveries.SingleOrDefault(p=>File.ReadAllBytes(p).SequenceEqual(external));
   Check(!writing&&IsReceipt(after,"save-error")&&baseline==initialHash,"actual preimage mismatch does not acknowledge save");
   Check(File.ReadAllBytes(path).SequenceEqual(staged)&&actual!=null,"external preimage and Feder candidate both exact; no automatic rollback");
   Check(RecoveryCount()==recoveryBefore+1&&Receipt(after).Contains(Path.GetFileName(actual!)),"recovery file retained and named in error");
   Check(Directory.EnumerateFiles(Versions,"*.pdf").Any(p=>Hash(p)==initialHash),"verified original history kept during race");
  }finally{afterFinalReplaceCheck=null;File.WriteAllBytes(path,original);}
  int recovered=RecoveryCount();
  var normal=Ticket();await BeginData(normal,staged);await Send(normal,"end");
  Check(IsReceipt(normal,"saved")&&!writing&&File.ReadAllBytes(path).SequenceEqual(staged)&&baseline==Hash(path),"normal changed save works after conflict");
  Check(RecoveryCount()==recovered,"normal replacement clears only its verified redundant recovery");
  string oldest=Ticket(),last=oldest;RememberSaveReceipt(oldest,new{action="save-error",ticket=oldest});
  for(int i=0;i<SaveReceiptLimit;i++){last=Ticket();RememberSaveReceipt(last,new{action="save-error",ticket=last});}
  Check(saveReceipts.Count==SaveReceiptLimit&&saveReceiptOrder.Count==SaveReceiptLimit&&!saveReceipts.ContainsKey(oldest)&&saveReceipts.ContainsKey(last),"receipt cache is bounded with oldest eviction");
  File.AppendAllText("qa32.log","BOUNTY STORAGE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
