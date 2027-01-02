using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using Microsoft.Win32;
partial class Desk {
    internal bool CanPromptRestore(FederWindow source)=>!checking&&!exiting&&!IsDisposed&&!ModalOpen&&active==source;
}
partial class FederWindow {
    string? current,baseline;
    long fileLoadGeneration;
    string? pendingFileTicket,currentFileTicket;
    CancellationTokenSource? pendingFileHash;
    void CancelPendingFileHash(){
        // The accepted request owns/disposes its token source. Reset, close
        // and renderer exit only cancel obsolete work, never another tab.
        pendingFileHash?.Cancel();
    }
    // Exactly one operation owns a staged path and one increment of saving.
    // The worker sees immutable file identities, never mutable UI fields.
    enum WritePhase { Receiving, Committing, Restoring }
    sealed class WriteOperation(string path,string oldHash,string versions,string staged,WritePhase phase,string? ticket){
        internal readonly string Path=path, Baseline=oldHash, Versions=versions, Staged=staged;
        internal readonly string? Ticket=ticket;
        internal WritePhase Phase=phase;
        internal FileStream? Stream;
        internal SaveChunkBuffer? Decoder;
    }
    sealed record RestoreApproval(string Ticket,string Path,string Baseline,string Id,string VersionHash);
    RestoreApproval? approvedRestore;
    long restorePromptGeneration;
    WriteOperation? writeOperation;
    // Terminal receipts retain only small responses, never PDF bytes.
    const int SaveReceiptLimit=64;
    readonly Dictionary<string,object> saveReceipts=new(StringComparer.Ordinal);
    readonly Queue<string> saveReceiptOrder=new();
    void RememberSaveReceipt(string? ticket,object response){
        if(ticket==null||saveReceipts.ContainsKey(ticket))return;
        saveReceipts.Add(ticket,response);saveReceiptOrder.Enqueue(ticket);
        while(saveReceiptOrder.Count>SaveReceiptLimit)saveReceipts.Remove(saveReceiptOrder.Dequeue());
    }
    bool ReplaySaveReceipt(string ticket){
        if(!saveReceipts.TryGetValue(ticket,out var response))return false;
        Reply(response);return true;
    }
    bool writing=>writeOperation!=null;
    string VersionsFor(string path)=>Path.Combine(root,"Versionen",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant()))));
    string Versions=>VersionsFor(current!);
#if TEST
    Func<Task>? holdBeforeCommit,holdBeforeRestoreValidation,holdBeforeRestoreApprovalHash;
    Action? beforeFinalReplaceCheck,afterFinalReplaceCheck;
    Action<string>? afterBackupCopy;
    Func<DateTime>? backupClock;
    Func<string,bool>? suppressTestReply;
    Func<Task>? holdBeforeFileHash;
    Func<Stream,Stream>? fileHashStreamWrapper;
#endif
    const int FileHashBufferSize=65536;
    static string Hash(string path){
        using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,FileHashBufferSize);
        return Convert.ToHexString(SHA256.HashData(f));
    }
    async Task<string> HashFileForLoadAsync(string path,CancellationToken stop){
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,FileHashBufferSize,FileOptions.Asynchronous|FileOptions.SequentialScan);
        Stream input=file;
#if TEST
        input=fileHashStreamWrapper?.Invoke(file)??file;
