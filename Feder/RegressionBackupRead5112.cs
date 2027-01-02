#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 async Task TestBackupRead5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  var path=Path.GetFullPath("backup-read-5112.pdf");MakeResourceFixture(path,8192);
  Open(path);await Ready(active!);await active!.TestBackupRead5112(path);
 }
}
partial class FederWindow{
 internal async Task TestBackupRead5112(string path){
  if(current!=path||Path.GetDirectoryName(path)!=Path.GetFullPath(Environment.CurrentDirectory))throw new Exception("Synthetic backup fixture only");
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" BACKUP READ "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task<string> Write(byte[] bytes){
   var ticket=Guid.NewGuid().ToString("D");var prefix="save:"+ticket+":";
   await HandleRequest(prefix+"begin");await HandleRequest(prefix+"data:"+Convert.ToBase64String(bytes));await HandleRequest(prefix+"end");
   return JsonSerializer.Serialize(saveReceipts[ticket]);
  }
  bool Saved(string receipt)=>JsonDocument.Parse(receipt).RootElement.GetProperty("action").GetString()=="saved";
  bool Failed(string receipt)=>JsonDocument.Parse(receipt).RootElement.GetProperty("action").GetString()=="save-error";
  string[] VersionsNow()=>Directory.GetFiles(Versions,"*.pdf");
  bool NoParts()=>!Directory.EnumerateFiles(Versions,"*.part").Any();
  byte[] original=File.ReadAllBytes(path),first=[..original,..Encoding.ASCII.GetBytes("\n% first verified save\n")],next=[..original,..Encoding.ASCII.GetBytes("\n% second save intent\n")],foreign=[..original,..Encoding.ASCII.GetBytes("\n% external modification\n")];
  bool partExact=false;
  afterBackupCopy=part=>partExact=part.EndsWith(".part",StringComparison.OrdinalIgnoreCase)&&File.ReadAllBytes(part).SequenceEqual(original)&&!VersionsNow().Any();
  string firstReceipt;
  try{firstReceipt=await Write(first);}finally{afterBackupCopy=null;}
  Check(partExact,"copied original staged privately before verified history publication");
  Check(Saved(firstReceipt)&&File.ReadAllBytes(path).SequenceEqual(first)&&baseline==Hash(path),"ordinary changed save preserves exact intended output");
  Check(VersionsNow().Length==1&&File.ReadAllBytes(VersionsNow()[0]).SequenceEqual(original)&&NoParts(),"published backup exactly original, staging removed");
  int touches=0;afterBackupCopy=_=>touches++;
  string unchanged;
  try{unchanged=await Write(first);}finally{afterBackupCopy=null;}
  Check(Saved(unchanged)&&touches==0&&VersionsNow().Length==1&&NoParts(),"unchanged save verifies original without copying another backup");
  var keepBaseline=baseline;File.WriteAllBytes(path,foreign);
  var conflict=await Write(next);
  Check(Failed(conflict)&&baseline==keepBaseline&&File.ReadAllBytes(path).SequenceEqual(foreign),"preexisting external change cannot be overwritten or acknowledged");
  Check(VersionsNow().Length==1&&File.ReadAllBytes(VersionsNow()[0]).SequenceEqual(original)&&NoParts(),"unverified external copy never visible as history version");
  File.WriteAllBytes(path,first); // restore synthetic fixture for another independent failure case
  afterBackupCopy=part=>File.WriteAllBytes(part,foreign);
  string corrupt;
  try{corrupt=await Write(next);}finally{afterBackupCopy=null;}
  Check(Failed(corrupt)&&baseline==keepBaseline&&File.ReadAllBytes(path).SequenceEqual(first)&&VersionsNow().Length==1&&NoParts(),"corrupted staged backup blocks save and never publishes");
  afterBackupCopy=_=>throw new IOException("synthetic interruption before backup verification");
  string interrupted;
  try{interrupted=await Write(next);}finally{afterBackupCopy=null;}
  Check(Failed(interrupted)&&File.ReadAllBytes(path).SequenceEqual(first)&&VersionsNow().Length==1&&NoParts(),"interrupted private backup leaves original/history intact");
  var success=await Write(next);
  Check(Saved(success)&&File.ReadAllBytes(path).SequenceEqual(next)&&VersionsNow().Length==2&&VersionsNow().Any(v=>File.ReadAllBytes(v).SequenceEqual(first))&&NoParts(),"later successful save publishes exact prior bytes and resumes normally");
  File.AppendAllText("qa32.log","BACKUP READ TOTAL "+pass+" pass 0 fail; successful changed save removes one original full-file SHA read; conflict may copy before discovering mismatch\n");
 }
}
#endif
