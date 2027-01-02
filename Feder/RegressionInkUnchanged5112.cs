#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestInkUnchanged5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="ink-unchanged-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires isolated synthetic ink-unchanged-5112.pdf");
  async Task Need(string js,string label,int timeout=22000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS INKFAST "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);throw new Exception("FAIL INKFAST "+label+" "+await t.Run("JSON.stringify({mode:window.ifV?.annotationEditorMode,manager:window.ifU?.()?.getMode(),count:window.ifEditors?.length,geometryCalls:window.ifCalls,proof:window.ifProof,edit:window.ifEdited?.id,saveError:window.ifSaveError,savedCount:window.ifSaved?.length,errors:window.errors})"));}
  await t.Run("window.ifApp=PDFViewerApplication;window.ifV=ifApp.pdfViewer;window.ifU=()=>ifV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();ifV.currentScaleValue='page-fit';ifV.currentPageNumber=1;ifV.update();window.ifMeta=async doc=>(await(await doc.getPage(1)).getAnnotations()).map(a=>({id:a.id,type:a.subtype,text:a.contentsObj?.str,author:a.titleObj?.str,rect:a.rect,points:a.inkLists,color:a.color?Array.from(a.color):null,opacity:a.opacity,thickness:a.borderStyle?.rawWidth}));void ifMeta(ifApp.pdfDocument).then(a=>window.ifOriginal=a)");
  await Need("ifV.pagesCount===1&&ifV.getPageView(0).renderingState===3&&ifOriginal?.length===96&&ifOriginal.every(a=>a.points?.[0]?.length===512)","actual dense source: 96 original Ink annotations with 256 points each");
  await t.Run("document.getElementById('pen').click()");
  await Need("ifV.annotationEditorMode===15&&ifU()?.getMode()===15&&ifU().getLayer(0)?.federReady()&&[...ifU().getEditors(0)].filter(e=>e.annotationElementId&&e.editorType==='ink'&&!e.deleted&&e.div?.isConnected).length===96","actual dense originals promoted into real Ink editors");
  await t.Run("window.ifEditors=[...ifU().getEditors(0)].filter(e=>e.annotationElementId&&e.editorType==='ink');window.ifCalls=0;for(const e of ifEditors){const o=e._drawOutlines,f=o.serialize;o.serialize=function(...args){ifCalls++;return f.apply(this,args)}};const start=performance.now();window.ifProof={nulls:ifEditors.filter(e=>e.serialize()===null).length,ms:performance.now()-start}");
  Log("INKFAST DENSE "+await t.Run("JSON.stringify({proof:ifProof,geometryCalls:ifCalls})"));
  await Need("ifProof.nulls===96&&ifCalls===0","all unchanged originals return identical null without copying actual path geometry");
  await t.Run("window.ifSwitchAt=performance.now();document.getElementById('mouse').click()");
  await Need("ifV.annotationEditorMode===0&&ifU()?.getMode()===0&&ifCalls===0&&ifV.getPageView(0).annotationLayer?.div?.isConnected","real Pen→Mouse returns to original layer without geometry-copy churn");
  Log("INKFAST MODE SWITCH "+await t.Run("JSON.stringify({ms:performance.now()-ifSwitchAt,geometryCalls:ifCalls})"));
  await t.Run("document.getElementById('pen').click()");
  await Need("ifV.annotationEditorMode===15&&ifU()?.getMode()===15&&[...ifU().getEditors(0)].filter(e=>e.annotationElementId&&e.editorType==='ink'&&!e.deleted&&e.div?.isConnected).length===96","all original annotations remain editable after mode switches");
  await t.Run("window.ifChosen=[...ifU().getEditors(0)].find(e=>e.annotationElementId===ifOriginal[0].id);window.ifCopy=ifChosen?.serialize(true);window.ifOriginalGeometry=ifCopy?.paths?.points?.[0];");
  await Need("ifCopy?.isCopy===true&&ifOriginalGeometry?.length===512","actual unchanged original copy still serializes all geometry");
  await t.Run("const p=ifChosen.federNudgePlan(12,6);if(!p)throw Error('original Ink nudge unavailable');p.apply();ifChosen.updateParams(21,'#1a44dc');ifChosen.updateParams(22,4);window.ifEdited=ifChosen.serialize(false)");
  await Need("ifEdited?.id===ifOriginal[0].id&&ifEdited.thickness===4&&Array.from(ifEdited.color).join(',')==='26,68,220'&&ifEdited.paths.points[0].length===512&&JSON.stringify(Array.from(ifEdited.paths.points[0]))!==JSON.stringify(Array.from(ifOriginalGeometry))","real imported Ink movement/style changes still serialize full new geometry and original identity");
  await t.Run("document.getElementById('mouse').click()");
  await Need("ifV.annotationEditorMode===0&&ifU()?.getMode()===0&&!federBusy()","actual changed original settles in Mouse mode");
  await t.Run("window.ifSaved=null;window.ifSaveError=null;void(async()=>{let load;try{const bytes=await ifApp.pdfDocument.saveDocument();window.ifSavedBytes=bytes;const pdfjs=await import('../build/pdf.mjs');load=pdfjs.getDocument({data:bytes.slice()});const doc=await load.promise;ifSaved=await ifMeta(doc)}catch(e){ifSaveError=e.stack||String(e);console.error(e)}finally{await load?.destroy()}})()");
  await Need("ifSaved?.length===96&&new Set(ifSaved.map(a=>a.id)).size===96&&ifOriginal.filter(o=>o.id!==ifEdited.id).every(o=>ifSaved.some(a=>JSON.stringify(o)===JSON.stringify(a)))","actual saved PDF preserves exact metadata and points for all 95 untouched originals",30000);
  await Need("ifSaved.some(a=>a.id===ifEdited.id&&a.thickness===4&&a.color.join(',')==='26,68,220'&&a.points?.[0]?.length===512&&JSON.stringify(a.points)!==JSON.stringify(ifOriginal[0].points))","actual saved changed original retains identity, new style and moved path");
  await t.Run("window.ifOldDoc=ifApp.pdfDocument;void ifApp.open({data:ifSavedBytes.slice()})");
  await Need("ifApp.pdfDocument!==ifOldDoc&&ifV.pagesCount===1&&ifV.getPageView(0)?.renderingState===3&&ifU()?.getLayer(0)?.div?.isConnected","actual same-WebView saved dense document reopened",30000);
  await t.Run("void ifMeta(ifApp.pdfDocument).then(a=>window.ifReopened=a)");
  await Need("ifReopened&&JSON.stringify(ifReopened)===JSON.stringify(ifSaved)&&window.errors.length===0","all 96 saved dense originals reopen exactly with zero runtime errors");
  Log("INKFAST TOTAL "+pass+" pass 0 fail");
 }
}
#endif
