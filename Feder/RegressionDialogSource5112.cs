#if TEST
using System.Text.Json;
partial class FederWindow{
 internal long TestDialogGeneration=>fileLoadGeneration;
 internal bool TestOwnsDialog(long generation,string? file)=>OwnsDialogSource(generation,file);
 internal string? TestDeferredDialogNotice=>deferredScriptNotice?.Text;
 internal Task TestResetDialogSource()=>HandleRequest("reset");
}
partial class Desk{
 async Task TestDialogSource5112(){
  if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Use fresh isolated blank TEST session");
  var first=active!;await Ready(first,false);var second=Add(null,useSpare:false);SelectTab(second);await Ready(second,false);SelectTab(first);
  int pass=0;
  void Need(bool ok,string label){if(!ok)throw new Exception("FAIL DIALOG SOURCE "+label);Log("PASS DIALOG SOURCE "+label);pass++;}
  async Task Wait(Func<Task<bool>> done,string label,int timeout=10000){long until=Environment.TickCount64+timeout;do{if(await done()){Need(true,label);return;}await Task.Delay(40);}while(Environment.TickCount64<until);Need(false,label);}
  async Task<bool> Js(FederWindow t,string expr)=>await t.Run("Boolean("+expr+")")=="true";
  string J(string s)=>JsonSerializer.Serialize(s);
  async Task<(string Result,bool Shown)> Browser(FederWindow source,string js,DialogResult choice,string? input=null){
   bool shown=false;using var timer=new System.Windows.Forms.Timer{Interval=80};
   timer.Tick+=(_,_)=>{
    var dlg=Application.OpenForms.OfType<FederPrompt>().LastOrDefault(x=>x.Visible);if(dlg==null)return;
    shown=true;timer.Stop();
    if(input!=null)dlg.Controls.OfType<TextBox>().Single(x=>!x.ReadOnly).Text=input;
    var button=dlg.Controls.OfType<Button>().FirstOrDefault(x=>x.Tag is DialogResult r&&r==choice);
    if(button!=null)button.PerformClick();else dlg.Close();
   };
   timer.Start();
   try{return(await source.Run(js).WaitAsync(TimeSpan.FromSeconds(12)),shown);}
   finally{timer.Stop();}
  }
  await Wait(()=>Task.FromResult(first.DialogReady&&second.DialogReady&&active==first),"two actual live WebViews, one hidden");
  await second.Run("window.qaDialogNotices=[];chrome.webview.addEventListener('message',e=>{if(e.data.action==='notice')qaDialogNotices.push(e.data.text)})");
  await first.Run("document.getElementById('open').focus()");
  await Wait(()=>Js(first,"document.activeElement.id==='open'"),"actual active viewer control focused");
  string a="Synthetic hidden alert A",b="Synthetic hidden alert B";
  var result=await Browser(second,"(()=>{alert("+J(a)+");return true})()",DialogResult.Cancel);
  Need(result.Result=="true"&&!result.Shown&&second.TestDeferredDialogNotice==a&&active==first&&await Js(first,"document.activeElement.id==='open'"),"real hidden alert completes without native modal or stealing active focus");
  result=await Browser(second,"(()=>{alert("+J(b)+");return true})()",DialogResult.Cancel);
  Need(result.Result=="true"&&!result.Shown&&second.TestDeferredDialogNotice==b,"only latest still-owned local notice retained");
  SelectTab(second);
  await Wait(()=>Js(second,"qaDialogNotices.filter(x=>x==="+J(b)+").length===1&&!qaDialogNotices.includes("+J(a)+")&&document.getElementById('notice').textContent==="+J(b)),"actual activation replays exact bounded source notice once");
  SelectTab(first);SelectTab(second);await Task.Delay(150);
  Need(second.TestDeferredDialogNotice==null&&await Js(second,"qaDialogNotices.filter(x=>x==="+J(b)+").length===1"),"reselection cannot replay consumed message");
  string retry=FederLocale.T("Der Dialog wurde im Hintergrund abgebrochen. Bitte erneut versuchen.");
  SelectTab(first);string confirm="Synthetic hidden confirmation";
  result=await Browser(second,"confirm("+J(confirm)+")",DialogResult.Cancel);
  Need(result.Result=="false"&&!result.Shown&&active==first&&second.TestDeferredDialogNotice==confirm+"\n"+retry,"real hidden confirm safely returns Cancel with retry notice");
  SelectTab(second);
  await Wait(()=>Js(second,"qaDialogNotices.includes("+J(confirm+"\n"+retry)+")"),"hidden confirmation retry notice owned by source tab");
  SelectTab(first);string prompt="Synthetic hidden prompt";
  result=await Browser(second,"prompt("+J(prompt)+",'default')",DialogResult.Cancel);
  Need(result.Result=="null"&&!result.Shown&&active==first&&second.TestDeferredDialogNotice==prompt+"\n"+retry,"real hidden prompt cannot accept input and retains retry notice");
  SelectTab(second);
  await Wait(()=>Js(second,"qaDialogNotices.includes("+J(prompt+"\n"+retry)+")"),"hidden prompt retry notice reaches original tab");
  result=await Browser(second,"confirm('Synthetic active confirm')",DialogResult.Yes);
  Need(result.Shown&&result.Result=="true"&&active==second,"current active confirm still uses actual native Feder modal and accepts");
  result=await Browser(second,"prompt('Synthetic active prompt','default')",DialogResult.OK,"actual QA input");
  Need(result.Shown&&result.Result==J("actual QA input")&&active==second,"current active prompt preserves actual native input result");
  result=await Browser(second,"(()=>{alert('Synthetic active alert');return true})()",DialogResult.OK);
  Need(result.Shown&&result.Result=="true"&&active==second,"current active alert still visible in actual native Feder modal");
  SelectTab(first);long oldGeneration=second.TestDialogGeneration;string stale="Synthetic obsolete alert";
  result=await Browser(second,"(()=>{alert("+J(stale)+");return true})()",DialogResult.Cancel);
  Need(result.Result=="true"&&!result.Shown&&second.TestOwnsDialog(oldGeneration,second.FilePath)&&second.TestDeferredDialogNotice==stale,"exact source generation owns pending hidden alert");
  await second.TestResetDialogSource();
  Need(second.TestDialogGeneration!=oldGeneration&&!second.TestOwnsDialog(oldGeneration,second.FilePath),"native reset invalidates old source generation, also external-link guard");
  SelectTab(second);await Task.Delay(150);
  Need(second.TestDeferredDialogNotice==null&&await Js(second,"!qaDialogNotices.includes("+J(stale)+")"),"replacement never receives obsolete hidden message");
  Need(await Js(first,"window.errors.length===0")&&await Js(second,"window.errors.length===0"),"no JavaScript errors in either actual viewer");
  Log("DIALOG SOURCE TOTAL "+pass+" pass 0 fail");
 }
}
#endif
