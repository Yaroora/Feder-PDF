#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestAdjacentAnchor5113(){
  var t=active??throw new Exception("Adjacent anchor QA requires the isolated document");
  var cwd=Path.GetFullPath(Environment.CurrentDirectory);
  if(!Path.GetFileName(cwd).StartsWith("qa-adjacent-",StringComparison.OrdinalIgnoreCase))throw new Exception("Use a dedicated qa-adjacent-* cwd");
  var fixture=Path.Combine(cwd,"anchor-fixture-3.pdf");
  if(t.FilePath is null||!string.Equals(Path.GetFullPath(t.FilePath),fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Only the synthetic fixture is permitted");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))!="565495E10CD9281AB7CB5C28A1ABE34423AEF88E7BCB62F9F1786237363C75ED")throw new Exception("Fixture digest mismatch");
  var start=await t.Run(File.ReadAllText(Path.Combine(cwd,"adjacent-anchor-probe.js"))).WaitAsync(TimeSpan.FromSeconds(5));
  if(start!="true")throw new Exception("Adjacent probe injection failed: "+start);
  var until=Environment.TickCount64+25000;bool completed=false;
  do{var remaining=until-Environment.TickCount64;if(remaining<=0)break;if(await t.Run("window.adjacentQA?.done===true").WaitAsync(TimeSpan.FromMilliseconds(remaining))=="true"){completed=true;break;}await Task.Delay(100);}while(Environment.TickCount64<until);
  var result=await t.Run("window.adjacentQA??null").WaitAsync(TimeSpan.FromSeconds(5));
  File.WriteAllText(Path.Combine(cwd,"adjacent-results.json"),result);
  if(!completed)throw new Exception("Adjacent anchor QA timed out; partial result retained");
  using var doc=JsonDocument.Parse(result);var root=doc.RootElement;
  if(root.GetProperty("error").ValueKind!=JsonValueKind.Null)throw new Exception("Adjacent probe runtime error: "+result);
  var rows=root.GetProperty("rows");var seen=new HashSet<(int,double)>();int pass=0,fail=0;
  foreach(var row in rows.EnumerateArray()){
   bool ok=false;
   if(!row.TryGetProperty("skip",out _)){
    int rotation=row.GetProperty("rotation").GetInt32(),current=row.GetProperty("current").GetInt32(),target=row.GetProperty("target").GetInt32();double split=row.GetProperty("split").GetDouble(),drift=row.GetProperty("drift").GetDouble();
    var visible=row.GetProperty("visible").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    var actual=row.GetProperty("actual").EnumerateArray().Select(x=>x.GetDouble()).ToArray();var bounds=row.GetProperty("bounds").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
    ok=(rotation is 90 or 180 or 270)&&(split==.3||split==.7)&&seen.Add((rotation,split))&&current!=target&&(current==1||current==2)&&(target==1||target==2)&&row.GetProperty("hit").GetString()==target.ToString()&&row.GetProperty("scale").GetDouble()==3.75&&double.IsFinite(drift)&&drift<=2.5&&visible.Contains(current)&&visible.Contains(target)&&row.GetProperty("globalClamp").EnumerateArray().All(x=>Math.Abs(x.GetDouble())<=.01)&&actual.Length==2&&bounds.Length==2&&Enumerable.Range(0,2).All(i=>double.IsFinite(actual[i])&&actual[i]>=-1&&actual[i]<=bounds[i]+1);
   }
   Log((ok?"PASS ADJACENT ":"FAIL ADJACENT ")+row.GetRawText());if(ok)pass++;else fail++;
  }
  var runtimeErrors=await t.Run("window.errors??null").WaitAsync(TimeSpan.FromSeconds(5));
  using var errDoc=JsonDocument.Parse(runtimeErrors);
  if(errDoc.RootElement.ValueKind!=JsonValueKind.Array||errDoc.RootElement.GetArrayLength()!=0)throw new Exception("Adjacent runtime errors: "+runtimeErrors);
  Log($"ADJACENT COMPLETE {pass} pass {fail} fail; runtime errors=0");
  if(rows.GetArrayLength()!=6||seen.Count!=6||pass!=6||fail!=0)throw new Exception("Adjacent geometry gate failed");
 }
}
#endif
