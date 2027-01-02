#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestThumbLifecycle5112(){
  var t=active??throw new Exception("Thumbnail lifecycle QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-thumb-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-thumb-* cwd");
  var fixture=Path.Combine(cwd,"thumb-lifecycle-fixture.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only synthetic thumbnail fixture permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="482D84AC68FD1801EBEEE7CB96D7762808B2C957F0A4A1257711B9A70E9E2558")throw new Exception("Thumbnail fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"thumb-lifecycle-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Thumbnail regression injection failed "+start);
  var until=Environment.TickCount64+60000;bool done=false;
  do{var remain=until-Environment.TickCount64;if(remain<=0)break;if(await t.Run("window.thumbLifecycleQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remain))=="true"){done=true;break;}await Task.Delay(80);}while(Environment.TickCount64<until);
  var result=await t.Run("window.thumbLifecycleQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"thumb-lifecycle-results.json"),result);
  if(!done)throw new Exception("Thumbnail lifecycle regression exceeded 60s; partial report saved");
  using var doc=JsonDocument.Parse(result);var root=doc.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS":"FAIL")+" THUMB "+row.GetRawText());
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=20||rows.EnumerateArray().Any(x=>!x.GetProperty("pass").GetBoolean()))throw new Exception("Thumbnail lifecycle QA failed: "+result);
  Log("THUMB LIFECYCLE TOTAL 20 pass 0 fail");
 }
}
#endif
