#if TEST
using System.Globalization;
using System.Text.Json;
partial class Desk{
 async Task TestCutOwner5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string a=Path.GetFullPath("cut-owner-a.pdf"),b=Path.GetFullPath("cut-owner-b.pdf"),c=Path.GetFullPath("cut-owner-c.pdf");
  MakeResourceFixture(a,2048);MakeResourceFixture(b,4096);MakeResourceFixture(c,8192);
  Open(a);await Ready(active!);await active!.TestCutOwner5112(a,b,c);
 }
}
partial class FederWindow{
 internal async Task TestCutOwner5112(string a,string b,string c){
  int pass=0;string hashA=Hash(a),hashB=Hash(b),hashC=Hash(c);
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" CUT OWNER "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=25000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(40);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  async Task<string> BrowserHash(){
   await Run("window.qaCutHash=null;void(async()=>{window.qaCutHash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await PDFViewerApplication.pdfDocument.getData())),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()})().catch(e=>window.qaCutHash='ERROR: '+e.message)");
   long until=Environment.TickCount64+15000;string result;
   do{result=await Run("window.qaCutHash");if(result!="null"){string hash=JsonSerializer.Deserialize<string>(result)!;if(hash.StartsWith("ERROR: "))throw new Exception(hash);return hash;}await Task.Delay(25);}while(Environment.TickCount64<until);
   throw new Exception("browser SHA did not complete");
  }
  async Task<double[]> XY(double x,double y)=>JsonSerializer.Deserialize<double[]>(await Run("(()=>{const p=PDFViewerApplication.pdfViewer.getPageView(0),r=p.div.getBoundingClientRect(),q=p.viewport.convertToViewportPoint("+x.ToString(CultureInfo.InvariantCulture)+","+y.ToString(CultureInfo.InvariantCulture)+");return[r.left+p.div.clientLeft+q[0],r.top+p.div.clientTop+q[1]]})()"))!;
  async Task Mouse(string type,double[] p,bool pressed)=>await Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=p[0],y=p[1],button=type=="mouseMoved"?(pressed?"left":"none"):"left",buttons=pressed?1:0,clickCount=type=="mouseMoved"?0:1,pointerType="mouse"}));
  async Task Drag(double[] start,double[] finish){
   await Mouse("mouseMoved",start,false);await Mouse("mousePressed",start,true);
   for(int i=1;i<=8;i++){await Mouse("mouseMoved",new[]{start[0]+(finish[0]-start[0])*i/8,start[1]+(finish[1]-start[1])*i/8},true);await Task.Delay(15);}
   await Mouse("mouseReleased",finish,false);
  }
  async Task SettlePage(){
   await Run("document.getElementById('mouse').click();PDFViewerApplication.pdfViewer.currentScaleValue='page-fit';PDFViewerApplication.pdfViewer.currentPageNumber=1;PDFViewerApplication.pdfViewer.scrollPageIntoView({pageNumber:1});PDFViewerApplication.pdfViewer.update()");
  }
  async Task StartFrame(){
   await SettlePage();await Run("document.getElementById('cut').click()");
   await Drag(await XY(60,600),await XY(160,500));
  }
  async Task KeyUndo(){
   await Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key="z",code="KeyZ",windowsVirtualKeyCode=90,modifiers=2}));
   await Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key="z",code="KeyZ",windowsVirtualKeyCode=90,modifiers=2}));
  }
  await Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}))");
  Check(await BrowserHash()==hashA,"actual initial synthetic A bytes exact");
  await StartFrame();
  await Wait(()=>Js("document.querySelector('#cropframe')&&!document.getElementById('accept').disabled"),"real A cutter rectangle prepared");
  await Run("document.getElementById('accept').click()");
  await Wait(()=>Js("document.querySelector('#cropframe.lifted canvas')&&!federBusy()"),"real crop preview lifted");
  await Drag(await XY(110,550),await XY(310,280));
  await Run("window.qaCutOld=PDFViewerApplication.pdfDocument;document.getElementById('accept').click()");
  await Wait(()=>Js("PDFViewerApplication.pdfDocument!==qaCutOld&&!document.body.classList.contains('cutting')&&!federBusy()&&federDirty(false)"),"real crop reopens same logical A with edited bytes");
  string moved=await BrowserHash();Check(moved!=hashA,"actual moved crop bytes differ from original");
  await Run("window.qaCutOld=PDFViewerApplication.pdfDocument;document.getElementById('undo').click()");
  await Wait(()=>Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==qaCutOld&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&!federBusy()"),"actual same-file crop undo reopens prior proxy");
  Check(await BrowserHash()==hashA,"undo restores exact original A bytes");
  await Run("window.qaCutOld=PDFViewerApplication.pdfDocument;document.getElementById('redo').click()");
  await Wait(()=>Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfDocument!==qaCutOld&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&!federBusy()"),"actual same-file crop redo reopens moved proxy");
  Check(await BrowserHash()==moved,"redo restores exact moved A bytes");
  await HandleRequest("reset");desk.Open(b);
  await Wait(async()=>current==b&&baseline==hashB&&await Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&!federBusy()"),"actual tagged B replacement loaded in same native WebView");
  Check(await BrowserHash()==hashB,"actual B browser bytes exact before old undo attempt");
  await Run("window.qaCutB=PDFViewerApplication.pdfDocument;window.qaCutState=()=>{const u=PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager;return {same:PDFViewerApplication.pdfDocument===qaCutB,busy:federBusy(),dirty:federDirty(false),canUndo:u?.federCan(false),canRedo:u?.federCan(true)}}");
  File.AppendAllText("qa32.log","CUT OWNER B BEFORE "+await Run("qaCutState()")+" hash="+hashB+"\n");
  await Run("document.getElementById('undo').click()");await KeyUndo();await Task.Delay(150);
  string bAfter=await BrowserHash();
  File.AppendAllText("qa32.log","CUT OWNER B AFTER "+await Run("qaCutState()")+" hash="+bAfter+" expected="+hashB+"\n");
  Check(await Js("(()=>{const s=qaCutState();return s.same&&!s.busy&&!s.dirty&&s.canUndo===false&&s.canRedo===false})()")&&bAfter==hashB,"old A crop undo/shortcut cannot reopen A bytes in actual B or mark unchanged B dirty");
  await Run("window.federModified();void window.federSave()");
  await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)")&&Hash(b)==hashB&&Hash(a)==hashA,"legitimate B original save exact, unrelated A unchanged");
  // Hold real B crop serialization after its source bytes are obtained, then
  // genuinely replace the file before old async work can resume.
  await Run("window.qaHeldCutDoc=PDFViewerApplication.pdfDocument;window.qaHeldCutGet=qaHeldCutDoc.getData;window.qaCutHeld=false;window.qaCutReleased=false;qaHeldCutDoc.getData=async function(){const bytes=await qaHeldCutGet.call(this);qaCutHeld=true;await new Promise(r=>window.qaCutRelease=r);qaCutReleased=true;return bytes}");
  try{
   await StartFrame();await Run("document.getElementById('accept').click()");
   await Wait(()=>Js("qaCutHeld&&federBusy()&&document.getElementById('outerContainer').inert"),"real B crop serialization held while preview pending");
   await HandleRequest("reset");desk.Open(c);
   await Wait(async()=>current==c&&baseline==hashC&&await Js("PDFViewerApplication.pdfDocument!==qaHeldCutDoc&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3&&!document.body.classList.contains('cutting')&&!document.getElementById('outerContainer').inert&&!federBusy()"),"true C replacement clears old crop mode/inert while work held");
   await Run("qaCutRelease()");
   await Wait(()=>Js("qaCutReleased"),"old actual B crop serialization resumes after C replacement");
   await Task.Delay(100);
   Check(await BrowserHash()==hashC&&await Js("!document.querySelector('#cropframe,#cutbar')&&!document.getElementById('outerContainer').inert&&!federBusy()&&!federDirty(false)"),"obsolete crop work leaves C exact, no preview or busy/inert/dirty state");
  }finally{if(!IsDisposed)try{await Run("qaHeldCutDoc.getData=qaHeldCutGet;window.qaCutRelease?.()");}catch{}}
  await Run("window.federModified();void window.federSave()");
  await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)")&&Hash(c)==hashC&&Hash(b)==hashB&&Hash(a)==hashA,"actual C save exact; A/B/C all untouched by stale crop");
  File.AppendAllText("qa32.log","CUT OWNER NATIVE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
