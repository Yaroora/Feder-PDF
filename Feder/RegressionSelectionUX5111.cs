#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestSelectionUX5111(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="selection-ux-5111.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase)||Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)))!="5E89C5326243647FC1B29820529C542CC5E11830C41CAFD6C8634B742C0F09DB")throw new Exception("Requires fresh generated selection-ux-5111.pdf in isolated TEST cwd");
  async Task Need(string js,string label,int timeout=12000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS SELUX "+label);pass++;return;}await Task.Delay(40);}while(Environment.TickCount64<end);throw new Exception("FAIL SELUX "+label+" "+await t.Run("JSON.stringify({errors:window.errors,mode:PDFViewerApplication.pdfViewer.annotationEditorMode,page:PDFViewerApplication.pdfViewer.currentPageNumber,notice:document.querySelector('#notice')?.textContent,rects:window.sxRects?.()})"));}
  await t.Run("""
   window.sxV=PDFViewerApplication.pdfViewer;window.sxU=()=>sxV._layerProperties.annotationEditorUIManager;
   window.sxEditors=i=>[...sxU().getEditors(i)].filter(e=>!e.deleted&&!e.isEmpty());window.sxChosen=()=>sxEditors(sxV.currentPageNumber-1).filter(e=>e.div?.classList.contains('federChosen'));
   window.sxGeo=e=>JSON.stringify({rect:e.getPDFRect(),draw:e.serializeDraw?.(true)??null});window.sxRects=()=>[0,1].map(i=>sxEditors(i).map(e=>({id:e.id,rect:e.getPDFRect()})));
   window.sxNear=(a,b,eps=.02)=>a.every((n,i)=>Math.abs(n-b[i])<eps);
   localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));sxV.currentPageNumber=1;sxV.currentScaleValue='page-fit';sxV.scrollPageIntoView({pageNumber:1});sxV.update();document.getElementById('mouse').click();
   """);
  await Need("PDFViewerApplication.pagesCount===2&&sxV._getVisiblePages().ids.has(1)&&sxV.getPageView(0).renderingState===3","fresh two-page PDF ready");await Task.Delay(500);
  await t.Run("document.getElementById('shapes').click();document.getElementById('draw_circle').click()");
  await Need("sxV.annotationEditorMode===15&&sxU().getMode()===15&&sxU().getLayer(0)?.federReady?.()!==false&&sxU().getLayer(0)?.div?.isConnected&&!federBusy()","circle tool ready");
  async Task<double[]> Point(double fx,double fy)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=sxV.getPageView(0).div.getBoundingClientRect(),v=sxV.container.getBoundingClientRect();const l=Math.max(r.left+8,v.left+8),u=Math.max(r.top+8,v.top+8),w=Math.min(r.right-8,v.right-8)-l,h=Math.min(r.bottom-8,v.bottom-8)-u;return [l+w*"+fx.ToString(System.Globalization.CultureInfo.InvariantCulture)+",u+h*"+fy.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
  var a=await Point(.28,.28);var b=await Point(.49,.43);
  await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mousePressed",x=a[0],y=a[1],button="left",buttons=1,clickCount=1}));
  for(int i=1;i<=8;i++){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseMoved",x=a[0]+(b[0]-a[0])*i/8,y=a[1]+(b[1]-a[1])*i/8,button="none",buttons=1}));await Task.Delay(14);}
  await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseReleased",x=b[0],y=b[1],button="left",buttons=0,clickCount=1}));
  await Need("sxEditors(0).length===1&&sxEditors(0)[0].editorType==='ink'&&sxU().firstSelectedEditor===sxEditors(0)[0]&&!!document.getElementById('objectBox')","real pointer circle created and selected");
  await t.Run("window.sxOriginal=sxEditors(0)[0];window.sxOriginalGeo=sxGeo(sxOriginal);window.sxOriginalRect=sxOriginal.getPDFRect().slice()");
  // Synthetic DataTransfer exercises the same application clipboard listeners
  // without reading or changing the user's real system clipboard.
  await t.Run("(()=>{const d=new DataTransfer();document.body.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.sxRaw=d.getData('application/x-feder-pdf');return sxRaw})()");
  await Need("JSON.parse(sxRaw).length===1&&JSON.parse(sxRaw)[0].annotationType===15&&!JSON.parse(sxRaw)[0].id&&!JSON.parse(sxRaw)[0].annotationElementId","selected circle copy provides object payload without source identity");
  async Task Paste(){await t.Run("(()=>{const d=new DataTransfer();d.setData('application/x-feder-pdf',sxRaw);document.body.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))})()");}
  await Paste();await Need("!federBusy()&&sxEditors(0).length===2&&sxChosen().length===1&&sxChosen()[0]!==sxOriginal&&sxGeo(sxOriginal)===sxOriginalGeo","first paste creates a new circle and leaves original geometry unchanged");
  await t.Run("window.sxFirst=sxChosen()[0];window.sxFirstRect=sxFirst.getPDFRect().slice()");
  await Paste();await Need("!federBusy()&&sxEditors(0).length===3&&sxChosen().length===1&&sxChosen()[0]!==sxFirst&&sxChosen()[0]!==sxOriginal&&sxGeo(sxOriginal)===sxOriginalGeo","repeated paste creates a third independent editor");
  await t.Run("window.sxSecond=sxChosen()[0];window.sxSecondRect=sxSecond.getPDFRect().slice()");
  await Need("!sxNear(sxSecondRect,sxFirstRect,1)&&!sxNear(sxSecondRect,sxOriginalRect,1)&&Math.abs((sxSecondRect[2]-sxSecondRect[0])-(sxOriginalRect[2]-sxOriginalRect[0]))<.1&&Math.abs((sxSecondRect[3]-sxSecondRect[1])-(sxOriginalRect[3]-sxOriginalRect[1]))<.1","pastes visibly cascade; circle dimensions preserved");
  async Task Key(string key,string code,int vk,int modifiers=0){foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers}));}
  await Key("ArrowRight","ArrowRight",39);await Need("!sxNear(sxSecond.getPDFRect(),sxSecondRect)&&sxChosen()[0]===sxSecond","right arrow moves same selected copy");
  await Key("ArrowDown","ArrowDown",40);await Key("ArrowLeft","ArrowLeft",37);await Key("ArrowUp","ArrowUp",38);
  await Need("sxNear(sxSecond.getPDFRect(),sxSecondRect,.08)&&sxGeo(sxOriginal)===sxOriginalGeo","four arrow directions return copy geometry without modifying original");
  await t.Run("window.sxBeforeCut=sxGeo(sxSecond);(()=>{const d=new DataTransfer();document.body.dispatchEvent(new ClipboardEvent('cut',{clipboardData:d,bubbles:true,cancelable:true}));window.sxCutRaw=d.getData('application/x-feder-pdf')})()");
  await Need("JSON.parse(sxCutRaw).length===1&&sxEditors(0).length===2&&!sxEditors(0).includes(sxSecond)&&sxGeo(sxOriginal)===sxOriginalGeo","cut removes only selected copy and provides payload");
  await Key("z","KeyZ",90,2);await Need("sxEditors(0).length===3&&sxEditors(0).includes(sxSecond)&&sxGeo(sxSecond)===sxBeforeCut","one Ctrl+Z restores exact same cut editor/geometry");
  await Key("y","KeyY",89,2);await Need("sxEditors(0).length===2&&!sxEditors(0).includes(sxSecond)","one Ctrl+Y redoes cut");
  await Key("z","KeyZ",90,2);await Need("sxEditors(0).length===3&&sxEditors(0).includes(sxSecond)","one Ctrl+Z restores copy again");
  await t.Run("document.getElementById('mouse').click();sxV.currentScaleValue='page-fit';sxV.currentPageNumber=2;sxV.scrollPageIntoView({pageNumber:2});sxV.update()");
  await Need("sxV.currentPageNumber===2&&sxV._getVisiblePages().ids.has(2)&&sxV.getPageView(1).renderingState===3","smaller destination page visible");
  await Paste();await Need("!federBusy()&&sxEditors(1).length===1&&sxChosen().length===1&&sxChosen()[0].pageIndex===1&&sxEditors(0).length===3","cross-page paste targets page two and retains page-one originals");
  await Need("(()=>{const r=sxChosen()[0].getPDFRect(),v=sxV.getPageView(1).pdfPage.view;return r[0]>=v[0]-.1&&r[1]>=v[1]-.1&&r[2]<=v[2]+.1&&r[3]<=v[3]+.1})()","cross-page pasted rectangle within destination bounds");
  await t.Run("window.sxExpected=[0,1].map(i=>sxEditors(i).map(e=>{const d=e.serialize(true);return {rect:Array.from(d.rect),color:Array.from(d.color),thickness:d.thickness}}))");
  await Need("sxExpected[0].length===3&&sxExpected[1].length===1&&sxExpected.flat().every(d=>d.rect.length===4&&d.rect.every(Number.isFinite)&&d.color.length===3&&Number.isFinite(d.thickness))","capture exact pre-save circle geometry and style");
  await t.Run("document.getElementById('mouse').click()");await Need("sxV.annotationEditorMode===0&&sxU().getMode()===0","mouse ready before save");
  await t.Run("document.getElementById('write').click()");await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save of four independent circles",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));await t.Run("window.sxOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==sxOld&&PDFViewerApplication.pagesCount===2&&document.querySelector('.page .annotationLayer')","native PDF reopened from actual written bytes",20000);
  await t.Run("window.sxSaved=null;void(async()=>{const result=[];for(const n of [1,2]){const a=await(await PDFViewerApplication.pdfDocument.getPage(n)).getAnnotations();result.push(a.filter(x=>x.subtype==='Ink').map(x=>({id:x.id,rect:x.rect,ink:x.inkLists,color:Array.from(x.color??[]),thickness:x.borderStyle?.width})));}window.sxSaved=result;})()");
  await Need("sxSaved?.[0]?.length===3&&sxSaved[1]?.length===1&&new Set(sxSaved.flat().map(a=>a.id)).size===4","saved PDF has exactly three circles on page one and one unique circle on page two");
  await Need("sxExpected.every((page,i)=>{const rest=sxSaved[i].slice();return page.every(a=>{const j=rest.findIndex(b=>sxNear(a.rect,b.rect,.15)&&sxNear(a.color,b.color,1)&&Math.abs(a.thickness-b.thickness)<.15&&b.ink?.length>0);if(j<0)return false;rest.splice(j,1);return true})})","all saved circle rectangles, colors, thicknesses and nonempty paths match pre-save geometry/style");
  await Need("window.errors.length===0","no runtime errors");Log("SELUX TOTAL "+pass+" pass 0 fail");
 }
}
#endif
