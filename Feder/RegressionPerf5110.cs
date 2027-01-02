#if TEST
using System.Diagnostics;
using System.Text.Json;
partial class Desk {
 async Task TestPerf5110(){
  var t=active!;var rows=new List<object>();
  await t.Run("PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");await Task.Delay(500);
  await t.Run("window.fixtureCount=null;void(async()=>window.fixtureCount=(await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations()).filter(x=>x.subtype==='FreeText').length)()");
  int source=-1;for(int i=0;i<50;i++){if(int.TryParse(await t.Run("window.fixtureCount"),out source))break;await Task.Delay(50);}if(source<0)throw new Exception("Missing fixture count");Log("SOURCE "+source);
  async Task Go(string id,int mode){var sw=Stopwatch.StartNew();var sync=await t.Run("(()=>{const s=performance.now();document.getElementById('"+id+"').click();return performance.now()-s})()");
   string ready="(()=>{const v=PDFViewerApplication.pdfViewer,u=v._layerProperties.annotationEditorUIManager,l=u?.getLayer(v.currentPageNumber-1);return v.annotationEditorMode==="+mode+"&&u?.getMode()==="+mode+"&&document.getElementById('"+id+"').getAttribute('aria-pressed')==='true'&&("+mode+"===0||l?.div?.isConnected&&!l.div.classList.contains('nonEditing')&&("+mode+"!==3||l.federTextReady()))})()";
   bool ok=false;while(sw.ElapsedMilliseconds<7000){if(await t.Run(ready)=="true"){ok=true;break;}await Task.Delay(30);}if(!ok)throw new Exception("mode timeout "+id+" "+await t.Run("JSON.stringify({mode:PDFViewerApplication.pdfViewer.annotationEditorMode,manager:PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager?.getMode(),errors:window.errors})"));
   double ms=sw.Elapsed.TotalMilliseconds;var editors=int.Parse(await t.Run("[...PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager.getEditors(0)].filter(e=>!e.deleted&&!e.isEmpty()).length"));if(mode!=0&&editors<source)throw new Exception("annotation count "+editors+" < "+source);rows.Add(new{id,sync=double.Parse(sync,System.Globalization.CultureInfo.InvariantCulture),ready=ms,editors});Log("MODE "+id+" "+ms.ToString("F1",System.Globalization.CultureInfo.InvariantCulture));
  }
  await Go("textTool",3);await Go("mouse",0);for(int i=0;i<8;i++){await Go("pen",15);await Go("textTool",3);await Go("mouse",0);await Go("textTool",3);await Go("mouse",0);}
  var status=await t.Run("(()=>{const status=document.getElementById('status');let mutations=0;const mo=new MutationObserver(r=>mutations+=r.length);mo.observe(status,{childList:true,subtree:true,attributes:true});const start=performance.now();for(let i=0;i<1000;i++)federModified();const statusMs=performance.now()-start;const n=mo.takeRecords().length;mo.disconnect();return {statusMs,mutations:n+mutations}})()");
  Log("PERF "+JsonSerializer.Serialize(new{rows,source,status=JsonDocument.Parse(status).RootElement}));
 }
}
#endif