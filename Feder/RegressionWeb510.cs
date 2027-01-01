#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestWeb510(){
  var t=active!;
  await t.Run("console.error=(...args)=>errors.push(args.map(a=>a?.stack||String(a)).join(' '));");
  async Task<bool> Wait(string js,int timeout=3500){var start=Environment.TickCount64;do{if(await t.Run("Boolean("+js+")")=="true")return true;await Task.Delay(60);}while(Environment.TickCount64-start<timeout);return false;}
  async Task Check(string js,string label,int timeout=3500){bool ok=await Wait(js,timeout);Log((ok?"PASS ":"FAIL ")+label);if(!ok)Log(await t.Run("JSON.stringify({msg:document.querySelector('#notice')?.textContent,errors,mode:PDFViewerApplication.pdfViewer.annotationEditorMode})"));}
  async Task Click(string id)=>await t.Run("document.getElementById("+JsonSerializer.Serialize(id)+").click()");
  async Task Mouse(string type,double x,double y,int buttons=0){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y,button=type=="mouseMoved"?"none":"left",buttons,clickCount=type=="mouseMoved"?0:1}));}
  async Task Drag(double x,double y,double a,double b){await Mouse("mousePressed",x,y,1);for(int i=1;i<7;i++)await Mouse("mouseMoved",x+(a-x)*i/6,y+(b-y)*i/6,1);await Mouse("mouseReleased",a,b);}
  await t.Run("PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
  await Task.Delay(900);
  await t.Run(@"window.bench=null;void (async()=>{const a=PDFViewerApplication,v=a.pdfViewer,times=[],frames=[];for(let i=0;i<36;i++){await new Promise(requestAnimationFrame);const start=performance.now();a.updateZoom(null,i%2===0?1.06:1/1.06,[innerWidth/2,innerHeight/2]);times.push(performance.now()-start);frames.push(start);}await new Promise(r=>setTimeout(r,950));const sorted=[...times].sort((a,b)=>a-b);window.bench={pages:a.pagesCount,median:sorted[18],p95:sorted[34],max:sorted.at(-1),total:frames.at(-1)-frames[0],scale:v.currentScale,lastScale:v.getPageView(a.pagesCount-1).scale,canvasPixels:[...document.querySelectorAll('.page canvas')].reduce((s,c)=>s+c.width*c.height,0)}})()");
  await Check("window.bench!=null","zoom benchmark complete",25000);Log("BENCH "+await t.Run("window.bench"));
  await Check("Math.abs(window.bench.scale-window.bench.lastScale)<.001","offscreen scales synchronized");
  await t.Run("PDFViewerApplication.pdfViewer.currentScaleValue='page-fit';PDFViewerApplication.pdfViewer.currentPageNumber=1");await Task.Delay(700);
  const string editor="PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager";
  await Click("pen");await Check("PDFViewerApplication.pdfViewer.annotationEditorMode===15","pen mode");
  await Click("mouse");await Check("PDFViewerApplication.pdfViewer.annotationEditorMode===0 && document.querySelector('#mouse').getAttribute('aria-pressed')==='true'&&document.querySelector('#pen').getAttribute('aria-pressed')!=='true'","mouse exclusive");
  await Click("rule");await Check("!!document.querySelector('#guide')","ruler exists");Log("RULER "+await t.Run("document.querySelector('#guide output')?.textContent??''"));await Click("mouse");
  foreach(var shape in new[]{"minus","square","triangle","circle","waypoints"}){
   await Click("mouse");await Click("shapes");await Click("draw_"+shape);
   await Check("PDFViewerApplication.pdfViewer.annotationEditorMode===15 && !!"+editor+".getLayer(0)?.div","shape layer "+shape);
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector('.page').getBoundingClientRect();return [r.left+r.width*.25,r.top+r.height*.3,r.width*.2,r.height*.09]})()"))!;
   int before=int.Parse(await t.Run("Array.from("+editor+".getEditors(0)).filter(e=>!e.deleted&&!e.isEmpty()).length"));
   if(shape=="waypoints"){await Mouse("mousePressed",xy[0],xy[1],1);await Mouse("mouseReleased",xy[0],xy[1]);await Mouse("mousePressed",xy[0]+xy[2],xy[1]+xy[3],1);await Mouse("mouseReleased",xy[0]+xy[2],xy[1]+xy[3]);await Click("finishPath");}
   else await Drag(xy[0],xy[1],xy[0]+xy[2],xy[1]+xy[3]);
   await Check("Array.from("+editor+".getEditors(0)).filter(e=>!e.deleted&&!e.isEmpty()).length>"+before,"shape committed "+shape);
   Log("SHAPE "+shape+" "+await t.Run("JSON.stringify({notice:document.querySelector('#notice')?.textContent,errors})"));
  }
  await Click("mouse");
  Log("ENDSTATE "+await t.Run("JSON.stringify({errors,dirty:window.federDirty(false)})"));
 }
}
#endif
