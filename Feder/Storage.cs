using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using Microsoft.Win32;
partial class FederWindow {
    string? current,baseline;
    bool writing;
    FileStream? stream;
    string? temp;
    string Versions=>Path.Combine(root,"Versionen",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(current!.ToUpperInvariant()))));
    static string Hash(string path){
        using var f=File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }
    void Reply(object msg){if(!IsDisposed&&view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(msg));}
    async void Receive(CoreWebView2WebMessageReceivedEventArgs e){
        if(!e.Source.StartsWith(Origin+"/web/viewer.html?file="))return;
        try{
            string msg=e.TryGetWebMessageAsString();
            switch(msg){
                case string req when req.StartsWith("federUpdate:"):desk.ReceiveUpdateUi(this,req[12..]);break;
                case string req when req.StartsWith("federModal:"):desk.ReceiveModal(this,req[11..]);break;
                case string req when req.StartsWith("tab:"):desk.Shortcut(req[4..]);break;
                case string req when req.StartsWith("spot:"):if(FilePath!=null&&Position!=req[5..]){Position=req[5..];desk.Schedule();}break;
                case string req when req.StartsWith("spell:"):
                    var sep=req.IndexOf(':',6);
                    if(sep<0||req.Length>92||!int.TryParse(req.AsSpan(6,sep-6),out int ticket))break;
                    var suggestions=FederSpelling.Suggest(req[(sep+1)..]);
#if TEST
                    File.AppendAllText("qa32.log","Spell suggestions: "+string.Join("|",suggestions)+"\n");
#endif
                    Reply(new{action="spell",ticket,suggestions});break;
                case "theme:light":desk.Theme(true);break;
                case "theme:dark":desk.Theme(false);break;
                case "ready":SetReady();break;
                case "usage":Usage();break;
                case "checkUpdates": if(desk.active==this) _=desk.CheckUpdates(true);break; case string req when req.StartsWith("language:"): if(desk.active==this)await desk.RequestLanguage(req[9..]);break;
                case string req when req.StartsWith("limits:"):
                    var numbers=req[7..].Split(',').Select(int.Parse).ToArray();
                    File.WriteAllText(Limits,JsonSerializer.Serialize(new[]{Math.Clamp(numbers[0],1,30),Math.Clamp(numbers[1],16,4096)}));Usage();break;
                case "file":
                    if(e.AdditionalObjects.FirstOrDefault() is not CoreWebView2File file || !File.Exists(file.Path)||!file.Path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new IOException(FederLocale.T("Bitte eine lokale PDF auswählen."));
                    string path=Path.GetFullPath(file.Path);
                    if(current!=null||FilePath==null||!string.Equals(path,FilePath,StringComparison.OrdinalIgnoreCase)){
                        desk.Open(path,this);return;
                    }
                    current=path;
                    try{baseline=await Task.Run(()=>Hash(path));}
                    catch{current=null;throw;}
                    if(!IsDisposed)Reply(new{action="load",spot=Position,saved=File.GetLastWriteTimeUtc(path)});break;
                case "reset":if(!writing){picking=false;current=null;baseline=null;FilePath=null;Position=null;desk.RefreshTabs();desk.Schedule();}break;
                case "batch":
                    var files=e.AdditionalObjects.OfType<CoreWebView2File>().Select(o=>o.Path).Where(p=>p.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)).ToArray();
                    desk.BeginInvoke(new Action(()=>{foreach(var f in files)desk.Open(f);}));break;
                case "open":desk.Choose();break;
                case "new":desk.AddBlank();break;
                case "history":
                    if(current==null)return;
                    var list=Directory.Exists(Versions)?Directory.GetFiles(Versions,"*.pdf").OrderDescending().Select(f=>new{id=Path.GetFileName(f),size=new FileInfo(f).Length}).ToArray():[];
                    Reply(new{action="history",list});break;
                case string req when req.StartsWith("restorePrompt:"):
                    string item=req[14..];
                    if(desk.active!=this||writing||current==null||item!=Path.GetFileName(item)||!item.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(Versions,item)))break;
                    if(await desk.PromptAsync(FederLocale.T("Diese Version wiederherstellen?"),item[..Math.Min(19,item.Length)]+"\n"+FederLocale.T("Der aktuelle Stand bleibt im Verlauf."),FederLocale.T("Wiederherstellen"),DialogResult.Yes,FederLocale.T("Abbrechen"))==DialogResult.Yes&&!IsDisposed&&desk.active==this)
                        Reply(new{action="restore-approved",id=item});
                    break;
                case "close":desk.CloseOne(this);break;
                case "begin":
                    if(current==null||writing||baseline==null)throw new IOException(FederLocale.T("Datei noch nicht bereit."));
                    writing=true;saving++;
                    temp=Path.Combine(Path.GetDirectoryName(current)!,".Feder-"+Guid.NewGuid()+".tmp");
                    stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072);
                    Reply(new{action="next"});break;
                case "end":
                    if(stream==null||current==null||temp==null)throw new IOException(FederLocale.T("Übertragung unterbrochen."));
                    stream.Dispose();stream=null;
                    await Task.Run(()=>Commit(temp));
                    writing=false;saving--;temp=null;
                    Reply(new{action="saved",saved=File.GetLastWriteTimeUtc(current)});break;
                case "abort":Abort();break;
                default:
                    if(msg.StartsWith("data:")&&stream!=null){
                        stream.Write(Convert.FromBase64String(msg.Substring(5)));Reply(new{action="next"});
                    }else if(msg.StartsWith("restore:")){
                        if(writing){Reply(new{action="restore-error",message=FederLocale.T("Speichern läuft noch. Bitte erneut versuchen.")});break;}
                        if(current==null||baseline==null)throw new IOException(FederLocale.T("Datei noch nicht bereit."));
                        var id=msg.Substring(8);
                        if(id!=Path.GetFileName(id)||!id.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new IOException(FederLocale.T("Ungültige Version."));
                        var old=Path.Combine(Versions,id);
                        if(!File.Exists(old))throw new IOException(FederLocale.T("Diese Version ist nicht mehr verfügbar."));
                        writing=true;saving++;
                        temp=Path.Combine(Path.GetDirectoryName(current)!,".Feder-"+Guid.NewGuid()+".tmp");
                        await Task.Run(()=>{File.Copy(old,temp);File.SetAttributes(temp,File.GetAttributes(temp)&~FileAttributes.ReadOnly);});
                        // Parse the staged version independently before touching the original.
                        var stagedHash=await Task.Run(()=>Hash(temp));
                        await ValidateRestore(temp);
                        await Task.Run(()=>{if(Hash(temp)!=stagedHash)throw new IOException(FederLocale.T("Version wurde während der Prüfung verändert."));Commit(temp);});
                        temp=null;saving--;writing=false;
                        desk.BeginInvoke(new Action(()=>desk.Reload(this)));
                    }else if(msg.StartsWith("scale:")&&int.TryParse(msg[6..],out int size)){
                        view.ZoomFactor=Math.Clamp(size,90,160)/100.0;
                    }
                    break;
            }
        }catch(Exception ex){Abort();Reply(new{action="error",message=ex.Message});}
    }
    async Task ValidateRestore(string path){
        var c=view.CoreWebView2;
        const string id="federRestoreValidationInput";
        await c.ExecuteScriptAsync("(()=>{document.getElementById('"+id+"')?.remove();const x=document.createElement('input');x.type='file';x.id='"+id+"';x.hidden=true;document.body.append(x)})()");
        try {
            using var doc=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
            int rootId=doc.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
            using var node=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=rootId,selector="#"+id})));
            int field=node.RootElement.GetProperty("nodeId").GetInt32();
            await c.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId=field,files=new[]{path}}));
            const string expression="(async()=>{let task;try{const f=document.getElementById('federRestoreValidationInput')?.files[0];if(!f)return false;const {getDocument}=await import('../build/pdf.mjs');task=getDocument({data:new Uint8Array(await f.arrayBuffer()),stopAtErrors:true});const d=await task.promise;if(d.numPages<1)return false;await d.getPage(1);if(d.numPages>1)await d.getPage(d.numPages);return true}catch{return false}finally{if(task)await task.destroy()}})()";
            using var reply=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("Runtime.evaluate",JsonSerializer.Serialize(new{expression,awaitPromise=true,returnByValue=true})).WaitAsync(TimeSpan.FromSeconds(45)));
            if(!reply.RootElement.TryGetProperty("result",out var result)||!result.TryGetProperty("value",out var valid)||valid.ValueKind!=JsonValueKind.True)
                throw new IOException(FederLocale.T("Version ist beschädigt oder nicht lesbar. Original unverändert."));
        } finally {
            try{await c.ExecuteScriptAsync("document.getElementById('"+id+"')?.remove()");}catch{}
        }
    }
    void Abort(){
        if(!writing)return;
        stream?.Dispose();stream=null;writing=false;saving--;
        try{if(temp!=null)File.Delete(temp);}catch{}temp=null;
    }
    void Commit(string staged){
        using(var f=File.OpenRead(staged)){
            var header=new byte[1024];int count=f.Read(header);
            if(!Encoding.ASCII.GetString(header,0,count).Contains("%PDF-"))throw new IOException(FederLocale.T("Ungültige PDF. Original unverändert."));
            f.Seek(-Math.Min(4096,f.Length),SeekOrigin.End);
            if(!new StreamReader(f).ReadToEnd().Contains("%%EOF"))throw new IOException(FederLocale.T("Unvollständiger Export."));
        }
        Directory.CreateDirectory(Versions);
        using var gate=new FileStream(Path.Combine(Versions,"write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var next=Hash(staged);
        if(Hash(current!)!=baseline)throw new IOException(FederLocale.T("Die PDF wurde extern geändert. Bitte über „Kopie speichern“ sichern."));
        if(next==baseline){File.Delete(staged);return;}
        var bak=Path.Combine(Versions,DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+".pdf");
        File.Copy(current!,bak);
        if(Hash(bak)!=baseline)throw new IOException(FederLocale.T("Versionskonflikt. Bitte eine Kopie speichern."));
        try { File.Replace(staged,current!,null); }
        catch {
            // A failed replacement must not accumulate duplicate versions.
            try {
                // Retain the recovery copy if an external actor changed/removed
                // the original during replacement, or if checking it fails.
                if (File.Exists(current!) && Hash(current!) == baseline) {
                    File.SetAttributes(bak, File.GetAttributes(bak) & ~FileAttributes.ReadOnly);
                    File.Delete(bak);
                }
            } catch { }
            throw;
        }
        baseline=next;
        try{TrimVersions();}catch{}
    }
    internal static void RemoveApp(){
        if(!FederPrompt.Ask(null,FederLocale.T("Feder deinstallieren?"),FederLocale.T("Feder deinstallieren? Lokale PDF-Versionen bleiben erhalten."),FederLocale.T("Deinstallieren"),FederLocale.T("Abbrechen")))return;
        var reg=Registry.CurrentUser;
        foreach(var k in new[]{@"Software\Classes\FederPDF.Document",@"Software\FederPDF\Capabilities",@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FederPDF"})reg.DeleteSubKeyTree(k,false);
        using(var key=reg.OpenSubKey(@"Software\RegisteredApplications",true))key?.DeleteValue("Feder PDF",false);
        using(var key=reg.OpenSubKey(@"Software\Classes\.pdf\OpenWithProgids",true))key?.DeleteValue("FederPDF.Document",false);
        foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.DesktopDirectory})File.Delete(Path.Combine(Environment.GetFolderPath(folder),"Feder PDF.lnk"));
        var path=PdfDocumentIcon.InstalledApp;
        PdfDocumentIcon.Remove(path);
        if(string.Equals(path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)){
            var si=new ProcessStartInfo("powershell.exe"){CreateNoWindow=true,UseShellExecute=false};
            si.ArgumentList.Add("-NoProfile");si.ArgumentList.Add("-Command");
            si.ArgumentList.Add("Wait-Process -Id "+Environment.ProcessId+" -ErrorAction SilentlyContinue; Remove-Item -LiteralPath (Join-Path $env:LOCALAPPDATA 'Programs/FederPDF/Feder.exe')");
            Process.Start(si);
        }
    }
}

