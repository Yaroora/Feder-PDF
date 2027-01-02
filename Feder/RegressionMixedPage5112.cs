#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestMixedPage5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="mixed-crosspage-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic mixed-crosspage-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS MIXEDPAGE "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);
   throw new Exception("FAIL MIXEDPAGE "+label+" "+await t.Run("JSON.stringify({mode:miV.annotationEditorMode,busy:federBusy(),all:[...miAll(0),...miAll(1)].map(e=>({id:e.id,type:e.editorType,attached:e.isAttachedToDOM,rect:e.getPDFRect(),pixel:miPixel(e)})),chosen:miChosen().map(e=>e.id),notice:document.querySelector('#notice')?.textContent,decode:window.miEntered,prepared:window.miPrepared,releases:window.miReleases,chooser:window.miChooser,clipboardTrace:window.miClipboardTrace,meta:window.miMeta,errors:window.errors})"));
  }
  async Task Mouse(string type,double[] xy,string button="left",int buttons=0)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button=type=="mouseMoved"?"none":button,buttons,clickCount=1}));
  async Task Click(double[] xy){await Mouse("mousePressed",xy,"left",1);await Mouse("mouseReleased",xy);}
  async Task Drag(double[] a,double[] b,string button){int mask=button=="right"?2:1;await Mouse("mousePressed",a,button,mask);for(int i=1;i<=8;i++){await Mouse("mouseMoved",new[]{a[0]+(b[0]-a[0])*i/8,a[1]+(b[1]-a[1])*i/8},button,mask);await Task.Delay(12);}await Mouse("mouseReleased",b,button);}
  async Task Key(string key,int vk){foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code="Key"+key.ToUpperInvariant(),windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk,modifiers=2}));}
  async Task<double[]> P(double x,double y)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=miV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
  async Task MouseMode(){await t.Run("document.getElementById('mouse').click()");await Need("miV.annotationEditorMode===0&&miU().getMode()===0","Mouse mode settled");}
  await t.Run("""
    window.miV=PDFViewerApplication.pdfViewer;window.miU=()=>miV._layerProperties.annotationEditorUIManager;window.miAll=(n=0)=>[...miU().getEditors(n)].filter(e=>!e.deleted&&!e.isEmpty());window.miChosen=(n=0)=>miAll(n).filter(e=>e.div?.classList.contains('federChosen'));window.miPixel=e=>{const c=e?.editorType==='stamp'?e.div?.querySelector('canvas'):null;if(!c?.width||!c.height)return null;return Array.from(c.getContext('2d').getImageData(c.width>>1,c.height>>1,1,1).data)};window.miRed=p=>p?.[0]>200&&p[1]<60&&p[2]<60;window.miGeo=e=>JSON.stringify({id:e.id,rect:e.getPDFRect(),draw:e.serializeDraw?.(true)??null});window.miPaste=data=>{const d=new DataTransfer();d.setData('application/x-feder-pdf',JSON.stringify(data));document.body.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}))};window.miChooser=0;window.miInputClick=HTMLInputElement.prototype.click;HTMLInputElement.prototype.click=function(...args){if(this.type==='file'){miChooser++;return}return miInputClick.apply(this,args)};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));miV.currentScaleValue='page-fit';miV.currentPageNumber=1;miV.update()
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
  // The target has a smaller nonzero-origin CropBox and intrinsic 90°
  // rotation; paste must fit the complete group without touching source.
  await MouseMode();
  await t.Run("miV.currentPageNumber=2;miV.currentScaleValue='page-fit';miV.scrollPageIntoView({pageNumber:2});miV.update();window.miTargetView=null;window.miFit=null");
  await Need("miV.currentPageNumber===2&&miV.getPageView(1)?.renderingState===3&&miV._getVisiblePages().ids.has(2)&&miU().getLayer(1)?.federReady()","smaller rotated target page ready");
  await t.Run("(()=>{const p=miV.getPageView(1).pdfPage,v=miTargetView=p.view,[l,b,r,t]=v;const x=Math.min(...miCopy.map(a=>a.rect[0])),y=Math.min(...miCopy.map(a=>a.rect[1])),u=Math.max(...miCopy.map(a=>a.rect[2])),w=Math.max(...miCopy.map(a=>a.rect[3]));window.miFit=Math.min(1,(r-l)/(u-x),(t-b)/(w-y));window.miTargetRotation=p.rotate;window.miInside=e=>{const q=e.getPDFRect();return q[0]>=l-1.5&&q[1]>=b-1.5&&q[2]<=r+1.5&&q[3]<=t+1.5};miPaste(miCopy)})()");
  await Need("JSON.stringify(miTargetView)==='[50,70,350,470]'&&miTargetRotation===90&&miFit>0&&miFit<1","actual target CropBox/origin/rotation forces proportional fit");
  await Need("!federBusy()&&miAll(0).length===3&&miAll(1).length===3&&miChosen(1).length===3&&new Set(miChosen(1).map(e=>e.editorType)).size===3&&miAll(1).some(e=>e.editorType==='stamp'&&miRed(miPixel(e))&&!e.div.hidden)","actual cross-page mixed paste creates three visible target objects");
  await Need("miOriginal.every((e,i)=>miAll(0).includes(e)&&miGeo(e)===miOriginalGeo[i])&&miChosen(1).every(e=>!miOriginal.includes(e)&&miInside(e))","source geometry/identity unchanged; target group stays within actual CropBox");
  await Need("(()=>{const a=miCopy.find(e=>e.annotationType===3),e=miChosen(1).find(e=>e.editorType==='freetext'),d=e.serialize(true);return d.value===a.value&&JSON.stringify(d.federStyle)===JSON.stringify(a.federStyle)&&Math.abs(d.fontSize-a.fontSize*miFit)<.001})()","scaled target FreeText retains exact original content/style and proportional font");
  await t.Run("window.miTargetRefs=miChosen(1).slice();window.miTargetGeometry=miTargetRefs.map(miGeo)");
  await Key("z",90);
  await Need("!federBusy()&&miAll(1).length===0&&miAll(0).length===3&&miOriginal.every((e,i)=>miAll(0).includes(e)&&miGeo(e)===miOriginalGeo[i])","one actual Ctrl+Z removes only target-page group");
  await Key("y",89);
  await Need("!federBusy()&&miAll(1).length===3&&miTargetRefs.every((e,i)=>miAll(1).includes(e)&&miGeo(e)===miTargetGeometry[i])&&miAll(1).some(e=>e.editorType==='stamp'&&miRed(miPixel(e)))&&miOriginal.every((e,i)=>miGeo(e)===miOriginalGeo[i])","one Ctrl+Y restores same target identities, exact geometry and image; source untouched");
  await MouseMode();await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completed for both pages",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.miOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==miOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.page .annotationLayer')","native saved bytes reopened",20000);
  await t.Run("window.miMeta=null;void(async()=>{window.miMeta=await Promise.all([1,2].map(async n=>{const p=await PDFViewerApplication.pdfDocument.getPage(n),a=await p.getAnnotations();return a.map(e=>({type:e.subtype,text:e.contentsObj?.str,hasAppearance:e.hasAppearance,rect:e.rect}))}))})()");
  await Need("miMeta?.length===2&&miMeta.every(a=>a.length===3&&a.filter(e=>e.type==='FreeText'&&e.text==='Mixed text H₂O').length===1&&a.filter(e=>e.type==='Ink').length===1&&a.filter(e=>e.type==='Stamp'&&e.hasAppearance).length===1)","native saved PDF has exact original and target mixed annotations on respective pages");
  await t.Run("window.miSavedPixel=null;void(async()=>{const p=await PDFViewerApplication.pdfDocument.getPage(2),a=miMeta[1].find(e=>e.type==='Stamp'),v=p.getViewport({scale:2}),c=document.createElement('canvas');c.width=Math.ceil(v.width);c.height=Math.ceil(v.height);try{const ctx=c.getContext('2d');await p.render({canvas:c,canvasContext:ctx,viewport:v,annotationMode:1}).promise;const [x,y]=v.convertToViewportPoint((a.rect[0]+a.rect[2])/2,(a.rect[1]+a.rect[3])/2);miSavedPixel=Array.from(ctx.getImageData(Math.round(x),Math.round(y),1,1).data)}finally{c.width=c.height=0}})().catch(e=>miSavedPixel={error:String(e)})");
  await Need("miRed(miSavedPixel)&&window.errors.length===0","actual saved rotated-page Stamp appearance has correct red pixels and no runtime errors",20000);
  await t.Run("HTMLInputElement.prototype.click=miInputClick");
  Log("MIXEDPAGE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
