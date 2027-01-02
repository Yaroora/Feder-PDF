#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestZoomAnchor5112(){
  var t=active??throw new Exception("Anchor QA requires an active synthetic document");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-anchor-",StringComparison.OrdinalIgnoreCase))throw new Exception("Anchor QA requires a dedicated qa-anchor-* working directory");
  var fixture=Path.Combine(cwd,"anchor-fixture-3.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Anchor QA only permits its exact synthetic fixture in the test cwd");
  var sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)));
  if(sha!="565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED")throw new Exception("Anchor QA fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"anchor-native-regression.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Anchor QA injection failed: "+start);
  var deadline=Environment.TickCount64+60000;
  bool done=false;
  do{
   var remaining=deadline-Environment.TickCount64;if(remaining<=0)break;
   if(await t.Run("window.federAnchorQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remaining))=="true"){done=true;break;}
   await Task.Delay(100);
  }while(Environment.TickCount64<deadline);
  var report=await t.Run("window.federAnchorQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"anchor-results.json"),report);
  if(!done)throw new Exception("Anchor QA exceeded 60s; partial report saved");
  using var doc=JsonDocument.Parse(report);var result=doc.RootElement;
  var checks=result.GetProperty("results");var failures=result.GetProperty("failures");
  foreach(var row in checks.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS ANCHOR ":"FAIL ANCHOR ")+row.GetRawText());
  foreach(var row in failures.EnumerateArray())Log("ANCHOR FAILURE "+row.GetRawText());
  Log($"ANCHOR COMPLETE {checks.GetArrayLength()} checks, {failures.GetArrayLength()} failures");
  if(checks.GetArrayLength()!=54||failures.GetArrayLength()!=0)throw new Exception("Anchor QA failed: "+checks.GetArrayLength()+" checks, "+failures.GetArrayLength()+" failures");
 }
}
#endif
