#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestClipboard5104(){
  var t=active!;int passed=0,failed=0;
  async Task<bool> Wait(string js,int timeout=5000){long until=Environment.TickCount64+timeout;do{if(await t.Run("Boolean("+js+")")=="true")return true;await Task.Delay(80);}while(Environment.TickCount64<until);return false;}
  async Task Need(string js,string label,int timeout=1200){bool ok=await Wait(js,timeout);Log((ok?"PASS ":"FAIL ")+label);if(ok)passed++;else{failed++;Log(await t.Run("JSON.stringify({html:document.activeElement?.innerHTML,text:document.activeElement?.innerText,sel:getSelection()?.toString(),sup:document.queryCommandState('superscript'),sub:document.queryCommandState('subscript'),errors})"));}}
  const string box="document.activeElement";
  await t.Run("localStorage.federAuto='off';PDFViewerApplication.pdfViewer.currentScaleValue='page-fit'");
  await Task.Delay(900);
  async Task NewAt(double y,double x=.25){
   var old=await t.Run("document.querySelectorAll('.freeTextEditor').length");
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{let r=document.querySelector('.page').getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   for(int i=1;i<=2;i++)foreach(var type in new[]{"mousePressed","mouseReleased"})
    await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,modifiers=2,clickCount=i}));
   if(!await Wait("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')&&document.querySelectorAll('.freeTextEditor').length>"+old))throw new Exception("New text field failed: "+await t.Run("document.activeElement.className"));
  }
  async Task Type(string s)=>await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text=s}));
  async Task Toggle(string id)=>await t.Run("document.getElementById("+JsonSerializer.Serialize(id)+").click()");
  async Task Space(){foreach(var type in new[]{"keyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key=" ",code="Space",text=type=="keyDown"?" ":"",windowsVirtualKeyCode=32,nativeVirtualKeyCode=32}));}
  async Task Copy(string selection)=>await t.Run("(()=>{const r=document.createRange();"+selection+";const s=getSelection();s.removeAllRanges();s.addRange(r);const d=new DataTransfer();document.activeElement.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.testClipboard={html:d.getData('text/html'),plain:d.getData('text/plain')};return testClipboard})()");
  async Task Paste()=>await t.Run("(()=>{const d=new DataTransfer();d.setData('text/html',testClipboard.html);d.setData('text/plain',testClipboard.plain);document.activeElement.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}));return document.activeElement.innerHTML})()");
  await NewAt(.12);await Type("H");await Toggle("subscript");await Type("2");await Toggle("subscript");await Type("O");
  await Need(box+".innerText==='H2O'&&readRuns("+box+").some(a=>a[0]===2&&(a[1]&0x40000000))","formatted source H2O");
  await Copy("r.selectNodeContents(document.activeElement)");
  await Need("testClipboard.plain==='H2O'&&testClipboard.html.includes('<sub>2</sub>')","HTML and plain clipboard formats for mixed selection");
  await NewAt(.25);await Paste();
  await Need(box+".innerText==='H2O'&&readRuns("+box+").some(a=>a[0]===2&&(a[1]&0x40000000))","paste into new field preserves subscript");
  await Copy("r.selectNodeContents(document.activeElement.querySelector('sub'))");
  await Need("testClipboard.plain==='2'&&testClipboard.html.includes('<sub>2</sub>')","selection entirely inside subscript retains ancestor");
  await NewAt(.36);await Paste();
  await Need(box+".innerText==='2'&&readRuns("+box+").some(a=>a[0]===1&&(a[1]&0x40000000))","only subscript pasted into new field");
  await NewAt(.47);await Type("16");await Toggle("superscript");await Type("1");await Type("2");await Type("3");await Type("4");
  await Need("document.queryCommandState('superscript')&&readRuns("+box+").some(a=>a[0]===6&&(a[1]&0x20000000))","four digits remain superscript");
  await Space();await Type("abc");
  await Need(box+".innerText==='161234 abc'&&!document.queryCommandState('superscript')&&JSON.stringify(readRuns("+box+"))===JSON.stringify([[2,0],[6,0x20000000],[10,0]])","space exits superscript before next word");
  await Copy("r.selectNodeContents(document.activeElement)");
  await NewAt(.58);await Paste();
  await Need(box+".innerText==='161234 abc'&&readRuns("+box+").some(a=>a[0]===6&&(a[1]&0x20000000))","superscript and normal text copy");
  await NewAt(.69);await Type("O");await Toggle("subscript");await Type("2");await Space();await Type("abc");
  await Need(box+".innerText==='O2 abc'&&!document.queryCommandState('subscript')&&JSON.stringify(readRuns("+box+"))===JSON.stringify([[1,0],[2,0x40000000],[6,0]])","space exits subscript before next word");
  await t.Run("(()=>{let d=new DataTransfer();d.setData('text/plain','plain');d.setData('text/html','<img src=x onerror=alert(1)><b>plain</b>');document.activeElement.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}));return true})()");
  await Need(box+".innerText.endsWith('plain')&&!"+box+".querySelector('img,b')","unmarked external HTML remains plain text");
  // A mixed-format multiline selection must preserve both text and inline formatting.
  await NewAt(.12,.56);await Type("A");await Toggle("bold");await Type("B");await Toggle("italic");await Type("C");await Toggle("italic");await Toggle("bold");
  await t.Run("document.execCommand('insertParagraph')");
  await Type("D");await t.Run("document.execCommand('foreColor',false,'#cc1122')");await Type("E");
  await t.Run("window.expectedMixed={text:document.activeElement.innerText,runs:readRuns(document.activeElement)}");
  await Need("expectedMixed.text==='ABC\\nDE'&&expectedMixed.runs.some(r=>r[1]&1)&&expectedMixed.runs.some(r=>r[1]&8)&&expectedMixed.runs.some(r=>r[1]&16)","multiline bold italic color source");
  await Copy("r.selectNodeContents(document.activeElement)");
  await NewAt(.25,.56);await Paste();
  await Need(box+".innerText===expectedMixed.text&&JSON.stringify(readRuns("+box+"))===JSON.stringify(expectedMixed.runs)","multiline bold italic color paste");
  await t.Run("(()=>{const b=document.activeElement.querySelector('b');const r=document.createRange();r.selectNodeContents(b);const s=getSelection();s.removeAllRanges();s.addRange(r);const d=new DataTransfer();document.activeElement.dispatchEvent(new ClipboardEvent('cut',{clipboardData:d,bubbles:true,cancelable:true}));window.testClipboard={html:d.getData('text/html'),plain:d.getData('text/plain')};return testClipboard})()");
  await Need("testClipboard.plain.includes('B')&&!document.activeElement.innerText.includes('B')","rich cut removes selection and preserves clipboard");
  await NewAt(.36,.56);await Paste();
  await Need(box+".innerText===testClipboard.plain&&readRuns("+box+").some(r=>r[1]&1)","rich cut pastes bold text");
  await t.Run("(()=>{const d=new DataTransfer();d.setData('text/plain','Safe');d.setData('text/html','<div data-feder-rich-clipboard=\"1\"><img src=x onerror=alert(1)><script>window.maliciousRan=true</script><sup>Safe</sup></div>');document.activeElement.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}));return true})()");
  await Need(box+".innerText.endsWith('Safe')&&!window.maliciousRan&&!"+box+".querySelector('img,script')","marked HTML sanitized and safe script styling retained");

  await t.Run("document.getElementById('mouse').click();document.getElementById('write').click()");
  await Need("!window.federBusy()&&!window.federDirty(false)","PDF save succeeds",15000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pagesCount===1&&!!document.querySelector('.annotationLayer')","saved PDF reopens",15000);
  await t.Run("void PDFViewerApplication.pdfDocument.getPage(1).then(p=>p.getAnnotations()).then(a=>window.clipAnn=a.filter(x=>x.subtype==='FreeText').map(x=>({text:x.contentsObj?.str,style:x.federStyle})))");
  await Need("window.clipAnn?.length===9","nine edited annotations persisted",10000);
  Log("ANN "+await t.Run("window.clipAnn"));
  await Need("window.clipAnn?.filter(a=>a.text==='H2O'&&a.style?.some(r=>r[1]&0x40000000)).length===2","original and copied rich H2O persisted");
  await Need("window.clipAnn?.filter(a=>a.text==='161234 abc'&&a.style?.some(r=>r[1]&0x20000000)).length===2","original and copied superscript persisted");
  Log("CLIPBOARD TOTAL "+passed+" pass "+failed+" fail");
 }
}
#endif
