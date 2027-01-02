#if TEST
partial class FederWindow {
 internal async Task TestMemory5112(){
  int pass=0,scans=0;
  void Check(bool condition,string label){if(!condition)throw new Exception("MEMORY "+label);File.AppendAllText("qa32.log","PASS MEMORY "+label+"\n");pass++;}
  var release=new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
  usageScanner=_=>{scans++;return release.Task;};
  await Run("window.usageReplies=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='usage')usageReplies.push(e.data)})");
  var previousLimits=File.Exists(Limits)?File.ReadAllText(Limits):null;
  try{
   var first=HandleRequest("usage");var second=HandleRequest("usage");
   Check(!first.IsCompleted&&!second.IsCompleted&&scans==1,"repeated usage requests share one pending scan");
   Check(await Run("1+1")=="2","renderer bridge remains responsive during scan");
   var changedLimits=HandleRequest("limits:17,128");
   release.SetResult(4096);await Task.WhenAll(first,second,changedLimits);
   await Task.Delay(50);
   Check(await Run("usageReplies.length===1&&usageReplies[0].bytes===4096")=="true","only newest request receives completed snapshot");
   Check(await Run("usageReplies[0].limits[0]===17&&usageReplies[0].limits[1]===128")=="true","pending scan replies with latest saved limits");
   Check(usageScan==null,"completed scan released");
   usageScanner=_=>Task.FromException<long>(new IOException("synthetic scan failure"));
   await HandleRequest("usage");Check(usageScan==null,"failed scan released");
   usageScanner=_=>Task.FromResult(8192L);await HandleRequest("usage");await Task.Delay(50);
   Check(await Run("usageReplies.at(-1).bytes===8192")=="true","next scan recovers after failure");
   var beforeExit=await Run("usageReplies.length");
   var heldExit=new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
   usageScanner=_=>heldExit.Task;var exitingScan=HandleRequest("usage");
   rendererExited=true;
   try{heldExit.SetResult(1234);await exitingScan;}
   finally{rendererExited=false;}
   await Task.Delay(50);
   Check(await Run("usageReplies.length")==beforeExit&&usageScan==null,"renderer exit suppresses late reply and releases scan");
  }finally{
   usageScanner=null;release.TrySetResult(0);
   if(previousLimits==null){if(File.Exists(Limits))File.Delete(Limits);}
   else File.WriteAllText(Limits,previousLimits);
  }
  var fixture=Path.Combine(Environment.CurrentDirectory,"memory-usage-fixture-"+Guid.NewGuid().ToString("N"));
  for(int i=0;i<8;i++){
   var sub=Directory.CreateDirectory(Path.Combine(fixture,"set"+i)).FullName;
   for(int j=0;j<32;j++)File.WriteAllBytes(Path.Combine(sub,j+".pdf"),new byte[]{1,2,3,4,5,6,7,8});
   File.WriteAllText(Path.Combine(sub,"ignored.txt"),"not counted");
  }
  Check(await ScanUsage(fixture)==2048,"real metadata scan counts nested PDF bytes only");
  Check(await ScanUsage(Path.Combine(fixture,"missing"))==0,"missing backup directory reports zero");
  File.AppendAllText("qa32.log","MEMORY TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
