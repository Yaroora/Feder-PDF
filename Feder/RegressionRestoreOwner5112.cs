#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 internal void HoldRestoreOwnerCloseCheck(bool active)=>checking=active;
 async Task TestRestoreOwner5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string path=Path.GetFullPath("restore-owner-5112.pdf");MakeResourceFixture(path,0);
  Open(path);await Ready(active!);await active!.TestRestoreOwner5112(path);
 }
}
partial class FederWindow{
 internal async Task TestRestoreOwner5112(string path){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" RESTORE OWNER "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=15000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  byte[] original=File.ReadAllBytes(path),first=[..original,..Encoding.ASCII.GetBytes("\n% approved version before external alteration\n")],second=[..original,..Encoding.ASCII.GetBytes("\n% changed version explicitly approved on retry\n")];
  string initialHash=Hash(path),folder=Versions,item="manual-restore-owner.pdf",selected=Path.Combine(folder,item);
  Directory.CreateDirectory(folder);File.WriteAllBytes(selected,first);
  Check(current==path&&baseline==initialHash&&Hash(selected)!=initialHash,"synthetic target and distinguishable historical version loaded");
  var entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  var release=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  holdBeforeRestoreApprovalHash=()=>{entered.TrySetResult(true);return release.Task;};
  try{
   var stale=HandleRequest("restorePrompt:"+item);
   await Wait(()=>Task.FromResult(entered.Task.IsCompletedSuccessfully),"exact original restore fingerprint request held");
   desk.AddBlank();
   release.TrySetResult(true);await stale;
   Check(desk.active!=this&&!desk.ModalOpen&&approvedRestore==null,"obsolete source cannot show modal or approve after switching tabs");
  }finally{holdBeforeRestoreApprovalHash=null;release.TrySetResult(true);}
  desk.SelectTab(this);
  await Wait(()=>Task.FromResult(desk.active==this&&!IsDisposed&&current==path),"original tab continues with same association");
  var blockedEntered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  var blockedRelease=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  holdBeforeRestoreApprovalHash=()=>{blockedEntered.TrySetResult(true);return blockedRelease.Task;};
  try{
   var blocked=HandleRequest("restorePrompt:"+item);
   await Wait(()=>Task.FromResult(blockedEntered.Task.IsCompletedSuccessfully),"restore fingerprint request held before close check");
   desk.HoldRestoreOwnerCloseCheck(true);
   blockedRelease.TrySetResult(true);await blocked;
   Check(!desk.ModalOpen&&approvedRestore==null,"pending close/update check prevents delayed restore confirmation");
  }finally{desk.HoldRestoreOwnerCloseCheck(false);holdBeforeRestoreApprovalHash=null;blockedRelease.TrySetResult(true);}
  await Run("window.qaRestoreOwnerErrors=[];window.qaRestoreOwnerApprovals=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='restore-error')qaRestoreOwnerErrors.push(e.data);if(e.data.action==='restore-approved')qaRestoreOwnerApprovals.push(e.data)})");
  var firstPrompt=HandleRequest("restorePrompt:"+item);
  await Wait(async()=>desk.ModalOpen&&await Js("document.querySelector('#federModal[open]')&&document.getElementById('federModalDescription').textContent.includes("+JsonSerializer.Serialize(item)+")"),"real restore confirmation displays exact selected history filename");
  File.WriteAllBytes(selected,second); // simulate external change during user confirmation
  await Run("document.querySelector('#federModal .feder-modal-actions button.solid').click()");
  await firstPrompt;
  await Wait(async()=>!desk.ModalOpen&&!writing&&approvedRestore==null&&await Js("qaRestoreOwnerApprovals.length===1&&qaRestoreOwnerErrors.length===1&&!federBusy()&&qaRestoreOwnerErrors[0].message==="+JsonSerializer.Serialize(FederLocale.T("Version wurde während der Prüfung verändert."))),"actual approved restore rejects substituted version hash and releases reservation");
  Check(File.ReadAllBytes(path).SequenceEqual(original)&&baseline==initialHash&&File.ReadAllBytes(selected).SequenceEqual(second),"target and externally updated history bytes remain untouched after mismatch");
  // Explicit retry reads a new exact fingerprint and obtains a new native
  // confirmation. The newly approved version can then restore normally.
  var retryPrompt=HandleRequest("restorePrompt:"+item);
  await Wait(async()=>desk.ModalOpen&&await Js("document.querySelector('#federModal[open]')"),"second explicit confirmation offered for newly observed bytes");
  await Run("document.querySelector('#federModal .feder-modal-actions button.solid').click()");
  await retryPrompt;
  await Wait(()=>Task.FromResult(desk.active!=this&&desk.active?.FilePath==path&&File.ReadAllBytes(path).SequenceEqual(second)),"real restore with correct new fingerprint replaces target and reloads its tab");
  Check(Directory.EnumerateFiles(folder,"*.pdf").Any(f=>File.ReadAllBytes(f).SequenceEqual(original))&&File.ReadAllBytes(selected).SequenceEqual(second),"successful restore retains exact previous target in history and selected version itself");
  File.AppendAllText("qa32.log","RESTORE OWNER TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
