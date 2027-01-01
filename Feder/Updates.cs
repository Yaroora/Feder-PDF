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
    internal static async Task<bool> Verify(string path,Offer offer,CancellationToken token){
        await using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
        return f.Length==offer.Bytes&&Convert.ToHexString(await SHA256.HashDataAsync(f,token)).Equals(offer.Sha256,StringComparison.OrdinalIgnoreCase);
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
    internal async Task StartUpdateChecks(){
        try{await Task.Delay(3500,stop.Token);while(!stop.IsCancellationRequested){await CheckUpdates(false);await Task.Delay(TimeSpan.FromHours(4),stop.Token);}}catch(OperationCanceledException){}
    }
    internal async Task CheckUpdates(bool manual){
        if(updateBusy||checking||exiting||IsDisposed)return;updateBusy=true;
        try{
            FederUpdates.Offer? offer=null;
            if(manual){
                using var check=new FederUpdateDialog(this,FederLocale.T("Nach Updates suchen"),FederLocale.T("Feder sucht auf GitHub nach einer neuen Version."),FederLocale.T("Abbrechen"),progress:true);
                using var checkCancel=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                Exception? checkError=null;
                check.CancelRequested+=()=>checkCancel.Cancel();
                check.Shown+=async (_,_)=>{
                    try{offer=await FederUpdates.Check(checkCancel.Token);}
                    catch(Exception ex){checkError=ex;}
                    finally{check.Complete();}
                };
                check.ShowDialog(this);
                if(checkCancel.IsCancellationRequested)return;
                if(checkError is not null)throw checkError;
            }else offer=await FederUpdates.Check(stop.Token);
            if(IsDisposed||exiting||stop.IsCancellationRequested)return;
            if(offer==null){
                if(manual)FederUpdateDialog.Notice(this,FederLocale.T("Feder ist aktuell"),FederLocale.T("Es ist kein neueres, geprüftes Release verfügbar."));
                return;
            }
            if(UpdateNotificationPreference.Suppress(folder,offer.Tag,manual,offeredTag))return;offeredTag=offer.Tag;
            if(!string.Equals(Application.ExecutablePath,PdfDocumentIcon.InstalledApp,StringComparison.OrdinalIgnoreCase)){
                if(manual)FederUpdateDialog.Notice(this,FederLocale.T("Neues Update verfügbar"),FederLocale.T("Ein Update ist verfügbar. Verwende den Installer aus dem offiziellen GitHub-Release."));
                return;
            }
            string version=string.Format(FederLocale.T("Version {0}"),offer.Version.ToString(3));
            using(var dlg=new FederUpdateDialog(this,FederLocale.T("Neues Update verfügbar"),
                version+"\n\n"+FederLocale.T("Feder lädt den Installer von GitHub, prüft die SHA-256-Prüfsumme und speichert deine offenen PDFs. Anschliessend wird Feder neu gestartet."),
                FederLocale.T("Jetzt aktualisieren"),FederLocale.T("Später"),skipOption:true,skipInitially:UpdateNotificationPreference.IsSkipped(folder,offer.Tag))){
                if(dlg.ShowDialog(this)!=DialogResult.OK){
                    if(!UpdateNotificationPreference.Set(folder,offer.Tag,dlg.SkipUpdate))FederUpdateDialog.Notice(this,FederLocale.T("Update-Einstellung konnte nicht gespeichert werden."),FederLocale.T("Die Einstellung kann beim nächsten Start unverändert sein."));
                    return;
                }
            }
            using var progressDlg=new FederUpdateDialog(this,FederLocale.T("Update wird geladen"),FederLocale.T("Der Installer wird von GitHub heruntergeladen."),FederLocale.T("Abbrechen"),progress:true);
            using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            progressDlg.CancelRequested+=()=>cancelled.Cancel();
            string? downloaded=null;Exception? failure=null;
            progressDlg.Shown+=async (_,_)=>{
                try{
                    var progress=new Progress<FederUpdates.Transfer>(p=>{
                        if(p.Verifying){
                            progressDlg.SetStage(FederLocale.T("SHA-256 wird geprüft"),FederLocale.T("Feder überprüft die heruntergeladene Datei."));
                        }else{
                            double percent=Math.Clamp(p.Written*100d/p.Total,0,100);
                            string state=string.Format(FederLocale.T("{0}% · {1} / {2} MB"),(int)percent,(p.Written/(1024d*1024)).ToString("0.0"),(p.Total/(1024d*1024)).ToString("0.0"));
                            progressDlg.SetStage(FederLocale.T("Update wird geladen"),FederLocale.T("Der Installer wird von GitHub heruntergeladen."),state,percent);
                        }
                    });
                    progressDlg.SetStage(FederLocale.T("Update wird geladen"),FederLocale.T("Der Installer wird von GitHub heruntergeladen."),string.Format(FederLocale.T("{0}% · {1} / {2} MB"),0,"0.0",(offer.Bytes/(1024d*1024)).ToString("0.0")),0);
                    var file=await FederUpdates.DownloadDetailed(offer,folder,progress,cancelled.Token);
                    progressDlg.SetStage(FederLocale.T("SHA-256 wird geprüft"),FederLocale.T("Feder überprüft die heruntergeladene Datei."));
                    if(!await FederUpdates.Verify(file,offer,cancelled.Token))throw new IOException(FederLocale.T("Die Prüfsumme stimmt nicht."));
                    cancelled.Token.ThrowIfCancellationRequested();
                    progressDlg.SetStage(FederLocale.T("Installation wird vorbereitet"),FederLocale.T("Feder speichert deine geöffneten PDFs und startet den Installer."));
                    downloaded=file;
                }catch(Exception ex){failure=ex;}
                finally{progressDlg.Complete();}
            };
            progressDlg.ShowDialog(this);
            if(cancelled.IsCancellationRequested)return;
            if(downloaded==null){
                if(failure!=null)FederUpdateDialog.Notice(this,FederLocale.T("Update konnte nicht geladen werden."),failure.Message);
                return;
            }
            if(IsDisposed||exiting)return;
            pendingUpdate=downloaded;Close();
        }catch(OperationCanceledException ex){
            if(manual&&!IsDisposed&&!exiting&&!stop.IsCancellationRequested)FederUpdateDialog.Notice(this,FederLocale.T("Update-Prüfung nicht erfolgreich."),ex.Message);
        }catch(Exception ex){
            if(manual&&!IsDisposed&&!exiting)FederUpdateDialog.Notice(this,FederLocale.T("Update-Prüfung nicht erfolgreich."),ex.Message);
        }finally{updateBusy=false;}
    }
    void LaunchPendingUpdate(){
        if(pendingUpdate==null)return;
        var info=new ProcessStartInfo(pendingUpdate){UseShellExecute=true};info.ArgumentList.Add("--apply-update");info.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(Process.Start(info)==null)throw new IOException(FederLocale.T("Der Installer konnte nicht gestartet werden."));pendingUpdate=null;
    }
}
