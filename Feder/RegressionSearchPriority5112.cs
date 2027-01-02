#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestSearchPriority5112(){
  var t=active??throw new Exception("Search priority QA requires active fixture");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-search-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use dedicated qa-search-* cwd");
  var fixture=Path.Combine(cwd,"search-1000.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only synthetic search fixture permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="A68CA69A1B1733EEC4FF955A83A49DFDEE117B43CBB9BFB1C76538F684BB3F96")throw new Exception("Search fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"search-priority-native.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Search regression injection failed "+start);
  var until=Environment.TickCount64+90000;bool done=false;
  do{var remain=until-Environment.TickCount64;if(remain<=0)break;if(await t.Run("window.searchPriorityQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remain))=="true"){done=true;break;}await Task.Delay(60);}while(Environment.TickCount64<until);
  var result=await t.Run("window.searchPriorityQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"search-priority-results.json"),result);
  if(!done)throw new Exception("Search priority regression exceeded 90s; partial report saved");
  using var doc=JsonDocument.Parse(result);var root=doc.RootElement;var rows=root.GetProperty("results");
  foreach(var row in rows.EnumerateArray())Log((row.GetProperty("pass").GetBoolean()?"PASS":"FAIL")+" SEARCH "+row.GetRawText());
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null||rows.GetArrayLength()!=11||rows.EnumerateArray().Any(x=>!x.GetProperty("pass").GetBoolean()))throw new Exception("Search priority QA failed: "+result);
  var metrics=root.GetProperty("metrics");
  if(File.Exists(Path.Combine(cwd,"expect-sequential-search"))&&metrics.GetProperty("firstCompletedPages").GetInt32()<900)throw new Exception("Baseline did not retain sequential search: "+metrics.GetRawText());
  if(File.Exists(Path.Combine(cwd,"require-fast-search"))&&metrics.GetProperty("firstCompletedPages").GetInt32()>2)throw new Exception("Candidate did not prioritize current page: "+metrics.GetRawText());
  Log("SEARCH METRICS "+metrics.GetRawText());
  Log("SEARCH PRIORITY TOTAL 11 pass 0 fail");
 }
}
#endif
