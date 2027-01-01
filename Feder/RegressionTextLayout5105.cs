#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestTextLayout5105(){
  var t=active!;int pass=0,fail=0;
  async Task Need(string js,string label,int timeout=6000){var end=Environment.TickCount64+timeout;bool ok=false;do{if(await t.Run("Boolean("+js+")")=="true"){ok=true;break;}await Task.Delay(80);}while(Environment.TickCount64<end);Log((ok?"PASS ":"FAIL ")+"TEXT LAYOUT "+label);if(ok)pass++;else{fail++;Log(await t.Run("JSON.stringify({errors,notice:document.querySelector('#notice')?.textContent,dirty:federDirty(false)})"));}}
  await t.Run("localStorage.federAuto='off';PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
  await Task.Delay(700);
  async Task NewAt(double x,double y){
   var old=await t.Run("document.querySelectorAll('.freeTextEditor').length");
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector('.page').getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   for(int i=1;i<=2;i++)foreach(var type in new[]{"mousePressed","mouseReleased"})
    await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,modifiers=2,clickCount=i}));
   await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')&&document.querySelectorAll('.freeTextEditor').length>"+old,"new field");
  }
  async Task Type(string s)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text=s}));
  string formula="2 C\u2082H\u2086 + 5 O\u2082 \u2192 4 CO\u2082 + 6 H\u2082O";
  await NewAt(.18,.24);await Type(formula);
  await Need("document.activeElement.innerText==="+JsonSerializer.Serialize(formula)+"&&!document.activeElement.closest('.freeTextEditor').federEditor.serialize(true).federSoftWrap","formula remains one live line");
  await t.Run("document.getElementById('mouse').click()");
  await NewAt(.18,.43);await Type("This narrow field wraps its words without clipping any text.");
  await t.Run("document.activeElement.closest('.freeTextEditor').federEditor.federSetWidth(125)");
  await Need("document.activeElement.closest('.freeTextEditor').federEditor.serialize(true).federWidth===125","fixed width preserved");
  await t.Run("document.getElementById('mouse').click()");
  await NewAt(.18,.67);await Type("First line");await t.Run("document.execCommand('insertParagraph')");await Type("Second line");
  await Need("document.activeElement.innerText==='First line\\nSecond line'","explicit line break preserved");
  await t.Run("document.getElementById('mouse').click();document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)","save succeeds",15000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pagesCount===1&&!!document.querySelector('.annotationLayer')","reopen succeeds",15000);
  await t.Run("void (async()=>window.textLayoutAnn=(await (await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations()).filter(a=>a.subtype==='FreeText').map(a=>({text:a.contentsObj?.str,lines:a.textContent,rect:a.rect,font:a.defaultAppearanceData?.fontSize,width:a.federWidth})))()");
  await Need("window.textLayoutAnn?.length===3","all three fields saved");
  await Need("textLayoutAnn.some(a=>a.text==="+JsonSerializer.Serialize(formula)+"&&a.lines.length===1&&a.lines[0]===a.text)","formula appearance is a complete single line");
  await Need("textLayoutAnn.some(a=>a.width===125&&a.lines.length>=2&&a.lines.join('').replace(/\\s/g,'')===a.text.replace(/\\s/g,''))","fixed width wraps without loss");
  await Need("textLayoutAnn.some(a=>a.text==='First line\\nSecond line'&&a.lines.length===2&&a.lines[1]==='Second line')","explicit multiline appearance preserved");
  Log(await t.Run("JSON.stringify(textLayoutAnn)"));
  Log("TEXT LAYOUT TOTAL "+pass+" pass "+fail+" fail");
 }
}
#endif
