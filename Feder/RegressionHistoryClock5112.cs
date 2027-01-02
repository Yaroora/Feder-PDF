#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 async Task TestHistoryClock5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string path=Path.GetFullPath("history-clock-5112.pdf");MakeResourceFixture(path,0);
  Open(path);await Ready(active!);await active!.TestHistoryClock5112(path);
 }
}
partial class FederWindow{
 internal async Task TestHistoryClock5112(string path){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" HISTORY CLOCK "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task<bool> Write(byte[] bytes){
   string ticket=Guid.NewGuid().ToString("D"),prefix="save:"+ticket+":";
   await HandleRequest(prefix+"begin");await HandleRequest(prefix+"data:"+Convert.ToBase64String(bytes));await HandleRequest(prefix+"end");
   using var doc=JsonDocument.Parse(JsonSerializer.Serialize(saveReceipts[ticket]));return doc.RootElement.GetProperty("action").GetString()=="saved";
  }
  byte[] original=File.ReadAllBytes(path),first=[..original,..Encoding.ASCII.GetBytes("\n% clock first\n")],second=[..original,..Encoding.ASCII.GetBytes("\n% clock second\n")],third=[..original,..Encoding.ASCII.GetBytes("\n% clock third\n")],fourth=[..original,..Encoding.ASCII.GetBytes("\n% clock fourth\n")];
  string folder=Versions;Directory.CreateDirectory(folder);string manual=Path.Combine(folder,"manual-preserve.pdf");File.WriteAllBytes(manual,original);
  string[] Generated()=>Directory.GetFiles(folder,"*.pdf").Where(f=>IsGeneratedVersionName(Path.GetFileName(f))).Order().ToArray();
  var priorLimits=File.Exists(Limits)?File.ReadAllBytes(Limits):null;
  try{
   SaveLimits(new[]{15,256});
   backupClock=()=>new DateTime(2020,1,2,3,4,5,DateTimeKind.Local);
   Check(await Write(first)&&File.ReadAllBytes(path).SequenceEqual(first),"first changed native save at fixed clock tick");
   Check(await Write(second)&&File.ReadAllBytes(path).SequenceEqual(second),"second changed native save at same clock tick succeeds");
   var names=Generated();
   Check(names.Length==2&&Path.GetFileName(names[0])=="2020-01-02 03-04-05-000.pdf"&&Path.GetFileName(names[1])=="2020-01-02 03-04-05-001.pdf"&&File.ReadAllBytes(names[0]).SequenceEqual(original)&&File.ReadAllBytes(names[1]).SequenceEqual(first),"collision reserves distinct generated names and both exact prior bytes");
   SaveLimits(new[]{1,256});
   backupClock=()=>new DateTime(1990,1,2,3,4,5,DateTimeKind.Local);
   Check(await Write(third)&&File.ReadAllBytes(path).SequenceEqual(third),"changed save succeeds after backward clock shift");
   names=Generated();
   Check(names.Length==1&&Path.GetFileName(names[0])=="1990-01-02 03-04-05-000.pdf"&&File.ReadAllBytes(names[0]).SequenceEqual(second),"limit one keeps actual just-saved preimage despite earlier wall-clock name");
   Check(File.ReadAllBytes(manual).SequenceEqual(original),"manual unknown version unaffected by unchanged retention policy");
   Check(await Write(fourth)&&File.ReadAllBytes(path).SequenceEqual(fourth),"another changed save at same earlier clock succeeds");
   names=Generated();
   Check(names.Length==1&&Path.GetFileName(names[0])=="1990-01-02 03-04-05-001.pdf"&&File.ReadAllBytes(names[0]).SequenceEqual(third)&&File.ReadAllBytes(manual).SequenceEqual(original),"collision plus limit one preserves actual latest preimage and manual file");
  }finally{
   backupClock=null;
   if(priorLimits==null){if(File.Exists(Limits))File.Delete(Limits);}
   else File.WriteAllBytes(Limits,priorLimits);
  }
  File.AppendAllText("qa32.log","HISTORY CLOCK TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
