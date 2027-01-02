#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestUnicodeNfd5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="unicode-nfd-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic unicode-nfd-5112.pdf");
  async Task Need(string js,string label,int timeout=10000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS UNICODENFD "+label);pass++;return;}await Task.Delay(50);}while(Environment.TickCount64<end);
   throw new Exception("FAIL UNICODENFD "+label+" "+await t.Run("JSON.stringify({mode:unV.annotationEditorMode,active:document.activeElement?.className,text:window.unBox?.innerText,runs:window.unBox&&readRuns(unBox),expected:window.unExpected,meta:window.unMeta,pixels:window.unPixels,notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  async Task MouseMode(){
   await t.Run("document.getElementById('mouse').click()");
   await Need("unV.annotationEditorMode===0&&unU().getMode()===0","Mouse mode settles");
  }
  async Task NewAt(double x,double y){
   await MouseMode();var before=int.Parse(await t.Run("[...unU().getEditors(0)].filter(e=>e.editorType==='freetext'&&!e.deleted).length"));
   await t.Run("document.getElementById('textTool').click()");
   await Need("unV.annotationEditorMode===3&&unU().getMode()===3&&unU().getLayer(0)?.federTextReady()","Text mode ready");
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=unV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
   await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')&&[...unU().getEditors(0)].filter(e=>e.editorType==='freetext'&&!e.deleted).length==="+(before+1),"actual pointer creates exactly one text field");
   await t.Run("window.unBox=document.activeElement;window.unEditor=unBox.closest('.freeTextEditor').federEditor");
  }
  async Task Type(string text)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
  async Task Keep(string text,string styleCondition){
   await Need("unBox.innerText==="+JsonSerializer.Serialize(text)+"&&unEditor.isInEditMode()&&("+styleCondition+")","exact original code units and expected live style");
   await t.Run("unExpected.push({text:unBox.innerText,style:readRuns(unBox)})");
  }
  await t.Run("window.unV=PDFViewerApplication.pdfViewer;window.unU=()=>unV._layerProperties.annotationEditorUIManager;window.unExpected=[];localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));unV.pagesRotation=0;unV.currentScaleValue='page-fit';unV.currentPageNumber=1;unV.update()");
  await Need("unV.currentPageNumber===1&&unV.getPageView(0).renderingState===3","synthetic blank PDF ready");await Task.Delay(300);
  // CDP real text insertion simulates a composed Unicode input without
  // normalizing it; the expected string is the original decomposed sequence.
  await NewAt(.18,.18);await Type("Cafe\u0301 A\u0308");
  await Keep("Cafe\u0301 A\u0308","readRuns(unBox).every(r=>!(r[1]&0x6000000f))");
  await NewAt(.18,.38);
  // Real editor's rich HTML clipboard path with exact adjacent base+mark in
  // each uniformly styled run. No OS clipboard or user data is touched.
  const string rich="<div data-feder-rich-clipboard='1'><div><b>e\u0301</b> <sub>A\u0308</sub></div><div><i>o\u0308</i></div></div>";
  await t.Run("(()=>{const d=new DataTransfer();d.setData('text/plain','e\\u0301 A\\u0308\\no\\u0308');d.setData('text/html',"+JsonSerializer.Serialize(rich)+");unBox.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))})()");
  await Keep("e\u0301 A\u0308\no\u0308","(()=>{let r=readRuns(unBox),a=[];for(const [end,flags] of r)while(a.length<end)a.push(flags);return (a[0]&1)&&(a[1]&1)&&(a[3]&0x40000000)&&(a[4]&0x40000000)&&(a[5]&2)&&(a[6]&2)})()");
  await MouseMode();await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed with decomposed text",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.unOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==unOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.page .annotationLayer')","actual saved bytes reopened",20000);
  await t.Run("window.unV=PDFViewerApplication.pdfViewer;window.unMeta=null;void(async()=>{const p=await PDFViewerApplication.pdfDocument.getPage(1),a=await p.getAnnotations();window.unMeta=a.filter(x=>x.subtype==='FreeText').map(x=>({text:x.contentsObj?.str,style:x.federStyle||[],rect:x.rect}))})()");
  await Need("unMeta?.length===2&&unExpected.every(e=>unMeta.some(a=>a.text===e.text&&JSON.stringify(a.style)===JSON.stringify(e.style)))","native PDF metadata retains original decomposed text and exact styles");
  // Render the actual saved PDF appearance stream into a detached canvas.
  // The fixture page is blank, so non-white pixels inside every annotation
  // rectangle prove visible PDF appearance (not an editable DOM overlay).
  await t.Run("window.unPixels=null;void(async()=>{const p=await PDFViewerApplication.pdfDocument.getPage(1),viewport=p.getViewport({scale:1.5,rotation:0}),c=document.createElement('canvas');c.width=Math.ceil(viewport.width);c.height=Math.ceil(viewport.height);const ctx=c.getContext('2d',{willReadFrequently:true});await p.render({canvasContext:ctx,canvas:c,viewport,intent:'print',annotationMode:1}).promise;window.unPixels=unMeta.map(a=>{const r=viewport.convertToViewportRectangle(a.rect),x=Math.max(0,Math.floor(Math.min(r[0],r[2]))),y=Math.max(0,Math.floor(Math.min(r[1],r[3]))),w=Math.min(c.width-x,Math.ceil(Math.abs(r[2]-r[0]))),h=Math.min(c.height-y,Math.ceil(Math.abs(r[3]-r[1])));if(w<=0||h<=0)return 0;const d=ctx.getImageData(x,y,w,h).data;let n=0;for(let i=0;i<d.length;i+=4)if(d[i+3]>0&&Math.min(d[i],d[i+1],d[i+2])<220)n++;return n})})().catch(e=>{window.unPixels={error:String(e)}})");
  await Need("Array.isArray(unPixels)&&unPixels.length===2&&unPixels.every(n=>n>10)","actual PDF appearance renders visible nonblank glyphs for each field",20000);
  await Need("window.errors.length===0","no runtime errors");
  Log("UNICODENFD TOTAL "+pass+" pass 0 fail");
 }
}
#endif
