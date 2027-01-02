#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestPreviewCache5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="print-cancel-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic print-cancel-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS PREVIEWCACHE "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL PREVIEWCACHE "+label+" "+await t.Run("JSON.stringify({snapshotReads:window.pvcSnapshots,build:window.pvcBuilt,buildError:window.pvcBuildError,dialog:document.getElementById('printDesk')?.open,canvas:[document.querySelector('#pdPaper canvas')?.width,document.querySelector('#pdPaper canvas')?.height],label:document.getElementById('pdPage')?.textContent,mode:window.pvcV?.annotationEditorMode,manager:window.pvcU?.()?.getMode(),errors:window.errors})"));}
  await t.Run("window.pvcApp=PDFViewerApplication;window.pvcV=pvcApp.pdfViewer;window.pvcU=()=>pvcV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();pvcV.pagesRotation=90;pvcV.currentScaleValue='page-fit';pvcV.currentPageNumber=1;pvcV.scrollPageIntoView({pageNumber:1});pvcV.update()");
  await Need("pvcV.pagesCount===2&&pvcV.pageViewsReady&&pvcV.getPageView(0).renderingState===3&&pvcU()?.getLayer(0)?.div?.isConnected","synthetic mixed-size pages and actual editor layer ready");
  await t.Run("document.getElementById('pen').click()");
  await Need("pvcV.annotationEditorMode===15&&pvcU()?.getMode()===15&&pvcU().getLayer(0)?.federReady()","Pen tool ready for dense synthetic annotations");
  // Use actual PDF.js InkEditor.deserialize and layer.add, not fake storage
  // keys. All geometry is synthetic, no private document or saved output.
  await t.Run("window.pvcBuilt=false;window.pvcBuildError=null;void(async()=>{try{const layer=pvcU().getLayer(0);for(let i=0;i<128;i++){const x=17+i%16*16,y=35+Math.floor(i/16)*42,points=[];for(let j=0;j<16;j++)points.push(x+j*.65,y+Math.sin(j*.9)*2);const e=await layer.deserialize({annotationType:15,color:[30+i%3*80,90,160],thickness:1,opacity:1,paths:{points:[new Float32Array(points)]},pageIndex:0,rect:[x-.5,y-2.5,x+10.5,y+2.5],rotation:0,deleted:false});if(!e)throw Error('could not deserialize synthetic Ink');layer.add(e)}pvcBuilt=true}catch(error){pvcBuildError=error.stack||String(error);console.error(error)}})()");
  await Need("pvcBuilt&&[...pvcU().getEditors(0)].filter(e=>e.editorType==='ink'&&!e.annotationElementId&&!e.deleted&&!e.isEmpty()).length===128&&pvcApp.pdfDocument.annotationStorage.size>=128","128 actual Ink annotations created and stored",30000);
  await t.Run("document.getElementById('mouse').click()");
  await Need("pvcV.annotationEditorMode===0&&pvcU()?.getMode()===0","Mouse mode settles dense editor changes before switching tools");
  await t.Run("document.getElementById('textTool').click()");
  await Need("pvcV.annotationEditorMode===3&&pvcU()?.getMode()===3&&pvcU().getLayer(0)?.federTextReady()","Text tool ready after dense edits");
  await t.Run("window.pvcPoint=(()=>{const layer=pvcU().getLayer(0).div,r=layer.getBoundingClientRect();for(const fy of [.63,.76,.50,.35])for(const fx of [.65,.42,.78,.27]){const p=[r.left+r.width*fx,r.top+r.height*fy];if(document.elementFromPoint(...p)===layer)return p}return null})()");
  await Need("Array.isArray(pvcPoint)","actual blank point accepts text placement in dense document");var xy=JsonSerializer.Deserialize<double[]>(await t.Run("pvcPoint"))!;
  foreach(var kind in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=kind,x=xy[0],y=xy[1],button="left",buttons=kind=="mousePressed"?1:0,clickCount=1,force=kind=="mousePressed"?.5:0,pointerType="mouse"}));
  await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real active text draft opened");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Preview draft QA"}));
  await Need("document.activeElement.innerText==='Preview draft QA'","real active draft contains synthetic text without committing");
  await t.Run("window.pvcStorage=pvcApp.pdfDocument.annotationStorage;window.pvcPrintDescriptor=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(pvcStorage),'print');window.pvcSnapshots=[];Object.defineProperty(pvcStorage,'print',{configurable:true,get(){const start=performance.now(),snapshot=pvcPrintDescriptor.get.call(this),values=[...(snapshot.serializable.map?.values()||[])];pvcSnapshots.push({ms:performance.now()-start,count:values.length,ink:values.filter(a=>a.annotationType===15).length,draft:values.some(a=>a.value==='Preview draft QA')});return snapshot}});window.print()");
  try{
   await Need("document.getElementById('printDesk').open&&document.querySelector('#pdPaper canvas')?.width===1300&&document.querySelector('#pdPaper canvas')?.height===975&&!document.getElementById('pdGo').disabled&&pvcSnapshots.length===1&&pvcSnapshots[0].ink===128&&pvcSnapshots[0].draft&&pvcU()?.getMode()===0","first real dense preview commits draft and captures exact 128 Ink path snapshot");
   await t.Run("window.pvcFirst=document.querySelector('#pdPaper canvas');document.getElementById('pdNext').click()");
   await Need("document.querySelector('#pdPaper canvas')?.width===1300&&document.querySelector('#pdPaper canvas')?.height===867&&!document.getElementById('pdGo').disabled&&pvcSnapshots.length===1&&pvcFirst.width===0&&pvcFirst.height===0","second real rotated page reuses snapshot and releases prior raster");
   await t.Run("window.pvcSecond=document.querySelector('#pdPaper canvas');const r=document.getElementById('pdRange');r.focus();r.value='1';r.dispatchEvent(new InputEvent('input',{bubbles:true}))");
   await Need("document.querySelector('#pdPaper canvas')?.height===975&&!document.getElementById('pdGo').disabled&&pvcSnapshots.length===1&&pvcSecond.width===0&&pvcSecond.height===0","actual selected-page range reuses exact snapshot at full preview resolution");
   await t.Run("window.pvcLast=document.querySelector('#pdPaper canvas');document.getElementById('pdClose').click()");
   await Need("!document.getElementById('printDesk').open&&pvcLast.width===0&&pvcLast.height===0&&!pvcApp.printService","closing preview releases last raster without physical print");
   await t.Run("window.print()");
   await Need("document.getElementById('printDesk').open&&!document.getElementById('pdGo').disabled&&pvcSnapshots.length===2&&pvcSnapshots[1].draft&&pvcSnapshots[1].ink===128","reopening takes fresh actual annotation-storage snapshot");
   Log("PREVIEWCACHE SNAPSHOTS "+await t.Run("JSON.stringify(pvcSnapshots)"));
   await t.Run("document.getElementById('pdClose').click()");
   await Need("!document.getElementById('printDesk').open&&window.errors.length===0&&!pvcApp.printService","no runtime errors or system print request");
   Log("PREVIEWCACHE TOTAL "+pass+" pass 0 fail");
  }finally{await t.Run("if(document.getElementById('printDesk').open)document.getElementById('pdClose').click();if(window.pvcStorage)delete pvcStorage.print");}
 }
}
#endif
