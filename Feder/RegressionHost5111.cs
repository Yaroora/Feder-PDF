#if TEST
using Microsoft.Web.WebView2.Core;
partial class FederWindow {
    internal async Task<bool> TestMissingPathRejected(string path){
        try{await Pick(path);return false;}catch(FileNotFoundException){return true;}
    }
    internal void TestResetFailedOpen(string path)=>ResetFailedOpen(path);
    // Exercise the lifecycle handler, without terminating any actual process.
    internal void TestRendererFailure(CoreWebView2ProcessFailedKind kind)=>HandleRendererFailure(kind);
}
partial class Desk {
    async Task TestHost5111(){
        int pass=0;
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL HOST "+label);Log("PASS HOST "+label);pass++;}
        async Task Wait(Func<Task<bool>> condition,string label){
            for(int i=0;i<100;i++){if(await condition()){Need(true,label);return;}await Task.Delay(60);}
            Need(false,label);
        }
        Task<int>? cached=null;int creates=0;
        Task<int> Create(){creates++;return Task.FromResult(17);}
        var first=FederWindow.RetrySharedInitialization(ref cached,Create);
        Need(await first==17&&ReferenceEquals(first,FederWindow.RetrySharedInitialization(ref cached,Create))&&creates==1,"healthy task stays shared");
        cached=Task.FromException<int>(new IOException("synthetic initialization fault"));_=cached.Exception;
        Need(await FederWindow.RetrySharedInitialization(ref cached,Create)==17&&creates==2,"faulted task replaced");
        cached=Task.FromCanceled<int>(new CancellationToken(true));
        Need(await FederWindow.RetrySharedInitialization(ref cached,Create)==17&&creates==3,"cancelled task replaced");
        var pending=new TaskCompletionSource<int>();cached=pending.Task;
        Need(ReferenceEquals(pending.Task,FederWindow.RetrySharedInitialization(ref cached,Create))&&creates==3,"in-flight task stays shared");pending.SetResult(19);
        var tab=active!;if(tab.FilePath!=null)throw new Exception("HOST test must start on a blank disposable session without PDF arguments");await Ready(tab,false);
        string missing=Path.Combine(Environment.CurrentDirectory,"missing-"+Guid.NewGuid().ToString("N")+".pdf");
        Need(await tab.TestMissingPathRejected(missing),"missing initial file rejects instead of returning success");
        tab.FilePath=missing;tab.Position="old position";
        tab.TestResetFailedOpen(missing+"-other");Need(tab.FilePath==missing&&tab.Position=="old position","unrelated failed path cannot clear tab");
        tab.TestResetFailedOpen(missing);Need(tab.FilePath==null&&tab.Position==null,"matching failed pending file clears phantom tab and position");
        var other=Add(null);SelectTab(other);await Ready(other,false);SelectTab(tab);await Ready(tab,false);
        var prompt=PromptAsync("QA modal","Synthetic renderer lifecycle","OK",DialogResult.Yes,"Cancel");
        await Wait(async()=>ModalOpen&&await tab.Run("Boolean(document.querySelector('#federModal[open]'))")=="true","inline modal opened");
        other.TestRendererFailure(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        Need(ModalOpen&&!strip.Enabled&&!prompt.IsCompleted,"unrelated renderer failure does not cancel modal");
        tab.TestRendererFailure(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive);
        Need(await prompt.WaitAsync(TimeSpan.FromSeconds(10))==DialogResult.Cancel&&strip.Enabled&&!ModalOpen,"matching renderer failure cancels and immediately unlocks");
        await Wait(async()=>await tab.Run("!document.querySelector('#federModal[open]')")=="true","stalled-renderer dismissal is idempotent when renderer responds");
        Need(!tab.RendererExited&&!tab.StartupFailed,"unresponsive event does not discard live viewer");
        int index=tabs.IndexOf(other);var group=new TabGroup{Name="Host QA",ColorIndex=10};other.Group=group;
        other.TestRendererFailure(CoreWebView2ProcessFailedKind.RenderProcessExited);
        Need(other.StartupFailed&&other.RendererExited&&await other.CanClose(true),"crashed no-document control is safe to replace");
        SelectTab(other);var fresh=active!;
        Need(fresh!=other&&other.IsDisposed&&tabs[index]==fresh&&fresh.Group==group,"explicit reselection recreates failed blank in exact group and slot");await Ready(fresh,false);
        if(File.Exists("blank.pdf")){
            Open(Path.GetFullPath("blank.pdf"));var doc=active!;await Ready(doc);
            doc.Changed=true; // Conservative dirty-state marker on the disposable PDF.
            doc.TestRendererFailure(CoreWebView2ProcessFailedKind.RenderProcessExited);
            Need(doc.RendererExited&&!doc.StartupFailed&&!await doc.CanClose(true),"loaded document cannot auto-close or auto-reload after renderer exit");
            SelectTab(doc);Need(active==doc&&!doc.IsDisposed,"loaded crashed document remains in session for explicit user decision");
        }
        Log("HOST TOTAL "+pass+" pass 0 fail (synthetic lifecycle events; no real crash)");
    }
}
#endif