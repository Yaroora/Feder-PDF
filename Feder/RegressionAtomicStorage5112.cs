#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 async Task TestAtomicStorage5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  var path=Path.GetFullPath("atomic-storage-5112.pdf");MakeResourceFixture(path,0);
  Open(path);await Ready(active!);await active!.TestAtomicStorage5112(path);
 }
}
partial class FederWindow{
 internal async Task TestAtomicStorage5112(string path){
  if(current!=path||Path.GetDirectoryName(path)!=Path.GetFullPath(Environment.CurrentDirectory))throw new Exception("Synthetic atomic fixture only");
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" ATOMIC STORAGE "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  string Ticket()=>Guid.NewGuid().ToString("D");
  Task Send(string ticket,string command)=>HandleRequest("save:"+ticket+":"+command);
  async Task Write(string ticket,byte[] bytes){await Send(ticket,"begin");await Send(ticket,"data:"+Convert.ToBase64String(bytes));await Send(ticket,"end");}
  string Receipt(string ticket)=>saveReceipts.TryGetValue(ticket,out var m)?JsonSerializer.Serialize(m):"";
  bool Action(string ticket,string action){using var j=JsonDocument.Parse(Receipt(ticket));return j.RootElement.GetProperty("action").GetString()==action;}
  var original=File.ReadAllBytes(path);
  byte[] first=[..original,..Encoding.ASCII.GetBytes("\n% verified first candidate\n")];
  byte[] intended=[..original,..Encoding.ASCII.GetBytes("\n% intended second candidate\n")];
  byte[] foreign=[..original,..Encoding.ASCII.GetBytes("\n% externally swapped candidate\n")];
  bool blocked=false;
  var t1=Ticket();
  // Actual staging handle must deny in-place writes while still permitting
  // ordinary Windows File.Replace with source AND target guards held.
  afterFinalReplaceCheck=()=>{try{File.WriteAllBytes(writeOperation!.Staged,foreign);}catch(IOException){blocked=true;}};
  try{await Write(t1,first);}finally{afterFinalReplaceCheck=null;}
  Check(blocked,"in-place staged modification denied during final replacement");
  Check(Action(t1,"saved")&&File.ReadAllBytes(path).SequenceEqual(first)&&baseline==Hash(path),"ordinary replacement with held source and target guards succeeds exactly");
  Check(!Directory.EnumerateFiles(Environment.CurrentDirectory,".Feder-recovery-*.pdf").Any(),"verified ordinary recovery removed");
  string originalBaseline=baseline!;
  var t2=Ticket();
  var swap=Path.Combine(Environment.CurrentDirectory,"stage-swap-"+Guid.NewGuid().ToString("N")+".pdf");
  afterFinalReplaceCheck=()=>{
   File.WriteAllBytes(swap,foreign);
   // A different atomic replacement can bypass delete-sharing guards.
   File.Replace(swap,writeOperation!.Staged,null);
  };
  try{await Write(t2,intended);}finally{afterFinalReplaceCheck=null;}
  Check(Action(t2,"save-error")&&!writing&&baseline==originalBaseline,"staged atomic substitution cannot acknowledge wrong bytes");
  var oldRecovery=Directory.EnumerateFiles(Environment.CurrentDirectory,".Feder-recovery-*.pdf").Single();
  var newRecovery=Directory.EnumerateFiles(Environment.CurrentDirectory,".Feder-intended-recovery-*.pdf").Single();
  Check(File.ReadAllBytes(oldRecovery).SequenceEqual(first)&&File.ReadAllBytes(newRecovery).SequenceEqual(intended)&&File.ReadAllBytes(path).SequenceEqual(foreign),"old preimage, verified intended bytes and actual foreign path all exact");
  Check(Receipt(t2).Contains(Path.GetFileName(oldRecovery))&&Receipt(t2).Contains(Path.GetFileName(newRecovery)),"recovery error names both exact local copies");
  Check(Directory.EnumerateFiles(Versions,"*.pdf").Any(p=>File.ReadAllBytes(p).SequenceEqual(first)),"verified history preserved on staged conflict");
  // Restore the synthetic fixture baseline for the subsequent native test,
  // not an automatic application rollback. Both recovery copies remain.
  File.WriteAllBytes(path,first);
  var item="2027-01-01 00-00-01-123.pdf";Directory.CreateDirectory(Versions);
  File.WriteAllBytes(Path.Combine(Versions,item),original);
  var restore=Ticket();approvedRestore=new RestoreApproval(restore,path,baseline!,item);
  await Run("window.qaAtomicRestore=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='restore-error')qaAtomicRestore.push(e.data)})");
  holdBeforeRestoreValidation=()=>{File.WriteAllBytes(writeOperation!.Staged,foreign);return Task.CompletedTask;};
  try{await HandleRequest("restore:"+restore+":"+item);}finally{holdBeforeRestoreValidation=null;}
  long until=Environment.TickCount64+5000;
  while(await Run("qaAtomicRestore.some(m=>m.ticket==="+JsonSerializer.Serialize(restore)+")")!="true"&&Environment.TickCount64<until)await Task.Delay(30);
  Check(await Run("qaAtomicRestore.some(m=>m.ticket==="+JsonSerializer.Serialize(restore)+")")=="true"&&Hash(path)==originalBaseline&&!writing,"restore fingerprint changed after validation fails without replacing original");
  Check(File.ReadAllBytes(oldRecovery).SequenceEqual(first)&&File.ReadAllBytes(newRecovery).SequenceEqual(intended),"later restore failure leaves prior recovery copies intact");
  var limitsBefore=File.Exists(Limits)?File.ReadAllText(Limits):null;
  try{
   SaveLimits(new[]{15,256});
   using(var readerHandle=new FileStream(Limits,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
    SaveLimits(new[]{7,128});
    using var reader=new StreamReader(readerHandle,Encoding.UTF8,true,1024,leaveOpen:true);
    var old=JsonSerializer.Deserialize<int[]>(reader.ReadToEnd());
    Check(old is {Length:2}&&old.SequenceEqual(new[]{15,256})&&GetLimits().SequenceEqual(new[]{7,128}),"atomic settings replacement tolerates existing reader and both complete values");
   }
   beforeLimitsReplace=()=>throw new IOException("synthetic interruption before settings rename");
   bool failed=false;try{SaveLimits(new[]{3,64});}catch(IOException){failed=true;}finally{beforeLimitsReplace=null;}
   Check(failed&&GetLimits().SequenceEqual(new[]{7,128}),"interrupted settings write retains prior valid limits");
   Check(!Directory.EnumerateFiles(Path.GetDirectoryName(Limits)!,"limits-*.tmp").Any(),"only owned failed settings temporary cleaned");
  }finally{
   beforeLimitsReplace=null;
   if(limitsBefore==null){if(File.Exists(Limits))File.Delete(Limits);}else File.WriteAllText(Limits,limitsBefore);
  }
  File.AppendAllText("qa32.log","ATOMIC STORAGE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
