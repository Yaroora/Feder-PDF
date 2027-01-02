#if TEST
using System.Text.Json;
using System.Security.Cryptography;
partial class Desk{
 async Task TestActivePointerRelease5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="active-pointer-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic active-pointer-5112.pdf");
  var original=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)));
  async Task Need(string js,string name,int timeout=12000){
   var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS ACTIVEPOINTER "+name);pass++;return;}await Task.Delay(60);}while(Environment.TickCount64<end);
   throw new Exception("FAIL ACTIVEPOINTER "+name+" "+await t.Run("JSON.stringify({busy:federBusy(),dirty:federDirty(false),scale:apV.currentScale,trace:apTrace,notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  await t.Run("window.apV=PDFViewerApplication.pdfViewer;apV.currentScaleValue='page-fit';apV.currentPageNumber=1;apV.update();document.getElementById('mouse').click();window.apTrace=[];window.apAbort=new AbortController();for(const k of ['pointermove','lostpointercapture'])window.addEventListener(k,e=>{if(apTrace.length<30)apTrace.push({type:k,id:e.pointerId,kind:e.pointerType,buttons:e.buttons,pressure:e.pressure,trusted:e.isTrusted})},{capture:true,signal:apAbort.signal});localStorage.federAuto='on';localStorage.saveDelay='3';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}))");
  await Need("apV.annotationEditorMode===0&&apV.getPageView(0).renderingState===3&&!federBusy()","Mouse mode and page ready");
  var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=apV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.4,r.top+r.height*.4]})()"))!;
  async Task Mouse(string type,int buttons,double shift=0)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0]+shift,y=xy[1],button=type=="mouseMoved"?"none":"left",buttons,clickCount=1}));
  async Task Wheel()=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x=xy[0],y=xy[1],deltaX=0,deltaY=-120,modifiers=2}));
  await Mouse("mousePressed",1);
  await Need("federBusy()","actual page pointerdown acquires busy gate");
  await Mouse("mouseMoved",1,2);
  await Need("federBusy()&&apTrace.some(e=>e.type==='pointermove'&&e.trusted&&e.kind==='mouse'&&e.buttons===1)","real held mouse movement does not clear gate");
  await t.Run("window.apScale=apV.currentScale;window.federModified()");
  await Wheel();await Task.Delay(3500);
  await Need("federBusy()&&federDirty(false)&&apV.currentScale===apScale","held pointer blocks autosave and ordinary Ctrl-wheel");
  // Deliberately omit pointerup until after the WebView sees a real no-button
  // mouse move, modelling a missing release outside its bounds.
  await Mouse("mouseMoved",0,4);
  await Need("apTrace.some(e=>e.type==='pointermove'&&e.trusted&&e.kind==='mouse'&&e.buttons===0&&!(e.pressure>0))&&!federBusy()","trusted observed hover alone clears stale page busy gate");
  await Wheel();
  await Need("apV.currentScale>apScale","ordinary Ctrl-wheel works again without needing a synthetic release");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","actual autosave resumes after observed release",15000);
  await Mouse("mouseReleased",0,4);
  await Need("!federBusy()&&window.errors.length===0","late release harmless and no runtime errors");
  if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)))!=original)throw new Exception("No-op autocheck changed synthetic PDF bytes");
  await t.Run("apAbort.abort()");Log("ACTIVEPOINTER TOTAL "+pass+" pass 0 fail");
 }
}
#endif
