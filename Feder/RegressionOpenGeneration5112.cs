#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestOpenGeneration5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string a=Path.GetFullPath("open-generation-a.pdf"),b=Path.GetFullPath("open-generation-b.pdf");
  MakeResourceFixture(a,2048);MakeResourceFixture(b,4096);
  Open(a);await Ready(active!);await active!.TestOpenGeneration5112(a,b);
 }
}
partial class FederWindow{
 internal async Task TestOpenGeneration5112(string a,string b){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" OPEN GENERATION "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=20000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  async Task<string> BrowserHash(){
   await Run("window.qaGenerationHash=null;void(async()=>{qaGenerationHash=Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',await PDFViewerApplication.pdfDocument.getData())),x=>x.toString(16).padStart(2,'0')).join('').toUpperCase()})()");
   long until=Environment.TickCount64+10000;
   do{string value=await Run("qaGenerationHash");if(value!="null")return JsonSerializer.Deserialize<string>(value)!;await Task.Delay(25);}while(Environment.TickCount64<until);
   throw new Exception("Browser hash failed");
  }
  string hashA=Hash(a),hashB=Hash(b);
  await Run("window.qaGenerationApp=PDFViewerApplication;window.qaGenerationErrors=0;qaGenerationApp.eventBus.on('documenterror',()=>qaGenerationErrors++);window.qaGenerationBytes=null;void(async()=>{qaGenerationBytes=(await qaGenerationApp.pdfDocument.getData()).slice()})()");
  await Wait(()=>Js("qaGenerationBytes!==null"),"actual original A bytes captured for synthetic internal reopen");
  const string holdDestroy="window.qaGenerationHeld=false;window.qaGenerationOldResult=null;window.qaGenerationOldTask=qaGenerationApp.pdfLoadingTask;window.qaGenerationDestroy=qaGenerationOldTask.destroy;qaGenerationOldTask.destroy=function(...args){qaGenerationHeld=true;return new Promise((resolve,reject)=>{let released=false;window.qaGenerationRelease=()=>{if(released)return;released=true;Promise.resolve(qaGenerationDestroy.apply(this,args)).then(resolve,reject)}})};void qaGenerationApp.open({data:qaGenerationBytes.slice(),filename:'synthetic-old-rebase.pdf'}).then(()=>qaGenerationOldResult='resolved',()=>qaGenerationOldResult='rejected')";
  try{
   await Run(holdDestroy);
   await Wait(()=>Js("qaGenerationHeld&&qaGenerationApp.pdfLoadingTask===null&&qaGenerationApp.pdfDocument===null"),"actual old loading task destroy held during internal reopen");
   await HandleRequest("reset");desk.Open(b);
   await Wait(async()=>current==b&&baseline==hashB&&await Js("qaGenerationApp._federClosingPromise&&qaGenerationApp.pdfLoadingTask===null&&qaGenerationOldResult===null"),"new genuine tagged File waits same old close barrier");
   await Run("qaGenerationRelease()");
   await Wait(async()=>current==b&&FilePath==b&&baseline==hashB&&await Js("qaGenerationOldResult==='resolved'&&qaGenerationApp.pdfDocument&&qaGenerationApp.pdfViewer.getPageView(0)?.renderingState===3&&qaGenerationErrors===0"),"only newest File renders after actual old close releases; obsolete invocation settles");
   Check(await BrowserHash()==hashB,"browser exact newest B bytes match native association");
   await Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));window.federModified();void window.federSave()");
   await Wait(async()=>!writing&&await Js("!federBusy()&&!federDirty(false)")&&Hash(a)==hashA&&Hash(b)==hashB,"legitimate newest B save leaves both files exact");
   // A direct close while an older open is awaiting actual destroy must
   // invalidate the pending open, not create a new proxy after close.
   await Run(holdDestroy);
   await Wait(()=>Js("qaGenerationHeld&&qaGenerationApp.pdfLoadingTask===null"),"second real loading task destroy held");
   await Run("window.qaGenerationExplicitClosed=false;void qaGenerationApp.close().then(()=>qaGenerationExplicitClosed=true)");
   Check(await Js("!qaGenerationExplicitClosed&&qaGenerationOldResult===null"),"explicit close shares pending barrier");
   await Run("qaGenerationRelease()");
   await Wait(()=>Js("qaGenerationExplicitClosed&&qaGenerationOldResult==='resolved'&&qaGenerationApp.pdfLoadingTask===null&&qaGenerationApp.pdfDocument===null&&!qaGenerationApp._federClosingPromise"),"explicit close invalidates actual pending open invocation");
   await HandleRequest("reset");desk.Open(b);
   await Wait(async()=>current==b&&FilePath==b&&baseline==hashB&&await Js("qaGenerationApp.pdfDocument&&qaGenerationApp.pdfViewer.getPageView(0)?.renderingState===3"),"legitimate genuine reopen after explicit close succeeds");
   Check(await BrowserHash()==hashB&&Hash(a)==hashA&&Hash(b)==hashB&&await Js("qaGenerationErrors===0"),"exact B and original fixture hashes/no stale errors after reopen");
  }finally{if(!IsDisposed)try{await Run("window.qaGenerationRelease?.()");}catch{}}
  File.AppendAllText("qa32.log","OPEN GENERATION NATIVE TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
