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
        if(response.StatusCode==HttpStatusCode.NotFound)throw new IOException("Noch kein öffentliches Release verfügbar.");
        response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(timed.Token);using var data=new MemoryStream();
        var buffer=new byte[8192];int n;while((n=await stream.ReadAsync(buffer,timed.Token))>0){if(data.Length+n>1024*1024)throw new IOException("Ungültige Release-Antwort.");data.Write(buffer,0,n);}
        return Parse(System.Text.Encoding.UTF8.GetString(data.ToArray()),Current);
    }
    internal static bool AllowedRedirect(Uri u)=>u.IsAbsoluteUri&&u.Scheme=="https"&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)&&(u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com");
    internal static async Task<bool> Verify(string path,Offer offer,CancellationToken token){
        await using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
        return f.Length==offer.Bytes&&Convert.ToHexString(await SHA256.HashDataAsync(f,token)).Equals(offer.Sha256,StringComparison.OrdinalIgnoreCase);
    }
    internal static async Task<string> Download(Offer offer,string root,IProgress<int>? progress,CancellationToken token){
        var dir=Path.Combine(root,"Updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var target=Path.Combine(dir,offer.Name);var temp=target+".part";using var c=Client();
        using var timed=CancellationTokenSource.CreateLinkedTokenSource(token);timed.CancelAfter(TimeSpan.FromMinutes(10));
        try{
            var url=offer.Download;
            for(int i=0;i<6;i++){
                using var resp=await c.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timed.Token);
                if((int)resp.StatusCode is >=300 and <400){
                    if(resp.Headers.Location is not Uri next)throw new IOException("Ungültige Download-Weiterleitung.");
                    var absolute=next.IsAbsoluteUri?next:new Uri(url,next);if(!AllowedRedirect(absolute))throw new IOException("Nicht erlaubter Download-Server.");url=absolute;continue;
                }
                resp.EnsureSuccessStatusCode();if(resp.Content.Headers.ContentLength is long len&&len!=offer.Bytes)throw new IOException("Falsche Dateigrösse.");
                await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
                await using(var input=await resp.Content.ReadAsStreamAsync(timed.Token)){
                    long count=0;int read,last=-1;var buffer=new byte[131072];
                    while((read=await input.ReadAsync(buffer,timed.Token))>0){
                        count+=read;if(count>offer.Bytes)throw new IOException("Falsche Dateigrösse.");
                        await output.WriteAsync(buffer.AsMemory(0,read),timed.Token);int percent=(int)(count*100/offer.Bytes);if(percent!=last){progress?.Report(percent);last=percent;}
                    }
                }
                if(!await Verify(temp,offer,timed.Token))throw new IOException("Die SHA-256-Prüfsumme stimmt nicht.");
                File.Move(temp,target);return target;
            }
            throw new IOException("Zu viele Download-Weiterleitungen.");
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
            var offer=await FederUpdates.Check(stop.Token);if(IsDisposed||exiting||stop.IsCancellationRequested)return;
            if(offer==null){if(manual)MessageBox.Show(this,"Es ist kein neueres, geprüftes Release verfügbar.","Feder PDF");return;}
            if(!manual&&offeredTag==offer.Tag)return;offeredTag=offer.Tag;
            if(!string.Equals(Application.ExecutablePath,PdfDocumentIcon.InstalledApp,StringComparison.OrdinalIgnoreCase)){if(manual)MessageBox.Show(this,"Ein Update ist verfügbar. Verwende den Installer aus dem offiziellen GitHub-Release.","Feder PDF");return;}
            using(var dlg=new Form{Text="Feder PDF – Update",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,ClientSize=new Size(470,210),Font=new Font("Segoe UI",10),BackColor=Color.FromArgb(22,30,35),ForeColor=Color.Gainsboro,ShowInTaskbar=false}){
                var title=new Label{Left=24,Top=20,Width=420,Height=36,Text="Neues Update: Feder "+offer.Version.ToString(3),Font=new Font("Segoe UI",16,FontStyle.Bold),ForeColor=Color.FromArgb(153,227,201)};
                var desc=new Label{Left=24,Top=64,Width=420,Height=78,Text="Feder lädt den Installer von GitHub, prüft dessen SHA-256 und speichert deine offenen PDFs. Anschliessend wird Feder neu gestartet."};
                var now=new Button{Text="Jetzt aktualisieren",Left=265,Top=158,Width=180,Height=35,DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(37,99,86),ForeColor=Color.White};
                var later=new Button{Text="Später",Left=24,Top=158,Width=115,Height=35,DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
                dlg.Controls.AddRange(new Control[]{title,desc,now,later});dlg.AcceptButton=now;dlg.CancelButton=later;
                if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            }
            using var progressDlg=new Form{Text="Feder PDF – Update wird geladen",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,ClientSize=new Size(440,132),ShowInTaskbar=false,ControlBox=false};
            var bar=new ProgressBar{Left=20,Top=23,Width=400,Height=26,Minimum=0,Maximum=100};
            var cancel=new Button{Text="Abbrechen",Left=300,Top=75,Width=120,Height=32};progressDlg.Controls.AddRange(new Control[]{bar,cancel});
            using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            cancel.Click+=(_,_)=>cancelled.Cancel();string? downloaded=null;Exception? failure=null;bool done=false;
            progressDlg.FormClosing+=(_,e)=>{if(!done){e.Cancel=true;cancelled.Cancel();}};
            progressDlg.Shown+=async (_,_)=>{
                try{downloaded=await FederUpdates.Download(offer,folder,new Progress<int>(p=>{if(!bar.IsDisposed)bar.Value=p;}),cancelled.Token);}
                catch(Exception ex){failure=ex;}finally{done=true;progressDlg.Close();}
            };
            progressDlg.ShowDialog(this);
            if(downloaded==null){if(failure!=null&&failure is not OperationCanceledException)MessageBox.Show(this,"Update konnte nicht geladen werden. "+failure.Message,"Feder PDF");return;}
            if(IsDisposed||exiting)return;if(!await FederUpdates.Verify(downloaded,offer,stop.Token))throw new IOException("Die Prüfsumme stimmt nicht.");
            pendingUpdate=downloaded;Close();
        }catch(OperationCanceledException){}catch(Exception ex){if(manual&&!IsDisposed&&!exiting)MessageBox.Show(this,"Update-Prüfung nicht erfolgreich. "+ex.Message,"Feder PDF");}finally{updateBusy=false;}
    }
    void LaunchPendingUpdate(){
        if(pendingUpdate==null)return;
        var info=new ProcessStartInfo(pendingUpdate){UseShellExecute=true};info.ArgumentList.Add("--apply-update");info.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(Process.Start(info)==null)throw new IOException("Der Installer konnte nicht gestartet werden.");pendingUpdate=null;
    }
}
