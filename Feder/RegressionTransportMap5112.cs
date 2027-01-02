#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestTransportMap5112(){
  var t=active??throw new Exception("Transport map QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-transport-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-transport-* cwd");
  var fixture=Path.Combine(cwd,"anchor-fixture-3.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only exact synthetic anchor fixture permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED")throw new Exception("Transport fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"transport-page-map-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Transport map regression injection failed "+start);
  var until=Environment.TickCount64+60000;bool done=false;
  do{var remain=until-Environment.TickCount64;if(remain<=0)break;if(await t.Run("window.transportMapQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remain))=="true"){done=true;break;}await Task.Delay(60);}while(Environment.TickCount64<until);
  var report=await t.Run("window.transportMapQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"transport-map-results.json"),report);
  if(!done)throw new Exception("Transport map QA exceeded 60s; partial report saved");
  using var json=JsonDocument.Parse(report);var root=json.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS":"FAIL")+" TRANSPORT "+row.GetRawText());
  var failures=rows.EnumerateArray().Where(x=>!x.GetProperty("pass").GetBoolean()).Select(x=>x.GetProperty("name").GetString()!).ToArray();
  var known=new[]{"cold destination after move","moved proxy retained at new slot","same-physical cold copied slot","same-physical distinct logical proxies","cold destination after delete","deleted page slot distinct"};
  var baseline=File.Exists(Path.Combine(cwd,"expect-old-transport"));
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=16||(baseline?!failures.SequenceEqual(known):failures.Length!=0))throw new Exception("Transport map QA failed: "+report);
  Log($"TRANSPORT MAP TOTAL {rows.GetArrayLength()-failures.Length} pass {failures.Length} {(baseline?"expected baseline failures":"fail")}");
 }
}
#endif
