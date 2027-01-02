#if TEST
partial class Desk {
    async Task TestIntegratedUi5108(){
        int pass=0,fail=0;
        void Check(bool ok,string label){Log((ok?"PASS ":"FAIL ")+"INLINE UI "+label);if(ok)pass++;else fail++;}
        async Task<bool> Wait(Func<Task<bool>> condition){
            for(int i=0;i<100;i++){if(await condition())return true;await Task.Delay(60);}
            return false;
        }
        async Task<bool> Js(FederWindow t,string js)=>await t.Run("Boolean("+js+")")=="true";
        var tab=active!;
        var id=NewUpdateId();
        SetUpdateUi(new(id,"offer",true,"Update verfügbar","Du kannst während des Downloads weiterarbeiten.","Version 99.8.7","Dieses Update überspringen",false,"Herunterladen","Später",hideLabel:"Schliessen",indicator:"Update anzeigen"));
        Check(await Wait(()=>Js(tab,"!document.getElementById('federUpdatePanel').hidden")),"offer rendered in existing viewer");
        Check(await Js(tab,"getComputedStyle(document.getElementById('federUpdateTitle')).fontSize==='15px'&&parseFloat(getComputedStyle(document.getElementById('federUpdatePanel')).borderRadius)>0"),"compact Feder typography and surface");
        await Snap("inline-update-offer");
        using var token=new CancellationTokenSource();updateCancel=token;updateBusy=true;
        SetUpdateUi(new(id,"downloading",true,"Update wird heruntergeladen","Du kannst während des Downloads weiterarbeiten.","Version 99.8.7",cancel:"Abbrechen",hideLabel:"Ausblenden",percent:65,bytesText:"49 von 70 MB",indicator:"Update wird heruntergeladen"));
        Check(await Wait(()=>Js(tab,"document.getElementById('federUpdatePercent').textContent==='65%'&&document.getElementById('federUpdateBytes').textContent==='49 von 70 MB'")),"separate honest percentage and size");
        Check(await Js(tab,"!document.body.inert&&!document.querySelector('dialog[open]')&&getComputedStyle(document.getElementById('federUpdateCentre')).pointerEvents==='none'"),"download does not block the editor");
        await Snap("inline-update-progress");
        await tab.Run("document.getElementById('federUpdateClose').click()");
        Check(await Wait(async()=>!updateUi.open&&await Js(tab,"document.getElementById('federUpdatePanel').hidden&&!document.getElementById('federUpdateIndicator').hidden"))&&!token.IsCancellationRequested,"cross hides progress without cancellation");
        SetUpdateUi(updateUi with{percent=82,bytesText="57 von 70 MB"});
        Check(await Wait(()=>Js(tab,"document.getElementById('federUpdatePanel').hidden&&document.getElementById('federUpdatePercent').textContent==='82%'")),"hidden download continues without popping back up");
        Check(strip.Enabled&&await Js(tab,"!document.body.inert&&!document.querySelector('dialog[open]')"),"native tab strip and editor available");
        var second=Add(null);SelectTab(second);await Ready(second,false);
        Check(await Wait(()=>Js(second,"document.getElementById('federUpdatePanel').hidden&&!document.getElementById('federUpdateIndicator').hidden")),"new tab mirrors hidden download");
        await second.Run("document.getElementById('federUpdateIndicator').click()");
        Check(await Wait(async()=>updateUi.open&&await Js(second,"!document.getElementById('federUpdatePanel').hidden&&document.getElementById('federUpdatePercent').textContent==='82%'")),"indicator reopens live download");
        await tab.Run("window.hiddenUpdateMessages=0;chrome.webview.addEventListener('message',e=>{if(e.data.action==='federUpdateUI')hiddenUpdateMessages++})");
        SetUpdateUi(updateUi with{percent=83});SetUpdateUi(updateUi with{percent=84});
        Check(await Wait(()=>Js(second,"document.getElementById('federUpdatePercent').textContent==='84%'")),"active tab receives current download progress");
        Check(await Js(tab,"hiddenUpdateMessages===0"),"hidden tab is not awakened for progress updates");
        SelectTab(tab);await Ready(tab);
        Check(await Wait(()=>Js(tab,"document.getElementById('federUpdatePercent').textContent==='84%'")),"returning tab immediately receives latest progress snapshot");
        Check(await Wait(()=>Js(tab,"!document.getElementById('federUpdatePanel').hidden")),"switch back mirrors visible state");
        Check(!token.IsCancellationRequested,"tab switching does not cancel");
        await tab.Run("document.documentElement.dataset.skin='light'");
        Check(await Wait(()=>Js(tab,"getComputedStyle(document.getElementById('federUpdatePanel')).backgroundColor==='rgb(255, 255, 255)'")),"light theme follows Feder");
        await Snap("inline-update-light");
        await tab.Run("document.documentElement.dataset.skin='dark'");
        await tab.Run("document.querySelector('#federUpdateSecondary').click()");
        Check(await Wait(()=>Task.FromResult(token.IsCancellationRequested)),"cancel button cancels explicitly");
        updateCancel=null;UpdateIdle();
        Check(await Wait(()=>Js(tab,"document.getElementById('federUpdateCentre').hidden")),"idle removes update card and indicator");
        SetUpdateUi(new(NewUpdateId(),"ready",false,"Update ready",primary:"Restart",indicator:"Update ready"));
        SelectTab(second);await Ready(second,false);
        Check(await Wait(()=>Js(second,"document.getElementById('federUpdatePanel').dataset.kind==='ready'&&!document.getElementById('federUpdateIndicator').hidden")),"hidden tab receives ready state on activation");
        SetUpdateUi(new(NewUpdateId(),"error",true,"Synthetic update error",primary:"OK",indicator:"Update error"));
        SelectTab(tab);await Ready(tab);
        Check(await Wait(()=>Js(tab,"document.getElementById('federUpdatePanel').dataset.kind==='error'&&!document.getElementById('federUpdatePanel').hidden")),"hidden tab receives error state on activation");
        UpdateIdle();SelectTab(second);await Ready(second,false);
        Check(await Wait(()=>Js(second,"document.getElementById('federUpdateCentre').hidden")),"cancelled or idle update clears on activation");
        SelectTab(tab);await Ready(tab);
        // Keep the offer active in the second tab. The hidden viewer's stale
        // actions must not affect it, but the old view must recover on return.
        SetUpdateUi(new(NewUpdateId(),"offer",true,"Update available",primary:"Download",secondary:"Later",skipLabel:"Skip"));
        Check(await Wait(()=>Js(tab,"!document.getElementById('federUpdatePanel').hidden&&document.getElementById('federUpdatePanel').dataset.kind==='offer'")),"test offer rendered before tab switch");
        SelectTab(second);await Ready(second,false);
        bool dismissed=await Js(tab,"(()=>{document.getElementById('federUpdateSkip').checked=true;document.getElementById('federUpdateSkip').dispatchEvent(new Event('change'));document.getElementById('federUpdateClose').click();return document.getElementById('federUpdatePanel').hidden})()");
        Check(dismissed&&await Wait(()=>Js(tab,"!document.getElementById('federUpdatePanel').hidden&&document.getElementById('federUpdateSkip').checked"))&&updateUi.kind=="offer"&&updateUi.open,"inactive offer dismiss rejected and renderer authoritative state restored");
        bool accepted=await Js(tab,"(()=>{document.getElementById('federUpdatePrimary').click();return document.getElementById('federUpdatePrimary').disabled})()");
        Check(accepted&&await Wait(()=>Js(tab,"!document.getElementById('federUpdatePrimary').disabled"))&&updateUi.kind=="offer"&&updateUi.open,"inactive accept rejected and optimistic button unlocked");
        SelectTab(tab);await Ready(tab);
        Check(await Wait(()=>Js(tab,"!document.getElementById('federUpdatePanel').hidden&&!document.getElementById('federUpdatePrimary').disabled")),"returning to tab shows authoritative offer");
        UpdateIdle();
        var ask=PromptAsync("Sprache ändern","Die Sprache wird nach dem Neustart angewendet.","Jetzt neu starten",DialogResult.Yes,"Später");
        Check(await Wait(()=>Js(tab,"Boolean(document.querySelector('#federModal[open]'))")),"common prompt lives in existing viewer");
        Check(!strip.Enabled&&await Js(tab,"document.activeElement.textContent==='Später'"),"safe default and native tab lock");
        await Snap("inline-prompt-dark");
        await tab.Run("document.getElementById('federModal').close()");
        Check(await ask==DialogResult.Cancel&&strip.Enabled&&!ModalOpen,"external close safely cancels and unlocks");
        Drop(second);
        Log("INLINE UI TOTAL "+pass+" pass "+fail+" fail");
    }
}
#endif
