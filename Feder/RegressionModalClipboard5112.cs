#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestModalClipboard5112(){
  var t=active!;int pass=0;
  if(Path.GetFileName(t.FilePath)!="modal-clipboard-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic modal-clipboard-5112.pdf");
  async Task Need(string js,string label,int timeout=15000){
   var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS MODALCLIP "+label);pass++;return;}await Task.Delay(45);}while(Environment.TickCount64<end);
   throw new Exception("FAIL MODALCLIP "+label+" "+await t.Run("JSON.stringify({mode:mcV.annotationEditorMode,focus:document.activeElement?.outerHTML?.slice(0,180),dialogs:[...document.querySelectorAll('dialog[open]')].map(d=>d.id),all:mcAll().map(e=>({id:e.id,type:e.editorType,rect:e.getPDFRect()})),events:window.mcTrace,notice:document.querySelector('#notice')?.textContent,errors:window.errors})"));
  }
  async Task Click(double[] xy){foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));}
  await t.Run("""
    window.mcV=PDFViewerApplication.pdfViewer;window.mcU=()=>mcV._layerProperties.annotationEditorUIManager;window.mcAll=()=>[...mcU().getEditors(0)].filter(e=>!e.deleted&&!e.isEmpty());window.mcTrace=[];window.mcEvent=(kind,target,object)=>{const d=new DataTransfer();d.setData('text/plain','test modal text');if(object)d.setData('application/x-feder-pdf',mcRaw);const e=new ClipboardEvent(kind,{clipboardData:d,bubbles:true,cancelable:true});target.dispatchEvent(e);const result={kind,target:target.id||target.className,prevented:e.defaultPrevented,plain:d.getData('text/plain'),custom:d.getData('application/x-feder-pdf')};mcTrace.push(result);return result};localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));mcV.currentScaleValue='page-fit';mcV.currentPageNumber=1;document.getElementById('textTool').click()
    """);
  await Need("mcV.annotationEditorMode===3&&mcU().getLayer(0)?.federTextReady()&&mcV.getPageView(0).renderingState===3","synthetic PDF Text mode ready");
  var p=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=mcV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.22,r.top+r.height*.24]})()"))!;
  await Click(p);await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real pointer creates original text");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Modal H₂O"}));
  await t.Run("window.mcOriginal=document.activeElement.closest('.freeTextEditor').federEditor;document.getElementById('mouse').click()");
  await Need("mcV.annotationEditorMode===0&&mcAll().length===1&&!mcOriginal.isInEditMode()","original committed");
  var q=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=mcOriginal.div.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()"))!;
  await Click(q);await Need("mcV.annotationEditorMode===3&&mcU().firstSelectedEditor===mcOriginal&&mcOriginal.isSelected&&!mcOriginal.isInEditMode()","actual original selected for object clipboard");
  await t.Run("(()=>{const d=new DataTransfer();document.body.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.mcRaw=d.getData('application/x-feder-pdf')})();window.mcGeo=JSON.stringify(mcOriginal.getPDFRect());window.mcUndo=mcU().federCan(false);window.mcRedo=mcU().federCan(true);window.mcDirty=federDirty(false)");
  await Need("JSON.parse(mcRaw).length===1&&JSON.parse(mcRaw)[0].value==='Modal H₂O'","real object copy fixture contains original text");
  // Actual browser modal with explicit focus, no toolbar state change. The
  // clipboard events use only generated fixture DataTransfer, not OS data.
  await t.Run("window.mcDialog=document.createElement('dialog');mcDialog.id='mcProbe';mcDialog.innerHTML='<button type=button id=mcButton>Probe</button><textarea id=mcInput>test modal text</textarea>';document.body.append(mcDialog);mcDialog.showModal();document.getElementById('mcButton').focus()");
  try{
   await Need("mcDialog.open&&document.activeElement===document.getElementById('mcButton')","actual modal open and non-text button focused");
   await t.Run("mcTrace.length=0;for(const kind of ['copy','cut','paste'])mcEvent(kind,document.activeElement,kind==='paste')");
   await Task.Delay(200);
   await Need("mcTrace.length===3&&mcTrace.every(e=>!e.prevented&&e.plain==='test modal text')&&mcTrace.filter(e=>e.kind!=='paste').every(e=>!e.custom)&&mcTrace.find(e=>e.kind==='paste').custom===mcRaw","object clipboard events on focused modal button left unconsumed");
   await Need("!federBusy()&&mcAll().length===1&&mcAll()[0]===mcOriginal&&JSON.stringify(mcOriginal.getPDFRect())===mcGeo&&mcU().federCan(false)===mcUndo&&mcU().federCan(true)===mcRedo&&federDirty(false)===mcDirty","modal clipboard cannot change PDF, history or dirty state");
   await t.Run("(()=>{const d=new DataTransfer();d.setData('application/pdfjs',mcRaw);const e=new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true});document.activeElement.dispatchEvent(e);window.mcPdfjsPrevented=e.defaultPrevented})()");await Task.Delay(150);
   await Need("mcPdfjsPrevented===false&&mcAll().length===1&&mcAll()[0]===mcOriginal&&mcU().federCan(false)===mcUndo&&mcU().federCan(true)===mcRedo","packed PDF.js fallback MIME also leaves actual focused modal and PDF untouched");
   await t.Run("document.getElementById('mcInput').focus();mcTrace.length=0;for(const kind of ['copy','cut','paste'])mcEvent(kind,document.activeElement,kind==='paste')");
   await Need("document.activeElement===document.getElementById('mcInput')&&mcTrace.every(e=>!e.prevented&&e.plain==='test modal text')&&mcTrace.filter(e=>e.kind!=='paste').every(e=>!e.custom)&&mcAll().length===1","focused modal textarea leaves normal clipboard defaults untouched");
  }finally{await t.Run("mcDialog.close();mcDialog.remove()");}
  await t.Run("window.print()");
  try{
   await Need("document.getElementById('printDesk').open","actual production print dialog open");
   await t.Run("document.querySelector('#printDesk button:not([disabled])').focus();mcTrace.length=0;mcEvent('paste',document.activeElement,true)");
   await Task.Delay(200);
   await Need("document.activeElement?.closest('#printDesk')&&document.activeElement.tagName==='BUTTON'&&mcTrace.length===1&&!mcTrace[0].prevented&&mcAll().length===1&&!federBusy()","actual production print modal focused button cannot paste behind dialog");
  }finally{await t.Run("document.getElementById('printDesk')?.close()");}
  await t.Run("mcTrace.length=0;mcEvent('paste',document.body,true)");
  await Need("!federBusy()&&mcTrace[0].prevented&&mcAll().length===2&&mcAll().includes(mcOriginal)","identical object paste works normally after modal closes");
  await t.Run("mcU().undo()");
  await Need("mcAll().length===1&&mcAll()[0]===mcOriginal&&JSON.stringify(mcOriginal.getPDFRect())===mcGeo&&window.errors.length===0","normal Undo restores exact original after modal test, no runtime errors");
  Log("MODALCLIP TOTAL "+pass+" pass 0 fail");
 }
}
#endif
