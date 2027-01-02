#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestWheel5112(){
  var t=active!;int pass=0;
  async Task Need(string js,string label,int timeout=8000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS WHEEL "+label);pass++;return;}await Task.Delay(30);}while(Environment.TickCount64<end);throw new Exception("FAIL WHEEL "+label+" "+await t.Run("JSON.stringify({result:window.wheelResult,error:window.wheelError,pinchBurst:window.pinchBurst,pinchScale:window.pinchScale,pinchScroll:window.pinchScroll,pinchPointer:window.pinchPointer,pinchBlur:window.pinchBlur,pinchNext:window.pinchNext,errors:window.errors})"));}
  await t.Run("document.getElementById('mouse').click();PDFViewerApplication.pdfViewer.currentScale=1");await Task.Delay(700);
  await t.Run("window.wheelCalls=[];window.wheelOriginal=PDFViewerApplication.updateZoom;PDFViewerApplication.updateZoom=function(...a){wheelCalls.push(a);return wheelOriginal.apply(this,a)}");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=2}));
  await t.Run("window.wheelResult=null;window.wheelError=null;void(async()=>{try{const p=document.querySelector('.page'),r=p.getBoundingClientRect(),x=r.left+Math.min(r.width/2,100),y=Math.max(r.top+60,150);const start=performance.now();for(let i=0;i<50;i++)p.dispatchEvent(new WheelEvent('wheel',{bubbles:true,cancelable:true,ctrlKey:true,deltaMode:1,deltaY:-1,clientX:x,clientY:y}));const synchronousMs=performance.now()-start;const immediate=wheelCalls.length;await new Promise(requestAnimationFrame);await new Promise(requestAnimationFrame);window.wheelResult={synchronousMs,elapsedMs:performance.now()-start,immediate,calls:wheelCalls.length,scale:PDFViewerApplication.pdfViewer.currentScale}}catch(e){window.wheelError=String(e)+' '+e.stack}})()");
  await Need("!!window.wheelResult","burst settled");Log("WHEEL BURST "+await t.Run("JSON.stringify(wheelResult)"));
  await Need("wheelResult.scale===25","50 upward ticks reach same maximum");
  if(await t.Run("typeof PDFViewerApplication.federWheelZoom==='function'")=="true"){
   await Need("wheelResult.calls===1&&wheelResult.immediate===0","one layout for same-frame burst");
   await t.Run("PDFViewerApplication.pdfViewer.currentScale=1;wheelCalls.length=0");await Task.Delay(400);
   await t.Run("PDFViewerApplication.federWheelZoom(2,[200,200]);document.body.dispatchEvent(new KeyboardEvent('keydown',{key:'Shift',bubbles:true}));window.wheelFlush={calls:wheelCalls.length,scale:PDFViewerApplication.pdfViewer.currentScale}");
   await Need("wheelFlush.calls===1&&wheelFlush.scale===1.3","pending wheel flushes before keyboard action");
   await t.Run("wheelCalls.length=0;PDFViewerApplication.federWheelZoom(1,[200,200]);window.dispatchEvent(new Event('blur'));window.wheelCancelled=null;requestAnimationFrame(()=>window.wheelCancelled=wheelCalls.length)");
   await Need("window.wheelCancelled===0","external blur cancels pending wheel");
   await t.Run("PDFViewerApplication.pdfViewer.currentScale=1;wheelCalls.length=0");await Task.Delay(400);
   await t.Run("window.wheelClick=null;void(async()=>{const v=document.getElementById('viewerContainer'),r=v.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+Math.min(150,r.height/2),target=document.elementFromPoint(x,y),options={bubbles:true,cancelable:true,pointerId:931,pointerType:'mouse',button:0,buttons:1,clientX:x,clientY:y};PDFViewerApplication.federWheelZoom(4,[x,y]);target.dispatchEvent(new PointerEvent('pointerdown',options));const during=PDFViewerApplication.pdfViewer.currentScale;target.dispatchEvent(new PointerEvent('pointerup',{...options,buttons:0}));await new Promise(requestAnimationFrame);await new Promise(requestAnimationFrame);window.wheelClick={during,scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length,sameTarget:document.elementFromPoint(x,y)===target,dirty:federDirty(false)}})()");
   await Need("!!window.wheelClick","same-frame pointer action settled");
   await Need("wheelClick.during===1&&wheelClick.scale===1&&wheelClick.calls===0&&wheelClick.sameTarget","pointerdown retains actual hit-tested target");
   await Need("!wheelClick.dirty","cancelled wheel and blank-page click leave PDF unchanged");
   await t.Run("window.wheelNext=null;PDFViewerApplication.federWheelZoom(1,[200,200]);requestAnimationFrame(()=>requestAnimationFrame(()=>window.wheelNext=PDFViewerApplication.pdfViewer.currentScale))");
   await Need("window.wheelNext===1.1","next wheel works after pointer cancellation");
  }
  await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=0}));
  // Pixel-mode wheel with Ctrl modifier but no physical Ctrl key exercises
  // Feder's precision-touchpad route. These are synthetic events in real
  // WebView2; hardware input is measured separately by the native profiler.
  await t.Run("PDFViewerApplication.pdfViewer.currentScale=1");await Task.Delay(400);
  await t.Run("window.sendPinch=(amount,dx=0)=>{const v=PDFViewerApplication.pdfViewer,c=v.container.getBoundingClientRect(),p=v.getPageView(v.currentPageNumber-1).div,r=p.getBoundingClientRect(),x=(Math.max(r.left,c.left)+Math.min(r.right,c.right))/2+dx,y=(Math.max(r.top,c.top)+Math.min(r.bottom,c.bottom))/2;const event=new WheelEvent('wheel',{bubbles:true,cancelable:true,ctrlKey:true,deltaMode:0,deltaY:-amount*100,clientX:x,clientY:y});window.ePinchOrigin=[event.clientX,event.clientY];p.dispatchEvent(event);return ePinchOrigin};window.ePinchOrigin=null;wheelCalls.length=0;window.pinchBurst=null;for(let i=0;i<4;i++)sendPinch(.2,i);window.pinchImmediate=wheelCalls.length;requestAnimationFrame(()=>requestAnimationFrame(()=>{pinchBurst={scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length,immediate:pinchImmediate,origin:wheelCalls[0]?.[2],expected:ePinchOrigin}}))");
  await Need("pinchBurst?.scale===1.73&&pinchBurst.calls===1&&pinchBurst.immediate===0","pinch burst preserves per-frame clamp with one scale update");
  await Need("JSON.stringify(pinchBurst.origin)===JSON.stringify(pinchBurst.expected)","pinch preserves final pointer origin");
  await t.Run("PDFViewerApplication.pdfViewer.currentScale=1");await Task.Delay(400);
  await t.Run("wheelCalls.length=0;window.pinchScale=null;sendPinch(.3);PDFViewerApplication.pdfViewer.currentScale=2;requestAnimationFrame(()=>requestAnimationFrame(()=>pinchScale={scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length}))");
  await Need("pinchScale?.scale===2&&pinchScale.calls===0","explicit scale supersedes unsent pinch");
  await t.Run("PDFViewerApplication.pdfViewer.currentScale=2");await Task.Delay(400);
  await t.Run("window.pinchScroll=null;wheelCalls.length=0;(()=>{const wv=PDFViewerApplication.pdfViewer.container,oldScroll=wv.scrollTop;sendPinch(.2);wv.scrollTop=oldScroll>100?oldScroll-100:oldScroll+100;const moved=wv.scrollTop!==oldScroll;requestAnimationFrame(()=>requestAnimationFrame(()=>pinchScroll={moved,scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length}))})()");
  await Need("pinchScroll?.moved&&pinchScroll.scale===2&&pinchScroll.calls===0","actual intervening scroll invalidates pinch geometry");
  await t.Run("wheelCalls.length=0;window.pinchPointer=null;sendPinch(.2);document.getElementById('mouse').dispatchEvent(new PointerEvent('pointerdown',{bubbles:true,cancelable:true,pointerType:'mouse',button:0,buttons:1,pointerId:944}));document.getElementById('mouse').dispatchEvent(new PointerEvent('pointerup',{bubbles:true,cancelable:true,pointerType:'mouse',button:0,buttons:0,pointerId:944}));requestAnimationFrame(()=>requestAnimationFrame(()=>pinchPointer={scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length}))");
  await Need("pinchPointer?.scale===2&&pinchPointer.calls===0","new pointer input cancels pending pinch");
  await t.Run("wheelCalls.length=0;window.pinchBlur=null;sendPinch(.2);window.dispatchEvent(new Event('blur'));requestAnimationFrame(()=>requestAnimationFrame(()=>pinchBlur={scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length}))");
  await Need("pinchBlur?.scale===2&&pinchBlur.calls===0","external blur cancels pending pinch");
  await t.Run("wheelCalls.length=0;window.pinchNext=null;sendPinch(.2);requestAnimationFrame(()=>requestAnimationFrame(()=>pinchNext={scale:PDFViewerApplication.pdfViewer.currentScale,calls:wheelCalls.length}))");
  await Need("pinchNext?.scale===2.44&&pinchNext.calls===1","subsequent pinch works after cancellation");
  Log("PINCH NATIVE "+await t.Run("JSON.stringify({pinchBurst,pinchScale,pinchScroll,pinchPointer,pinchBlur,pinchNext})"));
  await t.Run("PDFViewerApplication.updateZoom=wheelOriginal;PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
  await Need("!federDirty(false)","zoom did not change document");
  await Need("window.errors.length===0","no runtime errors");
  Log("WHEEL TOTAL "+pass+" pass 0 fail");
 }
}
#endif
