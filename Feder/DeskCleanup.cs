partial class Desk {
 #if !TEST
    bool cleanupScheduled;
    internal async void ScheduleProgramCleanup(FederWindow t){
        if(cleanupScheduled||active!=t||exiting)return;
        cleanupScheduled=true;
        try{
            await Task.Delay(TimeSpan.FromSeconds(15),stop.Token);
            var tab=active;
            if(tab==null||!tab.Started||updateBusy||checking||exiting){cleanupScheduled=false;return;}
            var ready=await tab.Run("Boolean(window.federTabState&&((!PDFViewerApplication.pdfDocument&&document.body.classList.contains('start'))||PDFViewerApplication.pdfDocument?.numPages>0))");
            if(ready!="true"){cleanupScheduled=false;return;}
            await Task.Run(()=>AppCleanup.Clean(folder,Application.ExecutablePath,Path.Combine(folder,typeof(FederWindow).Module.ModuleVersionId.ToString()),FederUpdates.Current));
        }catch(OperationCanceledException){}catch{cleanupScheduled=false;}
    }
 #else
    internal void ScheduleProgramCleanup(FederWindow t){}
 #endif
}
