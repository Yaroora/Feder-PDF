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
    bool started,ready,picking;
    internal TabGroup? Group;
    internal bool Started=>started;
    static Task<CoreWebView2Environment>? sharedEnv;
    static Task<string>? sharedAssets;
    internal void Attach(string? path,string? pos){
        FilePath=path;Position=pos;desk.RefreshTabs();desk.Schedule();
        if(ready&&path!=null)OpenBlank(path);
    }
    void SetReady(){
        MemoryTarget(!Visible);
        ready=true;desk.PublishUpdateUi(this);
        if(FilePath!=null)OpenBlank(FilePath);
        if(desk.tabs.Contains(this))desk.Prepare();desk.ScheduleProgramCleanup(this);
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
    }
    void MemoryTarget(bool low){if(IsDisposed||view.CoreWebView2==null)return;try{view.CoreWebView2.MemoryUsageTargetLevel=low?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;}catch(NotImplementedException){}catch(System.Runtime.InteropServices.COMException){}}
    internal void DeactivateTool(){if(ready&&!IsDisposed){Reply(new{action="deactivate"});MemoryTarget(true);}}
    internal async void Wake(){
        if(started){
            if(ready){MemoryTarget(false);view.Focus();Reply(new{action="activate"});if(desk.tabs.Contains(this))desk.Prepare();desk.ScheduleProgramCleanup(this);}
            return;
        }
        started=true;
        try{await StartViewer();}
        catch(Exception ex){if(!IsDisposed)await desk.NoticeAsync("Feder PDF",ex.Message);}
    }
    internal async Task<bool> CanClose(bool automatic=false){
        if(!started||!ready||view.CoreWebView2==null)return !Changed;
        if(!await WaitIdle())return false;
        var state=await view.ExecuteScriptAsync("window.federTabState?.()");
        if(state=="null")return !Changed;
        using var info=JsonDocument.Parse(state);
        var status=info.RootElement;
        if(status.GetProperty("spot").ValueKind==JsonValueKind.Object)Position=status.GetProperty("spot").GetRawText();
        if(!status.GetProperty("dirty").GetBoolean())return true;
        if(automatic){
            await view.ExecuteScriptAsync("window.federSave()");
            return await WaitIdle()&&await view.ExecuteScriptAsync("window.federDirty?.()")=="false";
        }
        var answer=await desk.PromptAsync(FederLocale.T("Änderungen speichern?"),FederLocale.T("Änderungen in „")+Path.GetFileName(FilePath)+FederLocale.T("“ vor dem Schließen speichern?"),FederLocale.T("Speichern"),DialogResult.Yes,FederLocale.T("Nicht speichern"),DialogResult.No,FederLocale.T("Abbrechen"),DialogResult.Cancel);
        if(answer==DialogResult.Cancel)return false;
        if(answer==DialogResult.No)return true;
        await view.ExecuteScriptAsync("window.federSave()");
        return await WaitIdle()&&await view.ExecuteScriptAsync("window.federDirty?.()")=="false";
    }
    async Task<bool> WaitIdle(){
        for(int i=0;i<300;i++){
            if(saving==0&&await view.ExecuteScriptAsync("window.federBusy?.()")!="true")return true;
            await Task.Delay(100);
        }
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
    internal async void OpenBlank(string path){
        if(picking||current!=null)return;
        picking=true;FilePath=path;desk.RefreshTabs();desk.Schedule();
        try{await Pick(path);}
        catch(Exception ex){if(!IsDisposed){FilePath=null;desk.RefreshTabs();await desk.NoticeAsync("Feder PDF",ex.Message);}}
        finally{picking=false;}
    }
    async Task StartViewer(){
        var assets=sharedAssets??=Task.Run(Assets);
        // The mapped virtual host is local. Skip the .local DNS delay on each navigation.
        var env=await (sharedEnv??=CoreWebView2Environment.CreateAsync(null,Path.Combine(root,Profile),new(){Language=FederLocale.Tag,AdditionalBrowserArguments="--host-resolver-rules=\"MAP feder.local ~NOTFOUND\""}));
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
            try{BeginInvoke(new Action(()=>{
                try{
                    if(IsDisposed||desk.IsDisposed)return;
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
            BeginInvoke(new Action(async()=>{
                if(await desk.PromptAsync(FederLocale.T("Link im Browser öffnen?"),u.AbsoluteUri,FederLocale.T("Link öffnen"),DialogResult.Yes,FederLocale.T("Abbrechen"))!=DialogResult.Yes)return;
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
        c.DownloadStarting+=Save;
        c.WebMessageReceived+=(_,e)=>{
            Receive(e);
        };
        var url=Origin+"/web/viewer.html?file=";
        c.Settings.AreBrowserAcceleratorKeysEnabled=false;
#if TEST
        await c.AddScriptToExecuteOnDocumentCreatedAsync("window.errors=[];window.onerror=(m,f,l)=>errors.push(m+' '+l);window.onunhandledrejection=e=>errors.push(String(e.reason));console.error=(...a)=>errors.push(a.join(' '))");
#endif
        await c.AddScriptToExecuteOnDocumentCreatedAsync("window.FEDER_LANGUAGE="+JsonSerializer.Serialize(FederLocale.Code)+";window.FEDER_LOCALE="+JsonSerializer.Serialize(FederLocale.Tag)+";window.FEDER_LANGUAGE_CHOICE="+JsonSerializer.Serialize(FederLocale.Choice));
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
                var name=Path.GetFileName(e.ResultFilePath);
                using var dlg=new SaveFileDialog{FileName=Path.GetFileNameWithoutExtension(name)+FederLocale.T(" - bearbeitet.pdf"),Filter=FederLocale.T("PDF-Datei")+"|*.pdf",DefaultExt="pdf",OverwritePrompt=false};
                if(!name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)){dlg.Filter=FederLocale.T("Alle Dateien")+"|*.*";dlg.FileName=name;dlg.DefaultExt="";}
                if(dlg.ShowDialog(this)!=DialogResult.OK){e.Cancel=true;saving--;return;}
                var target=dlg.FileName;
                if(string.Equals(target,current,StringComparison.OrdinalIgnoreCase)){e.Cancel=true;saving--;FederPrompt.Show(desk,FederLocale.T("Zum Speichern im Original Strg+S verwenden."));return;}
                bool replace=File.Exists(target);if(replace&&!FederPrompt.Ask(desk,FederLocale.T("Datei ersetzen?"),Path.GetFileName(target),FederLocale.T("Ersetzen"),FederLocale.T("Abbrechen"))){e.Cancel=true;saving--;return;}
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


