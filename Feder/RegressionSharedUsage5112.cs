#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestSharedUsage5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  var first=active!;await Ready(first,false);
  AddBlank();var second=active!;await Ready(second,false);
  await first.TestSharedUsage5112(second);
 }
}
partial class FederWindow{
 internal async Task TestSharedUsage5112(FederWindow second){
  int pass=0,scans=0,firstReplies=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" SHARED USAGE "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=10000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  string folder=Path.Combine(root,"Versionen"),fixture=Path.Combine(folder,"shared-usage-"+Guid.NewGuid().ToString("N"));
  for(int i=0;i<8;i++){
   var sub=Directory.CreateDirectory(Path.Combine(fixture,"set"+i)).FullName;
   for(int j=0;j<16;j++)File.WriteAllBytes(Path.Combine(sub,j+".pdf"),new byte[]{1,2,3,4,5,6,7,8});
  }
  long expected=await ScanUsage(folder);
  var held=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  sharedUsageScanner=async f=>{scans++;await held.Task;return await ScanUsage(f);};
  suppressTestReply=json=>{using var d=JsonDocument.Parse(json);if(d.RootElement.GetProperty("action").GetString()=="usage")firstReplies++;return false;};
  var previousLimits=File.Exists(second.Limits)?File.ReadAllBytes(second.Limits):null;
  try{
   await second.Run("window.qaSharedUsage=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='usage')qaSharedUsage.push(e.data)})");
   var first=HandleRequest("usage");var next=second.HandleRequest("usage");
   Check(scans==1&&!first.IsCompleted&&!next.IsCompleted&&ReferenceEquals(usageScan,second.usageScan)&&ReferenceEquals(sharedUsageScan,usageScan),"two live tabs share exactly one outstanding real metadata scan");
   Check(await second.Run("1+1")=="2","active renderer remains responsive while shared scan held");
   var changed=second.HandleRequest("limits:6,64");
   Check(scans==1&&!changed.IsCompleted,"same-view third usage request joins cross-tab scan after actual limits save");
   desk.CloseOne(this);
   await Wait(()=>Task.FromResult(IsDisposed&&!desk.tabs.Contains(this)),"close first consumer without canceling other pending request");
   held.TrySetResult(true);await Task.WhenAll(first,next,changed);
   await Wait(async()=>await second.Run("qaSharedUsage.length===1&&qaSharedUsage[0].bytes==="+expected+"&&qaSharedUsage[0].limits[0]===6&&qaSharedUsage[0].limits[1]===64")=="true","surviving active tab receives exact worker total and latest limits only once");
   Check(firstReplies==0&&usageScan==null&&second.usageScan==null&&sharedUsageScan==null&&sharedUsageFolder==null,"disposed waiter suppressed and shared/per-view task references released");
   File.WriteAllBytes(Path.Combine(fixture,"new.pdf"),new byte[7]);
   sharedUsageScanner=f=>{scans++;return ScanUsage(f);};
   await second.HandleRequest("usage");
   await Wait(async()=>scans==2&&await second.Run("qaSharedUsage.length===2&&qaSharedUsage[1].bytes==="+(expected+7))=="true","later request creates new real scan after folder changed, no completed cache");
   sharedUsageScanner=_=>{scans++;return Task.FromException<long>(new IOException("synthetic shared usage failure"));};
   await second.HandleRequest("usage");
   Check(scans==3&&sharedUsageScan==null&&second.usageScan==null,"shared failed task releases all references");
   sharedUsageScanner=f=>{scans++;return ScanUsage(f);};
   await second.HandleRequest("usage");
   await Wait(async()=>scans==4&&await second.Run("qaSharedUsage.length===3&&qaSharedUsage[2].bytes==="+(expected+7))=="true","next real scan recovers after failure");
  }finally{
   sharedUsageScanner=null;suppressTestReply=null;held.TrySetResult(true);
   if(previousLimits==null){if(File.Exists(second.Limits))File.Delete(second.Limits);}
   else File.WriteAllBytes(second.Limits,previousLimits);
  }
  File.AppendAllText("qa32.log","SHARED USAGE METRIC one actual traversal for three simultaneous requests across two tabs\nSHARED USAGE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
