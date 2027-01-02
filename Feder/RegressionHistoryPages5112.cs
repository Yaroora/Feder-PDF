#if TEST
using System.Text;
using System.Text.Json;
partial class Desk{
 async Task TestHistoryPages5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string path=Path.GetFullPath("history-pages-5112.pdf"),other=Path.GetFullPath("history-pages-other.pdf");
  MakeResourceFixture(path,2048);MakeResourceFixture(other,4096);
  Open(path);await Ready(active!);await active!.TestHistoryPages5112(path,other);
 }
}
partial class FederWindow{
 internal async Task TestHistoryPages5112(string path,string other){
  int pass=0;
  void Check(bool ok,string label){File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" HISTORY PAGES "+label+"\n");if(!ok)throw new Exception(label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=15000){
   long until=Environment.TickCount64+timeout;
   do{if(await done()){Check(true,label);return;}await Task.Delay(30);}while(Environment.TickCount64<until);
   Check(false,label);
  }
  async Task<bool> Js(string expr)=>await Run("Boolean("+expr+")")=="true";
  async Task<string[]> Rows()=>JsonSerializer.Deserialize<string[]>(await Run("Array.from(document.querySelectorAll('#tools .historyRow'),r=>r.dataset.versionId)"))!;
  async Task OpenHistory()=>await Run("document.getElementById('history').focus();document.getElementById('history').click()");
  async Task Key(string key,string code,int vk){
   await Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="rawKeyDown",key,code,windowsVirtualKeyCode=vk}));
   await Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type="keyUp",key,code,windowsVirtualKeyCode=vk}));
  }
  Check(await Js("window.FEDER_HISTORY_PAGES===true&&window.FEDER_HISTORY_TOKENS===true"),"paged capability advertised separately from legacy tokens");
  Directory.CreateDirectory(Versions);
  string versionFolder=Versions;
  for(int i=0;i<135;i++)File.Copy(path,Path.Combine(versionFolder,"000-archive-"+i.ToString("D3")+".pdf"));
  File.Copy(path,Path.Combine(versionFolder,"2000-01-01 00-00-00-001.pdf"));
  File.Copy(path,Path.Combine(versionFolder,"2000-01-01 00-00-00-002.pdf"));
  var names=Directory.GetFiles(versionFolder,"*.pdf").Select(Path.GetFileName).OrderDescending().Select(s=>s!).ToArray();
  int scans=historyNameScans,stats=historyMetadataReads;
  await OpenHistory();
  await Wait(async()=>await Js("document.querySelector('.historyPager')?.dataset.page==='0'&&!document.getElementById('tools').hidden")&&(await Rows()).SequenceEqual(names.Take(64)),"first native page exactly newest-first 64 names");
  Check(historyNameScans==scans+1&&historyMetadataReads==stats+64&&await Js("document.getElementById('historyPrev').disabled&&!document.getElementById('historyNext').disabled&&document.activeElement.classList.contains('historyRow')"),"one background enumeration, bounded 64 metadata lookups, correct initial focus/pager");
  Check(await Js("Array.from(document.querySelectorAll('.historyRow')).filter(r=>r.dataset.versionId.startsWith('2000-01-01')).every(r=>r.querySelector('span').textContent.endsWith(r.dataset.versionId.slice(20,23))&&r.title.includes(r.dataset.versionId)&&r.getAttribute('aria-label').includes(r.dataset.versionId))"),"same-second versions distinguish milliseconds and exact accessible identifiers");
  await Key("End","End",35);
  Check(await Js("document.activeElement===Array.from(document.querySelectorAll('#tools .historyRow')).at(-1)"),"keyboard End from history row still reaches last visible version");
  await Run("document.getElementById('historyNext').focus()");await Key("Enter","Enter",13);
  await Wait(async()=>await Js("document.querySelector('.historyPager')?.dataset.page==='1'")&&(await Rows()).SequenceEqual(names.Skip(64).Take(64)),"keyboard Enter opens next exact native page");
  Check(historyNameScans==scans+1&&historyMetadataReads==stats+128,"next page reuses names and does only 64 fresh metadata lookups");
  string deleted=names[130];File.Delete(Path.Combine(versionFolder,deleted));
  await Run("document.getElementById('historyNext').click()");
  await Wait(async()=>await Js("document.querySelector('.historyPager')?.dataset.page==='2'&&document.getElementById('historyNext').disabled")&&(await Rows()).SequenceEqual(names.Skip(128).Where(n=>n!=deleted)),"missing history row skipped without hiding other final-page versions");
  Check(historyNameScans==scans+1&&historyMetadataReads==stats+137,"all three pages do one name scan and exactly one metadata lookup per listed snapshot name");
  await Run("document.getElementById('historyPrev').click()");
  await Wait(async()=>await Js("document.querySelector('.historyPager')?.dataset.page==='1'")&&(await Rows()).SequenceEqual(names.Skip(64).Take(64)),"previous native page remains reachable and ordered");
  string clicked=names[70];File.Delete(Path.Combine(versionFolder,clicked));
  await Run("Array.from(document.querySelectorAll('#tools .historyRow')).find(r=>r.dataset.versionId==="+JsonSerializer.Serialize(clicked)+").click()");
  await Wait(async()=>!desk.ModalOpen&&!writing&&await Js("document.getElementById('notice').textContent==="+JsonSerializer.Serialize(FederLocale.T("Diese Version ist nicht mehr verfügbar."))),"deleted selected version shows explicit notice; no restore begins");
  await OpenHistory();
  await Wait(async()=>historyNameScans==scans+2&&await Js("document.querySelector('.historyPager')?.dataset.page==='0'")&&(await Rows()).SequenceEqual(names.Take(64)),"fresh opening after close re-enumerates instead of keeping stale snapshot");
  await Key("Escape","Escape",27);
  Check(await Js("document.getElementById('tools').hidden&&document.activeElement.id==='history'"),"history Escape still returns opener");
  // A real changed native save creates one generated history version while
  // manually named snapshots retain their existing entries.
  byte[] original=File.ReadAllBytes(path),changed=[..original,..Encoding.ASCII.GetBytes("\n% history pagination save\n")];
  string ticket=Guid.NewGuid().ToString("D"),prefix="save:"+ticket+":";
  await HandleRequest(prefix+"begin");await HandleRequest(prefix+"data:"+Convert.ToBase64String(changed));await HandleRequest(prefix+"end");
  Check(File.ReadAllBytes(path).SequenceEqual(changed)&&baseline==Hash(path),"actual changed save succeeds and retains native association");
  string[] after=Directory.GetFiles(versionFolder,"*.pdf").Select(Path.GetFileName).OrderDescending().Select(s=>s!).ToArray();
  Check(after.Length==136&&after.Any(n=>IsGeneratedVersionName(n)),"save preserves all surviving manually named versions and adds verified generated backup");
  await OpenHistory();
  await Wait(async()=>historyNameScans==scans+3&&(await Rows()).SequenceEqual(after.Take(64)),"history refresh after save includes newest generated version");
  await Key("Escape","Escape",27);
  // Hold the actual old native response after its worker page scan. Replace
  // the same disposable WebView's native file association before release.
  int beforeSent=accessHistorySent,beforeReceived=accessHistoryReceived;
  var hold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  accessHistoryHold=hold;
  try{
   await OpenHistory();
   await Wait(()=>Task.FromResult(accessHistoryReceived==beforeReceived+1),"old actual history reply held after worker result");
   await HandleRequest("reset");desk.Open(other);
   string otherHash=Hash(other);
   await Wait(async()=>current==other&&FilePath==other&&baseline==otherHash&&await Js("PDFViewerApplication.pdfDocument&&PDFViewerApplication.pdfViewer.getPageView(0)?.renderingState===3"),"same native tab replaced with another synthetic document");
  }finally{accessHistoryHold=null;hold.TrySetResult(true);}
  await Task.Delay(150);
  Check(accessHistorySent==beforeSent&&await Js("document.getElementById('tools').hidden"),"old exact path/generation history cannot dispatch into replacement");
  // Legacy tagged-without-page request remains accepted and unpaged. Test
  // its response directly on this fresh document (no history versions).
  await Run("window.qaLegacyHistory=null;chrome.webview.addEventListener('message',e=>{if(e.data.action==='history'&&e.data.request==='987654')qaLegacyHistory=e.data})");
  await HandleRequest("history:987654");
  await Wait(()=>Js("window.qaLegacyHistory?.list.length===0"),"legacy tagged protocol still returns ordinary unpaged list");
  File.AppendAllText("qa32.log","HISTORY PAGES TOTAL "+pass+" pass 0 fail\n");
 }
}
#endif
