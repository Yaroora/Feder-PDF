#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestGestureSettlement5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="gesture-settlement-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic gesture-settlement-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS GESTURE "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);
   throw new Exception("FAIL GESTURE "+label+" "+await t.Run("JSON.stringify({mode:giV.annotationEditorMode,busy:federBusy(),capture:window.giCaptures,captureIds:window.giIds&&[...giIds].map(id=>[id,giViewer.hasPointerCapture(id)]),actualContainer:window.giViewer===giV.container,exactOriginal:window.giShape&&giGeo(giShape)===window.giOriginal,exactAfter:window.giShape&&giGeo(giShape)===window.giAfter,preview:document.getElementById('objectBox')?.style.translate,notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  async Task Mouse(string type,double[] p,int buttons=0){
   await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=p[0],y=p[1],button=type=="mouseMoved"?"none":"left",buttons,clickCount=1}));
  }
  async Task Key(string key,string code,int vk,int modifiers=0){
   foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers}));
  }
  async Task<double[]> P(double x,double y)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=giV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
  async Task ShapeMode(string kind){
   await t.Run("document.getElementById('mouse').click()");await Need("giV.annotationEditorMode===0&&giU().getMode()===0","Mouse settled");
   await t.Run("document.getElementById('shapes').click();document.getElementById('draw_"+kind+"').click()");
   await Need("giV.annotationEditorMode===15&&giU().getMode()===15&&giU().getLayer(0)?.federReady()&&document.body.classList.contains('drawingShapes')","shape "+kind+" ready");
  }
  await t.Run("window.giV=PDFViewerApplication.pdfViewer;window.giU=()=>giV._layerProperties.annotationEditorUIManager;window.giInk=()=>[...giU().getEditors(0)].filter(e=>e.editorType==='ink'&&!e.deleted&&!e.isEmpty());window.giGeo=e=>JSON.stringify(e.serializeDraw(true));window.giCaptures=[];window.giViewer=document.getElementById('viewerContainer');window.giIds=new Set();window.giOwn=()=>[...giIds].find(id=>giViewer.hasPointerCapture(id))??null;window.giAttempt=()=>giCaptures.findLast(e=>e.kind==='native-set'&&e.owned&&e.target===giViewer.id)?.id??null;window.giNativeSet=Element.prototype.setPointerCapture;Element.prototype.setPointerCapture=function(id){const result=giNativeSet.call(this,id);giIds.add(id);giCaptures.push({kind:'native-set',id,target:this.id||this.className?.baseVal||this.className,owned:this.hasPointerCapture(id)});return result};window.giCaptureAbort=new AbortController();for(const k of ['gotpointercapture','lostpointercapture'])window.addEventListener(k,e=>{giIds.add(e.pointerId);giCaptures.push({kind:k,id:e.pointerId,trusted:e.isTrusted,buttons:e.buttons,target:e.target?.id||e.target?.className?.baseVal||e.target?.className,owned:giViewer.hasPointerCapture(e.pointerId)})},{capture:true,signal:giCaptureAbort.signal});localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));giV.currentScaleValue='page-fit';giV.currentPageNumber=1;giV.update()");
  await Need("giV.currentPageNumber===1&&giV.getPageView(0).renderingState===3","synthetic PDF ready");
  await ShapeMode("circle");
  var a=await P(.18,.18);var b=await P(.46,.43);
  await Mouse("mousePressed",a,1);await Mouse("mouseMoved",b,1);await Mouse("mouseReleased",b);
  await Need("giInk().length===1&&!!document.getElementById('objectBox')&&!federBusy()","actual circle created and selected");
  await t.Run("window.giShape=giInk()[0];window.giOriginal=giGeo(giShape);giCaptures.length=0");
  var p=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.getElementById('objectBox').getBoundingClientRect();return [(r.left+r.right)/2,(r.top+r.bottom)/2]})()"))!;
  var q=new[]{p[0]+30,p[1]+17};
  await Mouse("mousePressed",p,1);await Mouse("mouseMoved",q,1);
  await Need("federBusy()&&giGeo(giShape)===giOriginal&&giAttempt()!==null&&!!document.getElementById('objectBox').style.translate","actual shape drag is preview-only and browser capture was acquired on pointerdown");
  await t.Run("window.giPointer=giAttempt()");
  bool hadCapture=await t.Run("giViewer.hasPointerCapture(giPointer)")=="true";
  if(hadCapture){
   await t.Run("giViewer.releasePointerCapture(giPointer);if(giViewer.hasPointerCapture(giPointer))throw Error('Native release did not clear ownership')");
   await Mouse("mouseMoved",new[]{q[0]+1,q[1]+1},1);
  }
  // Windows CI CDP may silently remove real capture between pointer events:
  // native-set owned=true, then hasPointerCapture=false without got/lost.
  // If the actual boundary was not delivered, replay exactly that boundary
  // on the real pending gesture; never label the replay physical.
  if(await t.Run("federBusy()&&!giViewer.hasPointerCapture(giPointer)&&!giCaptures.some(e=>e.kind==='lostpointercapture'&&e.trusted&&e.id===giPointer)")=="true"){
   Log("GESTURE CDP LIMITATION: capture acquired but native lost event not delivered; replaying DOM loss boundary (physical capture-loss unverified) "+await t.Run("JSON.stringify(giCaptures)"));
   await t.Run("giViewer.dispatchEvent(new PointerEvent('lostpointercapture',{pointerId:giPointer,pointerType:'mouse',buttons:1,bubbles:true}))");
  }else Log("GESTURE NATIVE CAPTURE "+await t.Run("JSON.stringify(giCaptures)"));
  await Need("!giViewer.hasPointerCapture(giPointer)&&!federBusy()&&giGeo(giShape)!==giOriginal","capture-loss boundary settles the real held preview with shape identity unchanged");
  await t.Run("window.giAfter=giGeo(giShape)");await Mouse("mouseReleased",q);
  await Need("giGeo(giShape)===giAfter&&!federBusy()","later physical release cannot apply an additional movement");
  await t.Run("giU().undo()");await Need("giGeo(giShape)===giOriginal","one Undo restores exact original paths after interrupted move");
  await t.Run("giU().redo()");await Need("giGeo(giShape)===giAfter","one Redo restores exact settled paths");
  // Independent actual native perceived release: no synthetic pointercancel
  // or pointerup; the trusted CDP hover with buttons=0 must settle once.
  p=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.getElementById('objectBox').getBoundingClientRect();return [(r.left+r.right)/2,(r.top+r.bottom)/2]})()"))!;q=new[]{p[0]+19,p[1]+13};
  await t.Run("giCaptures.length=0");await Mouse("mousePressed",p,1);await Mouse("mouseMoved",q,1);
  await Need("federBusy()&&giGeo(giShape)===giAfter&&!!document.getElementById('objectBox').style.translate","another actual held shape drag leaves geometry as preview");
  await Mouse("mouseMoved",new[]{q[0]+1,q[1]+1},0);
  await Need("!federBusy()&&giGeo(giShape)!==giAfter","actual observed mouse hover with no buttons settles last preview");
  await t.Run("window.giHoverAfter=giGeo(giShape)");await Mouse("mouseReleased",q);
  await Need("giGeo(giShape)===giHoverAfter&&!federBusy()","late actual pointerup after hover cannot duplicate movement");
  await t.Run("giU().undo()");await Need("giGeo(giShape)===giAfter","one Undo restores exact previous geometry after native hover settlement");
  // A real preview with explicit pointercancel must roll back, not settle.
  p=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.getElementById('objectBox').getBoundingClientRect();return [(r.left+r.right)/2,(r.top+r.bottom)/2]})()"))!;q=new[]{p[0]+18,p[1]+12};
  await t.Run("giCaptures.length=0");await Mouse("mousePressed",p,1);await Mouse("mouseMoved",q,1);
  await Need("federBusy()&&giGeo(giShape)===giAfter&&giAttempt()!==null","second real drag preview ready for explicit cancellation");
  await t.Run("giViewer.dispatchEvent(new PointerEvent('pointercancel',{pointerId:giAttempt(),pointerType:'mouse',buttons:0,bubbles:true,cancelable:true}))");
  await Mouse("mouseReleased",q);
  await Need("!federBusy()&&giGeo(giShape)===giAfter","explicit pointercancel rolls preview back, not commit");
  // Hold actual layer readiness during shape creation; style can legitimately
  // be changed before async commit resumes.
  await ShapeMode("square");
  await t.Run("document.getElementById('shapeWeight').value='2';document.getElementById('shapeWeight').dispatchEvent(new Event('change'));window.giLayer=giU().getLayer(0);window.giReady=giLayer.federReady;giLayer.federReady=()=>false");
  try{
   a=await P(.23,.55);b=await P(.48,.75);
   await Mouse("mousePressed",a,1);await Mouse("mouseMoved",b,1);await Mouse("mouseReleased",b);
   await Need("federBusy()&&giInk().length===1&&!document.querySelector('.shapePreview')","completed real rectangle waits for held layer readiness");
   await t.Run("document.getElementById('shapeWeight').value='8';document.getElementById('shapeWeight').dispatchEvent(new Event('change'));giLayer.federReady=giReady");
   await Need("!federBusy()&&giInk().length===2&&giInk().find(e=>e!==giShape)?.serialize(true).thickness===2","completed async rectangle keeps original 2pt width despite newer 8pt setting");
  }finally{await t.Run("giLayer.federReady=giReady");}
  await t.Run("document.getElementById('mouse').click()");await Need("giV.annotationEditorMode===0&&giU().getMode()===0","Mouse settled before modal");
  // Spy existing open/write handlers and viewer Save entry in the disposable
  // renderer, never allow a real chooser/save prompt from this shortcut test.
  await t.Run("window.giShortcuts=[];window.giOpen=document.getElementById('open').onclick;window.giWrite=document.getElementById('write').onclick;window.giSave=window.federSave;document.getElementById('open').onclick=()=>giShortcuts.push('open');document.getElementById('write').onclick=()=>giShortcuts.push('write');window.federSave=()=>giShortcuts.push('viewerSave');window.print()");
  try{
   await Need("document.getElementById('printDesk').open","actual print-preview modal opened");
   await Key("s","KeyS",83,2);await Key("o","KeyO",79,2);await Task.Delay(120);
   await Need("giShortcuts.length===0&&document.getElementById('printDesk').open","actual Ctrl+S/O cannot operate behind print dialog");
   await Key("Escape","Escape",27);
   await Need("!document.getElementById('printDesk').open","actual Escape still closes print dialog");
   await Key("s","KeyS",83,2);await Key("o","KeyO",79,2);
   await Need("giShortcuts.includes('write')&&giShortcuts.includes('open')","ordinary file shortcuts remain active outside modal");
  }finally{await t.Run("document.getElementById('printDesk')?.close();document.getElementById('open').onclick=giOpen;document.getElementById('write').onclick=giWrite;window.federSave=giSave;Element.prototype.setPointerCapture=giNativeSet;giCaptureAbort.abort()");}
  await Need("window.errors.length===0","no runtime errors");
  Log("GESTURE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
