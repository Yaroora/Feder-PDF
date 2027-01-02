#if TEST
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
partial class Desk {
 [StructLayout(LayoutKind.Sequential)] struct ZoomNativeMemory {
  internal uint length,load;
  internal ulong totalPhysical,availablePhysical,totalPageFile,availablePageFile,totalVirtual,availableVirtual,availableExtendedVirtual;
 }
 [DllImport("kernel32.dll",EntryPoint="GlobalMemoryStatusEx",ExactSpelling=true,SetLastError=true)]
 [return:MarshalAs(UnmanagedType.Bool)]
 static extern bool ZoomGlobalMemoryStatusEx(ref ZoomNativeMemory status);
 object ZoomSampleContext(){
  var status=new ZoomNativeMemory{length=(uint)Marshal.SizeOf<ZoomNativeMemory>()};bool valid=false;
  try{valid=ZoomGlobalMemoryStatusEx(ref status)&&status.load<=100&&status.totalPhysical>0&&status.availablePhysical<=status.totalPhysical;}catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
  var warm=spare;return new{machineMemoryLoad=valid?(uint?)status.load:null,machineAvailablePhysicalBytes=valid?(ulong?)status.availablePhysical:null,warmSparePresent=warm!=null&&!warm.IsDisposed,warmSpareStarted=warm!=null&&!warm.IsDisposed&&warm.Started};
 }
 async Task TestZoomPerf5112(){
  var t=active!;var results=new List<object>();
  int cpuThrottleRate=File.Exists("zoom-cpu-throttle.txt")?int.Parse(File.ReadAllText("zoom-cpu-throttle.txt").Trim()):1;
  if(cpuThrottleRate is not (1 or 4))throw new Exception("Unsupported TEST-only CPU throttle rate");
  if(cpuThrottleRate!=1){
   var cwd=Path.GetFullPath(Environment.CurrentDirectory);var fixture=Path.Combine(cwd,"fixture.pdf");
   if(!Path.GetFileName(cwd).StartsWith("qa-zoom-",StringComparison.OrdinalIgnoreCase)||
      !File.Exists("zoom-throttle.allow")||File.ReadAllText("zoom-throttle.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
      !string.Equals(t.FilePath,fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("CPU throttle requires isolated synthetic TEST fixture");
   using var stream=File.OpenRead(fixture);var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
   if(hash is not ("183B9FBA74724B16A44E54F146336BCBC3813F68E8A6C733CCEA8D320A4B3D5B" or "0EF743997200719FA6D6066ED6CFE78C1DD7F981D6A16EA6E95BBAD07D75253F" or "C6E86E41DEECA49362168520FFD55A88D060B18EFBDBED6C83163818DC79EC6F" or "7B366002C1594A7A862BE5DE5F85930E90F7AE612CBF4155BE0A22E26822E407"))throw new Exception("CPU throttle fixture hash mismatch");
  }
  async Task Need(string js,string name,int timeout=20000){var end=Environment.TickCount64+timeout*cpuThrottleRate;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS ZOOM "+name);return;}await Task.Delay(35);}while(Environment.TickCount64<end);throw new Exception("FAIL ZOOM "+name+" "+await t.Run("JSON.stringify({errors:window.errors,visibility:document.visibilityState,scale:PDFViewerApplication.pdfViewer.currentScale,page:PDFViewerApplication.pdfViewer.currentPageNumber,mode:PDFViewerApplication.pdfViewer.annotationEditorMode})"));}

  await Need("Array.isArray(window.zpDelivered)&&!!window.PDFViewerApplication?.pagesCount","early trusted-input observer installed");
  await t.Run("window.zpPagesReady=false;void PDFViewerApplication.pdfViewer.pagesPromise.then(()=>window.zpPagesReady=true)");
  await Need("zpPagesReady","all page proxies loaded",30000);
  try{
   if(cpuThrottleRate!=1){await t.Core.CallDevToolsProtocolMethodAsync("Emulation.setCPUThrottlingRate",JsonSerializer.Serialize(new{rate=cpuThrottleRate}));Log("ZOOM CPU THROTTLE ACK "+cpuThrottleRate);}
  await t.Core.CallDevToolsProtocolMethodAsync("Performance.enable","{}");
  async Task<Dictionary<string,double>> Metrics(){var json=await t.Core.CallDevToolsProtocolMethodAsync("Performance.getMetrics","{}");return JsonDocument.Parse(json).RootElement.GetProperty("metrics").EnumerateArray().Where(x=>new[]{"LayoutDuration","RecalcStyleDuration","ScriptDuration","TaskDuration","JSHeapUsedSize","LayoutCount","RecalcStyleCount","Nodes"}.Contains(x.GetProperty("name").GetString())).ToDictionary(x=>x.GetProperty("name").GetString()!,x=>x.GetProperty("value").GetDouble());}
  var probeMode=File.Exists("zoom-probe-mode.txt")?File.ReadAllText("zoom-probe-mode.txt").Trim():"detailed";
  if(probeMode is not ("detailed" or "lite"))throw new Exception("Invalid zoom TEST probe mode");
  await t.Run("window.zpProbeMode="+JsonSerializer.Serialize(probeMode));
  Log("ZOOM SETUP "+await t.Run(File.ReadAllText("zoom-profiler.js")));
  if(File.Exists("zoom-geometry-probe.js")||File.Exists("zoom-geometry.allow")){
   var cwd=Path.GetFullPath(Environment.CurrentDirectory);var fixture=Path.Combine(cwd,"fixture.pdf");
   if(!Path.GetFileName(cwd).StartsWith("qa-zoom-",StringComparison.OrdinalIgnoreCase)||
      !File.Exists("zoom-geometry.allow")||File.ReadAllText("zoom-geometry.allow").Trim()!="FEDER-SYNTHETIC-TRACE-ONLY"||
      !string.Equals(t.FilePath,fixture,StringComparison.OrdinalIgnoreCase))throw new Exception("Geometry trace requires isolated synthetic TEST fixture");
   if(await t.Run(File.ReadAllText("zoom-geometry-probe.js"))!="true")throw new Exception("Geometry trace failed to initialize");
   Log("ZOOM GEOMETRY TRACE ACTIVE (diagnostic only)");
  }
  await t.Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();PDFViewerApplication.pdfViewer.scrollMode=0");
  await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===0","mouse ready");
  async Task ReadyPage(int page,int rotation){
   await t.Run("(()=>{const v=PDFViewerApplication.pdfViewer;v.pagesRotation="+rotation+";v.currentScale=1.25;v.currentPageNumber="+page+";v.scrollPageIntoView({pageNumber:"+page+"});v.update()})()");
   await Need("PDFViewerApplication.pdfViewer.currentPageNumber==="+page+"&&PDFViewerApplication.pdfViewer.getPageView("+(page-1)+").renderingState===3","page ready "+page);
   await Task.Delay(800);
  }
  async Task Series(string label,int page,int rotation,bool mouse,bool burst=false){
   await ReadyPage(page,rotation);
   var preFootprint=await t.Run("zpFootprint()");var anchor=await t.Run("zpPoint()");var a=JsonDocument.Parse(anchor).RootElement;var x=a.GetProperty("x").GetDouble();var y=a.GetProperty("y").GetDouble();
   if(!double.IsFinite(x)||!double.IsFinite(y)||y<0)throw new Exception("Bad benchmark origin "+anchor);
   if(mouse)await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"rawKeyDown\",\"key\":\"Control\",\"code\":\"ControlLeft\",\"windowsVirtualKeyCode\":17,\"modifiers\":2}");
   var contextBefore=ZoomSampleContext();var rendererBefore=await Metrics();using var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;var sw=Stopwatch.StartNew();
   await t.Run("zpBegin()");var inputMs=new List<double>();
   int batch=burst?4:1;
   for(int i=0;i<32;i+=batch){
    var iw=Stopwatch.StartNew();var sends=new List<Task<string>>();
    for(int j=0;j<batch;j++){var dy=((i+j)%8<4?-1:1)*(mouse?120:12);sends.Add(t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x,y,deltaX=0,deltaY=dy,modifiers=2})));}
    await Task.WhenAll(sends);inputMs.Add(iw.Elapsed.TotalMilliseconds);await Task.Delay(burst?16:8);
   }
   if(mouse)await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent","{\"type\":\"keyUp\",\"key\":\"Control\",\"code\":\"ControlLeft\",\"windowsVirtualKeyCode\":17,\"modifiers\":0}");
   var inputEnd=sw.Elapsed.TotalMilliseconds;
   // Wait for both deferred zoom redraw and visible page rasterization, without counting idle frames in measured input phase.
   var phase=await t.Run("zpFinish("+anchor+",false)");
   var settle=Stopwatch.StartNew();
   await Need("(()=>{const v=PDFViewerApplication.pdfViewer,vis=v._getVisiblePages().views;return performance.now()-zp.lastScale>=1000&&vis.length>0&&vis.every(x=>x.view.renderingState===3)})()","visible raster settled",12000);
   await Task.Delay(300);
   var final=await t.Run("zpFinish("+anchor+")");
   var rendererAfter=await Metrics();var rendererDelta=rendererAfter.ToDictionary(k=>k.Key,k=>k.Value-rendererBefore.GetValueOrDefault(k.Key));process.Refresh();
   var contextAfter=ZoomSampleContext();
   var row=new{label,page,rotation,mouse,cpuThrottleRate,contextBefore,contextAfter,hostPrivateCommit=process.PrivateMemorySize64,preFootprint=JsonDocument.Parse(preFootprint).RootElement,rendererBefore,rendererAfter,rendererDelta,dispatchBatchSize=batch,inputEventCount=32,anchor=JsonDocument.Parse(anchor).RootElement,inputWallMs=inputEnd,inputDispatchMs=inputMs,settleMs=settle.Elapsed.TotalMilliseconds,hostCpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,hostWorkingSet=process.WorkingSet64,phase=JsonDocument.Parse(phase).RootElement,final=JsonDocument.Parse(final).RootElement};
   results.Add(row);Log("ZOOM RESULT "+JsonSerializer.Serialize(row));File.WriteAllText("zoom-results.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
   await Need("zp.zoom.length>0&&zp.scales.length>0","actual zoom updates observed");await Need("zpDelivered.length>0&&zpDelivered.every(e=>e.trusted)&&Math.abs(zpDelivered.reduce((s,e)=>s+e.delta,0))<.01&&Math.abs(zpDelivered.reduce((s,e)=>s+Math.abs(e.delta),0)-"+(mouse?3840:384)+")<.01","native coalesced wheel delta and trust preserved");await Need("window.errors.length===0","no runtime errors");
  }
  var pages=int.Parse(await t.Run("PDFViewerApplication.pagesCount"));var middle=Math.Min(pages-2,Math.Max(2,pages/2));
  if(File.ReadAllText("step32").Trim()=="zoomburst5112"){
   await Series("trackpad-burst",middle,0,false,true);
   await Series("mouse-burst",middle,0,true,true);
   await Series("intrinsic90-burst",Math.Max(7,middle/7*7),0,false,true);
   await Series("intrinsic90-global90",Math.Max(7,middle/7*7),90,false,true);
  }else{
   await Series("trackpad-cold",middle,0,false);
   await Series("trackpad-warm",middle,0,false);
   await Series("mouse-wheel",middle,0,true);
   await Series("rotated-trackpad",middle+1,90,false);
  }
  var probes=new List<object>();
  foreach(var scale in new[]{1.5,.25}){
   await ReadyPage(middle,0);await t.Run("PDFViewerApplication.pdfViewer.currentScale="+scale.ToString(System.Globalization.CultureInfo.InvariantCulture));await Task.Delay(400);
   var anchor=await t.Run("zpPoint()");await t.Run("zpBegin()");
   foreach(var factor in new[]{2.0,.5}){
    var a=JsonDocument.Parse(anchor).RootElement;
    await t.Run("PDFViewerApplication.updateZoom(null,"+factor.ToString(System.Globalization.CultureInfo.InvariantCulture)+",["+a.GetProperty("x").GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)+","+a.GetProperty("y").GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)+"])");
    await Task.Delay(1100);
    var row=await t.Run("zpFinish("+anchor+",false)");probes.Add(new{startScale=scale,factor,result=JsonDocument.Parse(row).RootElement});
   }
   await t.Run("zp.active=false");
  }
  File.WriteAllText("zoom-anchor-probes.json",JsonSerializer.Serialize(probes,new JsonSerializerOptions{WriteIndented=true}));
  Log("ZOOM COMPLETE "+results.Count+" cases; user PDF and installed app untouched");
  }finally{
   if(cpuThrottleRate!=1){await t.Core.CallDevToolsProtocolMethodAsync("Emulation.setCPUThrottlingRate","{\"rate\":1}");Log("ZOOM CPU THROTTLE RESET 1");}
  }
 }
}
#endif
