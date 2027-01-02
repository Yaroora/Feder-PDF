using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class FederUpdates {
    internal const string Repository="Yaroora/Feder-PDF";
    internal const string Endpoint="https://api.github.com/repos/"+Repository+"/releases/latest";
    const long MaxInstaller=300L*1024*1024;
    internal record Offer(Version Version,string Tag,string Name,Uri Download,string Sha256,long Bytes);
    internal static Version Current=>Assembly.GetExecutingAssembly().GetName().Version??new Version(0,0,0,0);
    internal static Offer? Parse(string json,Version current){
        using var doc=JsonDocument.Parse(json);var r=doc.RootElement;
        if(r.GetProperty("draft").GetBoolean()||r.GetProperty("prerelease").GetBoolean())return null;
        var tag=r.GetProperty("tag_name").GetString()??"";
        if(!Regex.IsMatch(tag,@"^v\d{1,5}\.\d{1,5}\.\d{1,5}$")||!Version.TryParse(tag[1..],out var p))return null;
        var version=new Version(p.Major,p.Minor,p.Build,0);if(version<=current)return null;
        var name="Feder_PDF_Setup_"+p.ToString(3)+".exe";
        var expected="https://github.com/"+Repository+"/releases/download/"+tag+"/"+name;
        var matches=r.GetProperty("assets").EnumerateArray().Where(a=>a.GetProperty("name").GetString()==name).ToArray();
        if(matches.Length!=1)return null;var asset=matches[0];
        if(asset.GetProperty("state").GetString()!="uploaded"||asset.GetProperty("browser_download_url").GetString()!=expected)return null;
        if(!asset.TryGetProperty("digest",out var d))return null;var digest=d.GetString()??"";
        if(!Regex.IsMatch(digest,@"^sha256:[a-fA-F0-9]{64}$"))return null;
        long bytes=asset.GetProperty("size").GetInt64();if(bytes<1024||bytes>MaxInstaller)return null;
        return new(version,tag,name,new Uri(expected),digest[7..].ToUpperInvariant(),bytes);
    }
    static HttpClient Client(){
        var c=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=Timeout.InfiniteTimeSpan};
        c.DefaultRequestHeaders.UserAgent.ParseAdd("FederPDF/"+Current.ToString(3));return c;
    }
    internal static async Task<Offer?> Check(CancellationToken token){
        using var c=Client();using var timed=CancellationTokenSource.CreateLinkedTokenSource(token);timed.CancelAfter(TimeSpan.FromSeconds(20));
        using var req=new HttpRequestMessage(HttpMethod.Get,Endpoint);req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response=await c.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,timed.Token);
        if(response.StatusCode==HttpStatusCode.NotFound)throw new IOException(FederLocale.T("Noch kein öffentliches Release verfügbar."));
        response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(timed.Token);using var data=new MemoryStream();
        var buffer=new byte[8192];int n;while((n=await stream.ReadAsync(buffer,timed.Token))>0){if(data.Length+n>1024*1024)throw new IOException(FederLocale.T("Ungültige Release-Antwort."));data.Write(buffer,0,n);}
        return Parse(System.Text.Encoding.UTF8.GetString(data.ToArray()),Current);
    }
    internal static bool AllowedRedirect(Uri u)=>u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&(u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com");
    // The successful caller owns the same read-only lease used for the hash.
    // With FileShare.Read, a writer or replacement cannot change the verified
    // Windows file before the installer launch boundary.
    internal static async Task<FileStream?> OpenVerifiedRead(string path,Offer offer,CancellationToken token){
        var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
        try{
            token.ThrowIfCancellationRequested();
            if(f.Length==offer.Bytes&&Convert.ToHexString(await SHA256.HashDataAsync(f,token)).Equals(offer.Sha256,StringComparison.OrdinalIgnoreCase)){
                token.ThrowIfCancellationRequested();return f;
            }
        }catch{f.Dispose();throw;}
        f.Dispose();return null;
    }
    internal static async Task<bool> Verify(string path,Offer offer,CancellationToken token){
        using var lease=await OpenVerifiedRead(path,offer,token);return lease!=null;
    }
    internal record Transfer(long Written,long Total,bool Verifying);
    internal static Task<string> Download(Offer offer,string root,IProgress<int>? progress,CancellationToken token)=>DownloadCore(offer,root,progress,null,token);
    internal static Task<string> DownloadDetailed(Offer offer,string root,IProgress<Transfer> progress,CancellationToken token)=>DownloadCore(offer,root,null,progress,token);
    static async Task<string> DownloadCore(Offer offer,string root,IProgress<int>? progress,IProgress<Transfer>? detail,CancellationToken token){
        var dir=Path.Combine(root,"Updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var target=Path.Combine(dir,offer.Name);var temp=target+".part";using var c=Client();
        using var timed=CancellationTokenSource.CreateLinkedTokenSource(token);timed.CancelAfter(TimeSpan.FromMinutes(10));
        try{
            var url=offer.Download;
            for(int i=0;i<6;i++){
                using var resp=await c.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timed.Token);
                if((int)resp.StatusCode is >=300 and <400){
                    if(resp.Headers.Location is not Uri next)throw new IOException(FederLocale.T("Ungültige Download-Weiterleitung."));
                    var absolute=next.IsAbsoluteUri?next:new Uri(url,next);if(!AllowedRedirect(absolute))throw new IOException(FederLocale.T("Nicht erlaubter Download-Server."));url=absolute;continue;
                }
                resp.EnsureSuccessStatusCode();if(resp.Content.Headers.ContentLength is long len&&len!=offer.Bytes)throw new IOException(FederLocale.T("Falsche Dateigrösse."));
                await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
                await using(var input=await resp.Content.ReadAsStreamAsync(timed.Token)){
                    long count=0;int read,last=-1;var buffer=new byte[131072];detail?.Report(new Transfer(0,offer.Bytes,false));
                    while((read=await input.ReadAsync(buffer,timed.Token))>0){
                        count+=read;if(count>offer.Bytes)throw new IOException(FederLocale.T("Falsche Dateigrösse."));
                        await output.WriteAsync(buffer.AsMemory(0,read),timed.Token);int percent=(int)(count*100/offer.Bytes);if(percent!=last){progress?.Report(percent);detail?.Report(new Transfer(count,offer.Bytes,false));last=percent;}
                    }
                }
                detail?.Report(new Transfer(new FileInfo(temp).Length,offer.Bytes,true));
                if(!await Verify(temp,offer,timed.Token))throw new IOException(FederLocale.T("Die SHA-256-Prüfsumme stimmt nicht."));
                File.Move(temp,target);return target;
            }
            throw new IOException(FederLocale.T("Zu viele Download-Weiterleitungen."));
        }catch{try{if(File.Exists(temp))File.Delete(temp);}catch{}throw;}
    }
}
partial class Desk {
    bool updateBusy;string? offeredTag;string? pendingUpdate;
    bool manualUpdateCheck, restartRequested, verifyingRestart;
    FederUpdates.Offer? updateOffer;
    string? updateInstaller;
    CancellationTokenSource? updateCancel;
    TaskCompletionSource<bool>? updateOperationDone;
    // One app-wide state is mirrored into every ready viewer. The transaction id
    // is never reused, and stale renderer actions cannot start an installation.
    sealed record UpdateUi(string id,string kind,bool open,string title="",string description="",
        string version="",string skipLabel="",bool skip=false,string primary="",string secondary="",
        string cancel="",string hideLabel="",int? percent=null,string bytesText="",string indicator="");
    UpdateUi updateUi=new("", "idle", false);
    internal bool UpdateWorkInProgress=>updateBusy&&updateUi.kind!="ready";
    static string U(string text)=>FederLocale.T(text);
    static string NewUpdateId()=>Guid.NewGuid().ToString("N");
    string UpdateVersion()=>updateOffer==null?"":string.Format(U("Version {0}"),updateOffer.Version.ToString(3));
    static string DownloadSize(long written,long total)=>string.Format(U("{0} von {1} MB"),
        (written>=total?Math.Ceiling(total/1048576d):Math.Floor(written/1048576d)).ToString("0"),Math.Ceiling(total/1048576d).ToString("0"));
    void SetUpdateUi(UpdateUi next){
        updateUi=next;
        if(IsDisposed||exiting)return;
        // Hidden tabs receive the current authoritative snapshot on activation.
        // Avoid waking every renderer for each download percentage.
        if(active!=null)PublishUpdateUi(active);
    }
    internal void PublishUpdateUi(FederWindow t,bool authoritative=false){
        if(IsDisposed||exiting||!tabs.Contains(t)||!t.Started)return;
        try{t.PostUpdateUi(updateUi,authoritative);}catch(ObjectDisposedException){}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
    }
    void UpdateIdle(){
        updateBusy=false;updateOffer=null;updateInstaller=null;
        SetUpdateUi(new(NewUpdateId(),"idle",false));
    }
    void UpdateMessage(string kind,string title,string description,bool open){
        updateBusy=false;updateOffer=null;updateInstaller=null;
        SetUpdateUi(new(updateUi.id,kind,open,title,description,primary:U("OK"),
            hideLabel:U("Schliessen"),indicator:U("Update anzeigen")));
    }
    void UpdateChecking(bool open){
        SetUpdateUi(new(updateUi.id,"checking",open,U("Nach Updates suchen"),U("Feder sucht nach einer neuen Version."),
            cancel:U("Abbrechen"),hideLabel:U("Ausblenden"),indicator:U("Suche nach Updates")));
    }
    void UpdateReady(bool open){
        SetUpdateUi(new(updateUi.id,"ready",open,U("Update bereit"),U("Feder speichert die offenen PDFs vor dem Neustart."),
            UpdateVersion(),primary:U("Jetzt neu starten"),secondary:U("Später"),hideLabel:U("Ausblenden"),indicator:U("Update bereit")));
        updateBusy=true; // Keep the verified installer until the user restarts.
    }
    internal async Task StartUpdateChecks(){
        try{await Task.Delay(3500,stop.Token);while(!stop.IsCancellationRequested){
            await CheckUpdates(false);await Task.Delay(TimeSpan.FromHours(4),stop.Token);
        }}catch(OperationCanceledException){}
    }
    internal async Task CheckUpdates(bool manual){
        if(checking||exiting||IsDisposed)return;
        if(updateUi.kind is "offer" or "downloading" or "verifying" or "ready" or "checking"){
            if(manual)SetUpdateUi(updateUi with{open=true});return;
        }
        if(updateBusy){
            // Promote a silent request instead of launching a duplicate request.
            if(manual&&!manualUpdateCheck){manualUpdateCheck=true;UpdateChecking(true);}return;
        }
        if(!manual&&updateUi.kind!="idle"&&updateUi.open)return;
        updateBusy=true;manualUpdateCheck=manual;
        SetUpdateUi(new(NewUpdateId(),"idle",false));
        if(manual)UpdateChecking(true);
        using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        updateCancel=cancelled;
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);updateOperationDone=done;
        try{
            var offer=await FederUpdates.Check(cancelled.Token);
            cancelled.Token.ThrowIfCancellationRequested();if(IsDisposed||exiting)return;
            bool visible=manualUpdateCheck&&updateUi.open;
            if(offer==null){
                if(manualUpdateCheck)UpdateMessage("notice",U("Feder ist aktuell"),U("Es ist kein neueres, geprüftes Release verfügbar."),visible);
                else UpdateIdle();
                return;
            }
            if(UpdateNotificationPreference.Suppress(folder,offer.Tag,manualUpdateCheck,offeredTag)){UpdateIdle();return;}
            offeredTag=offer.Tag;
#if TEST
            bool installed=false;
#else
            bool installed=string.Equals(Application.ExecutablePath,PdfDocumentIcon.InstalledApp,StringComparison.OrdinalIgnoreCase);
#endif
            if(!installed){
                if(manualUpdateCheck)UpdateMessage("notice",U("Update verfügbar"),U("Ein Update ist verfügbar. Verwende den Installer aus dem offiziellen GitHub-Release."),visible);
                else UpdateIdle();
                return;
            }
            updateOffer=offer;updateBusy=false;
            SetUpdateUi(new(updateUi.id,"offer",!manualUpdateCheck||visible,U("Update verfügbar"),
                U("Du kannst während des Downloads weiterarbeiten."),UpdateVersion(),U("Dieses Update überspringen"),
                UpdateNotificationPreference.IsSkipped(folder,offer.Tag),U("Herunterladen"),U("Später"),
                hideLabel:U("Schliessen"),indicator:U("Update anzeigen")));
        }catch(OperationCanceledException ex){
            if(!IsDisposed&&!exiting&&!stop.IsCancellationRequested&&manualUpdateCheck&&!cancelled.IsCancellationRequested)
                UpdateMessage("error",U("Update-Prüfung nicht erfolgreich."),ex.Message,updateUi.open);
            else if(!IsDisposed&&!exiting)UpdateIdle();
        }catch(Exception ex){
            if(!IsDisposed&&!exiting&&manualUpdateCheck&&!cancelled.IsCancellationRequested)
                UpdateMessage("error",U("Update-Prüfung nicht erfolgreich."),ex.Message,updateUi.open);
            else if(!IsDisposed&&!exiting)UpdateIdle();
        }finally{if(ReferenceEquals(updateCancel,cancelled))updateCancel=null;done.TrySetResult(true);if(ReferenceEquals(updateOperationDone,done))updateOperationDone=null;manualUpdateCheck=false;}
    }
    internal void ReceiveUpdateUi(FederWindow source,string json){
        if(IsDisposed||exiting||!tabs.Contains(source)||json.Length>512)return;
        if(source!=active){PublishUpdateUi(source,true);return;}
        try{
            using var d=JsonDocument.Parse(json);
            var root=d.RootElement;
            if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String||id.GetString()!=updateUi.id||
                !root.TryGetProperty("action",out var a)||a.ValueKind!=JsonValueKind.String){PublishUpdateUi(source,true);return;}
            string? action=a.GetString();
            bool skipped=root.TryGetProperty("skip",out var s)&&s.ValueKind==JsonValueKind.True;
            string kind=updateUi.kind;
            if(action=="show"&&kind!="idle"){SetUpdateUi(updateUi with{open=true});return;}
            if(!updateUi.open){PublishUpdateUi(source,true);return;} // Only the displayed panel may invoke its action.
            switch(action){
                case "later" when kind=="offer":
                case "hide" when kind=="offer":
                    if(updateOffer!=null&&!UpdateNotificationPreference.Set(folder,updateOffer.Tag,skipped)){
                        UpdateMessage("error",U("Update-Einstellung konnte nicht gespeichert werden."),U("Die Einstellung kann beim nächsten Start unverändert sein."),true);
                    }else UpdateIdle();
                    break;
                case "accept" when kind=="offer"&&updateOffer!=null&&!updateBusy&&!checking:
                    _=DownloadUpdate(updateOffer);break;
                case "later" when kind=="ready":
                case "hide" when kind is "ready" or "checking" or "downloading" or "verifying":
                    if(verifyingRestart)restartRequested=false;
                    SetUpdateUi(updateUi with{open=false});break;
                case "cancel" when kind is "checking" or "downloading" or "verifying":
                    if(updateCancel!=null&&updateUi.cancel.Length>0){
                        restartRequested=false;
                        SetUpdateUi(updateUi with{cancel="",description=U("Abbruch läuft")});
                        updateCancel.Cancel();
                    }else PublishUpdateUi(source,true);
                    break;
                case "restart" when kind=="ready"&&updateInstaller!=null&&updateOffer!=null&&!checking:
                    _=RestartUpdate();break;
                case "dismiss" when kind is "error" or "notice":
                case "hide" when kind is "error" or "notice":
                    UpdateIdle();break;
                default:PublishUpdateUi(source,true);break;
            }
        }catch(JsonException){PublishUpdateUi(source,true);}
    }
    async Task DownloadUpdate(FederUpdates.Offer offer){
        updateBusy=true;
        string id=updateUi.id;
        updateInstaller=null;
        using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        updateCancel=cancelled;
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);updateOperationDone=done;
        string? downloaded=null;
        try{
            SetUpdateUi(new(id,"downloading",updateUi.open,U("Update wird heruntergeladen"),U("Du kannst während des Downloads weiterarbeiten."),
                UpdateVersion(),cancel:U("Abbrechen"),hideLabel:U("Ausblenden"),percent:0,bytesText:DownloadSize(0,offer.Bytes),indicator:U("Update wird heruntergeladen")));
            var progress=new Progress<FederUpdates.Transfer>(p=>{
                if(IsDisposed||exiting||cancelled.IsCancellationRequested||updateUi.id!=id||updateUi.kind is not ("downloading" or "verifying"))return;
                if(p.Verifying){
                    SetUpdateUi(new(id,"verifying",updateUi.open,U("Update wird geprüft"),U("Die heruntergeladene Datei wird geprüft."),
                        UpdateVersion(),cancel:U("Abbrechen"),hideLabel:U("Ausblenden"),indicator:U("Update wird geprüft")));
                }else if(updateUi.kind=="downloading"){
                    int percent=(int)Math.Clamp(p.Written*100d/p.Total,0,100);
                    SetUpdateUi(updateUi with{percent=Math.Max(updateUi.percent??0,percent),bytesText=DownloadSize(p.Written,p.Total)});
                }
            });
            downloaded=await FederUpdates.DownloadDetailed(offer,folder,progress,cancelled.Token);
            cancelled.Token.ThrowIfCancellationRequested();
            if(!await FederUpdates.Verify(downloaded,offer,cancelled.Token))throw new IOException(U("Die Prüfsumme stimmt nicht."));
            cancelled.Token.ThrowIfCancellationRequested();
            if(IsDisposed||exiting)return;
            updateInstaller=downloaded;UpdateReady(updateUi.open);
        }catch(OperationCanceledException){
            if(downloaded!=null)try{File.Delete(downloaded);}catch{}
            if(!IsDisposed&&!exiting){
                if(cancelled.IsCancellationRequested)UpdateIdle();
                else UpdateMessage("error",U("Update konnte nicht geladen werden."),U("Zeitlimit beim Download erreicht."),updateUi.open);
            }
        }catch(Exception ex){
            if(downloaded!=null)try{File.Delete(downloaded);}catch{}
            if(!IsDisposed&&!exiting)UpdateMessage("error",U("Update konnte nicht geladen werden."),ex.Message,updateUi.open);
        }finally{if(ReferenceEquals(updateCancel,cancelled))updateCancel=null;done.TrySetResult(true);if(ReferenceEquals(updateOperationDone,done))updateOperationDone=null;}
    }
    async Task RestartUpdate(){
        if(updateOffer==null||updateInstaller==null||checking||IsDisposed||exiting)return;
        var offer=updateOffer;var location=updateInstaller;
        verifyingRestart=true;restartRequested=true;
        using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        updateCancel=cancelled;
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);updateOperationDone=done;
        try{
            SetUpdateUi(new(updateUi.id,"verifying",true,U("Update wird geprüft"),U("Letzte Prüfung vor dem Neustart."),
                UpdateVersion(),cancel:U("Abbrechen"),hideLabel:U("Ausblenden"),indicator:U("Update wird geprüft")));
            if(!await FederUpdates.Verify(location,offer,cancelled.Token))throw new IOException(U("Die Prüfsumme stimmt nicht."));
            cancelled.Token.ThrowIfCancellationRequested();
            if(IsDisposed||exiting)return;
            if(!restartRequested||checking||ModalOpen){UpdateReady(updateUi.open);return;}
            pendingUpdate=location;
            // Explicit user acceptance only. FormClosing saves all PDFs and the
            // session before LaunchPendingUpdate; a save failure keeps this file.
            UpdateReady(false);
            Close();
        }catch(OperationCanceledException){
            if(!IsDisposed&&!exiting)UpdateReady(updateUi.open);
        }catch(Exception ex){
            if(!IsDisposed&&!exiting)UpdateMessage("error",U("Update-Prüfung nicht erfolgreich."),ex.Message,updateUi.open);
        }finally{
            verifyingRestart=false;restartRequested=false;
            if(ReferenceEquals(updateCancel,cancelled))updateCancel=null;done.TrySetResult(true);if(ReferenceEquals(updateOperationDone,done))updateOperationDone=null;
        }
    }
    internal async Task StopUpdateForExit(){
        // This is called only after all PDFs and session metadata were safely
        // saved. Do not cancel the explicit installation path.
        if(pendingUpdate!=null)return;
        var cancellation=updateCancel;var done=updateOperationDone?.Task;
        try{cancellation?.Cancel();}catch(ObjectDisposedException){}
        if(done!=null)try{await done.WaitAsync(TimeSpan.FromSeconds(5));}catch(TimeoutException){}
    }
    // Every aborted installation close consumes its one-shot restart intent.
    // Retain the verified file for an explicit retry, not a later ordinary close.
    internal void UpdateCloseFailed(){
        var installer=pendingUpdate;pendingUpdate=null;
        if(installer!=null&&updateOffer!=null&&string.Equals(updateInstaller,installer,StringComparison.OrdinalIgnoreCase))UpdateReady(true);
    }
