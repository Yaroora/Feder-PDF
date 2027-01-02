#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestTextDragFocus5111(){
  var t=active!;int pass=0;
  async Task Need(string js,string label,int timeout=7000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS TEXT DRAG FOCUS "+label);pass++;return;}await Task.Delay(60);}while(Environment.TickCount64<end);throw new Exception("FAIL TEXT DRAG FOCUS "+label+"; "+await t.Run("JSON.stringify({busy:federBusy(),ref:window.dragEd&&[dragEd.x,dragEd.y,dragEd.federWidth],errors:window.errors})"));}
  await t.Run("localStorage.federAuto='off';PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");await Task.Delay(650);
  var coords=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector('.page').getBoundingClientRect();return [r.left+r.width*.25,r.top+r.height*.3]})()"))!;
  for(int clicks=1;clicks<=2;clicks++)foreach(var p in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=p,x=coords[0],y=coords[1],button="left",buttons=p=="mousePressed"?1:0,modifiers=2,clickCount=clicks}));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","test text opened");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Text frame geometry"}));
  await t.Run("window.dragEd=document.activeElement.closest('.freeTextEditor').federEditor;window.dragUi=PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager;window.dragInitial=[dragEd.x,dragEd.y,dragEd.federWidth||0];window.dragStart=(sel,id)=>{const grip=dragEd.div.querySelector(sel),r=grip.getBoundingClientRect();window.dragGrip=grip;window.dragPoint=[r.left+r.width/2,r.top+r.height/2];grip.dispatchEvent(new PointerEvent('pointerdown',{pointerId:id,pointerType:'mouse',button:0,buttons:1,bubbles:true,cancelable:true,clientX:dragPoint[0],clientY:dragPoint[1]}))};window.dragEvent=(type,id,dx,dy,buttons=1)=>dragGrip.dispatchEvent(new PointerEvent(type,{pointerId:id,pointerType:'mouse',buttons,button:type==='pointerup'?0:-1,bubbles:true,cancelable:true,clientX:dragPoint[0]+dx,clientY:dragPoint[1]+dy}));window.dragReset=()=>window.dispatchEvent(new FocusEvent('blur'))");
  await t.Run("dragStart('.federTextWidth',71);dragEvent('pointermove',71,-32,0)");await Need("federBusy()&&dragEd.federWidth!==dragInitial[2]","width preview changes and save busy gate set");
  await t.Run("window.widthAfter=dragEd.federWidth;dragReset();dragEvent('lostpointercapture',71,0,0,0)");await Need("!federBusy()&&dragEd.federWidth===widthAfter","blur settles width, duplicate capture loss harmless");
  await t.Run("dragUi.undo()");await Need("dragEd.federWidth===dragInitial[2]","one undo restores starting width");
  await t.Run("dragUi.redo()");await Need("dragEd.federWidth===widthAfter","redo restores settled width");
  await t.Run("dragStart('.federTextWidth',72);dragEvent('pointermove',72,25,0);dragEvent('pointercancel',72,25,0,0)");await Need("!federBusy()&&dragEd.federWidth===widthAfter","explicit cancel rolls width back without stale busy");
  await t.Run("dragEd.enterInEditMode();dragStart('.federTextEdge[data-side=top]',73);dragEvent('pointermove',73,30,18)");await Need("federBusy()&&(dragEd.x!==dragInitial[0]||dragEd.y!==dragInitial[1])","text move preview changes");
  await t.Run("window.moveAfter=[dragEd.x,dragEd.y];dragEvent('lostpointercapture',73,0,0,0);dragReset()");await Need("!federBusy()&&Math.abs(dragEd.x-moveAfter[0])<.0001&&Math.abs(dragEd.y-moveAfter[1])<.0001","capture loss settles move and clears busy");
  await t.Run("dragUi.undo()");await Need("Math.abs(dragEd.x-dragInitial[0])<.0001&&Math.abs(dragEd.y-dragInitial[1])<.0001","one undo restores text position");
  await t.Run("dragUi.redo()");await Need("Math.abs(dragEd.x-moveAfter[0])<.0001&&Math.abs(dragEd.y-moveAfter[1])<.0001","redo restores settled position");
  await t.Run("dragEd.enterInEditMode();dragStart('.federTextEdge[data-side=top]',74);dragEvent('pointermove',74,-20,20);dragEvent('pointercancel',74,-20,20,0)");await Need("!federBusy()&&Math.abs(dragEd.x-moveAfter[0])<.0001&&Math.abs(dragEd.y-moveAfter[1])<.0001","explicit cancellation restores latest valid text position");
  Log("TEXT DRAG FOCUS TOTAL "+pass+" pass; simulated WebView interruption events, not native OS/physical pointer test");
 }
}
#endif