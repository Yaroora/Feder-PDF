#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestMixedStampPaste5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="mixed-stamp-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic mixed-stamp-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS MIXEDSTAMP "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);
   throw new Exception("FAIL MIXEDSTAMP "+label+" "+await t.Run("JSON.stringify({mode:miV.annotationEditorMode,busy:federBusy(),all:miAll().map(e=>({id:e.id,type:e.editorType,attached:e.isAttachedToDOM,rect:e.getPDFRect(),pixel:miPixel(e)})),chosen:miChosen().map(e=>e.id),notice:document.querySelector('#notice')?.textContent,decode:window.miEntered,prepared:window.miPrepared,releases:window.miReleases,chooser:window.miChooser,clipboardTrace:window.miClipboardTrace,meta:window.miMeta,errors:window.errors})"));
  }
  async Task Mouse(string type,double[] xy,string button="left",int buttons=0)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button=type=="mouseMoved"?"none":button,buttons,clickCount=1}));
  async Task Click(double[] xy){await Mouse("mousePressed",xy,"left",1);await Mouse("mouseReleased",xy);}
  async Task Drag(double[] a,double[] b,string button){int mask=button=="right"?2:1;await Mouse("mousePressed",a,button,mask);for(int i=1;i<=8;i++){await Mouse("mouseMoved",new[]{a[0]+(b[0]-a[0])*i/8,a[1]+(b[1]-a[1])*i/8},button,mask);await Task.Delay(12);}await Mouse("mouseReleased",b,button);}
  async Task Key(string key,int vk){foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code="Key"+key.ToUpperInvariant(),windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers=2}));}
  async Task<double[]> P(double x,double y)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=miV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
  async Task MouseMode(){await t.Run("document.getElementById('mouse').click()");await Need("miV.annotationEditorMode===0&&miU().getMode()===0","Mouse mode settled");}
  await t.Run("""
    window.miV=PDFViewerApplication.pdfViewer;window.miU=()=>miV._layerProperties.annotationEditorUIManager;window.miAll=()=>[...miU().getEditors(0)].filter(e=>!e.deleted&&!e.isEmpty());window.miChosen=()=>miAll().filter(e=>e.div?.classList.contains('federChosen'));window.miPixel=e=>{const c=e?.editorType==='stamp'?e.div?.querySelector('canvas'):null;if(!c?.width||!c.height)return null;return Array.from(c.getContext('2d').getImageData(c.width>>1,c.height>>1,1,1).data)};window.miRed=p=>p?.[0]>200&&p[1]<60&&p[2]<60;window.miGeo=e=>JSON.stringify({id:e.id,rect:e.getPDFRect(),draw:e.serializeDraw?.(true)??null});window.miPaste=data=>{const d=new DataTransfer();d.setData('application/x-feder-pdf',JSON.stringify(data));document.body.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))};window.miChooser=0;window.miInputClick=HTMLInputElement.prototype.click;HTMLInputElement.prototype.click=function(...args){if(this.type==='file'){miChooser++;return}return miInputClick.apply(this,args)};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));miV.currentScaleValue='page-fit';miV.currentPageNumber=1;miV.update()
    """);
  await Need("miV.currentPageNumber===1&&miV.getPageView(0).renderingState===3&&miU().getLayer(0)?.federReady()","synthetic PDF and editable layer ready");await Task.Delay(250);
  await t.Run("document.getElementById('textTool').click()");
  await Need("miV.annotationEditorMode===3&&miU().getLayer(0)?.federTextReady()","Text mode ready");
  await Click(await P(.19,.18));await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual pointer creates original FreeText");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Mixed text H₂O"}));
  await MouseMode();
  // Real synthetic PNG File is decoded through the same Stamp path as a pasted image.
  await t.Run("window.miOriginalFile=null;(()=>{const c=document.createElement('canvas');c.width=96;c.height=64;const ctx=c.getContext('2d');ctx.fillStyle='#ed2020';ctx.fillRect(0,0,c.width,c.height);c.toBlob(b=>{miOriginalFile=new File([b],'mixed-red.png',{type:'image/png',lastModified:1});void miU().getLayer(0).pasteEditor({mode:13},{bitmapFile:miOriginalFile})},'image/png')})()");
  await Need("miAll().length===2&&miRed(miPixel(miAll().find(e=>e.editorType==='stamp')))&&!federBusy()","actual original Stamp ready with known red pixel");
  await MouseMode();
  await t.Run("document.getElementById('shapes').click();document.getElementById('draw_circle').click()");
  await Need("miV.annotationEditorMode===15&&miU().getLayer(0)?.federReady()&&document.body.classList.contains('drawingShapes')","shape tool ready");
  await Drag(await P(.62,.66),await P(.82,.79),"left");
  await Need("miAll().length===3&&!federBusy()&&!!document.getElementById('objectBox')","actual original Ink circle committed");
  await MouseMode();await t.Run("document.getElementById('pen').click()");
  await Need("miV.annotationEditorMode===15&&miU().getMode()===15&&miU().getLayer(0)?.federReady()&&miAll().every(e=>e.div?.isConnected&&e.div.getBoundingClientRect().width>0)","all three actual object types ready for mixed right-drag");
  await Task.Delay(200);
  var r=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const p=miV.getPageView(0).div,pr=p.getBoundingClientRect(),v=miV.container.getBoundingClientRect(),rs=miAll().map(e=>e.div.getBoundingClientRect()),l=Math.min(...rs.map(r=>r.left)),t=Math.min(...rs.map(r=>r.top)),rr=Math.max(...rs.map(r=>r.right)),b=Math.max(...rs.map(r=>r.bottom));for(const pad of [12,20,28,40]){const x=Math.max(pr.left+2,v.left+2,l-pad),y=Math.max(pr.top+2,v.top+2,t-pad),x2=Math.min(pr.right-2,v.right-2,rr+pad),y2=Math.min(pr.bottom-2,v.bottom-2,b+pad),hit=document.elementFromPoint(x,y);if(x<l-2&&y<t-2&&x2>rr+2&&y2>b+2&&hit?.closest('.page')===p&&!hit.closest('.freeTextEditor,.inkEditor,.stampEditor,#multiBox'))return[x,y,x2,y2]}throw Error('No blank mixed selection origin')})()"))!;
  await Drag(new[]{r[0],r[1]},new[]{r[2],r[3]},"right");
  await Need("miChosen().length===3&&new Set(miChosen().map(e=>e.editorType)).size===3","actual mixed right-drag selects text, Ink and Stamp");
  await t.Run("window.miOriginal=miChosen().slice();window.miOriginalGeo=miOriginal.map(miGeo);window.miUndo=miU().federCan(false);window.miRedo=miU().federCan(true);window.miDirty=federDirty(false);(()=>{const d=new DataTransfer();document.body.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.miCopy=JSON.parse(d.getData('application/x-feder-pdf'));miCopy.sort((a,b)=>Number(a.annotationType===13)-Number(b.annotationType===13))})()");
  await Need("miCopy.length===3&&miCopy.every(a=>!a.id&&!a.annotationElementId)&&miCopy.some(a=>a.annotationType===13&&a.bitmapUrl.startsWith('data:image/'))","actual mixed copy payload has local image bytes and no source identity");
  // Corrupt only the final stamp, after the other mixed entries. This must
  // leave all original refs, selection, dirty state and history unchanged.
  foreach(var mutation in new[]{"delete bad.at(-1).bitmapUrl","bad.at(-1).bitmapUrl='data:image/png;base64,AAAA'"}){
   await t.Run("(()=>{const bad=structuredClone(miCopy);"+mutation+";miPaste(bad)})()");await Task.Delay(200);
   await Need("!federBusy()&&miAll().length===3&&miOriginal.every((e,i)=>miAll().includes(e)&&miGeo(e)===miOriginalGeo[i])&&miChosen().length===3&&miOriginal.every(e=>miChosen().includes(e))&&miU().federCan(false)===miUndo&&miU().federCan(true)===miRedo&&federDirty(false)===miDirty&&miChooser===0","invalid mixed stamp rejected atomically: "+mutation);
  }
  // Hold actual bitmap decoder before any editor attachment.
  await t.Run("window.miImages=miU().imageManager;window.miGet=miImages.getFromUrl;window.miEntered=false;window.miGate=new Promise(r=>window.miRelease=r);miImages.getFromUrl=async function(url){miEntered=true;await miGate;return miGet.call(this,url)};miPaste(miCopy)");
  try{
   await Need("miEntered&&federBusy()&&miAll().length===3&&miChosen().length===3&&miOriginal.every(e=>miChosen().includes(e))","valid mixed paste holds decoder without partial attachment or selection");
   await t.Run("miRelease()");
   await Need("!federBusy()&&miAll().length===6&&miChosen().length===3&&miChosen().some(e=>e.editorType==='stamp'&&miRed(miPixel(e))&&!e.div.hidden)&&miOriginal.every((e,i)=>miAll().includes(e)&&miGeo(e)===miOriginalGeo[i])","first mixed paste commits all three visible independent copies");
  }finally{await t.Run("miImages.getFromUrl=miGet;miRelease?.()");}
  await t.Run("window.miFirst=miChosen().slice();window.miFirstRects=miFirst.map(e=>JSON.stringify(e.getPDFRect()))");
  // Real trusted CDP Ctrl+C/V in isolated Windows runner. No person's
  // clipboard is accessed; only generated synthetic selection is copied.
  await t.Run("window.miClipboardTrace=[];window.miSet=DataTransfer.prototype.setData;window.miGetData=DataTransfer.prototype.getData;DataTransfer.prototype.setData=function(k,v){const result=miSet.call(this,k,v);if(k==='application/x-feder-pdf')miClipboardTrace.push({kind:'set',length:v.length});return result};DataTransfer.prototype.getData=function(k){const result=miGetData.call(this,k);if(k==='application/x-feder-pdf')miClipboardTrace.push({kind:'get',length:result.length});return result}");
  try{
   await Key("c",67);await Key("v",86);
   await Need("!federBusy()&&miClipboardTrace.some(e=>e.kind==='set'&&e.length>0)&&miClipboardTrace.some(e=>e.kind==='get'&&e.length>0)&&miAll().length===9&&miChosen().length===3&&miChosen().some(e=>e.editorType==='stamp'&&miRed(miPixel(e))&&!e.div.hidden)&&miFirst.every(e=>miAll().includes(e))&&miChosen().every(e=>!miFirst.includes(e)&&!miOriginal.includes(e))","actual Ctrl+C/V creates second independent mixed group",20000);
  }finally{Log("MIXEDSTAMP TRUSTED CLIPBOARD "+await t.Run("JSON.stringify(miClipboardTrace)"));await t.Run("DataTransfer.prototype.setData=miSet;DataTransfer.prototype.getData=miGetData");}
  await Need("miChosen().some(e=>!miFirstRects.includes(JSON.stringify(e.getPDFRect())))&&miOriginal.every((e,i)=>miGeo(e)===miOriginalGeo[i])","repeat paste has distinct placement and original geometry intact");
  await Key("z",90);await Need("!federBusy()&&miAll().length===6","one actual Ctrl+Z removes all three second copies");
  await Key("z",90);await Need("!federBusy()&&miAll().length===3&&miOriginal.every((e,i)=>miAll().includes(e)&&miGeo(e)===miOriginalGeo[i])","second Ctrl+Z removes all three first copies, originals exact");
  await Key("y",89);await Need("!federBusy()&&miAll().length===6&&miAll().filter(e=>e.editorType==='stamp').every(e=>miRed(miPixel(e)))","one Ctrl+Y restores entire first mixed group and visible image");
  await Key("y",89);await Need("!federBusy()&&miAll().length===9&&miAll().filter(e=>e.editorType==='stamp').every(e=>miRed(miPixel(e)))","second Ctrl+Y restores entire second mixed group and visible image");
  await MouseMode();await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  async Task Reopen(){
   await t.Run("window.miOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
   await Need("PDFViewerApplication.pdfDocument!==miOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.page .annotationLayer')","native saved PDF bytes reopened",20000);
   await t.Run("window.miV=PDFViewerApplication.pdfViewer;window.miMeta=null;void(async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();window.miMeta=a.map(e=>({type:e.subtype,text:e.contentsObj?.str,hasAppearance:e.hasAppearance,rect:e.rect}))})()");
   await Need("miMeta?.length===9&&miMeta.filter(e=>e.type==='FreeText'&&e.text==='Mixed text H₂O').length===3&&miMeta.filter(e=>e.type==='Ink').length===3&&miMeta.filter(e=>e.type==='Stamp'&&e.hasAppearance).length===3","native PDF has exactly three of every original/copied type");
  }
  await Reopen();
  // A real old-document decode completes after same-WebView replacement.
  // Count only the exact newly acquired image ref, never existing old stamps.
  await t.Run("window.miImages=miU().imageManager;window.miGet=miImages.getFromUrl;window.miDelete=miImages.deleteId;window.miEntered=false;window.miPrepared=null;window.miReleases=0;window.miGate=new Promise(r=>window.miRelease=r);miImages.getFromUrl=async function(url){miEntered=true;await miGate;const d=await miGet.call(this,url);miPrepared=d?.id;return d};miImages.deleteId=function(id){if(id===miPrepared)miReleases++;return miDelete.call(this,id)};miPaste(miCopy)");
  try{
   await Need("miEntered&&federBusy()","old document actual stamp decode pending");
   await Reopen();
   await t.Run("miRelease()");
   await Need("!federBusy()&&!!miPrepared&&miReleases===1&&!federDirty(false)&&miMeta.length===9","obsolete decoded stamp released exactly one ref, never mutates replacement PDF");
  }finally{await t.Run("miImages.getFromUrl=miGet;miImages.deleteId=miDelete;miRelease?.();HTMLInputElement.prototype.click=miInputClick");}
  await Need("window.errors.length===0&&miChooser===0","no runtime errors or unintended file chooser");
  Log("MIXEDSTAMP TOTAL "+pass+" pass 0 fail");
 }
}
#endif
