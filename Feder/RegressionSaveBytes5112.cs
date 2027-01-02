#if TEST
using System.Text.Json;
partial class Desk{
 const string SaveBytesStructuralFixture="JVBERi0xLjMKJeLjz9MKMSAwIG9iago8PAovUHJvZHVjZXIgKHB5cGRmKQo+PgplbmRvYmoKMiAwIG9iago8PAovVHlwZSAvUGFnZXMKL0NvdW50IDIKL0tpZHMgWyA0IDAgUiA1IDAgUiBdCj4+CmVuZG9iagozIDAgb2JqCjw8Ci9UeXBlIC9DYXRhbG9nCi9QYWdlcyAyIDAgUgo+PgplbmRvYmoKNCAwIG9iago8PAovVHlwZSAvUGFnZQovUmVzb3VyY2VzIDw8Cj4+Ci9NZWRpYUJveCBbIDAuMCAwLjAgMjQwIDMyMCBdCi9QYXJlbnQgMiAwIFIKPj4KZW5kb2JqCjUgMCBvYmoKPDwKL1R5cGUgL1BhZ2UKL1Jlc291cmNlcyA8PAo+PgovTWVkaWFCb3ggWyAwLjAgMC4wIDM2MCA0ODAgXQovUGFyZW50IDIgMCBSCj4+CmVuZG9iagp4cmVmCjAgNgowMDAwMDAwMDAwIDY1NTM1IGYgCjAwMDAwMDAwMTUgMDAwMDAgbiAKMDAwMDAwMDA1NCAwMDAwMCBuIAowMDAwMDAwMTE5IDAwMDAwIG4gCjAwMDAwMDAxNjggMDAwMDAgbiAKMDAwMDAwMDI2MiAwMDAwMCBuIAp0cmFpbGVyCjw8Ci9TaXplIDYKL1Jvb3QgMyAwIFIKL0luZm8gMSAwIFIKPj4Kc3RhcnR4cmVmCjM1NgolJUVPRgo=";
 async Task TestSaveBytes5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string large=Path.GetFullPath("save-bytes-large.pdf"),structural=Path.GetFullPath("save-bytes-structural.pdf");
  MakeResourceFixture(large,3*1024*1024+137);File.WriteAllBytes(structural,Convert.FromBase64String(SaveBytesStructuralFixture));
  Open(large);await Ready(active!);await active!.TestSaveBytes5112(large,structural);
 }
}
partial class FederWindow{
 internal async Task TestSaveBytes5112(string large,string structural){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" SAVE BYTES "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=30000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(25);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  string initial=Hash(large),structuralBefore=Hash(structural);long size=new FileInfo(large).Length;
  await Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}))");
  Check(await Js("window.FEDER_TEST_SAVE_JOB===true&&typeof window.federSaveJobState==='function'&&window.federSaveJobState()===null")&&size>2*1024*1024,"explicit TEST numeric job observation, multi-chunk fixture");
  var hold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  string? nextTicket=null;holdBeforeCommit=()=>hold.Task;
  suppressTestReply=json=>{
   using var doc=JsonDocument.Parse(json);var msg=doc.RootElement;
   if(msg.GetProperty("action").GetString()!="next"||nextTicket!=null)return false;
   nextTicket=msg.GetProperty("ticket").GetString();return true;
  };
  try{
   await Run("window.federModified();void window.federSave()");
   await Wait(async()=>nextTicket!=null&&writeOperation?.Phase==WritePhase.Receiving&&await Js("federSaveJobState()?.hasBytes&&!federSaveJobState().endSent&&!federSaveJobState().rebase&&federSaveJobState().bytes==="+size),"real normal bridge job retains full serialized payload before first native next");
   suppressTestReply=null;Reply(new{action="next",ticket=nextTicket});
   await Wait(async()=>writeOperation?.Phase==WritePhase.Committing&&await Js("federSaveJobState()?.endSent&&!federSaveJobState().hasBytes&&federSaveJobState().bytes===0"),"actual normal save releases serialized payload before held native commit");
   Check(new FileInfo(writeOperation!.Staged).Length==size&&Hash(writeOperation.Staged)==initial,"all native staged bytes exact despite zero retained JS job bytes");
  }finally{suppressTestReply=null;holdBeforeCommit=null;hold.TrySetResult(true);}
  await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)&&federSaveJobState()===null")&&Hash(large)==initial,"real ordinary ACK completes exact unchanged original and releases job");
  File.AppendAllText("qa32.log","SAVE BYTES METRIC eligible serialized bytes during held native normal commit="+size+" (not process RSS)\n");
  await HandleRequest("reset");desk.Open(structural);
  await Wait(async()=>current==structural&&baseline==structuralBefore&&await Js("PDFViewerApplication.pdfDocument?.numPages===2&&PDFViewerApplication.pdfViewer.pageViewsReady&&PDFViewerApplication.pdfThumbnailViewer.getThumbnail(1)?.checkbox&&!PDFViewerApplication.pdfThumbnailViewer.hasStructuralChanges()"),"actual two-page structural fixture and thumbnail controls loaded");
  // Use the actual thumbnail selection/delete production route. Direct
  // PagesMapper mutation bypasses pagesedited and leaves stale page views.
  await Run("window.qaStructuralBefore=PDFViewerApplication.pdfDocument;PDFViewerApplication.pdfThumbnailViewer.getThumbnail(1).checkbox.click();document.getElementById('viewsManagerStatusActionDelete').click()");
  await Wait(()=>Js("PDFViewerApplication.pdfThumbnailViewer.hasStructuralChanges()&&PDFViewerApplication.pdfViewer.pagesCount===1&&federDirty(false)"),"actual thumbnail deletion updates page views and requests structural save");
  var holdStructural=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);holdBeforeCommit=()=>holdStructural.Task;
  string? intendedHash=null;
  try{
   await Run("void window.federSave()");
   await Wait(async()=>writeOperation?.Phase==WritePhase.Committing&&await Js("federSaveJobState()?.endSent&&federSaveJobState().rebase&&federSaveJobState().hasBytes&&federSaveJobState().bytes>0"),"actual structural save retains exact bytes through held native rebase commit");
   var op=writeOperation!;intendedHash=Hash(op.Staged);long length=new FileInfo(op.Staged).Length;
   Check(await Js("federSaveJobState().bytes==="+length),"retained structural payload length equals native staged bytes");
  }finally{holdBeforeCommit=null;holdStructural.TrySetResult(true);}
  await Wait(async()=>!writing&&Hash(structural)==intendedHash&&baseline==intendedHash&&await Js("PDFViewerApplication.pdfDocument!==qaStructuralBefore&&PDFViewerApplication.pdfDocument.numPages===1&&!PDFViewerApplication.pdfThumbnailViewer.hasStructuralChanges()&&!federBusy()&&!federDirty(false)&&federSaveJobState()===null"),"real acknowledged structural rebase opens exact one-page native result and clears job");
  Check(Directory.GetFiles(Versions,"*.pdf").Any(f=>Hash(f)==structuralBefore)&&Hash(large)==initial,"previous two-page bytes preserved in history; unrelated large file unchanged");
  File.AppendAllText("qa32.log","SAVE BYTES TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
