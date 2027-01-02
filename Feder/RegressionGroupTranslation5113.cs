#if TEST
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
 async Task TestGroupTranslation5113(){
  var t=active!;int pass=0,fail=0;
  if(Path.GetFileName(t.FilePath)!="group-meta-5113.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase)||Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(t.FilePath!)))!="ECC5D5FCE12B03AD84CE22F41501CD447C3453FA45C2F61463CFBC7FA423D4D3")throw new Exception("Requires the fresh isolated generated group metadata fixture");
  async Task Need(string js,string label,int timeout=10000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS GROUPMETA "+label);pass++;return;}await Task.Delay(50);}while(Environment.TickCount64<end);throw new Exception("FAIL GROUPMETA "+label+" "+await t.Run("JSON.stringify({errors:window.errors,mode:PDFViewerApplication.pdfViewer.annotationEditorMode,notice:document.querySelector('#notice')?.textContent,meta:window.gmMeta})"));}
  async Task Check(string js,string label){bool ok=await t.Run("Boolean("+js+")")=="true";Log((ok?"PASS GROUPMETA ":"FAIL GROUPMETA ")+label);if(ok)pass++;else fail++;}
  await t.Run("""
   window.gmV=PDFViewerApplication.pdfViewer;window.gmU=()=>gmV._layerProperties.annotationEditorUIManager;window.gmChosen=()=>[...gmU().getEditors(0)].filter(e=>e.div?.classList.contains('federChosen'));
   window.gmSnapshot=async()=> (await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations()).map(a=>({id:a.id,type:a.subtype,text:a.contentsObj?.str??null,author:a.titleObj?.str??null,rect:a.rect,color:a.color?Array.from(a.color):null,font:a.defaultAppearanceData?{name:a.defaultAppearanceData.fontName,size:a.defaultAppearanceData.fontSize,color:Array.from(a.defaultAppearanceData.fontColor)}:null,border:a.borderStyle?.width??null,ink:a.inkLists??null})).sort((a,b)=>a.id.localeCompare(b.id));
   window.gmGeometry=list=>JSON.stringify(list.map(e=>({id:e.id,rect:e.getPDFRect(),draw:e.serializeDraw?.(true)??null})).sort((a,b)=>a.id.localeCompare(b.id)));
   localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));gmV.currentScaleValue='page-fit';gmV.currentPageNumber=1;document.getElementById('mouse').click();void(async()=>window.gmMeta=await gmSnapshot())();
   """);
  await Need("gmMeta?.length===3&&gmMeta.every(a=>a.author?.startsWith('Feder QA'))&&gmMeta.some(a=>a.type==='Ink'&&a.text==='Imported ink comment')","real imported text/ink metadata parsed");
  await Task.Delay(600);await t.Run("window.gmInitial=gmMeta");
  async Task Drag(double[] a,double[] b,string button){var mask=button=="right"?2:1;await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mousePressed",x=a[0],y=a[1],button,buttons=mask,clickCount=1}));for(int i=1;i<=8;i++){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseMoved",x=a[0]+(b[0]-a[0])*i/8,y=a[1]+(b[1]-a[1])*i/8,button="none",buttons=mask}));await Task.Delay(12);}await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseReleased",x=b[0],y=b[1],button,buttons=0,clickCount=1}));}
  async Task SelectAll(){
   bool initialMax=WindowState==FormWindowState.Maximized;
   for(int attempt=0;attempt<3;attempt++){
    if(attempt>0){
     // Reset any partial selection before repeating the actual pointer gesture.
     await t.Run("document.getElementById('mouse').click()");await Task.Delay(200);
     if(attempt==2&&initialMax){
      Log("GROUP POINTER MAXIMIZED FAILURE: two actual gestures failed. Restoring normal geometry for diagnostic only; this is not a maximized pass.");fail++;
      WindowState=FormWindowState.Normal;var area=Screen.FromControl(this).WorkingArea;var w=Math.Min(1320,area.Width);var h=Math.Min(910,area.Height);Bounds=new Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);await Task.Delay(500);
      await t.Run("gmV.currentScaleValue='page-fit';gmV.currentPageNumber=1;gmV.update()");
     }
    }
    await t.Run("document.getElementById('pen').click()");
    await Need("gmV.annotationEditorMode===15&&gmU().getMode()===15&&!federBusy()&&gmU().getLayer(0)?.federReady?.()!==false&&!gmU().getLayer(0)?.div?.classList.contains('nonEditing')&&[...gmU().getEditors(0)].filter(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected).length===3","three imported editors promoted before right-drag");
    await Task.Delay(180);
    var rect=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const p=document.querySelector('.page'),pr=p.getBoundingClientRect(),v=gmV.container.getBoundingClientRect(),rs=[...gmU().getEditors(0)].filter(e=>e.annotationElementId&&!e.deleted&&!e.isEmpty()&&e.div?.isConnected).map(e=>e.div.getBoundingClientRect());const l=Math.min(...rs.map(r=>r.left)),u=Math.min(...rs.map(r=>r.top)),r=Math.max(...rs.map(r=>r.right)),b=Math.max(...rs.map(r=>r.bottom));const left=Math.max(pr.left+2,v.left+2),top=Math.max(pr.top+2,v.top+2),right=Math.min(pr.right-2,v.right-2),bottom=Math.min(pr.bottom-2,v.bottom-2);const hit=(x,y)=>{const e=document.elementFromPoint(x,y);return e?.closest('.page')===p&&!e.closest('.freeTextEditor,.freeTextAnnotation,.inkEditor,.inkAnnotation,.highlightEditor,.highlightAnnotation,#multiBox')};for(const pad of [14,22,32,48,60]){const x=Math.max(left,l-pad),y=Math.max(top,u-pad),x2=Math.min(right,r+pad),y2=Math.min(bottom,b+pad);if(x<l-2&&y<u-2&&x2>r+2&&y2>b+2&&hit(x,y))return [x,y,x2,y2]}return [Math.max(left,l-12),Math.max(top,u-12),Math.min(right,r+12),Math.min(bottom,b+12)]})()"))!;
    await t.Run("window.gmTrace=[];window.gmTraceFns=[];for(const k of ['pointerdown','pointermove','pointerup','lostpointercapture']){const fn=e=>gmTrace.push({k,x:e.clientX,y:e.clientY,button:e.button,buttons:e.buttons,page:e.target?.closest?.('.page')?.dataset.pageNumber,cls:String(e.target?.className?.baseVal??e.target?.className??e.target?.nodeName),trusted:e.isTrusted});window.addEventListener(k,fn,true);gmTraceFns.push(()=>window.removeEventListener(k,fn,true))}");
    Log("GROUP POINTER "+WindowState+" attempt="+attempt+" rect="+JsonSerializer.Serialize(rect)+" hit="+await t.Run("(()=>{const e=document.elementFromPoint("+JsonSerializer.Serialize(rect[0])+","+JsonSerializer.Serialize(rect[1])+");return JSON.stringify({cls:String(e?.className?.baseVal??e?.className??e?.nodeName),page:e?.closest('.page')?.dataset.pageNumber,viewport:[innerWidth,innerHeight,devicePixelRatio]})})()"));
    try{await Drag(new[]{rect[0],rect[1]},new[]{rect[2],rect[3]},"right");for(int i=0;i<60;i++){if(await t.Run("gmChosen().length===3&&!!document.getElementById('multiBox')")=="true"){Log("PASS GROUP POINTER real right-drag selects all three imported editors");pass++;return;}await Task.Delay(50);}}
    finally{Log("GROUP POINTER TRACE "+await t.Run("JSON.stringify({events:gmTrace,chosen:gmChosen().length,box:!!document.getElementById('multiBox'),errors:window.errors,notice:document.querySelector('#notice')?.textContent})"));await t.Run("gmTraceFns.forEach(f=>f())");}
   }
   throw new Exception("Actual right-drag could not select all three imported editors; see hit and pointer trace.");
  }
  await SelectAll();
  await t.Run("window.gmBefore=gmChosen();window.gmBeforeGeom=gmGeometry(gmBefore);window.gmBoxBefore=document.getElementById('multiBox').getBoundingClientRect().left");
  var center=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=document.getElementById('multiBox').getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()"))!;
  await Drag(center,new[]{center[0]+24,center[1]+15},"left");
  await Need("gmChosen().length===3&&document.getElementById('multiBox')?.getBoundingClientRect().left>gmBoxBefore+10","genuine group translation visibly moved");
  await t.Run("window.gmAfter=gmChosen();window.gmAfterGeom=gmGeometry(gmAfter)");
  // Soft assertions deliberately let the original build continue to native save so its identity/metadata loss can be observed.
  await Check("gmBefore.every(e=>gmAfter.includes(e)&&!e.deleted&&e.annotationElementId)","all imported editor references and annotation IDs retained");
  await Check("gmAfterGeom!==gmBeforeGeom","group geometry changed");
  await t.Run("gmU().undo()");
  await Need("gmBefore.every(e=>[...gmU().getEditors(0)].includes(e)&&!e.deleted)&&gmGeometry(gmBefore)===gmBeforeGeom","one undo restores all original editors and exact geometry");
  await t.Run("gmU().redo()");
  await Need("gmAfter.every(e=>[...gmU().getEditors(0)].includes(e)&&!e.deleted)&&gmGeometry(gmAfter)===gmAfterGeom","one redo restores all translated geometry");
  await t.Run("document.getElementById('mouse').click()");await Need("gmV.annotationEditorMode===0&&gmU().getMode()===0","mouse tool ready before native save");
  await t.Run("document.getElementById('write').click()");await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","actual native save",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));await t.Run("window.gmOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");await Need("PDFViewerApplication.pdfDocument!==gmOld&&PDFViewerApplication.pagesCount===1&&document.querySelector('.page .annotationLayer')","exact written PDF reopened",20000);await t.Run("window.gmMeta=null;void(async()=>gmMeta=await gmSnapshot())()");await Need("gmMeta?.length===3","three annotations persisted without duplicates");Log("GROUPMETA SAVED "+await t.Run("JSON.stringify({before:gmInitial,after:gmMeta})"));
  await Check("gmInitial.every(a=>gmMeta.some(b=>a.id===b.id&&a.type===b.type&&a.author===b.author&&a.text===b.text&&JSON.stringify(a.color)===JSON.stringify(b.color)&&JSON.stringify(a.font)===JSON.stringify(b.font)&&a.border===b.border))","exact original PDF IDs, authors, comment/text, color/font and border preserved");
  await Check("gmInitial.every(a=>gmMeta.some(b=>a.id===b.id&&JSON.stringify(a.rect)!==JSON.stringify(b.rect)))","all original annotation rectangles translated in saved PDF");
  await Need("window.errors.length===0","no runtime errors");Log("GROUPMETA TOTAL "+pass+" pass "+fail+" fail");if(fail!=0)throw new Exception("Group identity/metadata regression");
 }
}
#endif
