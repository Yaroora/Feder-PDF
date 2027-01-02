#if TEST
using System.Text.Json;
partial class Desk{
 async Task TestLocaleLabels5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  string path=Path.GetFullPath("locale-labels-5112.pdf");MakeResourceFixture(path,0);
  Open(path);var t=active!;await Ready(t);int pass=0;
  string J(string s)=>JsonSerializer.Serialize(s);
  string T(string s)=>FederLocale.T(s);
  async Task Need(string js,string label){
   long end=Environment.TickCount64+10000;
   do{if(await t.Run("Boolean("+js+")")=="true"){Log("PASS LOCALE LABELS "+label);pass++;return;}await Task.Delay(35);}while(Environment.TickCount64<end);
   throw new Exception("FAIL LOCALE LABELS "+label+" "+await t.Run("JSON.stringify({locale:document.documentElement.lang,title:document.getElementById('status')?.title,save:document.getElementById('write')?.title,warning:document.getElementById('keyWarning')?.textContent,errors:window.errors})"));
  }
  async Task Key(string key,string code,int vk){
   foreach(var type in new[]{"rawKeyDown","keyUp"})await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key,code,windowsVirtualKeyCode=vk,nativeVirtualKeyCode=vk}));
  }
  await RunSettings();
  async Task RunSettings(){await t.Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));localStorage.federSaveDetail='date';window.dispatchEvent(new StorageEvent('storage',{key:'federSaveDetail'}))");}
  await Need("document.documentElement.dataset.federLocale==="+J(FederLocale.Code)+"&&document.getElementById('status').dataset.state==='saved'&&!!document.querySelector('#status time')","current locale and saved original status ready");
  string saved=T("Gespeichert"),dirty=T("Nicht gespeichert"),last=T("Zuletzt gespeichert am {0}."),off=T("Autospeichern ist deaktiviert."),cmd=T("Original speichern (Strg+S)");
  await Need("(()=>{const s=document.getElementById('status'),tm=s.querySelector('time'),date=new Intl.DateTimeFormat(document.documentElement.lang,{dateStyle:'short',timeStyle:'medium'}).format(new Date(tm.dateTime)),expected="+J(saved+". ")+"+"+J(last)+".replace('{0}',date)+' '+"+J(off)+";return tm.textContent===date&&s.title===expected&&document.getElementById('write').title==="+J(cmd+". ")+"+expected})()","actual native WebView localized date and complete saved tooltip");
  await t.Run("window.federModified()");
  await Need("document.getElementById('status').dataset.state==='dirty'&&document.getElementById('status').title.startsWith("+J(dirty+". ")+")&&document.getElementById('status').title.endsWith("+J(off)+")&&document.getElementById('write').title==="+J(cmd+". ")+"+document.getElementById('status').title","complete localized dirty status and save command");
  await t.Run("document.getElementById('prefs').click();document.querySelector('[data-section=keys]').click();document.getElementById('resetKeys').click();document.querySelector('[data-action=pen]').focus()");
  await Need("document.querySelector('#settings[open]')&&document.activeElement.dataset.action==='pen'&&document.activeElement.value==='S'&&document.querySelector('[data-action=textTool]').value==='T'","actual settings keyboard field and default bindings");
  await Key("t","KeyT",84);
  string duplicate=T("{0} ist schon für „{1}“ belegt.").Replace("{0}","T").Replace("{1}",T("Textmodus"));
  await Need("document.getElementById('keyWarning').textContent==="+J(duplicate)+"&&document.activeElement.value==='S'&&document.querySelector('[data-action=textTool]').value==='T'","actual conflicting trusted key warning fully localized, both bindings retained");
  await Key("q","KeyQ",81);
  await Need("document.activeElement.value==='Q'&&document.getElementById('keyWarning').textContent===''","valid trusted alternate key clears warning normally");
  await t.Run("document.getElementById('exitPrefs').click();void window.federSave()");
  await Need("!document.querySelector('#settings[open]')&&!federBusy()&&!federDirty(false)&&window.errors.length===0","dismiss unapplied settings, original save still works");
  Log("LOCALE LABELS TOTAL "+pass+" pass 0 fail");
 }
}
#endif
