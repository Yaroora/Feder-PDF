#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestPendingImage5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="save-serialize-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic save-serialize-5112.pdf");
  var originalBytes=File.ReadAllBytes(t.FilePath!);
  async Task Need(string js,string label,int timeout=18000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS PENDINGIMAGE "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL PENDINGIMAGE "+label+" "+await t.Run("JSON.stringify({mode:window.piV?.annotationEditorMode,pending:window.piU?.()?.federHasPendingImage,busy:window.federBusy?.(),dirty:window.federDirty?.(false),held:window.piHeld,probe:window.piProbe,worker:window.piWorker,notice:document.getElementById('notice')?.textContent,stamp:window.piStamp?.()?.id,errors:window.errors})"));}
  void Check(bool ok,string label){if(!ok)throw new Exception("FAIL PENDINGIMAGE "+label);Log("PASS PENDINGIMAGE "+label);pass++;}
  await t.Run("window.piApp=PDFViewerApplication;window.piV=piApp.pdfViewer;window.piU=()=>piV._layerProperties.annotationEditorUIManager;localStorage.federAuto='on';localStorage.saveDelay='3';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();piV.currentScaleValue='page-fit';piV.currentPageNumber=1;piV.scrollPageIntoView({pageNumber:1});piV.update();window.piStamp=()=>[...piU().getEditors(0)].find(e=>e.editorType==='stamp'&&!e.annotationElementId&&!e.deleted&&!e.isEmpty());window.piPendingNotice=()=>/Bild|image|imagen|immagine/i.test(document.getElementById('notice')?.textContent||'');window.piRun=(fn,key)=>{window[key]=null;void(async()=>{try{window[key]=await fn()}catch(e){window[key]={error:String(e)}}})()}");
  await Need("piV.pagesCount===2&&piV.pageViewsReady&&piV.getPageView(0).renderingState===3&&piU()?.getLayer(0)?.federReady()","actual PDF and first editor layer ready");
  await t.Run("window.piHeld={started:false,released:false};{const manager=piU().imageManager,get=manager.getFromFile.bind(manager);window.piGate=new Promise(r=>window.piRelease=()=>{piHeld.released=true;r()});window.piRestore=()=>manager.getFromFile=get;manager.getFromFile=async f=>{if(f.name==='held-image.png'){piHeld.started=true;await piGate}return get(f)}}piRun(async()=>{const c=document.createElement('canvas');c.width=128;c.height=96;const ctx=c.getContext('2d');ctx.fillStyle='rgb(231,31,171)';ctx.fillRect(0,0,128,96);const blob=await new Promise(r=>c.toBlob(r));c.width=c.height=0;await piU().getLayer(0).pasteEditor({mode:13},{bitmapFile:new File([blob],'held-image.png',{type:'image/png'})});return true},'piPaste')");
  await Need("piPaste===true&&piHeld.started&&!piHeld.released&&piV.annotationEditorMode===13&&piStamp()?.federPendingImage&&piU().federHasPendingImage&&federBusy()&&federDirty(false)&&piApp.pdfDocument.annotationStorage.has(piStamp().id)","actual new hidden image decode held, pending registration marked dirty and close busy");
  await t.Run("window.piProbe=(()=>{const s=piApp.pdfDocument.annotationStorage,ed=piStamp();const test=f=>{try{f();return null}catch(e){return String(e)}};return{display:ed.serialize()===null,ids:s.modifiedIds.ids.size,save:test(()=>s.serializable),print:test(()=>s.print),copy:test(()=>ed.serialize(true)),forSave:'serializableForSave' in s?test(()=>s.serializableForSave):'not available'}})();piRun(()=>piApp.pdfDocument.saveDocument(),'piWorker')");
  await Need("piProbe.display&&piProbe.ids===0&&/Bild wird noch geladen/.test(piProbe.save)&&/Bild wird noch geladen/.test(piProbe.print)&&/Bild wird noch geladen/.test(piProbe.copy)&&(/Bild wird noch geladen/.test(piProbe.forSave)||piProbe.forSave==='not available')&&/Bild wird noch geladen/.test(piWorker?.error)","actual pending display metadata unaffected; all real storage/copy/save/print snapshots fail closed before worker malformed image");
  await t.Run("document.getElementById('write').click();window.print();void federSave(false,true);void federSave(true,false)");
  await Need("federBusy()&&federDirty(false)&&piPendingNotice()&&!document.getElementById('printDesk').open&&!document.body.inert","actual manual save, save-copy, close-save and custom print blocked during held decode");
  await Task.Delay(3400);
  await Need("piU().federHasPendingImage&&federBusy()&&federDirty(false)&&!piHeld.released","actual autosave interval elapsed, pending image remains unsaved");
  Check(File.ReadAllBytes(t.FilePath!).SequenceEqual(originalBytes),"native source PDF unchanged after manual/automatic attempted save and close");
  await t.Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));piRestore();piRelease()");
  await Need("!piU().federHasPendingImage&&!federBusy()&&piStamp()?.div?.querySelector('canvas')?.width>0&&federDirty(false)&&piApp.pdfDocument.annotationStorage.has(piStamp().id)","release real decode creates actual image and restores ordinary save availability");
  await t.Run("window.piPixel=(()=>{const c=piStamp().div.querySelector('canvas');return Array.from(c.getContext('2d').getImageData(c.width>>1,c.height>>1,1,1).data)})();document.getElementById('mouse').click()");
  await Need("piPixel[0]>200&&piPixel[1]<60&&piPixel[2]>130&&piPixel[2]<220&&piV.annotationEditorMode===0&&piU()?.getMode()===0&&!federBusy()","actual decoded image shows correct pixels; normal mouse editor mode settles");
  await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.getElementById('status').dataset.state==='saved'","actual native manual save succeeds after decode",25000);
  var saved=File.ReadAllBytes(t.FilePath!);Check(!saved.SequenceEqual(originalBytes),"real native source PDF changed only after complete image");
  await t.Run("window.piOld=piApp.pdfDocument;void piApp.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(Convert.ToBase64String(saved))+"),c=>c.charCodeAt(0))})");
  await Need("piApp.pdfDocument!==piOld&&piV.pagesCount===2&&piV.getPageView(0).renderingState===3&&piU()?.getLayer(0)?.federReady()","actual saved bytes reopen in same WebView",25000);
  await t.Run("piRun(async()=>{const a=await(await piApp.pdfDocument.getPage(1)).getAnnotations();return{stamp:a.filter(x=>x.subtype==='Stamp'&&x.hasAppearance).length,ink:a.filter(x=>x.subtype==='Ink').length}},'piMeta')");
  await Need("piMeta?.stamp===1&&piMeta.ink===1","one real saved Stamp appearance and original Ink both persisted");
  await t.Run("piRun(async()=>{await piU().getLayer(0).pasteEditor({mode:13},{bitmapFile:new File([new Uint8Array([1,2,3,4])],'broken-image.png',{type:'image/png'})});return true},'piBroken')");
  await Need("piBroken===true&&piV.annotationEditorMode===13&&!piU().federHasPendingImage&&!federBusy()&&!piStamp()","actual invalid image decode cancels placeholder and releases busy gate");
  await t.Run("document.getElementById('mouse').click()");
  await Need("piV.annotationEditorMode===0&&piU()?.getMode()===0&&!federBusy()&&window.errors.length===0","invalid image decode recovery leaves ordinary tools operational and no runtime errors");
  Log("PENDINGIMAGE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
