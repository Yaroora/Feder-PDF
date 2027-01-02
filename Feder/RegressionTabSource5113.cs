#if TEST
partial class Desk {
    async Task TestTabSource5113(){
        if(tabs.Count!=1||active?.FilePath!=null)throw new Exception("Fresh isolated blank TEST session required");
        int pass=0;
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL TABSOURCE "+label);Log("PASS TABSOURCE "+label);pass++;}
        async Task Wait(Func<bool> predicate,string label){for(int i=0;i<150&&!predicate();i++)await Task.Delay(30);Need(predicate(),label);}
        var hidden=active!;AddBlank();var foreground=active!;await Ready(foreground,false);
        Need(active==foreground&&tabs.Count==2&&!hidden.Visible&&foreground.Visible,"background and active blank viewers established");
        var before=tabs.ToArray();Theme(false);
        // Theme light is a non-destructive, ordered sentinel for actual hidden WebView messages.
        await hidden.Run("chrome.webview.postMessage('tab:close');chrome.webview.postMessage('tab:new');chrome.webview.postMessage('tab:next');chrome.webview.postMessage('theme:light');true");
        await Wait(()=>BackColor==ColorTranslator.FromHtml("#E9EFED"),"hidden WebView sentinel received after queued messages");
        await Task.Delay(300);Need(ReferenceEquals(active,foreground)&&!foreground.IsDisposed&&!hidden.IsDisposed&&tabs.SequenceEqual(before),"hidden close/new/next cannot operate on current tab or order");Theme(false);
        await foreground.Run("chrome.webview.postMessage('tab:prev');true");await Wait(()=>active==hidden,"active previous command still switches tab");
        await hidden.Run("chrome.webview.postMessage('tab:new');true");await Wait(()=>tabs.Count==3&&active!=hidden&&active!=foreground,"active new command still creates exactly one new tab");var extra=active!;await Ready(extra,false);
        await extra.Run("chrome.webview.postMessage('tab:close');true");await Wait(()=>tabs.Count==2&&extra.IsDisposed,"active close command still closes its own blank tab");
        Need(tabs.SequenceEqual(before)&&!foreground.IsDisposed&&!hidden.IsDisposed,"original tabs intact and in order");
        Need(await active!.Run("window.errors.length===0")=="true","runtime error-free");
        Log("TABSOURCE TOTAL "+pass+" pass 0 fail");
    }
}
#endif
