#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestZoomDraft5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="zoom-annotation-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic zoom-annotation-5112.pdf in run cwd");
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS DRAFT "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL DRAFT "+label+" "+await t.Run("JSON.stringify({state:window.zdState?.(),events:window.zdEvents,errors:window.errors})"));}
  await t.Run("window.zdV=PDFViewerApplication.pdfViewer;window.zdU=()=>zdV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();zdV.pagesRotation=0;zdV.currentScaleValue='page-fit';zdV.currentPageNumber=2;zdV.scrollPageIntoView({pageNumber:2});zdV.update()");
  await Need("zdV.currentPageNumber===2&&zdV.getPageView(1).renderingState===3&&zdV._getVisiblePages().ids.has(2)","intrinsic rotated page ready");await Task.Delay(600);
  await t.Run("document.getElementById('textTool').click()");await Need("zdV.annotationEditorMode===3&&zdU().getLayer(1)?.federTextReady()","text tool ready");
  var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=zdV.getPageView(1).div.getBoundingClientRect();return [r.left+r.width*.23,r.top+r.height*.47]})()"))!;
  for(int i=0;i<2;i++){foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));await Task.Delay(160);if(await t.Run("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')")=="true")break;}
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real text focus");await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Draft survives rapid zoom"}));
  await Need("document.activeElement.innerText==='Draft survives rapid zoom'","real draft content");
  await t.Run("""
    window.zdDraft=document.activeElement.closest('.freeTextEditor').federEditor;window.zdEvents=[];
    window.zdState=()=>({id:zdDraft.id,editing:zdDraft.isInEditMode(),connected:!!zdDraft.div?.isConnected,empty:zdDraft.isEmpty(),text:zdDraft.editorDiv?.innerText,active:document.activeElement?.className,activeInside:zdDraft.div?.contains(document.activeElement),scale:zdV.currentScale,page:zdV.currentPageNumber,editors:[...zdU().getEditors(1)].map(e=>({id:e.id,editing:e.isInEditMode?.(),connected:e.div?.isConnected,empty:e.isEmpty(),text:e.editorDiv?.innerText}))});
    window.zdRecord=(name)=>zdEvents.push({name,state:zdState()});
    window.zdListeners=[];
    for(const kind of ['focusout','focusin','keydown','keyup']){const fn=e=>zdRecord(kind+':'+(e.key||e.target?.className));window.addEventListener(kind,fn,true);zdListeners.push(()=>window.removeEventListener(kind,fn,true));}
    for(const kind of ['scalechanging','pagerendered']){const fn=e=>zdRecord(kind+':'+(e.scale||e.pageNumber));PDFViewerApplication.eventBus.on(kind,fn);zdListeners.push(()=>PDFViewerApplication.eventBus.off(kind,fn));}
    zdRecord('before');
    """);
  var origin=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=zdV.getPageView(1).div.getBoundingClientRect();return [r.left+r.width*.5,r.top+r.height*.5]})()"))!;
  await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=2}));
  try{for(int i=0;i<16;i+=2){var dy=i%4==0?-120:120;var tasks=Enumerable.Range(0,2).Select(_=>t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x=origin[0],y=origin[1],deltaX=0,deltaY=dy,modifiers=2}))).ToArray();await Task.WhenAll(tasks);await Task.Delay(12);}}
  finally{await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key="Control",code="ControlLeft",windowsVirtualKeyCode=17,modifiers=0}));}
  await Task.Delay(950);await t.Run("zdRecord('after')");
  Log("DRAFT TRACE "+await t.Run("JSON.stringify(zdEvents)"));Log("DRAFT FINAL "+await t.Run("JSON.stringify(zdState())"));await t.Run("zdListeners.forEach(f=>f());zdListeners.length=0");
  await Need("zdEvents.some(x=>x.name.startsWith('scalechanging:'))","actual zoom occurred");
  // Open-state is compared baseline vs candidate, but text loss is always fatal.
  await Need("[...zdU().getEditors(1)].some(e=>!e.deleted&&!e.isEmpty()&&(e.editorDiv?.innerText==='Draft survives rapid zoom'||e.serialize(true)?.value==='Draft survives rapid zoom'))","draft content exists after zoom, even if baseline commits edit");
  await t.Run("document.getElementById('mouse').click();document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","actual native save");
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));await t.Run("window.zdOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==zdOld&&PDFViewerApplication.pagesCount===2&&document.querySelector('.page .annotationLayer')","native bytes reopened",20000);
  await t.Run("window.zdSaved=null;void(async()=>zdSaved=(await(await PDFViewerApplication.pdfDocument.getPage(2)).getAnnotations()).filter(a=>a.subtype==='FreeText').map(a=>a.contentsObj?.str))()");
  await Need("zdSaved?.includes('Draft survives rapid zoom')&&zdSaved.includes('Imported annotation page 2')","draft and original imported text both persisted");
  await Need("window.errors.length===0","runtime error-free");Log("DRAFT TOTAL "+pass+" pass 0 fail; compare final editing state in trace");
 }
}
#endif
