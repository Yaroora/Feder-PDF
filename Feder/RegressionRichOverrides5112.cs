#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestRichOverrides5112(){
  var t=active!;int pass=0;
  bool observe=File.ReadAllText("step32").Trim()=="richoverrideobserve5112";
  if(Path.GetFileName(t.FilePath)!="rich-override-5112.pdf"||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(t.FilePath!)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("Requires fresh synthetic rich-override-5112.pdf");
  async Task Need(string js,string label,int timeout=10000){
   var end=Environment.TickCount64+timeout;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS RICHOVERRIDE "+label);pass++;return;}await Task.Delay(60);}while(Environment.TickCount64<end);
   throw new Exception("FAIL RICHOVERRIDE "+label+" "+await t.Run("JSON.stringify({mode:roV.annotationEditorMode,active:document.activeElement?.className,html:window.roBox?.innerHTML,text:window.roBox?.innerText,runs:window.roBox&&readRuns(roBox),css:window.roBox&&Array.from(roBox.querySelectorAll('span'),e=>({text:e.textContent,style:e.style.cssText,cls:e.className,weight:getComputedStyle(e).fontWeight,italic:getComputedStyle(e).fontStyle})),csp:window.roCsp,selection:getSelection()?.toString(),meta:window.roMeta,errors:window.errors})"));
  }
  async Task Click(double x,double y){
   var xy=JsonSerializer.Deserialize<double[]>(await t.Run("(()=>{const r=roV.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*"+x.ToString(System.Globalization.CultureInfo.InvariantCulture)+",r.top+r.height*"+y.ToString(System.Globalization.CultureInfo.InvariantCulture)+"]})()"))!;
   foreach(var type in new[]{"mousePressed","mouseReleased"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
  }
  async Task Key(string key,int vk,int modifiers=0){
   foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code="Key"+key.ToUpperInvariant(),windowsVirtualKeyCode=vk,modifiers}));
  }
  async Task MouseMode(){
   await t.Run("document.getElementById('mouse').click()");
   await Need("roV.annotationEditorMode===0&&roU().getMode()===0&&!roU().hasSelection","Mouse mode settles before next editor");
  }
  async Task NewAt(double x,double y){
   await MouseMode();var before=int.Parse(await t.Run("[...roU().getEditors(0)].filter(e=>e.editorType==='freetext'&&!e.deleted).length"));
   await t.Run("document.getElementById('textTool').click()");
   await Need("roV.annotationEditorMode===3&&roU().getMode()===3&&roU().getLayer(0)?.federTextReady()","Text mode ready");
   await Click(x,y);
   await Need("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')","real pointer creates new text input");
   await t.Run("window.roBox=document.activeElement;window.roEditor=roBox.closest('.freeTextEditor').federEditor");
   await Need("[...roU().getEditors(0)].filter(e=>e.editorType==='freetext'&&!e.deleted).length==="+(before+1),"one independent editor created");
  }
  async Task Copy(string selection){
   await t.Run("(()=>{const r=document.createRange();"+selection+";const sel=getSelection();sel.removeAllRanges();sel.addRange(r);const d=new DataTransfer();roBox.dispatchEvent(new ClipboardEvent('copy',{clipboardData:d,bubbles:true,cancelable:true}));window.roClipboard={plain:d.getData('text/plain'),html:d.getData('text/html'),rich:d.getData('application/x-feder-rich-text')};})()");
  }
  async Task Paste(){
   // Standard HTML survives inter-tab clipboard transport; exercise same fallback.
   await t.Run("(()=>{const d=new DataTransfer();d.setData('text/plain',roClipboard.plain);d.setData('text/html',roClipboard.html);roBox.dispatchEvent(new ClipboardEvent('paste',{clipboardData:d,bubbles:true,cancelable:true}));})()");
  }
  await t.Run("window.roV=PDFViewerApplication.pdfViewer;window.roU=()=>roV._layerProperties.annotationEditorUIManager;localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));roV.currentScaleValue='page-fit';roV.currentPageNumber=1");
  await Need("roV.currentPageNumber===1&&roV.getPageView(0).renderingState===3","synthetic PDF ready");
  await NewAt(.18,.18);
  const string html="<div><b><i>A<span data-qa-reset='both'>B</span>C</i></b><u><span>D</span></u><strike>E</strike><sup>F</sup><sub>G</sub><font color='#cc1122'>H</font></div><div><b>J<span data-qa-reset='weight'>K</span>L</b><i>M<span data-qa-reset='italic'>N</span>O</i></div>";
  // Fixed synthetic editor DOM (not an external clipboard or real document).
  // Using explicit nested normal spans ensures the actual CSS case is tested
  // even if Chromium canonicalizes equivalent execCommand markup differently.
  // style-src 'self' rejects style attributes parsed through innerHTML.
  // Apply the source reset through actual CSSOM, as browser editing does.
  await t.Run("window.roCsp=[];document.addEventListener('securitypolicyviolation',e=>roCsp.push([e.violatedDirective,e.blockedURI]));roBox.innerHTML="+JsonSerializer.Serialize(html)+";for(const n of roBox.querySelectorAll('[data-qa-reset]')){if(n.dataset.qaReset!=='italic')n.style.fontWeight='normal';if(n.dataset.qaReset!=='weight')n.style.fontStyle='normal'}roBox.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText'}));window.roExpectedText='ABCDEFGH\\nJKLMNO';window.roExpectedRuns=[[1,9],[2,0],[3,9],[4,2],[5,4],[6,0x20000000],[7,0x40000000],[8,16|(0xcc<<21)|(0x11<<13)|(0x22<<5)],[9,1],[10,0],[11,1],[12,8],[13,0],[14,8]]");
  Log("RICHOVERRIDE CSSOM "+await t.Run("JSON.stringify(Array.from(roBox.querySelectorAll('[data-qa-reset]'),e=>({text:e.textContent,style:e.style.cssText,weight:getComputedStyle(e).fontWeight,italic:getComputedStyle(e).fontStyle})))"));
  await Need("roBox.innerText===roExpectedText&&getComputedStyle(roBox.querySelector('b i span')).fontWeight==='400'&&getComputedStyle(roBox.querySelector('b i span')).fontStyle==='normal'","actual WebView computed CSS shows B normal within outer bold italic");
  if(observe){await Need("readRuns(roBox)[0][0]===3&&readRuns(roBox)[0][1]===9","released serialization mislabels visibly normal B as bold italic");Log("RICHOVERRIDE BASELINE TOTAL "+pass+" pass; defect reproduced");return;}
  await Need("JSON.stringify(readRuns(roBox))===JSON.stringify(roExpectedRuns)","actual live effective runs match exact expected style, color and scripts");
  await Copy("r.selectNodeContents(roBox)");
  await Need("roClipboard.plain.replace(/\\s/g,'')==='ABCDEFGHJKLMNO'&&roClipboard.html.includes('federNormalWeight')&&roClipboard.html.includes('federNormalItalic')","multiline clipboard includes supported explicit resets");
  await NewAt(.18,.39);await Paste();
  await Need("roBox.innerText===roExpectedText&&JSON.stringify(readRuns(roBox))===JSON.stringify(roExpectedRuns)&&getComputedStyle(roBox.querySelector('.federNormalWeight')).fontWeight==='400'&&getComputedStyle(roBox.querySelector('.federNormalItalic')).fontStyle==='normal'","actual paste into independent field retains exact multiline text and mixed formatting");
  // Browser undo/redo of the real paste while input is still active.
  await Key("z",90,2);
  await Need("roEditor.isInEditMode()&&roBox.innerText.trim()===''","Ctrl+Z undoes actual paste without leaving text input");
  await Key("y",89,2);
  await Need("roBox.innerText===roExpectedText&&JSON.stringify(readRuns(roBox))===JSON.stringify(roExpectedRuns)","Ctrl+Y redoes paste with exact rich runs");
  // Select B inside the explicitly normal span then copy only that character.
  await Copy("const w=document.createTreeWalker(roBox,NodeFilter.SHOW_TEXT);let n;while(n=w.nextNode()){const i=n.data.indexOf('B');if(i>=0){r.setStart(n,i);r.setEnd(n,i+1);break}}");
  await Need("roClipboard.plain==='B'","partial selection copies only reset character");
  await NewAt(.18,.62);await Paste();
  await Need("roBox.innerText==='B'&&readRuns(roBox).length===0","partial reset character pastes as ordinary text");
  await MouseMode();await t.Run("document.getElementById('write').click()");
  await Need("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'","native save completes",20000);
  var bytes=Convert.ToBase64String(File.ReadAllBytes(t.FilePath!));
  await t.Run("window.roOld=PDFViewerApplication.pdfDocument;void PDFViewerApplication.open({data:Uint8Array.from(atob("+JsonSerializer.Serialize(bytes)+"),c=>c.charCodeAt(0))})");
  await Need("PDFViewerApplication.pdfDocument!==roOld&&PDFViewerApplication.pagesCount===1&&!!document.querySelector('.annotationLayer')","native saved bytes reopened",20000);
  await t.Run("window.roV=PDFViewerApplication.pdfViewer;window.roMeta=null;void(async()=>{const anns=await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations();window.roMeta=anns.filter(a=>a.subtype==='FreeText').map(a=>({id:a.id,text:a.contentsObj?.str,style:a.federStyle||[]}))})()");
  await Need("roMeta?.length===3&&roMeta.filter(a=>a.text===roExpectedText&&JSON.stringify(a.style)===JSON.stringify(roExpectedRuns)).length===2&&roMeta.some(a=>a.text==='B'&&a.style.length===0)","both full annotations and partial plain text persist with exact native PDF style metadata");
  await Need("window.errors.length===0","no runtime errors");
  Log("RICHOVERRIDE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
