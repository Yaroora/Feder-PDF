using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.IO.Compression;
using System.Text.Json;
using System.Diagnostics;

internal sealed partial class FederWindow : UserControl {
#if TEST
    const string Profile="TestProfile";
#else
    const string Profile="Feder2";
#endif
    const string Origin="https://feder.local";
    readonly WebView2 view=new(){Dock=DockStyle.Fill};
    internal string? FilePath;
    internal string? Position;
    internal bool Changed;
    readonly Desk desk;
    bool started,ready,picking,startupFailed,rendererExited;
    sealed record DeferredScriptNotice(long Generation,string? File,string Text);
    DeferredScriptNotice? deferredScriptNotice;
    bool OwnsDialogSource(long generation,string? file)=>!IsDisposed&&!desk.IsDisposed&&!rendererExited&&desk.tabs.Contains(this)&&
        generation==fileLoadGeneration&&string.Equals(file,FilePath,StringComparison.OrdinalIgnoreCase);
    void DeferScriptNotice(long generation,string? file,string message){
        if(OwnsDialogSource(generation,file))deferredScriptNotice=new(generation,file,message);
    }
    void PublishDeferredScriptNotice(){
        if(desk.active!=this||!ready)return;
        var notice=deferredScriptNotice;deferredScriptNotice=null;
        if(notice!=null&&OwnsDialogSource(notice.Generation,notice.File))Reply(new{action="notice",text=notice.Text});
    }
    internal TabGroup? Group;
    internal bool Started=>started;
    internal bool StartupFailed=>startupFailed;
    internal bool RendererExited=>rendererExited;
    internal bool CanReleaseWarmSpare=>ready&&!IsDisposed&&!startupFailed&&!rendererExited&&!Visible&&FilePath==null&&Group==null&&current==null&&baseline==null&&!Changed&&!picking&&!writing&&saving==0;
    static Task<CoreWebView2Environment>? sharedEnv;
    static Task<string>? sharedAssets;
    internal void Attach(string? path,string? pos){
        FilePath=path;Position=pos;desk.RefreshTabs();desk.Schedule();
        if(ready&&path!=null)OpenBlank(path);
    }
    void SetReady(){
        if(IsDisposed||startupFailed||rendererExited)return;
        MemoryTarget(!Visible);
        ready=true;desk.PublishUpdateUi(this);PublishLanguageChoice();PublishDeferredScriptNotice();
        if(FilePath!=null)OpenBlank(FilePath);
        if(desk.tabs.Contains(this))desk.Prepare();else desk.RecheckReadySpare(this);desk.ScheduleProgramCleanup(this);
    }
    #if TEST
    readonly string root=Path.Combine(Environment.CurrentDirectory,"test-state");
#else
    readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FederPDF");
#endif
    int saving;
    internal FederWindow(Desk owner,string? path,string? spot=null){
        desk=owner;FilePath=path;Position=spot;
        Dock=DockStyle.Fill;BackColor=Color.FromArgb(22,30,35);
        Controls.Add(view);
        Disposed+=(_,_)=>CancelPendingFileHash();
    }
    void MemoryTarget(bool low){if(IsDisposed||rendererExited||view.CoreWebView2==null)return;try{view.CoreWebView2.MemoryUsageTargetLevel=low?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;}catch(NotImplementedException){}catch(System.Runtime.InteropServices.COMException){}}
    internal void DeactivateTool(){if(ready&&!IsDisposed&&!rendererExited){Reply(new{action="deactivate"});MemoryTarget(true);}}
    internal async void Wake(bool activateRenderer=true){
        if(IsDisposed||startupFailed||rendererExited)return;
        if(started){
            if(ready){
                if(activateRenderer)MemoryTarget(false);
                view.Focus();
                if(activateRenderer)Reply(new{action="activate"});
                PublishDeferredScriptNotice();
                if(desk.tabs.Contains(this))desk.Prepare();desk.ScheduleProgramCleanup(this);
            }
            return;
        }
        started=true;
        try{await StartViewer();}
        catch(Exception ex){
            if(IsDisposed)return;
            // A failed, partially initialized control is not reused in place.
            // Re-select the tab to create a fresh control; a failed spare is discarded.
            if(!ready&&current==null&&!Changed){startupFailed=true;if(desk.DiscardFailedSpare(this))return;}
            if(!IsDisposed)await desk.NoticeAsync("Feder PDF",ex.Message);
        }
    }
    internal async Task<bool> CanClose(bool automatic=false){
        if(startupFailed)return !Changed&&current==null&&!writing&&saving==0;
        // A renderer exit makes the dirty state unknowable. Never automatically
        // discard it, including during an update or whole-app close.
        if(rendererExited&&!startupFailed){
            if(automatic)return false;
            if(saving!=0||writing){await desk.NoticeAsync("Feder PDF",FederLocale.T("Speichern läuft noch. Bitte erneut schließen, sobald die Datei gespeichert ist."));return false;}
            return await desk.PromptAsync(FederLocale.T("Speichern fehlgeschlagen"),
                FederLocale.T("Der PDF-Editor reagiert nicht mehr. Nicht gespeicherte Änderungen können nicht überprüft werden. Tab ohne Speichern schließen?"),
                FederLocale.T("Nicht speichern"),DialogResult.Yes,FederLocale.T("Abbrechen"))==DialogResult.Yes;
        }
        if(!started||!ready||view.CoreWebView2==null)return !Changed;
        if(!await WaitIdle()||rendererExited)return false;
        var state=await view.ExecuteScriptAsync("window.federTabState?.()");
        if(rendererExited)return false;
        if(state=="null")return !Changed;
        using var info=JsonDocument.Parse(state);
        var status=info.RootElement;
        if(status.GetProperty("spot").ValueKind==JsonValueKind.Object)Position=status.GetProperty("spot").GetRawText();
        if(!status.GetProperty("dirty").GetBoolean())return true;
        if(automatic){
            await view.ExecuteScriptAsync("window.federSave()");
            return await WaitIdle()&&!rendererExited&&await view.ExecuteScriptAsync("window.federDirty?.()")=="false"&&!rendererExited;
        }
        var answer=await desk.PromptAsync(FederLocale.T("Änderungen speichern?"),FederLocale.T("Änderungen in „")+Path.GetFileName(FilePath)+FederLocale.T("“ vor dem Schließen speichern?"),FederLocale.T("Speichern"),DialogResult.Yes,FederLocale.T("Nicht speichern"),DialogResult.No,FederLocale.T("Abbrechen"),DialogResult.Cancel);
        if(rendererExited||answer==DialogResult.Cancel)return false;
        if(answer==DialogResult.No)return true;
        await view.ExecuteScriptAsync("window.federSave()");
        return await WaitIdle()&&!rendererExited&&await view.ExecuteScriptAsync("window.federDirty?.()")=="false"&&!rendererExited;
    }
    async Task<bool> WaitIdle(){
        var clock=Stopwatch.StartNew();
        var budget=TimeSpan.FromSeconds(30);
        try{
            while(clock.Elapsed<budget){
                if(rendererExited)return false;
                if(saving==0){
                    var remaining=budget-clock.Elapsed;if(remaining<=TimeSpan.Zero)break;
                    if(await view.ExecuteScriptAsync("window.federBusy?.()").WaitAsync(remaining)!="true")return !rendererExited;
                }
                await Task.Delay(100);
            }
        }catch(TimeoutException){/* A stuck renderer must not block closing forever. */}
        await desk.NoticeAsync("Feder PDF",FederLocale.T("Speichern läuft noch. Bitte erneut schließen, sobald die Datei gespeichert ist."));return false;
    }
    internal Task<string> Run(string js)=>view.ExecuteScriptAsync(js);
    string Assets(){
#if TEST
        var bench=Path.Combine(Environment.CurrentDirectory,"benchmark-site");if(File.Exists(Path.Combine(bench,"web","viewer.html")))return bench;
#endif
        Directory.CreateDirectory(root);
        string dir=Path.Combine(root,typeof(FederWindow).Module.ModuleVersionId.ToString());
        lock(typeof(FederWindow))if(!Directory.Exists(dir)){
            string temp=dir+Guid.NewGuid();
            using var zip=typeof(FederWindow).Assembly.GetManifestResourceStream("site.zip")!;
            ZipFile.ExtractToDirectory(zip,temp);
            try{Directory.Move(temp,dir);}catch(IOException) when(Directory.Exists(dir)){Directory.Delete(temp,true);}
        }
        return dir;
    }
    // Only clear a failed initial load, never a different or already open document.
    void ResetFailedOpen(string path){
        if(IsDisposed||current!=null||writing||!string.Equals(FilePath,path,StringComparison.OrdinalIgnoreCase))return;
        FilePath=null;Position=null;baseline=null;Changed=false;
        desk.RefreshTabs();desk.Schedule();
    }
    internal async void OpenBlank(string path){
        if(picking||current!=null||startupFailed||rendererExited)return;
        picking=true;FilePath=path;desk.RefreshTabs();desk.Schedule();
        try{await Pick(path);}
        catch(Exception ex){if(!IsDisposed){ResetFailedOpen(path);await desk.NoticeAsync("Feder PDF",ex.Message);}}
        finally{picking=false;}
    }
    internal static Task<T> RetrySharedInitialization<T>(ref Task<T>? cached,Func<Task<T>> create){
        // Only faulted/cancelled shared initialization is retried. A healthy
        // or in-flight environment/asset task remains shared by every tab.
        if(cached==null||cached.IsFaulted||cached.IsCanceled)cached=create();
        return cached;
    }
    void HandleRendererFailure(CoreWebView2ProcessFailedKind kind){
        if(IsDisposed||kind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive))return;
        desk.CancelRendererModal(this);
        if(kind==CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)return;
        // Never reload a live document after a crash: unsaved edits may still be
        // unknown. Only a control where no document opened can be recreated.
        rendererExited=true;deferredScriptNotice=null;
        CancelReceiveOnRendererExit();
        if(current==null&&!Changed&&!writing&&saving==0){
            startupFailed=true;
            // Defer WebView disposal until its ProcessFailed callback returns.
            if(desk.IsHandleCreated&&!desk.IsDisposed)desk.BeginInvoke(new Action(()=>desk.DiscardFailedSpare(this)));
        }
    }
    async Task StartViewer(){
        var assets=RetrySharedInitialization(ref sharedAssets,()=>Task.Run(Assets));
        // The mapped virtual host is local. Skip the .local DNS delay on each navigation.
        var env=await RetrySharedInitialization(ref sharedEnv,()=>CoreWebView2Environment.CreateAsync(null,Path.Combine(root,Profile),new(){Language=FederLocale.Tag,AdditionalBrowserArguments="--host-resolver-rules=\"MAP feder.local ~NOTFOUND\""}));
        if(IsDisposed)return;
        await view.EnsureCoreWebView2Async(env);if(IsDisposed)return;
        var c=view.CoreWebView2;
        c.SetVirtualHostNameToFolderMapping("feder.local",await assets,CoreWebView2HostResourceAccessKind.Deny);
        c.Settings.IsZoomControlEnabled=false;
        c.Settings.IsPinchZoomEnabled=true;
        c.Settings.AreDevToolsEnabled=false;
        // Editable text uses WebView2's native spelling suggestions.
        // The viewer keeps its own menus everywhere else.
        c.Settings.AreDefaultContextMenusEnabled=true;
        // Native Chromium alerts, confirms and prompts use Feder's modal theme.
        c.Settings.AreDefaultScriptDialogsEnabled=false;
        c.ScriptDialogOpening+=(_,e)=>{
            var def=e.GetDeferral();
            long generation=fileLoadGeneration;string? file=FilePath;
            try{BeginInvoke(new Action(()=>{
                try{
                    // A hidden renderer's delayed dialog must not interrupt
                    // another document. A current hidden message is retained
                    // once for its own tab; a replaced file owns nothing.
                    if(!OwnsDialogSource(generation,file)||desk.active!=this){
                        if(OwnsDialogSource(generation,file)){
                            string message=e.Kind==CoreWebView2ScriptDialogKind.Alert?e.Message:
                                e.Message+"\n"+FederLocale.T("Der Dialog wurde im Hintergrund abgebrochen. Bitte erneut versuchen.");
                            DeferScriptNotice(generation,file,message);
                        }
                        if(e.Kind==CoreWebView2ScriptDialogKind.Alert)e.Accept();
                        return;
                    }
                    if(e.Kind==CoreWebView2ScriptDialogKind.Alert){
                        FederPrompt.Show(desk,e.Message);e.Accept();
                    }else if(e.Kind==CoreWebView2ScriptDialogKind.Prompt){
                        if(FederPrompt.TryInput(desk,FederLocale.T("Eingabe"),e.Message,e.DefaultText,out string result)){e.ResultText=result;e.Accept();}
                    }else if(FederPrompt.Ask(desk,FederLocale.T("Bestätigung"),e.Message,FederLocale.T("OK"),FederLocale.T("Abbrechen")))e.Accept();
                }catch{}finally{def.Complete();}
            }));}catch{def.Complete();}
        };
        c.ContextMenuRequested+=(_,e)=>{
#if TEST
            File.AppendAllText("qa32.log","Context menu editable="+e.ContextMenuTarget.IsEditable+"; items="+string.Join(",",e.MenuItems.Select(i=>i.Name+":"+i.Label))+"\n");e.Handled=true;
#else
            if(!e.ContextMenuTarget.IsEditable)e.Handled=true;
#endif
        };
        c.DocumentTitleChanged+=(_,_)=>{bool next=c.DocumentTitle.StartsWith("*");if(next!=Changed){Changed=next;desk.RefreshTabs();}};
        bool navigated=false;
        void External(string url){
            if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme is not ("https" or "http")||u.Host=="feder.local")return;
            long generation=fileLoadGeneration;string? file=FilePath;
            BeginInvoke(new Action(async()=>{
                bool Current()=>OwnsDialogSource(generation,file)&&desk.active==this&&desk.Enabled;
                if(!Current()){
                    DeferScriptNotice(generation,file,FederLocale.T("Der Dialog wurde im Hintergrund abgebrochen. Bitte erneut versuchen."));
                    return;
                }
                if(await desk.PromptAsync(FederLocale.T("Link im Browser öffnen?"),u.AbsoluteUri,FederLocale.T("Link öffnen"),DialogResult.Yes,FederLocale.T("Abbrechen"))!=DialogResult.Yes||!Current())return;
                try{
                    var brave=new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}
                        .Select(f=>Path.Combine(Environment.GetFolderPath(f),"BraveSoftware","Brave-Browser","Application","brave.exe")).FirstOrDefault(File.Exists);
                    if(brave!=null){var start=new ProcessStartInfo(brave){UseShellExecute=false};start.ArgumentList.Add(u.AbsoluteUri);Process.Start(start);}
                    else Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});
                }catch(Exception err){await desk.NoticeAsync(FederLocale.T("Link konnte nicht geöffnet werden"),err.Message);}
            }));
        }
        c.NavigationStarting+=(_,e)=>{
            if(navigated||e.Uri!=Origin+"/web/viewer.html?file="){e.Cancel=true;if(e.IsUserInitiated)External(e.Uri);return;}
            navigated=true;
        };
        c.NewWindowRequested+=(_,e)=>{e.Handled=true;if(e.IsUserInitiated)External(e.Uri);};
        c.ProcessFailed+=(_,e)=>HandleRendererFailure(e.ProcessFailedKind);
        c.DownloadStarting+=Save;
        c.WebMessageReceived+=(_,e)=>{
            Receive(e);
        };
        var url=Origin+"/web/viewer.html?file=";
        c.Settings.AreBrowserAcceleratorKeysEnabled=false;
