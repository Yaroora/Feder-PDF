#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestViewOwner5112(){
  var t=active??throw new Exception("View owner QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-view-owner-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-view-owner-* cwd");
  var fixture=Path.Combine(cwd,"anchor-fixture-3.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only exact synthetic anchor fixture permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED")throw new Exception("View owner fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"view-owner-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("View owner regression injection failed "+start);
  var until=Environment.TickCount64+60000;bool done=false;
  do{var remain=until-Environment.TickCount64;if(remain<=0)break;if(await t.Run("window.viewOwnerQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remain))=="true"){done=true;break;}await Task.Delay(60);}while(Environment.TickCount64<until);
  var result=await t.Run("window.viewOwnerQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"view-owner-results.json"),result);
  if(!done)throw new Exception("View owner regression exceeded 60s; partial report saved");
  using var json=JsonDocument.Parse(result);var root=json.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS":"FAIL")+" VIEW OWNER "+row.GetRawText());
  var failed=rows.EnumerateArray().Where(x=>!x.GetProperty("pass").GetBoolean()).Select(x=>x.GetProperty("name").GetString()!).ToArray();
  var baseline=File.Exists(Path.Combine(cwd,"expect-old-view-owner"));
  var known=new[]{"obsolete download cannot overwrite current byte length or dispatch documentloaded","obsolete initial view cannot reset current viewer or dispatch documentinit"};
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=6||(baseline?!failed.SequenceEqual(known):failed.Length!=0))throw new Exception("View owner QA failed: "+result);
  Log($"VIEW OWNER TOTAL {rows.GetArrayLength()-failed.Length} pass {failed.Length} {(baseline?"expected baseline failures":"fail")}");
 }
}
#endif
