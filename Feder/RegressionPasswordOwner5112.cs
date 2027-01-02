#if TEST
using System.Text.Json;
partial class Desk{
 // Locally generated blank AES-encrypted PDF; the dummy fixture password is
 // intentionally public TEST data, never a user's credential or document.
 const string PasswordFixture="JVBERi0xLjMKJeLjz9MKMSAwIG9iago8PAovUHJvZHVjZXIgPGQxNDFjNDVjYzY5ODgwMzY0Y2ZhMTRkNjI4ODhjMjE3MGRmNWUwOWM2MTM1YTg2ZWM5NDY4ZDkyMWU3NjVjYjA+Cj4+CmVuZG9iagoyIDAgb2JqCjw8Ci9UeXBlIC9QYWdlcwovQ291bnQgMQovS2lkcyBbIDQgMCBSIF0KPj4KZW5kb2JqCjMgMCBvYmoKPDwKL1R5cGUgL0NhdGFsb2cKL1BhZ2VzIDIgMCBSCj4+CmVuZG9iago0IDAgb2JqCjw8Ci9UeXBlIC9QYWdlCi9SZXNvdXJjZXMgPDwKPj4KL01lZGlhQm94IFsgMC4wIDAuMCAyNDAgMzIwIF0KL1BhcmVudCAyIDAgUgo+PgplbmRvYmoKNSAwIG9iago8PAovViA0Ci9SIDQKL0xlbmd0aCAxMjgKL1AgNDI5NDk2NzI5MgovRmlsdGVyIC9TdGFuZGFyZAovTyA8YjI4OTg1OTY5MDUzM2VlM2MxNGRiOTY4ZjAyYjYwNjRlMDNhNjJmYTVhMmIzNWY5ZjVmZmJjNmEwODNkMGRmND4KL1UgPGUzNDlmM2FmYjY5M2Q4NTIwY2M2NjA5MjllNzkwOTgxMjhiZjRlNWU0ZTc1OGE0MTY0MDA0ZTU2ZmZmYTAxMDg+Ci9DRiA8PAovU3RkQ0YgPDwKL0F1dGhFdmVudCAvRG9jT3BlbgovQ0ZNIC9BRVNWMgovTGVuZ3RoIDE2Cj4+Cj4+Ci9TdG1GIC9TdGRDRgovU3RyRiAvU3RkQ0YKPj4KZW5kb2JqCnhyZWYKMCA2CjAwMDAwMDAwMDAgNjU1MzUgZiAKMDAwMDAwMDAxNSAwMDAwMCBuIAowMDAwMDAwMTEzIDAwMDAwIG4gCjAwMDAwMDAxNzIgMDAwMDAgbiAKMDAwMDAwMDIyMSAwMDAwMCBuIAowMDAwMDAwMzE1IDAwMDAwIG4gCnRyYWlsZXIKPDwKL1NpemUgNgovUm9vdCAzIDAgUgovSW5mbyAxIDAgUgovSUQgWyA8MzgzMjMyNjE2NTYxMzUzNjYxMzU2MTMxMzMzMDM3NjE2NjY2Mzc2NTYyMzAzNTMyNjYzOTMyMzg2NTM2MzAzNT4gPDM4MzIzMjYxNjU2MTM1MzY2MTM1NjEzMTMzMzAzNzYxNjY2NjM3NjU2MjMwMzUzMjY2MzkzMjM4NjUzNjMwMzU+IF0KL0VuY3J5cHQgNSAwIFIKPj4Kc3RhcnR4cmVmCjYyMgolJUVPRgo=";
 async Task TestPasswordOwner5112(bool probe=false){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string encrypted=Path.GetFullPath("password-owner-encrypted.pdf"),other=Path.GetFullPath("password-owner-plain.pdf");
  File.WriteAllBytes(encrypted,Convert.FromBase64String(PasswordFixture));MakeResourceFixture(other,0);
  var t=active!;await Ready(t,false);await t.TestPasswordOwner5112(encrypted,other,probe);
 }
}
partial class FederWindow{
 internal async Task TestPasswordOwner5112(string encrypted,string other,bool probe){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" PASSWORD OWNER "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=20000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  string encryptedHash=Hash(encrypted),otherHash=Hash(other);
  // Hold the real encrypted PDF worker's request at the actual password
  // prompt async open boundary. The wrapper forwards the original args and
  // predicate untouched; the genuine old task is replaced before release.
  await Run("window.qaPasswordApp=PDFViewerApplication;window.qaPasswordPrompt=qaPasswordApp.passwordPrompt;window.qaPasswordOpen=qaPasswordPrompt.open;window.qaPasswordHeld=false;window.qaPasswordReleased=false;window.qaPasswordErrors=0;qaPasswordApp.eventBus.on('documenterror',()=>qaPasswordErrors++);qaPasswordPrompt.open=function(...args){qaPasswordHeld=true;window.qaPasswordOldTask=qaPasswordApp.pdfLoadingTask;return new Promise((resolve,reject)=>{let released=false;window.qaPasswordRelease=()=>{if(released)return;released=true;Promise.resolve(qaPasswordOpen.apply(this,args)).then(v=>{qaPasswordReleased=true;resolve(v)},reject)}})}");
  try{
   desk.Open(encrypted);
   await Wait(async()=>current==encrypted&&baseline==encryptedHash&&await Js("qaPasswordHeld&&qaPasswordOldTask===qaPasswordApp.pdfLoadingTask"),"real encrypted worker password request held at actual prompt open");
   await HandleRequest("reset");desk.Open(other);
   await Wait(async()=>current==other&&baseline==otherHash&&await Js("qaPasswordApp.pdfLoadingTask!==qaPasswordOldTask"),"actual encrypted loading task replaced by plain tagged File");
   await Run("qaPasswordPrompt.open=qaPasswordOpen;qaPasswordRelease()");
   await Wait(()=>Js("qaPasswordReleased"),"actual obsolete password prompt continuation released");
   bool staleDialog=await Js("qaPasswordPrompt.dialog.open");
   if(probe){
    File.AppendAllText("qa32.log","PASSWORD OWNER PROBE stale_dialog="+staleDialog.ToString().ToLowerInvariant()+"\n");
    if(staleDialog)await Run("qaPasswordPrompt.cancelButton.click()");
    File.AppendAllText("qa32.log","PASSWORD OWNER PROBE TOTAL "+pass+" pass 0 fail\n");
    return;
   }
   await Wait(async()=>!staleDialog&&await Js("qaPasswordApp.pdfDocument&&qaPasswordApp.pdfViewer.getPageView(0)?.renderingState===3&&!qaPasswordPrompt.dialog.open&&qaPasswordErrors===0"),"obsolete actual password callback cannot reopen dialog/reset replacement");
   Check(current==other&&FilePath==other&&baseline==otherHash,"plain replacement native association exact");
   // Verify actual fresh encrypted PDF handling, including incorrect-password
   // retry and the known fixture-only correct input. Never log password text.
   await HandleRequest("reset");desk.Open(encrypted);
   await Wait(async()=>current==encrypted&&baseline==encryptedHash&&await Js("qaPasswordPrompt.dialog.open&&qaPasswordPrompt.label.getAttribute('data-l10n-id')==='pdfjs-password-label'"),"new current encrypted File opens actual password prompt");
   await Run("qaPasswordPrompt.input.value='fixture-wrong';qaPasswordPrompt.submitButton.click()");
   await Wait(()=>Js("qaPasswordPrompt.dialog.open&&qaPasswordPrompt.label.getAttribute('data-l10n-id')==='pdfjs-password-invalid'"),"actual incorrect-password retry still works");
   await Run("qaPasswordPrompt.input.value='fixture-open-5112';qaPasswordPrompt.submitButton.click()");
   await Wait(async()=>current==encrypted&&FilePath==encrypted&&baseline==encryptedHash&&await Js("!qaPasswordPrompt.dialog.open&&qaPasswordApp.pdfDocument?.numPages===1&&qaPasswordApp.pdfViewer.getPageView(0)?.renderingState===3"),"actual current encrypted PDF decrypts and renders");
   Check(Hash(encrypted)==encryptedHash&&Hash(other)==otherHash,"no synthetic original bytes modified by password ownership test");
  }finally{
   if(!IsDisposed)try{await Run("qaPasswordPrompt.open=qaPasswordOpen;window.qaPasswordRelease?.();if(qaPasswordPrompt.dialog.open)qaPasswordPrompt.cancelButton.click()");}catch{}
  }
  File.AppendAllText("qa32.log","PASSWORD OWNER TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