#if TEST
        if(File.Exists("zoom-preload.js"))await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText("zoom-preload.js"));
        await c.AddScriptToExecuteOnDocumentCreatedAsync("window.FEDER_TEST_SAVE_JOB=true;window.errors=[];window.onerror=(m,f,l)=>errors.push(m+' '+l);window.onunhandledrejection=e=>errors.push(String(e.reason));console.error=(...a)=>errors.push(a.join(' '))");
#endif
        await c.AddScriptToExecuteOnDocumentCreatedAsync("window.FEDER_LANGUAGE="+JsonSerializer.Serialize(FederLocale.Code)+";window.FEDER_LOCALE="+JsonSerializer.Serialize(FederLocale.Tag)+";window.FEDER_LANGUAGE_CHOICE="+JsonSerializer.Serialize(FederLocale.Choice)+";window.FEDER_HISTORY_TOKENS=true;window.FEDER_HISTORY_PAGES=true;window.FEDER_FILE_TOKENS=true;window.FEDER_FILE_OWNER_TOKENS=true");
        c.Navigate(url);
#if TEST
        // The tab host runs the tests.
#endif

    }

    void Save(object? sender,CoreWebView2DownloadStartingEventArgs e){
        var def=e.GetDeferral();saving++;e.Handled=true;
        BeginInvoke(new Action(async()=>{
            try{
                var op=e.DownloadOperation;
                string target;
#if TEST
                var syntheticCopy=workloadCopyTarget;
                if(syntheticCopy!=null){
                    workloadCopyTarget=null;target=RequireWorkloadCopyTarget(syntheticCopy);
                }else
#endif
                {
                    var name=Path.GetFileName(e.ResultFilePath);
                    using var dlg=new SaveFileDialog{FileName=Path.GetFileNameWithoutExtension(name)+FederLocale.T(" - bearbeitet.pdf"),Filter=FederLocale.T("PDF-Datei")+"|*.pdf",DefaultExt="pdf",OverwritePrompt=false};
                    if(!name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)){dlg.Filter=FederLocale.T("Alle Dateien")+"|*.*";dlg.FileName=name;dlg.DefaultExt="";}
                    if(dlg.ShowDialog(this)!=DialogResult.OK){e.Cancel=true;saving--;return;}
                    target=dlg.FileName;
                }
                if(string.Equals(target,current,StringComparison.OrdinalIgnoreCase)){e.Cancel=true;saving--;FederPrompt.Show(desk,FederLocale.T("Zum Speichern im Original Strg+S verwenden."));return;}
                bool replace=File.Exists(target);
#if TEST
                if(syntheticCopy!=null&&replace)throw new IOException("Refusing to replace synthetic copy target");
#endif
                if(replace&&!FederPrompt.Ask(desk,FederLocale.T("Datei ersetzen?"),Path.GetFileName(target),FederLocale.T("Ersetzen"),FederLocale.T("Abbrechen"))){e.Cancel=true;saving--;return;}
                string tmp=Path.Combine(Path.GetDirectoryName(target)!,"Feder-"+Guid.NewGuid()+".tmp");
                e.ResultFilePath=tmp;
                bool done=false;
                op.StateChanged+=async (_,_)=>{
                    if(done||op.State==CoreWebView2DownloadState.InProgress)return;
                    done=true;saving--;
                    try{
                        if(op.State!=CoreWebView2DownloadState.Completed)throw new IOException(op.InterruptReason.ToString());
                        File.Move(tmp,target,replace);
                        
                    }catch(Exception ex){await desk.NoticeAsync(FederLocale.T("Speichern fehlgeschlagen"),ex.Message);}
                };
            }catch(Exception ex){saving--;e.Cancel=true;FederPrompt.Show(desk,ex.Message);}
            finally{def.Complete();}
        }));
    }
}