#endif
        try{return Convert.ToHexString(await SHA256.HashDataAsync(input,stop).ConfigureAwait(false));}
        finally{if(!ReferenceEquals(input,file))input.Dispose();}
    }
    void Reply(object msg){
        if(IsDisposed||rendererExited||view.CoreWebView2==null)return;
        var json=JsonSerializer.Serialize(msg);
#if TEST
        if(suppressTestReply?.Invoke(json)==true)return;
#endif
        view.CoreWebView2.PostWebMessageAsJson(json);
    }
    internal bool TryBatchOpenNotice(string text){
        if(!DialogReady)return false;
        try{Reply(new{action="notice",text});return true;}catch{return false;}
    }
    async void Receive(CoreWebView2WebMessageReceivedEventArgs e){
        if(IsDisposed||rendererExited||!e.Source.StartsWith(Origin+"/web/viewer.html?file="))return;
        try{await HandleRequest(e.TryGetWebMessageAsString(),e);}
        catch(Exception ex){RequestError(ex);}
    }
    void RequestError(Exception ex){
        // Settings, history, spelling and UI messages cannot abort a save.
        // Their failure must not send the editor's transactional "error" event.
        try{Reply(new{action="notice",text=ex.Message});}catch{}
    }
    async Task HandleRequest(string msg,CoreWebView2WebMessageReceivedEventArgs? e=null){
        try{
            switch(msg){
                case string req when req.StartsWith("federUpdate:"):desk.ReceiveUpdateUi(this,req[12..]);break;
                case string req when req.StartsWith("federModal:"):desk.ReceiveModal(this,req[11..]);break;
                case string req when req.StartsWith("tab:"):if(desk.active==this)desk.Shortcut(req[4..]);break;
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
                case "usage":await Usage();break;
                case "checkUpdates": if(desk.active==this) _=desk.CheckUpdates(true);break; case string req when req.StartsWith("language:"): if(desk.active==this)await desk.RequestLanguage(req[9..]);break;
                case string req when req.StartsWith("limits:"):
                    var numbers=req[7..].Split(',').Select(int.Parse).ToArray();
                    SaveLimits(new[]{Math.Clamp(numbers[0],1,30),Math.Clamp(numbers[1],16,4096)});await Usage();break;
                case string req when req=="file"||req.StartsWith("file:"):
                    await HandleFileRequest(req,e);break;
                case string req when req=="reset"||req.StartsWith("reset:"):
                    // Old renderer errors cannot clear an unrelated newly
                    // accepted File. Untagged hosts retain their original
                    // protocol; current Windows File workflow echoes its UUID.
                    if(req!="reset"&&(currentFileTicket==null||req.Length!=42||req[6..]!=currentFileTicket))break;
                    if(!writing){fileLoadGeneration++;pendingFileTicket=currentFileTicket=null;CancelPendingFileHash();ClearHistorySnapshot();approvedRestore=null;picking=false;current=null;baseline=null;FilePath=null;Position=null;desk.RefreshTabs();desk.Schedule();}break;
                case "batch":
                    var files=(e??throw new InvalidOperationException()).AdditionalObjects.OfType<CoreWebView2File>().Select(o=>o.Path).Where(p=>p.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)).ToArray();
                    desk.BeginInvoke(new Action(()=>desk.OpenBatch(files,source:this)));break;
                case "open":desk.Choose();break;
                case "new":desk.AddBlank();break;
                case string req when req=="history"||req.StartsWith("history:"):await HandleHistoryRequest(req);break;
                case "history-close":ClearHistorySnapshot();break;
                case string req when req.StartsWith("restorePrompt:"):{
                    string item=req[14..];
                    if(!desk.CanPromptRestore(this)||writing||current==null||baseline==null||item!=Path.GetFileName(item)||!item.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))break;
                    string ownerPath=current,ownerBaseline=baseline,selected=Path.Combine(Versions,item);
                    if(!AppCleanup.SafePath(selected,false)){
                        Reply(new{action="notice",text=FederLocale.T("Diese Version ist nicht mehr verfügbar.")});break;
                    }
                    long intent=++restorePromptGeneration,generation=fileLoadGeneration;
                    approvedRestore=null;
                    bool Owns()=>!IsDisposed&&!rendererExited&&desk.CanPromptRestore(this)&&!writing&&intent==restorePromptGeneration&&generation==fileLoadGeneration&&current==ownerPath&&baseline==ownerBaseline;
                    // Bind confirmation to the exact selected version bytes,
                    // not merely its timestamp/name. Hash off the UI thread.
                    string fingerprint;
                    try{
#if TEST
                        if(holdBeforeRestoreApprovalHash!=null)await holdBeforeRestoreApprovalHash();
#endif
                        if(!Owns())break;
                        fingerprint=await Task.Run(()=>Hash(selected));
                    }catch(IOException){if(Owns())Reply(new{action="notice",text=FederLocale.T("Diese Version ist nicht mehr verfügbar.")});break;}
                    catch(UnauthorizedAccessException){if(Owns())Reply(new{action="notice",text=FederLocale.T("Diese Version ist nicht mehr verfügbar.")});break;}
                    if(!Owns())break;
                    var requested=new RestoreApproval(Guid.NewGuid().ToString("D"),ownerPath,ownerBaseline,item,fingerprint);
                    if(await desk.PromptAsync(FederLocale.T("Diese Version wiederherstellen?"),item+"\n"+FederLocale.T("Der aktuelle Stand bleibt im Verlauf."),FederLocale.T("Wiederherstellen"),DialogResult.Yes,FederLocale.T("Abbrechen"))==DialogResult.Yes&&Owns()){
                        approvedRestore=requested;
                        Reply(new{action="restore-approved",ticket=requested.Ticket,id=requested.Id});
                    }
                    break;
                }
                case string req when req=="close"||req.StartsWith("close:"):
                    if(req=="close"||currentFileTicket!=null&&req.Length==42&&req[6..]==currentFileTicket)desk.CloseOne(this);
                    break;
                case string save when save.StartsWith("save:"):await HandleSaveRequest(save);break;
                case string restore when restore.StartsWith("restore:"):await RestoreWrite(restore[8..]);break;
                default:
                    if(msg.StartsWith("scale:")&&int.TryParse(msg[6..],out int size)){
                        view.ZoomFactor=Math.Clamp(size,90,160)/100.0;
                    }
                    break;
            }
        }catch(Exception ex){RequestError(ex);}
    }
    async Task HandleFileRequest(string request,CoreWebView2WebMessageReceivedEventArgs? e){
        if(request!="file"&&request.Length!=41)return;
        string? ticket=request=="file"?null:request[5..];
        if(ticket!=null&&!Guid.TryParseExact(ticket,"D",out _))return;
        // Never forward/release a duplicate of an accepted in-flight file.
        if(ticket!=null&&ticket==pendingFileTicket)return;
        string? path=null;
        long generation=0;
        CancellationTokenSource? loadStop=null;
        bool OwnsFileLoad()=>!IsDisposed&&!rendererExited&&generation==fileLoadGeneration&&string.Equals(current,path,StringComparison.OrdinalIgnoreCase);
        try{
            if(e?.AdditionalObjects.FirstOrDefault() is not CoreWebView2File file||!file.Path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new IOException(FederLocale.T("Bitte eine lokale PDF auswählen."));
            path=Path.GetFullPath(file.Path);
            if(!File.Exists(path)){
                ResetFailedOpen(path);
                if(ticket!=null)Reply(new{action="load-error",ticket,message=FederLocale.T("Datei verschoben oder nicht mehr verfügbar.")});
                else Reply(new{action="notice",text=FederLocale.T("Datei verschoben oder nicht mehr verfügbar.")});
                return;
            }
            if(current!=null||FilePath==null||!string.Equals(path,FilePath,StringComparison.OrdinalIgnoreCase)){
                desk.Open(path,this);
                if(ticket!=null)Reply(new{action="file-forwarded",ticket});
                return;
            }
            current=path;pendingFileTicket=currentFileTicket=ticket;generation=++fileLoadGeneration;
            loadStop=new CancellationTokenSource();pendingFileHash=loadStop;
#if TEST
            if(holdBeforeFileHash!=null)await holdBeforeFileHash();
#endif
            if(!OwnsFileLoad()){
                if(ticket!=null)Reply(new{action="file-forwarded",ticket});
                return;
            }
            var hash=await Task.Run(()=>HashFileForLoadAsync(path,loadStop.Token),loadStop.Token);
            if(!OwnsFileLoad()){
                if(ticket!=null)Reply(new{action="file-forwarded",ticket});
                return;
            }
            baseline=hash;
            // The renderer consumes the exact File object that supplied this
            // native path. A later selection in the same viewer cannot replace it.
            Reply(new{action="load",ticket,spot=Position,saved=File.GetLastWriteTimeUtc(path)});
        }catch(OperationCanceledException) when(loadStop?.IsCancellationRequested==true){
            if(ticket!=null)Reply(new{action="file-forwarded",ticket});
        }catch(Exception ex){
            if(generation!=0&&OwnsFileLoad()){current=null;baseline=null;currentFileTicket=null;ResetFailedOpen(path!);}
            if(ticket!=null||generation!=0)Reply(new{action="load-error",ticket,message=ex.Message});
            else RequestError(ex);
        }finally{
            if(generation!=0&&generation==fileLoadGeneration)pendingFileTicket=null;
            if(ReferenceEquals(pendingFileHash,loadStop))pendingFileHash=null;
            loadStop?.Dispose();
        }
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
    WriteOperation StartWrite(WritePhase phase,string? ticket=null){
        if(current==null||baseline==null||writing)throw new IOException(FederLocale.T("Datei noch nicht bereit."));
        var staged=Path.Combine(Path.GetDirectoryName(current)!,".Feder-"+Guid.NewGuid()+".tmp");
        var op=new WriteOperation(current,baseline,Versions,staged,phase,ticket);
        // CreateNew ensures this operation owns the staging file. No counter
        // or transaction is published before successful creation.
        op.Stream=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072);
        approvedRestore=null;writeOperation=op;saving++;
        return op;
    }
    static void CloseWriteStream(WriteOperation op){
        var file=op.Stream;op.Stream=null;
        try{file?.Dispose();}finally{op.Decoder?.Dispose();op.Decoder=null;}
    }
    void FinishWrite(WriteOperation op){
        if(!ReferenceEquals(writeOperation,op))return;
        try{CloseWriteStream(op);}catch{}
        // File.Replace consumes the staged file on success; on failure only
        // the unique owned staging path is removed, never the original.
        try{File.Delete(op.Staged);}catch{}
        writeOperation=null;saving--;
    }
    async Task HandleSaveRequest(string message){
        int separator=message.IndexOf(':',5);
        if(separator<0||!Guid.TryParseExact(message.AsSpan(5,separator-5),"D",out _))return;
        string ticket=message[5..separator];
        int commandAt=separator+1;
        // Match directly in the received string: a packet can contain 512 KiB
        // of PDF bytes, so slicing its Base64 payload creates large GC objects.
        if(message.AsSpan(commandAt).SequenceEqual("begin")){BeginSave(ticket);return;} // legacy host or TEST
        if(message.AsSpan(commandAt).StartsWith("begin:",StringComparison.Ordinal)){
            // Bind the staged original write to the exact accepted File,
            // even before the new load ACK reaches the renderer.
            if(writeOperation?.Ticket==ticket||ReplaySaveReceipt(ticket))return;
            if(currentFileTicket==null||!message.AsSpan(commandAt+6).SequenceEqual(currentFileTicket)){
                var response=new{action="save-error",ticket,message=FederLocale.T("Datei noch nicht bereit.")};
                RememberSaveReceipt(ticket,response);Reply(response);return;
            }
            BeginSave(ticket);return;
        }
        if(writeOperation?.Ticket!=ticket){
            // A lost final acknowledgement can be recovered by repeating end,
            // never by sending data again. Foreign data/abort stay ignored.
            if(message.AsSpan(commandAt).SequenceEqual("end"))ReplaySaveReceipt(ticket);
            return;
        }
        if(message.AsSpan(commandAt).SequenceEqual("end"))await EndSave();
        else if(message.AsSpan(commandAt).SequenceEqual("abort"))AbortReceiving();
        else if(message.AsSpan(commandAt).StartsWith("data:",StringComparison.Ordinal))WriteChunk(message,commandAt+5);
    }
    void BeginSave(string ticket){
        if(ReplaySaveReceipt(ticket))return;
        if(writing){
            // A new job must not wait forever or consume an older job's ack.
            // A repeated begin for the same job is simply ignored.
            if(writeOperation?.Ticket!=ticket){
                var response=new{action="save-error",ticket,message=FederLocale.T("Speichern läuft noch. Bitte erneut versuchen.")};
                RememberSaveReceipt(ticket,response);Reply(response);
            }
            return;
        }
        WriteOperation? op=null;
        try{op=StartWrite(WritePhase.Receiving,ticket);Reply(new{action="next",ticket});}
        catch(Exception ex){
            if(op!=null)FinishWrite(op);
            var response=new{action="save-error",ticket,message=ex.Message};
            RememberSaveReceipt(ticket,response);Reply(response);
        }
    }
    void WriteChunk(string message,int dataAt){
        var op=writeOperation;
        if(op?.Phase!=WritePhase.Receiving||op.Stream==null)return; // Late packet.
        try{(op.Decoder??=new SaveChunkBuffer()).WriteTo(op.Stream,message.AsSpan(dataAt));Reply(new{action="next",ticket=op.Ticket});}
        catch(Exception ex){
            FinishWrite(op);
            var response=new{action="save-error",ticket=op.Ticket,message=ex.Message};
            RememberSaveReceipt(op.Ticket,response);Reply(response);
        }
    }
    void AbortReceiving(){
        var op=writeOperation;
        // Once the stream has been handed to the commit/restore path, that
        // operation alone completes and releases its reservation. A late
        // abort cannot delete its input or decrement saving prematurely.
        if(op?.Phase==WritePhase.Receiving){
            FinishWrite(op);
            RememberSaveReceipt(op.Ticket,new{action="save-error",ticket=op.Ticket,message=FederLocale.T("Speichern fehlgeschlagen")});
        }
    }
    // Called on the UI thread only after an actual renderer/browser exit.
    // An orphaned receive has no producer; a native commit/restore still runs
    // to completion and retains its staged path and saving reservation.
    internal void CancelReceiveOnRendererExit(){
        CancelPendingFileHash();ClearHistorySnapshot();approvedRestore=null;AbortReceiving();
    }
    async Task EndSave(){
        var op=writeOperation;
        if(op?.Phase!=WritePhase.Receiving)return;
        op.Phase=WritePhase.Committing;
        object response;
        try{
            CloseWriteStream(op);
#if TEST
            if(holdBeforeCommit!=null)await holdBeforeCommit();
#endif
            var next=await Task.Run(()=>Commit(op));
            if(next!=baseline)ClearHistorySnapshot();
            baseline=next;
            response=new{action="saved",ticket=op.Ticket,saved=File.GetLastWriteTimeUtc(op.Path)};
        }catch(Exception ex){
            response=new{action="save-error",ticket=op.Ticket,message=ex.Message};
        }finally{FinishWrite(op);}
        RememberSaveReceipt(op.Ticket,response);Reply(response);
    }
    async Task RestoreWrite(string request){
        int separator=request.IndexOf(':');
        if(separator<0||!Guid.TryParseExact(request.AsSpan(0,separator),"D",out _))return;
        string ticket=request[..separator],id=request[(separator+1)..];
        var approval=approvedRestore;
        // A repeated request from the running restore must be ignored, not
        // treated as a failure of that restore. All other stale requests
        // receive an error bound only to their own ticket.
        if(writeOperation?.Phase==WritePhase.Restoring&&writeOperation.Ticket==ticket)return;
        if(approval?.Ticket!=ticket){Reply(new{action="restore-error",ticket,message=FederLocale.T("Ungültige Version.")});return;}
        approvedRestore=null; // One-time approval, even on validation failure.
        if(approval.Id!=id||approval.Path!=current||approval.Baseline!=baseline){Reply(new{action="restore-error",ticket,message=FederLocale.T("Ungültige Version.")});return;}
        if(writing){Reply(new{action="restore-error",ticket,message=FederLocale.T("Speichern läuft noch. Bitte erneut versuchen.")});return;}
        WriteOperation? op=null;
        bool restored=false;string? failure=null;
        try{
            if(current==null||baseline==null)throw new IOException(FederLocale.T("Datei noch nicht bereit."));
            if(id!=Path.GetFileName(id)||!id.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new IOException(FederLocale.T("Ungültige Version."));
            var old=Path.Combine(Versions,id);
            if(!AppCleanup.SafePath(old,false))throw new IOException(FederLocale.T("Diese Version ist nicht mehr verfügbar."));
            op=StartWrite(WritePhase.Restoring,ticket);
            var operation=op;
            var output=operation.Stream!;
            await Task.Run(()=>{using var input=File.OpenRead(old);input.CopyTo(output);});
            CloseWriteStream(operation);
            // Parse the exact staged copy before committing it; preserve the
            // existing baseline conflict and backup verification checks.
            var stagedHash=await Task.Run(()=>Hash(operation.Staged));
            if(stagedHash!=approval.VersionHash)throw new IOException(FederLocale.T("Version wurde während der Prüfung verändert."));
#if TEST
            if(holdBeforeRestoreValidation!=null)await holdBeforeRestoreValidation();
#endif
            await ValidateRestore(operation.Staged);
            // Compare the validated fingerprint in Commit's own guarded hash,
            // rather than checking once more and then opening the path again.
            var next=await Task.Run(()=>Commit(operation,stagedHash));
            ClearHistorySnapshot();baseline=next;restored=true;
        }catch(Exception ex){failure=ex.Message;}
        finally{if(op!=null)FinishWrite(op);}
        if(failure!=null)Reply(new{action="restore-error",ticket,message=failure});
        else if(restored&&!IsDisposed)desk.BeginInvoke(new Action(()=>desk.Reload(this)));
    }
    string NextBackupPath(string versions){
        DateTime when=
#if TEST
            backupClock?.Invoke()??
#endif
            DateTime.Now;
        // Called under this document's existing write gate. Keep the legacy
        // timestamp shape and skip occupied names rather than overwrite any
        // existing version when two successful saves share a clock tick.
        for(int attempt=0;attempt<1024;attempt++){
            var path=Path.Combine(versions,when.ToString("yyyy-MM-dd HH-mm-ss-fff",System.Globalization.CultureInfo.InvariantCulture)+".pdf");
            if(!File.Exists(path)&&!Directory.Exists(path))return path;
            when=when.AddMilliseconds(1);
        }
        throw new IOException(FederLocale.T("Versionskonflikt. Bitte eine Kopie speichern."));
    }
    string Commit(WriteOperation op,string? validatedHash=null){
        var staged=op.Staged;
        // Keep one staged file handle across header/footer and fingerprint
        // validation. Deny in-place writes during checks; Windows ReplaceFile
        // requires the replacement-source handle to be closed before use.
        using var stagedGuard=new FileStream(staged,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,FileHashBufferSize);
        var header=new byte[1024];int count=stagedGuard.Read(header);
        if(!Encoding.ASCII.GetString(header,0,count).Contains("%PDF-"))throw new IOException(FederLocale.T("Ungültige PDF. Original unverändert."));
        stagedGuard.Seek(-Math.Min(4096,stagedGuard.Length),SeekOrigin.End);
        using(var reader=new StreamReader(stagedGuard,Encoding.UTF8,true,1024,leaveOpen:true)){
            if(!reader.ReadToEnd().Contains("%%EOF"))throw new IOException(FederLocale.T("Unvollständiger Export."));
        }
        Directory.CreateDirectory(op.Versions);
        using var gate=new FileStream(Path.Combine(op.Versions,"write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        stagedGuard.Position=0;
        var next=Convert.ToHexString(SHA256.HashData(stagedGuard));
        if(validatedHash!=null&&next!=validatedHash)throw new IOException(FederLocale.T("Version wurde während der Prüfung verändert."));
        if(next==op.Baseline){
            // Unchanged saves still verify the current original, without
            // creating another history version.
            if(Hash(op.Path)!=op.Baseline)throw new IOException(FederLocale.T("Die PDF wurde extern geändert. Bitte über \"Kopie speichern\" sichern."));
            File.Delete(staged);return next;
        }
        var bak=NextBackupPath(op.Versions);
        var backupPart=bak+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            // Verify the exact copied bytes, not a separate prior read of the
            // original path. One full-file SHA read is eliminated on every
            // changed save, while final target/preimage checks stay intact.
            File.Copy(op.Path,backupPart);
#if TEST
            afterBackupCopy?.Invoke(backupPart);
#endif
            if(Hash(backupPart)!=op.Baseline)
                throw new IOException(FederLocale.T("Die PDF wurde extern geändert. Bitte über \"Kopie speichern\" sichern."));
            File.Move(backupPart,bak); // publish only a verified version
        }finally{
            try{
                if(File.Exists(backupPart)){
                    File.SetAttributes(backupPart,File.GetAttributes(backupPart)&~FileAttributes.ReadOnly);
                    File.Delete(backupPart);
                }
            }catch{}
        }
        // ReplaceFile can atomically save the actual overwritten preimage on
        // the same volume. Keep this separate from the verified version copy:
        // an external atomic rename can still race a final path comparison.
        var recovery=Path.Combine(Path.GetDirectoryName(op.Path)!,".Feder-recovery-"+Guid.NewGuid().ToString("N")+".pdf");
        try {
#if TEST
            beforeFinalReplaceCheck?.Invoke();
#endif
            // Deny in-place writes during the final check/replace. Delete
            // sharing is needed by ReplaceFile itself; external atomic
            // replacement remains possible, so verify the actual preimage.
            using(var guard=new FileStream(op.Path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,FileHashBufferSize)){
                if(Convert.ToHexString(SHA256.HashData(guard))!=op.Baseline)
                    throw new IOException(FederLocale.T("Die PDF wurde extern geändert. Bitte über \"Kopie speichern\" sichern."));
#if TEST
                afterFinalReplaceCheck?.Invoke();
#endif
                // Native QA proved ReplaceFile rejects a held replacement
                // source, even with FileShare.Delete. Keep the TARGET guard,
                // but release the staged-source handle at the last instant.
                stagedGuard.Dispose();
                File.Replace(staged,op.Path,recovery);
            }
            // Verify the actual newly replaced pathname too. An external
            // atomic rename of the stage or target can otherwise acknowledge
            // bytes different from the fingerprint we calculated above.
            if(Hash(op.Path)!=next||Hash(recovery)!=op.Baseline)
                throw new IOException(FederLocale.T("Die PDF wurde extern geändert. Bitte über \"Kopie speichern\" sichern."));
            // The actual preimage is verified and already preserved in bak.
            // A cleanup failure should not make a verified save appear failed.
            try{File.SetAttributes(recovery,File.GetAttributes(recovery)&~FileAttributes.ReadOnly);File.Delete(recovery);}catch{}
        }
        catch(Exception ex) {
            // A replacement may already have happened. Never automatically
            // roll back over a possible newer edit; preserve both files and
            // expose the exact recovery location instead of acknowledging.
            if(File.Exists(recovery)){
                // The exact displaced bytes remain recoverable. No success
                // receipt is sent; the editor keeps its unsaved changes.
                throw new IOException(string.Format(FederLocale.T("Dateikonflikt beim Speichern. Die vorherige Datei ist unter {0} gesichert. Bitte Original und Wiederherstellungskopie prüfen."),recovery)+" "+FederLocale.T("Die PDF wurde extern geändert. Bitte über „Kopie speichern“ sichern."),ex);
            }
            // A failed replacement must not accumulate duplicate versions.
            try {
                // Retain the recovery copy if an external actor changed/removed
                // the original during replacement, or if checking it fails.
                if (File.Exists(op.Path) && Hash(op.Path) == op.Baseline) {
                    File.SetAttributes(bak, File.GetAttributes(bak) & ~FileAttributes.ReadOnly);
                    File.Delete(bak);
                }
            } catch { }
            throw;
        }
        try{TrimVersions(op.Versions,bak);}catch{}
        return next;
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

