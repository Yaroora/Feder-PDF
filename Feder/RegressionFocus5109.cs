#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestFocus5109(){
  var t=active!; int pass=0;
  async Task Need(string js,string label,int timeout=7000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS FOCUS "+label);pass++;return;}await Task.Delay(70);}while(Environment.TickCount64<end);throw new Exception("FAIL FOCUS "+label+"; "+await t.Run("JSON.stringify({focus:document.hasFocus(),active:document.activeElement?.className,trace:window.focusTrace,errors:window.errors})"));}
  await t.Run("localStorage.federAuto='off';PDFViewerApplication.pdfViewer.currentScaleValue='page-fit';window.focusTrace=[];for(const k of ['focus','blur','focusout'])window.addEventListener(k,e=>focusTrace.push([k,document.hasFocus(),e.target===window,!!e.relatedTarget]),true)");
  await Task.Delay(700);
  async Task Point(double x,double y,int clicks=1,int modifiers=0){var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector('.page').getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;for(int i=1;i<=clicks;i++)foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,modifiers,clickCount=i}));}
  async Task SwitchAway(){
   // This isolated runner does not deliver window blur on top-level activation.
   // Reproduce the WebView's null-related-target focusout and window events;
   // explicit in-document interactions are still native CDP mouse/text input.
   await t.Run("(()=>{let a=document.activeElement;window.dispatchEvent(new FocusEvent('blur'));if(a?.matches('.freeTextEditor .internal[contenteditable=true]'))a.dispatchEvent(new FocusEvent('focusout',{bubbles:true,relatedTarget:null}));window.dispatchEvent(new FocusEvent('focus'));})()");
   await Task.Delay(150);Log("SIMULATED external focus boundary (WebView event regression)");
  }
  await Point(.2,.22,2,2);await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","empty text field created");
  await t.Run("window.liveBox=document.activeElement");await SwitchAway();await Need("liveBox.isConnected&&liveBox.contentEditable==='true'&&document.activeElement===liveBox","empty field survives and regains focus");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Before after"}));
  await t.Run("getSelection().setBaseAndExtent(liveBox.firstChild,2,liveBox.firstChild,6)");await SwitchAway();await Need("document.activeElement===liveBox&&liveBox.innerText==='Before after'&&getSelection().anchorOffset===2&&getSelection().focusOffset===6","nonempty text and selection survive");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="X"}));await Need("liveBox.innerText==='BeX after'","typing resumes at selection");
  await Point(.72,.72);await Need("liveBox.contentEditable!=='true'","intentional PDF click still ends editing");
  await t.Run("document.getElementById('shapes').click();document.getElementById('draw_waypoints').click()");await Point(.21,.42);await Point(.36,.48);await Need("!!document.querySelector('.shapePreview polyline')","multi-point draft exists");await t.Run("window.pathBefore=document.querySelector('.shapePreview polyline').getAttribute('points')");await SwitchAway();await Need("document.querySelector('.shapePreview polyline')?.getAttribute('points')===pathBefore&&document.body.classList.contains('drawingShapes')","shape draft and tool survive");
  await Point(.45,.57);await Need("document.querySelector('.shapePreview polyline')?.getAttribute('points')!==pathBefore","path continues after return");
  await t.Run("document.getElementById('finishPath').click()");await Need("!document.querySelector('.shapePreview')","explicit finish works");
  await t.Run("document.getElementById('pen').click()");await SwitchAway();await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===15","pen mode survives");
  await t.Run("document.getElementById('mark').click()");await SwitchAway();await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===9","marker mode survives");
  Log("FOCUS TOTAL "+pass+" pass 0 fail");
 }
}
#endif