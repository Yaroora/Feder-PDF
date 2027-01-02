#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestColdPageClone5112(){
  var t=active??throw new Exception("Cold page clone QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-cold-page-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-cold-page-* cwd");
  var fixture=Path.Combine(cwd,"anchor-fixture-3.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only exact synthetic anchor fixture permitted");
  const string digest="565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED";
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!=digest)throw new Exception("Cold clone fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"cold-page-clone-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Cold page clone injection failed "+start);
  var until=Environment.TickCount64+95000;bool done=false;
  do{var remain=until-Environment.TickCount64;if(remain<=0)break;if(await t.Run("window.coldCloneQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remain))=="true"){done=true;break;}await Task.Delay(60);}while(Environment.TickCount64<until);
  var result=await t.Run("window.coldCloneQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"cold-page-clone-results.json"),result);
  if(!done)throw new Exception("Cold page clone QA exceeded 95s; partial report saved");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!=digest)throw new Exception("Synthetic host fixture changed unexpectedly");
  using var json=JsonDocument.Parse(result);var root=json.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS":"FAIL")+" COLD PAGE CLONE "+row.GetRawText());
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=8||rows.EnumerateArray().Any(x=>!x.GetProperty("pass").GetBoolean()))throw new Exception("Cold page clone QA failed: "+result);
  Log("COLD PAGE CLONE NATIVE TOTAL 8 pass 0 fail");
 }
}
#endif
