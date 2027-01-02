#if TEST
using System.Diagnostics;
using System.Text.Json;
partial class Desk {
 async Task TestZoomPerf5112(){
  var t=active!;var results=new List<object>();
  async Task Need(string js,string name,int timeout=20000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS ZOOM "+name);return;}await Task.Delay(35);}while(Environment.TickCount64<end);throw new Exception("FAIL ZOOM "+name+" "+await t.Run("JSON.stringify({errors:window.errors,visibility:document.visibilityState,scale:PDFViewerApplication.pdfViewer.currentScale,page:PDFViewerApplication.pdfViewer.currentPageNumber,mode:PDFViewerApplication.pdfViewer.annotationEditorMode})"));}

  await Need("Array.isArray(window.zpDelivered)&&!!window.PDFViewerApplication?.pagesCount","early trusted-input observer installed");
  await t.Run("window.zpPagesReady=false;void PDFViewerApplication.pdfViewer.pagesPromise.then(()=>window.zpPagesReady=true)");
  await Need("zpPagesReady","all page proxies loaded",30000);
  await t.Core.CallDevToolsProtocolMethodAsync("Performance.enable","{}");
  async Task<Dictionary<string,double>> Metrics(){var json=await t.Core.CallDevToolsProtocolMethodAsync("Performance.getMetrics","{}");return JsonDocument.Parse(json).RootElement.GetProperty("metrics").EnumerateArray().Where(x=>new[]{"LayoutDuration","RecalcStyleDuration","ScriptDuration","TaskDuration","JSHeapUsedSize","LayoutCount","RecalcStyleCount","Nodes"}.Contains(x.GetProperty("name").GetString())).ToDictionary(x=>x.GetProperty("name").GetString()!,x=>x.GetProperty("value").GetDouble());}
  Log("ZOOM SETUP "+await t.Run(File.ReadAllText("zoom-profiler.js")));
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
   var rendererBefore=await Metrics();var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;var sw=Stopwatch.StartNew();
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
   var row=new{label,page,rotation,mouse,preFootprint=JsonDocument.Parse(preFootprint).RootElement,rendererBefore,rendererAfter,rendererDelta,dispatchBatchSize=batch,inputEventCount=32,anchor=JsonDocument.Parse(anchor).RootElement,inputWallMs=inputEnd,inputDispatchMs=inputMs,settleMs=settle.Elapsed.TotalMilliseconds,hostCpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,hostWorkingSet=process.WorkingSet64,phase=JsonDocument.Parse(phase).RootElement,final=JsonDocument.Parse(final).RootElement};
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
 }
}
#endif
