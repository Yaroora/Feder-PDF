#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestEditIntegrity5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="edit-integrity-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic edit-integrity-5112.pdf");
  async Task Need(string js,string label,int timeout=12000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS EDITINTEGRITY "+label);pass++;return;}await Task.Delay(50);}while(Environment.TickCount64<end);
   throw new Exception("FAIL EDITINTEGRITY "+label+" "+await t.Run("JSON.stringify({mode:eiV.annotationEditorMode,all:eiAll().map(e=>({id:e.id,value:e.editorDiv?.innerText,deleted:e.deleted,rect:e.getPDFRect()})),selected:eiU().firstSelectedEditor?.id,chosen:document.querySelectorAll('.federChosen').length,notice:document.querySelector('#notice')?.textContent,errors:window.errors,err:window.eiError})"));
  }
  async Task Click(double[] p){foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=p[0],y=p[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));}
  async Task Paste(string mutation){
   await t.Run("(()=>{const data=JSON.parse(eiRaw);"+mutation+";const d=new DataTransfer();d.setData('application/x-feder-pdf',JSON.stringify(data));document.body.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}));})()");
  }
  await t.Run("window.eiV=PDFViewerApplication.pdfViewer;window.eiU=()=>eiV._layerProperties.annotationEditorUIManager;window.eiAll=()=>[...eiU().getEditors(0)].filter(e=>!e.deleted);window.eiGeo=e=>JSON.stringify({rect:e.getPDFRect(),value:e.serialize(true)?.value,style:e.serialize(true)?.federStyle,color:Array.from(e.serialize(true)?.color||[])});window.eiNear=(a,b)=>a.every((v,i)=>Math.abs(v-b[i])<.03);localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));eiV.currentScaleValue='page-fit';eiV.currentPageNumber=1;eiV.update()");
  await Need("eiV.currentPageNumber===1&&eiV.getPageView(0).renderingState===3","synthetic page ready");
  await t.Run("document.getElementById('textTool').click()");
  await Need("eiV.annotationEditorMode===3&&eiU().getMode()===3&&eiU().getLayer(0)?.federTextReady()","Text tool ready");
  var place=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=eiV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.22,r.top+r.height*.27]})()"))!;
  await Click(place);await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","actual text field created");
  async Task Type(string text)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text}));
  await Type("H");await t.Run("document.getElementById('subscript').click()");await Type("2");await t.Run("document.getElementById('subscript').click()");await Type("O");
  await t.Run("window.eiSource=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await Need("eiV.annotationEditorMode===0&&eiU().getMode()===0&&eiAll().length===1&&eiSource.serialize(true).value==='H2O'&&eiSource.serialize(true).federStyle.some(r=>r[1]&0x40000000)","actual rich source committed");
  var center=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=eiSource.div.getBoundingClientRect();return [(r.left+r.right)/2,(r.top+r.bottom)/2]})()"))!;
  await Click(center);await Need("eiSource.isSelected&&eiU().firstSelectedEditor===eiSource&&!eiSource.isInEditMode()","actual pointer selects committed FreeText for object copy");
  await t.Run("window.eiSourceGeo=eiGeo(eiSource);window.eiCanUndo=eiU().federCan(false);window.eiCanRedo=eiU().federCan(true);window.eiDirty=federDirty(false);(()=>{const d=new DataTransfer();document.body.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.eiRaw=d.getData('application/x-feder-pdf')})()");
  await Need("JSON.parse(eiRaw).length===1&&JSON.parse(eiRaw)[0].value==='H2O'&&JSON.parse(eiRaw)[0].federStyle.some(r=>r[1]&0x40000000)","real rich object clipboard payload");
  foreach(var mutation in new[]{"data[0].federStyle=[['bad',1]]","data[0].federStyle=[[-1,1]]","data[0].federStyle=[[1,'bad']]","data[0].value=''","data[0].fontSize=0","data[0].color=[1,2]"}){
   await Paste(mutation);
   await Need("!federBusy()&&eiAll().length===1&&eiAll()[0]===eiSource&&eiU().firstSelectedEditor===eiSource&&eiSource.isSelected&&eiGeo(eiSource)===eiSourceGeo&&eiU().federCan(false)===eiCanUndo&&eiU().federCan(true)===eiCanRedo&&federDirty(false)===eiDirty","invalid external object rejected with no editor/history/selection change: "+mutation);
  }
  await Paste("");
  await Need("!federBusy()&&eiAll().length===2&&eiAll().includes(eiSource)&&eiGeo(eiSource)===eiSourceGeo&&eiAll().some(e=>e!==eiSource&&e.div.classList.contains('federChosen'))","valid rich object paste creates exact independent selected copy");
  await t.Run("window.eiCopy=eiAll().find(e=>e!==eiSource);window.eiCopyGeo=eiGeo(eiCopy);window.eiCopyRect=eiCopy.getPDFRect().slice()");
  await Need("eiCopy.serialize(true).value==='H2O'&&JSON.stringify(eiCopy.serialize(true).federStyle)===JSON.stringify(eiSource.serialize(true).federStyle)","copy retains actual subscript metadata");
  await t.Run("eiU().undo()");
  await Need("eiAll().length===1&&eiAll()[0]===eiSource&&eiGeo(eiSource)===eiSourceGeo","valid paste one Undo restores only original");
  await t.Run("eiU().redo()");
  await Need("eiAll().length===2&&eiAll().includes(eiCopy)&&eiGeo(eiCopy)===eiCopyGeo","valid paste one Redo restores same copy object and metadata");
  // Inject errors before actual editor movement. This exercises the real
  // CommandManager via production UIManager commands, without partial edits.
  await t.Run("window.eiFailUndo=true;window.eiFailRedo=false;window.eiPlan=eiCopy.federNudgePlan(4,0);eiU().addCommands({cmd:()=>{if(eiFailRedo)throw Error('QA redo failure');eiPlan.apply()},undo:()=>{if(eiFailUndo)throw Error('QA undo failure');eiPlan.undo()},mustExec:true});window.eiMoved=eiCopy.getPDFRect().slice();window.eiError=null;try{eiU().undo()}catch(e){eiError=e.message}");
  await Need("eiError==='QA undo failure'&&eiNear(eiCopy.getPDFRect(),eiMoved)&&!eiNear(eiCopyRect,eiMoved)","failed undo reports genuine error and retains applied movement");
  await t.Run("window.eiOther=eiCopy.federNudgePlan(0,4);eiU().addCommands({cmd:eiOther.apply,undo:eiOther.undo,mustExec:true});window.eiOtherMoved=eiCopy.getPDFRect().slice();window.eiError=null;try{eiU().undo()}catch(e){eiError=e.message}");
  await Need("!eiError&&!eiNear(eiOtherMoved,eiMoved)&&eiNear(eiCopy.getPDFRect(),eiMoved)","new actual movement after failed Undo is recorded and independently undoable");
  await t.Run("eiFailUndo=false;eiU().undo()");
  await Need("eiNear(eiCopy.getPDFRect(),eiCopyRect)&&eiU().federCan(true)","retry original Undo restores exact pre-move geometry");
  await t.Run("eiFailRedo=true;window.eiError=null;try{eiU().redo()}catch(e){eiError=e.message}");
  await Need("eiError==='QA redo failure'&&eiNear(eiCopy.getPDFRect(),eiCopyRect)&&eiU().federCan(true)","failed Redo reports error without advancing history position");
  await t.Run("eiFailRedo=false;eiU().redo()");
  await Need("eiNear(eiCopy.getPDFRect(),eiMoved)","retry Redo performs same original movement");
  await t.Run("eiU().undo();document.getElementById('mouse').click();document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","actual native save after recovery",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.eiOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==eiOld&&PDFViewerApplication.pagesCount===2&&!!document.querySelector('.annotationLayer')","native saved bytes reopened",20000);
  await t.Run("window.eiV=PDFViewerApplication.pdfViewer;window.eiMeta=null;void(async()=>{const a=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();eiMeta=a.filter(x=>x.subtype==='FreeText').map(x=>({id:x.id,text:x.contentsObj?.str,style:x.federStyle||[]}))})()");
  await Need("eiMeta?.length===2&&new Set(eiMeta.map(a=>a.id)).size===2&&eiMeta.every(a=>a.text==='H2O'&&a.style.some(r=>r[1]&0x40000000))","native saved PDF has precisely two correctly formatted independent text annotations, no blank or partial paste");
  await Need("window.errors.length===0","no uncaught runtime errors");
  Log("EDITINTEGRITY TOTAL "+pass+" pass 0 fail");
 }
}
#endif
