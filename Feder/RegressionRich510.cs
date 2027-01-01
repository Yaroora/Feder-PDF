#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestRich510(){
  var t=active!;
  int pass=0,fail=0;
  async Task<bool> Wait(string js,int timeout=4000){var end=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true")return true;await Task.Delay(60);}while(Environment.TickCount64<end);return false;}
  async Task Need(string js,string label,int timeout=4000){bool ok=await Wait(js,timeout);Log((ok?"PASS ":"FAIL ")+label);if(ok)pass++;else{fail++;Log(await t.Run("JSON.stringify({errors,mode:PDFViewerApplication.pdfViewer.annotationEditorMode,notice:document.querySelector('#notice')?.textContent})"));}}
  async Task Click(string id)=>await t.Run("document.getElementById("+JsonSerializer.Serialize(id)+").click()");
  async Task<double[]> Pos(string sel)=>JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector("+JsonSerializer.Serialize(sel)+").getBoundingClientRect();return [r.left,r.top,r.width,r.height]})()"))!;
  async Task Mouse(string type,double x,double y,int buttons=0,string button="left"){await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y,button=type=="mouseMoved"?"none":button,buttons,clickCount=type=="mouseMoved"?0:1}));}
  async Task Drag(double x,double y,double xx,double yy,string btn="left"){int buttons=btn=="right"?2:1;await Mouse("mousePressed",x,y,buttons,btn);for(int i=1;i<=8;i++)await Mouse("mouseMoved",x+(xx-x)*i/8,y+(yy-y)*i/8,buttons,btn);await Mouse("mouseReleased",xx,yy,0,btn);}
  async Task Key(string key,int vk){foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code=key,windowsVirtualKeyCode=vk}));}
  const string M="PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager";
  const string V="PDFViewerApplication.pdfViewer";
  const string one="document.querySelectorAll('#fed button:is(#mouse,#pen,#mark,#rub,#cut,#shapes,#rule,#textTool,#sign)[aria-pressed=true]').length===1";
  await t.Run("console.error=(...args)=>errors.push(args.map(a=>a?.stack||String(a)).join(' '));localStorage.federAuto='off';"+V+".currentScaleValue='page-fit'");
  await Task.Delay(900);
  await Need("document.querySelectorAll('.freeTextAnnotation').length===2","two external FreeText annotations present");
  await Snap("rich-before");
  await Click("shapes");await Need(V+".annotationEditorMode===15 && "+M+".getLayer(0)?.federReady?.()","mode transition complete");
  await Need(one,"shapes exclusive");
  await Need("Array.from("+M+".getEditors(0)).filter(e=>e.editorType==='ink'&&!e.deleted).length>=1","existing ink promoted");
  await Need("Array.from("+M+".getEditors(0)).filter(e=>e.editorType==='highlight'&&!e.deleted).length>=1","existing highlight promoted");
  await Need("Array.from("+M+".getEditors(0)).filter(e=>e.editorType==='freetext'&&!e.deleted).length===2","both external text annotations promoted");
  await Snap("rich-shapes");
  await Click("mouse");await Need(V+".annotationEditorMode===0 && "+one,"mouse mode exclusive");await Task.Delay(650);await Snap("rich-mouse");
  await Click("textTool");await Need(V+".annotationEditorMode===3 && "+one,"text mode exclusive");await Task.Delay(650);await Snap("rich-text");
  await Click("mouse");await Task.Delay(500);
  // Rapid requests must not resurrect pen after explicitly choosing mouse.
  await t.Run("document.getElementById('pen').click();document.getElementById('mouse').click()");
  await Task.Delay(800);await Need(V+".annotationEditorMode===0 && "+M+".getMode()===0 && "+one,"rapid pen to mouse remains mouse");
  var r=await Pos(".page");
  // Select saved objects with right mouse starting from pen, ensure group selection stays active.
  await Click("pen");await Task.Delay(350);
  await Drag(r[0]+r[2]*.05,r[1]+r[3]*.06,r[0]+r[2]*.95,r[1]+r[3]*.64,"right");
  await Need("document.querySelectorAll('.federChosen').length>=3 && document.querySelector('#mouse').getAttribute('aria-pressed')==='true' && "+one,"right drag selects saved objects once, mouse only");
  await Snap("rich-selected");await Click("mouse");await Task.Delay(650);
  // Pick the external ink with a non-palette RGB color, then create each shape.
  var ink=await Pos(".inkAnnotation");
  await Mouse("mousePressed",ink[0]+ink[2]/2,ink[1]+ink[3]/2,1);await Mouse("mouseReleased",ink[0]+ink[2]/2,ink[1]+ink[3]/2);await Task.Delay(700);
  await Click("shapes");await Click("draw_minus");await Need(V+".annotationEditorMode===15","shape mode after imported custom color");
  r=await Pos(".page");int before=int.Parse(await t.Run("Array.from("+M+".getEditors(0)).filter(e=>e.editorType==='ink'&&!e.deleted&&!e.isEmpty()).length"));
  await Drag(r[0]+r[2]*.22,r[1]+r[3]*.78,r[0]+r[2]*.5,r[1]+r[3]*.78);
  await Need("Array.from("+M+".getEditors(0)).filter(e=>e.editorType==='ink'&&!e.deleted&&!e.isEmpty()).length>"+before,"line after external color");
  await Click("mouse");await Task.Delay(400);
  // Click and delete second external FreeText, whose appearance lacks extractable text but /Contents is present.
  var loc=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let el=[...document.querySelectorAll('.freeTextAnnotation')].at(-1);let x=el.getBoundingClientRect();return [x.left,x.top,x.width,x.height]})()"))!;
  await Mouse("mousePressed",loc[0]+loc[2]/2,loc[1]+loc[3]/2,1);await Mouse("mouseReleased",loc[0]+loc[2]/2,loc[1]+loc[3]/2);
  await Need("!!document.querySelector('.freeTextEditor.selectedEditor')","external fallback text selected");
  await Key("Delete",46);await Task.Delay(500);
  await Need("window.federDirty(false)","external text deletion dirty");
  await Click("write");await Need("!window.federBusy()&&!window.federDirty(false)","native save complete",15000);
  var encoded=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(encoded)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pagesCount===1 && !!document.querySelector('.annotationLayer')","saved rich PDF reopened",12000);
  await t.Run("void PDFViewerApplication.pdfDocument.getPage(1).then(p=>p.getAnnotations()).then(a=>window.richAnn=a.map(x=>({type:x.subtype||x.annotationType,text:x.contentsObj?.str,id:x.id})))");
  await Need("Array.isArray(window.richAnn)","saved annotations parsed");Log("ANN "+await t.Run("window.richAnn"));
  await Need("window.richAnn?.filter(x=>x.type==='FreeText'||x.type===3).length===1","one external text deleted, other retained");
  await Need("window.richAnn?.filter(x=>x.type==='Ink'||x.type===15).length>=2","existing and new line saved");
  await Need("window.richAnn?.some(x=>x.type==='Highlight'||x.type===9)","existing highlight retained");
  await Snap("rich-reopened");Log("RICH "+pass+" pass "+fail+" fail");Log("ERRORS "+await t.Run("errors"));
 }
}
#endif
