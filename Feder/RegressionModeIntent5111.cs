#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestModeIntent5111(){
  var t=active??throw new Exception("Mode intent QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-mode-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-mode-* cwd");
  var fixture=Path.Combine(cwd,"mode-fixture-5111.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only synthetic mode fixture permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="9AB5E067C100B54F86E5FE9A501B8CDE5DB7E21841DCE1108165FD3F440810A6")throw new Exception("Mode fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"mode-intent-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Mode regression injection failed "+start);
  var until=Environment.TickCount64+60000;bool done=false;
  do{var remaining=until-Environment.TickCount64;if(remaining<=0)break;if(await t.Run("window.modeIntentQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remaining))=="true"){done=true;break;}await Task.Delay(80);}while(Environment.TickCount64<until);
  var result=await t.Run("window.modeIntentQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"mode-intent-results.json"),result);
  if(!done)throw new Exception("Mode intent regression exceeded 60s; partial report saved");
  using var doc=JsonDocument.Parse(result);var root=doc.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log("PASS MODEINTENT "+row.GetRawText());
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=16||rows.EnumerateArray().Any(x=>!x.GetProperty("pass").GetBoolean()))throw new Exception("Mode intent gate failed: "+result);
  var errors=await t.Run("window.errors??null").WaitAsync(TimeSpan.FromSeconds(5));using var err=JsonDocument.Parse(errors);
  if(err.RootElement.ValueKind!=JsonValueKind.Array||err.RootElement.GetArrayLength()!=0)throw new Exception("Mode runtime errors "+errors);
  Log("MODE INTENT TOTAL 16 pass 0 fail; errors=[]");
 }
}
#endif

