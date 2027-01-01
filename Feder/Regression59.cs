#if TEST
using System.Text.Json;
using System.Diagnostics;
partial class Desk{
 async Task TestFeder59(){
  var t=active!;
  if(Path.GetFileName(t.FilePath)!="disposable.pdf")throw new Exception("Run feder59 on disposable.pdf only");
  async Task Need(string js,string label,int ms=10000){
   var clock=Stopwatch.StartNew();
   do {
    if(await t.Run("Boolean("+js+")")=="true"){Log("PASS "+label);return;}
    await Task.Delay(50);
   }while(clock.ElapsedMilliseconds<ms);
   throw new Exception(label+" failed: "+await t.Run(js));
  }
  async Task<double[]> Rect(string selector){
   var json=await t.Run("(()=>{const r=document.querySelector("+JsonSerializer.Serialize(selector)+").getBoundingClientRect();return [r.left,r.top,r.width,r.height]})()");
   return JsonSerializer.Deserialize<double[]>(json)!;
  }
  async Task Mouse(string type,double x,double y,int buttons=0,int clicks=1){
   await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y,button=type=="mouseMoved"?"none":"left",buttons,clickCount=clicks}));
  }
  async Task Click(double x,double y){await Mouse("mousePressed",x,y,1);await Mouse("mouseReleased",x,y);}
  async Task Button(string selector){var r=await Rect(selector);await Click(r[0]+r[2]/2,r[1]+r[3]/2);}
  async Task Key(string key,int vk){
   foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code=key,windowsVirtualKeyCode=vk}));
  }
  async Task Drag(double x,double y,double endX,double endY){
   await Mouse("mousePressed",x,y,1);
   for(int i=1;i<=8;i++){await Mouse("mouseMoved",x+(endX-x)*i/8,y+(endY-y)*i/8,1);await Task.Delay(16);}
   await Mouse("mouseReleased",endX,endY);
  }
  async Task Reopen(){
   var encoded=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
   await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(encoded)+"),c=>c.charCodeAt(0))})");
   await Need("PDFViewerApplication.pagesCount===1 && document.querySelector('.page .textLayer span') && document.querySelector('.page .annotationLayer')","saved PDF reopened");
   await t.Run("PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
   await Task.Delay(700);
  }
  async Task Save(){
   await Button("#write");
   await Need("!window.federBusy() && !window.federDirty(false) && document.querySelector('#status').dataset.state==='saved'","saved via native bridge");
  }
  const string editors="PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager";
  const string activeText=".freeTextEditor .internal[contenteditable=true]";
  const string selectedText=".freeTextEditor.selectedEditor .internal";
  const string orange="rgb(250, 121, 25)";
  await t.Run("PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
  await Task.Delay(300);
  // The setting is changed through the actual Settings controls.
  await Button("#prefs");await Button("[data-section=save]");
  await Need("document.querySelector('#auto') && !document.querySelector('#pref-save').hidden","autosave row exists");
  if(await t.Run("document.querySelector('#auto').checked")=="true")await Button("#auto");
  await Need("document.querySelector('#after').disabled && document.querySelector('[data-section=save]').dataset.auto==='aus'","autosave off disables interval");
  await Button("#okPrefs");await Need("localStorage.federAuto==='off'","autosave off stored");
  await Button("#textTool");await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===3","text mode");
  var page=await Rect(".page");
  double x=page[0]+page[2]*.19,y=page[1]+page[3]*.27;
  await Click(x,y);
  await Need("document.querySelector("+JsonSerializer.Serialize(activeText)+")","editable text created");
  await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="ABC Feder 5.9"}));
  await Key("Home",36);await Key("Delete",46);
  await Need("document.querySelector("+JsonSerializer.Serialize(activeText)+")?.innerText==='BC Feder 5.9'","Delete changes a character and keeps text box");
  await Button("#mouse");await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===0","mouse mode");
  await Save();await Reopen();
  const string oldText=".annotationLayer .freeTextAnnotation";
  await Need("document.querySelector("+JsonSerializer.Serialize(oldText)+")","stored text annotation present");
  var old=await Rect(oldText);
  await Click(old[0]+Math.Min(12,old[2]/2),old[1]+Math.Min(8,old[3]/2));
  await Need("document.querySelector("+JsonSerializer.Serialize(selectedText)+")","single click selects saved text");
  await Need("!document.querySelector("+JsonSerializer.Serialize(activeText)+")","single click does not start editing");
  await Button("#format .textdot[data-c='#fa7919']");
  await Need("getComputedStyle(document.querySelector("+JsonSerializer.Serialize(selectedText)+")).color==="+JsonSerializer.Serialize(orange),"selected whole text recolored without selecting characters");
  await Need("document.querySelector("+JsonSerializer.Serialize(selectedText)+").innerText==='BC Feder 5.9'","recolor preserves content");
  await Button("#mouse");await Save();await Reopen();
  await Need("(awaitable=>!!awaitable)(document.querySelector("+JsonSerializer.Serialize(oldText)+"))","recolored annotation reopened");
  var annotationColor=await t.Run("PDFViewerApplication.pdfDocument.getPage(1).then(p=>p.getAnnotations()).then(a=>a.map(v=>({text:v.contentsObj?.str,color:Array.from(v.defaultAppearanceData?.fontColor||[])})))");
  Log("Saved annotations "+annotationColor);
  // ExecuteScriptAsync does not await returned promises; resolve and poll explicitly.
  await t.Run("void PDFViewerApplication.pdfDocument.getPage(1).then(p=>p.getAnnotations()).then(a=>window.feder59Annotations=a.map(v=>({text:v.contentsObj?.str,color:Array.from(v.defaultAppearanceData?.fontColor||[])})))");
  await Need("window.feder59Annotations?.some(a=>a.text==='BC Feder 5.9'&&a.color.join(',')==='250,121,25')","persisted PDF text and orange base color");
  // Real marker stroke, native save, reopened annotation, eraser click.
  page=await Rect(".page");
  var mx=page[0]+page[2]*.25;var my=page[1]+page[3]*.60;var endX=page[0]+page[2]*.62;
  await Button("#mark");await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===9","marker mode");
  Log("Marker target "+await t.Run("JSON.stringify({viewport:[innerWidth,innerHeight],target:document.elementFromPoint("+mx.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+my.ToString(System.Globalization.CultureInfo.InvariantCulture)+")?.className,layer:document.querySelector('.page .textLayer').getBoundingClientRect().toJSON()})"));
  await Drag(mx,my,endX,my);
  await Need("Array.from("+editors+".getEditors(0)).some(e=>e.editorType==='highlight'&&!e.isEmpty()&&!e.deleted)","marker stroke created");
  await Button("#mouse");await Save();await Reopen();
  await Need("document.querySelector('.annotationLayer .highlightAnnotation,.annotationLayer .inkAnnotation')","saved marker reopens");
  await Button("#rub");await Need("PDFViewerApplication.pdfViewer.annotationEditorMode===15","eraser active");
  page=await Rect(".page");mx=page[0]+page[2]*.25;my=page[1]+page[3]*.60;endX=page[0]+page[2]*.62;
  Log("Marker target "+await t.Run("JSON.stringify({viewport:[innerWidth,innerHeight],target:document.elementFromPoint("+mx.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+my.ToString(System.Globalization.CultureInfo.InvariantCulture)+")?.className,layer:document.querySelector('.page .textLayer').getBoundingClientRect().toJSON()})"));
  await Drag(mx,my,endX,my);
  await Need("!Array.from("+editors+".getEditors(0)).some(e=>['highlight','ink'].includes(e.editorType)&&!e.isEmpty()&&!e.deleted)","marker erased");
  await Button("#mouse");await Save();await Reopen();
  await Need("!document.querySelector('.annotationLayer .highlightAnnotation,.annotationLayer .inkAnnotation')","erased marker no longer reopens");
  await Need("document.querySelector('.annotationLayer .freeTextAnnotation')","other text remains after erasing marker");
  await Need("Array.isArray(errors)&&errors.length===0","no WebView JavaScript exceptions");
  var math=new TabGroup{Name="Mathe",ColorIndex=4};
  Assign(t,math);
  var other=Add(null);var econ=new TabGroup{Name="Wirtschaft",ColorIndex=6};
  Assign(other,econ);SelectTab(t);await Task.Delay(250);
  var m=strip.TestGroupBox(math);var w=strip.TestGroupBox(econ);var tab=strip.TestTabBox(t);
  Log("Group widths "+m.Width+" "+w.Width);
  Bar("feder59-groups");
  strip.TestHover(new Point(tab.Right-16,tab.Top+tab.Height/2));
  await Task.Delay(80);Bar("feder59-x-hover");
  strip.TestHover(new Point(m.Left+10,m.Top+m.Height/2));
  await Task.Delay(80);Bar("feder59-group-hover");
  Log("PASS native group/hover screenshots (inspect pixels visually)");
  Log("PASS Feder 5.9 regression sequence");
 }
}
#endif
