#if TEST
using System.Text.Json;
partial class Desk {
 async Task TestDocumentOwner5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use a fresh isolated blank TEST session");
  string path=Path.GetFullPath("document-owner-5112.pdf");MakeResourceFixture(path,4096);
  var t=active!;Open(path);await t.TestDocumentOwner5112(path);
 }
}
partial class FederWindow {
 internal async Task TestDocumentOwner5112(string path){
  int pass=0;var hash=Hash(path);
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" DOC OWNER "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label){
   long until=Environment.TickCount64+20000;
   do{if(await done()){Check(true,label);return;}await Task.Delay(35);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string s)=>await Run("Boolean("+s+")")=="true";
  await Wait(async()=>ready&&current==path&&baseline==hash&&await Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3"),"synthetic original loaded and native association established");
  try{
   await Run("window.qaOwnerApp=PDFViewerApplication;window.qaOwnerOld=qaOwnerApp.pdfDocument;window.qaOwnerErrors=0;qaOwnerApp.eventBus.on('documenterror',()=>qaOwnerErrors++);window.qaOwnerRealError=qaOwnerApp._otherError;window.qaOwnerHeld=false;window.qaOwnerOldResult=null;window.qaOwnerBytesReady=false;void(async()=>{window.qaOwnerBytes=(await qaOwnerOld.getData()).slice();qaOwnerBytesReady=true})()");
   await Wait(()=>Js("qaOwnerBytesReady"),"exact original bytes captured for replacement");
   // The actual invalid-PDF loading task enters the normal PDF.js error
   // branch and suspends only its localization. Reopen the exact original
   // while the old error is held. No synthetic host reset is injected.
   await Run("qaOwnerApp._otherError=function(){qaOwnerHeld=true;return new Promise(r=>window.qaOwnerRelease=()=>r('expected stale document error'))};void qaOwnerApp.open({data:new Uint8Array([37,80,68,70,45,49,46,55,10]),filename:'synthetic-invalid.pdf'}).then(()=>qaOwnerOldResult='resolved',()=>qaOwnerOldResult='rejected')");
   await Wait(()=>Js("qaOwnerHeld&&qaOwnerOldResult===null"),"real obsolete loading failure held before localization completes");
   await Run("window.qaOwnerReplacement=false;void qaOwnerApp.open({data:qaOwnerBytes.slice(),filename:"+JsonSerializer.Serialize(Path.GetFileName(path))+"}).then(async()=>{await qaOwnerApp.pdfViewer.firstPagePromise;qaOwnerReplacement=true})");
   await Wait(()=>Js("qaOwnerReplacement&&qaOwnerApp.pdfDocument!==qaOwnerOld&&qaOwnerApp.pdfViewer.getPageView(0)?.renderingState===3"),"same WebView replacement original successfully rendered");
   await Run("qaOwnerApp._otherError=qaOwnerRealError;qaOwnerRelease()");
   await Wait(()=>Js("qaOwnerOldResult==='resolved'"),"stale actual load rejection settles without caller failure");
   await Task.Delay(150);
   Check(await Js("qaOwnerErrors===0&&qaOwnerApp.pdfDocument!==null&&!document.body.classList.contains('start')")&&current==path&&FilePath==path&&baseline==hash,"stale error cannot dispatch reset or detach native file association");
   await Run("window.qaOwnerSavedHash=null;void(async()=>{const b=await qaOwnerApp.pdfDocument.getData();qaOwnerSavedHash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',b)),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()})()");
   await Wait(async()=>await Run("qaOwnerSavedHash")==JsonSerializer.Serialize(hash),"replacement browser exact PDF byte hash retained");
   // A genuine current failure must still be reported and clear the now
   // invalid association. Deliberately malformed disposable bytes only.
   await Run("qaOwnerApp._otherError=()=>Promise.resolve('expected current document error');window.qaOwnerCurrentResult=null;void qaOwnerApp.open({data:new Uint8Array([37,80,68,70,45,49,46,55,10]),filename:'current-invalid.pdf'}).then(()=>qaOwnerCurrentResult='resolved',()=>qaOwnerCurrentResult='rejected')");
   await Wait(async()=>await Js("qaOwnerCurrentResult==='rejected'&&qaOwnerErrors===1&&document.body.classList.contains('start')")&&current==null&&FilePath==null&&baseline==null,"actual current load error dispatches exactly once and resets native association");
   Check(Hash(path)==hash,"obsolete/current failures never change original fixture bytes");
  }finally{try{await Run("if(window.qaOwnerRealError)qaOwnerApp._otherError=qaOwnerRealError;window.qaOwnerRelease?.()");}catch{}}
  File.AppendAllText("qa32.log","DOC OWNER NATIVE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