#if TEST
    Action<string>? testLaunchInstaller;
#endif
    async Task LaunchPendingUpdate(){
        if(pendingUpdate==null)return;
        var location=pendingUpdate;var offer=updateOffer;
        if(offer==null||!string.Equals(location,updateInstaller,StringComparison.OrdinalIgnoreCase))
            throw new IOException(U("Die Prüfsumme stimmt nicht."));
        // Recheck after potentially lengthy PDF saves, away from the native UI
        // thread. Keep the exact verified file handle through Process.Start.
        using var installer=await Task.Run(()=>FederUpdates.OpenVerifiedRead(location,offer,stop.Token),stop.Token);
        if(IsDisposed||exiting||!ReferenceEquals(updateOffer,offer)||!string.Equals(pendingUpdate,location,StringComparison.OrdinalIgnoreCase)||!string.Equals(updateInstaller,location,StringComparison.OrdinalIgnoreCase))
            throw new IOException(U("Die Prüfsumme stimmt nicht."));
        if(installer==null){
            updateInstaller=null;updateOffer=null;UpdateMessage("error",U("Update-Prüfung nicht erfolgreich."),U("Die Prüfsumme stimmt nicht."),true);
            throw new IOException(U("Die Prüfsumme stimmt nicht."));
        }
#if TEST
        if(testLaunchInstaller!=null){testLaunchInstaller(location);pendingUpdate=null;return;}
#endif
        var info=new ProcessStartInfo(location){UseShellExecute=true};info.ArgumentList.Add("--apply-update");info.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(Process.Start(info)==null)throw new IOException(U("Der Installer konnte nicht gestartet werden."));pendingUpdate=null;
    }
}
