#if TEST
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
partial class FederWindow{
 internal async Task TestVersionPrune5112(){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" VERSION PRUNE "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  var expectedRoot=Path.Combine(Environment.CurrentDirectory,"test-state");
  if(!string.Equals(Path.GetFullPath(root),Path.GetFullPath(expectedRoot),StringComparison.OrdinalIgnoreCase))throw new Exception("Isolated TEST state required");
  var parent=Path.Combine(root,"Versionen");var versions=Path.Combine(parent,new string('A',64));
  Directory.CreateDirectory(versions);
  string W(string folder,string name,int size){Directory.CreateDirectory(folder);var p=Path.Combine(folder,name);File.WriteAllBytes(p,Enumerable.Repeat((byte)7,size).ToArray());return p;}
  string newest=W(versions,"2027-01-01 00-00-03-000.pdf",11),older=W(versions,"2027-01-01 00-00-02-000.pdf",13),oldest=W(versions,"2027-01-01 00-00-01-000.pdf",17);
  string unknown=W(versions,"manual.pdf",19),badDate=W(versions,"2027-99-99 00-00-01-000.pdf",23);
  var previous=File.Exists(Limits)?File.ReadAllText(Limits):null;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(Limits)!);
   File.WriteAllText(Limits,JsonSerializer.Serialize(new[]{-1,-1}));
   TrimVersions(versions);
   Check(File.Exists(newest)&&File.Exists(older)&&File.Exists(oldest)&&File.Exists(unknown)&&File.Exists(badDate),"invalid retention settings never prune");
   File.WriteAllText(Limits,JsonSerializer.Serialize(new[]{1,16}));
   TrimVersions(versions);
   Check(File.Exists(newest)&&!File.Exists(older)&&!File.Exists(oldest),"valid retention still prunes recognized old versions");
   Check(File.Exists(unknown)&&File.Exists(badDate),"unknown and invalid-date PDFs never pruned");
   var outside=Path.Combine(Environment.CurrentDirectory,"version-prune-outside-"+Guid.NewGuid().ToString("N"));
   string x=W(outside,"2027-01-01 00-00-02-000.pdf",101),y=W(outside,"2027-01-01 00-00-01-000.pdf",103);
   TrimVersions(outside);
   Check(File.Exists(x)&&File.Exists(y),"arbitrary directory cannot be pruned");
   // Windows junction to another *synthetic* directory within this QA cwd.
   // This creates only a link; no real user data or recursive deletion.
   string junction=Path.Combine(parent,new string('B',64));
   var start=new ProcessStartInfo("cmd.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   foreach(string arg in new[]{"/d","/c","mklink","/J",junction,outside})start.ArgumentList.Add(arg);
   using(var proc=Process.Start(start)??throw new Exception("Could not create synthetic junction")){
    var output=proc.StandardOutput.ReadToEndAsync();var error=proc.StandardError.ReadToEndAsync();
    await proc.WaitForExitAsync();
    if(proc.ExitCode!=0)throw new Exception("Synthetic junction creation failed: "+await output+" "+await error);
   }
   Check((File.GetAttributes(junction)&FileAttributes.ReparsePoint)!=0&&!AppCleanup.SafePath(junction,true),"fixture is an actual rejected reparse point");
   TrimVersions(junction);
   Check(File.Exists(x)&&File.Exists(y),"junction target PDFs never pruned");
   Check(await ScanUsage(parent)==53,"usage counts retained ordinary PDFs, not junction target");
   bool refused=false;try{await ScanUsage(junction);}catch(IOException){refused=true;}
   Check(refused,"direct reparse-root usage scan fails closed");
   var fixture=Path.Combine(Environment.CurrentDirectory,"hash-buffer-"+Guid.NewGuid().ToString("N")+".bin");
   var bytes=new byte[2*1024*1024+137];new Random(5112).NextBytes(bytes);File.WriteAllBytes(fixture,bytes);
   string reference;using(var stream=File.OpenRead(fixture))reference=Convert.ToHexString(SHA256.HashData(stream));
   Check(Hash(fixture)==reference,"64KiB buffer preserves exact full SHA256");
   bool locked=false;using(var handle=new FileStream(fixture,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
    try{Hash(fixture);}catch(IOException){locked=true;}
   }
   Check(locked&&Hash(fixture)==reference,"hash sharing semantics and original bytes preserved");
  }finally{
   if(previous==null){if(File.Exists(Limits))File.Delete(Limits);}else File.WriteAllText(Limits,previous);
  }
  File.AppendAllText("qa32.log","VERSION PRUNE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
