#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestStampDimensions5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="save-serialize-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic save-serialize-5112.pdf");
  async Task Need(string js,string label,int timeout=18000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS STAMPDIM "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL STAMPDIM "+label+" "+await t.Run("JSON.stringify({mode:window.sdV?.annotationEditorMode,page:window.sdV?.currentPageNumber,error:window.sdError,copy:window.sdCopy,saved:window.sdSaved,errors:window.errors})"));}
  await t.Run("window.sdApp=PDFViewerApplication;window.sdV=sdApp.pdfViewer;window.sdU=()=>sdV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();sdV.currentScaleValue='page-fit';sdV.currentPageNumber=1;sdV.scrollPageIntoView({pageNumber:1});sdV.update();window.sdPdf=null;void import('../build/pdf.mjs').then(m=>sdPdf=m);window.sdStamp=i=>[...sdU().getEditors(i)].find(e=>e.editorType==='stamp'&&!e.annotationElementId&&!e.deleted&&!e.isEmpty());window.sdColor=p=>p?.[0]>200&&p[1]<60&&p[2]>130&&p[2]<220;window.sdRun=(fn,key)=>{sdError=null;window[key]=null;void(async()=>{try{window[key]=await fn()}catch(e){sdError=e.stack||String(e);console.error(e)}})()};window.sdPaste=async(i,w,h)=>{const c=document.createElement('canvas');c.width=w;c.height=h;const ctx=c.getContext('2d');ctx.fillStyle='rgb(231,31,171)';ctx.fillRect(0,0,w,h);const blob=await new Promise(r=>c.toBlob(r));c.width=c.height=0;await sdU().getLayer(i).pasteEditor({mode:13},{bitmapFile:new File([blob],'synthetic-'+w+'x'+h+'.png',{type:'image/png'})});return true};window.sdCopyImage=(i,data,preview)=>{const o=sdStamp(i).copyCanvas(data,preview,true),d=o.imageData,p=((d.height>>1)*d.width+(d.width>>1))*4;const out={size:[o.width,o.height],dataSize:[d.width,d.height],dataPixel:Array.from(d.data.slice(p,p+4)),previewSize:o.canvas?[o.canvas.width,o.canvas.height]:null};if(o.canvas){const c=o.canvas;out.previewPixel=Array.from(c.getContext('2d').getImageData(c.width>>1,c.height>>1,1,1).data);c.width=c.height=0}return out}");
  await Need("sdPdf&&sdV.pagesCount===2&&sdV.pageViewsReady&&sdV.getPageView(0).renderingState===3&&sdU()?.getLayer(0)?.federReady()","actual fixture and first page ready");
  await t.Run("sdRun(()=>sdPaste(0,224,224),'sdFirst')");
  await Need("sdFirst===true&&sdV.annotationEditorMode===13&&sdStamp(0)?.div?.querySelector('canvas')?.width>0&&!federBusy()","actual square image at exact default data dimension decoded");
  await t.Run("window.sdCopy=sdCopyImage(0,224,null)");
  await Need("sdCopy?.dataSize.join(',')==='224,224'&&sdColor(sdCopy.dataPixel)&&sdCopy.previewSize===null","actual copyCanvas exact threshold initializes dimensions and preserves image data");
  await t.Run("document.getElementById('mouse').click();sdV.currentPageNumber=2;sdV.scrollPageIntoView({pageNumber:2});sdV.update()");
  await Need("sdV.currentPageNumber===2&&sdV.annotationEditorMode===0&&sdV.getPageView(1).renderingState===3&&sdU()?.getLayer(1)?.federReady()&&sdU().getMode()===0","second page ready after normal mode/navigation");
  await t.Run("sdRun(()=>sdPaste(1,1,4096),'sdThin')");
  await Need("sdThin===true&&sdV.annotationEditorMode===13&&sdStamp(1)?.div?.querySelector('canvas')?.width>=1&&!federBusy()","actual one-pixel-wide 4096-height stamp decoded and raster has positive dimensions");
  await t.Run("window.sdCopy=sdCopyImage(1,128,320)");
  await Need("sdCopy?.size.join(',')==='1,320'&&sdCopy?.dataSize.join(',')==='1,128'&&sdCopy.previewSize?.every(x=>x>=1)&&sdColor(sdCopy.dataPixel)&&sdColor(sdCopy.previewPixel)","actual extreme aspect preview/data scale returns bounded positive dimensions and correct pixels");
  await t.Run("document.getElementById('mouse').click();sdV.currentPageNumber=1;sdV.scrollPageIntoView({pageNumber:1});sdV.update()");
  await Need("sdV.annotationEditorMode===0&&sdU()?.getMode()===0&&!federBusy()","ordinary mode settles after square and thin stamp");
  await t.Run("sdRun(async()=>{window.sdBytes=await sdApp.pdfDocument.saveDocument();const load=sdPdf.getDocument({data:sdBytes.slice()});try{const doc=await load.promise;return await Promise.all([1,2].map(async n=>{const a=await(await doc.getPage(n)).getAnnotations();return{stamps:a.filter(x=>x.subtype==='Stamp'&&x.hasAppearance).length,ink:a.filter(x=>x.subtype==='Ink').length}}))}finally{await load.destroy()}},'sdSaved')");
  await Need("sdSaved?.length===2&&sdSaved.every(x=>x.stamps===1&&x.ink===1)&&window.errors.length===0","actual saved PDF has both stamp appearances and original Ink, no runtime errors",25000);
  Log("STAMPDIM TOTAL "+pass+" pass 0 fail");
 }
}
#endif
