#if TEST
using System.Text;
partial class FederWindow {
    internal async Task TestStorage5111(){
        var path=current??throw new Exception("No storage fixture loaded");
        if(!string.Equals(Path.GetFileName(path),"storage-5111.pdf",StringComparison.OrdinalIgnoreCase)||
           !string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Run storage5111 on an isolated working-directory storage-5111.pdf fixture only");
        int initialSaving=saving, pass=0;
        void Check(bool ok,string label){
            File.AppendAllText("qa32.log",(ok?"PASS":"FAIL")+" STORAGE "+label+"\n");
            if(!ok)throw new Exception("Storage isolation: "+label);
            pass++;
        }
        async Task Wait(Func<Task<bool>> done,string label){
            var until=Environment.TickCount64+15000;
            do{if(await done()){Check(true,label);return;}await Task.Delay(50);}while(Environment.TickCount64<until);
            Check(false,label);
        }
        string Ticket()=>Guid.NewGuid().ToString("D");
        Task Send(string ticket,string command)=>HandleRequest("save:"+ticket+":"+command);
        byte[] original=File.ReadAllBytes(path);
        string originalHash=Hash(path);
        Check(!writing&&baseline==originalHash,"fixture opened with matching baseline");

        // Actual JS-to-native-to-JS save, deliberately paused in the commit
        // phase. Faults from unrelated settings and late/foreign protocol
        // messages must not alter the live job or its counter.
        var release=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        holdBeforeCommit=()=>release.Task;
        try{
            await Run("window.federModified();void window.federSave()");
            await Wait(()=>Task.FromResult(writeOperation?.Phase==WritePhase.Committing),"real bridge enters commit");
            var op=writeOperation!;
            var ticket=op.Ticket!;
            var foreign=Ticket();
            Check(saving==initialSaving+1&&File.Exists(op.Staged),"commit owns its staged path and one reservation");
            await HandleRequest("limits:not-a-number"); // Deterministic unrelated request failure.
            await Send(foreign,"data:invalid!");
            await Send(foreign,"end");
            await Send(foreign,"abort");
            await Send(ticket,"begin"); // Duplicate begin.
            await Send(foreign,"begin"); // Busy error belongs to the foreign ticket.
            await Send(ticket,"abort"); // Commit cannot be canceled via late abort.
            CancelReceiveOnRendererExit(); // Direct hook test; no actual renderer exit.
            await Run("document.body.inert=true");
            Reply(new{action="saved",ticket=foreign,saved=DateTime.UtcNow});
            Reply(new{action="next",ticket=foreign});
            Reply(new{action="restore-error",ticket=foreign,message="stale restore failure"});
            Reply(new{action="save-error",ticket=foreign,message="stale failure"});
            await Task.Delay(200);
            Check(ReferenceEquals(op,writeOperation)&&saving==initialSaving+1&&File.Exists(op.Staged),
                "unrelated failure and stale messages cannot abort active commit");
            Check(await Run("window.federBusy()&&window.federDirty(false)&&document.body.inert")=="true",
                "stale save or restore response cannot clear editor job, dirty state or inert");
            await Run("document.body.inert=false");
        }finally{
            holdBeforeCommit=null;
            release.TrySetResult(true);
        }
        await Wait(async()=>!writing&&saving==initialSaving&&await Run("!window.federBusy()&&!window.federDirty(false)")=="true",
            "real tagged save acknowledged exactly once");
        Check(Hash(path)==originalHash,"unchanged PDF save preserves original bytes");

        // An explicit receive-phase abort is allowed, but any repeats and
        // stale packets must be harmless once that operation is released.
        var aborted=Ticket();await Send(aborted,"begin");
        var abortStage=writeOperation!.Staged;
        await Send(aborted,"abort");await Send(aborted,"abort");await Send(aborted,"end");
        Check(!writing&&saving==initialSaving&&!File.Exists(abortStage)&&Hash(path)==originalHash,
            "receive abort releases once without changing original");

        var orphan=Ticket();await Send(orphan,"begin");
        var orphanStage=writeOperation!.Staged;
        CancelReceiveOnRendererExit();CancelReceiveOnRendererExit();
        Check(!writing&&saving==initialSaving&&!File.Exists(orphanStage)&&Hash(path)==originalHash,
            "renderer-exit hook abandons only an orphaned receive, exactly once");

        var invalid=Ticket();await Send(invalid,"begin");
        var invalidStage=writeOperation!.Staged;
        await Send(aborted,"data:invalid!"); // Old malformed packet must not abort the new job.
        Check(writeOperation?.Ticket==invalid&&saving==initialSaving+1,"late malformed packet ignored");
        await Send(invalid,"data:invalid!");
        Check(!writing&&saving==initialSaving&&!File.Exists(invalidStage)&&Hash(path)==originalHash,
            "matching malformed packet cleans staged file and leaves original");

        var badPdf=Ticket();await Send(badPdf,"begin");
        var badStage=writeOperation!.Staged;
        await Send(badPdf,"data:"+Convert.ToBase64String(Encoding.ASCII.GetBytes("not a PDF")));
        await Send(badPdf,"end");
        Check(!writing&&saving==initialSaving&&!File.Exists(badStage)&&Hash(path)==originalHash,
            "failed commit validation releases once and preserves original");

        byte[] payload=[..original,..Encoding.ASCII.GetBytes("\n% Feder test 5111\n")];
        var good=Ticket();await Send(good,"begin");
        var goodStage=writeOperation!.Staged;
        await Send(good,"data:"+Convert.ToBase64String(payload));
        await Send(good,"end");
        Check(!writing&&saving==initialSaving&&!File.Exists(goodStage)&&File.ReadAllBytes(path).SequenceEqual(payload)&&baseline==Hash(path),
            "next valid commit succeeds and advances baseline");
        Check(Directory.EnumerateFiles(Versions,"*.pdf").Any(p=>Hash(p)==originalHash),"previous version still contains original bytes");

        // The existing external baseline conflict check must not be weakened.
        var savedHash=baseline;
        var conflict=Ticket();await Send(conflict,"begin");
        var conflictStage=writeOperation!.Staged;
        await Send(conflict,"data:"+Convert.ToBase64String(original));
        byte[] external=[..payload,..Encoding.ASCII.GetBytes("\n% external change\n")];
        File.WriteAllBytes(path,external); // Test fixture only, never a user document.
        try{
            await Send(conflict,"end");
            Check(!writing&&saving==initialSaving&&!File.Exists(conflictStage)&&File.ReadAllBytes(path).SequenceEqual(external)&&baseline==savedHash,
                "external modification rejected and external bytes kept");
        }finally{File.WriteAllBytes(path,payload);}
        Check(baseline==Hash(path),"fixture restored to verified baseline");

        // An invalid history item must not overwrite the source or leave a
        // reservation. ValidateRestore uses the actual PDF.js parser.
        string brokenName=Guid.NewGuid()+".pdf", broken=Path.Combine(Versions,brokenName);
        File.WriteAllText(broken,"invalid synthetic history item");
        var continueRestore=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        holdBeforeRestoreValidation=()=>continueRestore.Task;
        try{
            var restoreTicket=Ticket();
            approvedRestore=new RestoreApproval(restoreTicket,path,baseline!,brokenName,Hash(broken));
            // The JS wrapper must own and restore the exact prior inert state.
            await Run("document.body.inert=true");
            Reply(new{action="restore-approved",ticket=restoreTicket,id=brokenName});
            await Wait(()=>Task.FromResult(writeOperation?.Phase==WritePhase.Restoring),"tagged restore enters validation");
            var restoreOp=writeOperation!;
            Check(approvedRestore==null&&saving==initialSaving+1,"restore consumes approval once and owns one reservation");
            Check(await Run("document.body.inert&&window.federBusy()")=="true","renderer blocks close and save while restore pending");
            Reply(new{action="restore-approved",ticket=restoreTicket,id=brokenName});
            Reply(new{action="restore-error",ticket=Ticket(),message="stale restore error"});
            await HandleRequest("restore:"+restoreTicket+":"+brokenName);
            await Run("void window.federSave()");
            await Task.Delay(150);
            Check(ReferenceEquals(restoreOp,writeOperation)&&saving==initialSaving+1&&await Run("document.body.inert&&window.federBusy()")=="true",
                "duplicate restore and foreign restore error cannot release current restore");
        }finally{
            holdBeforeRestoreValidation=null;
            continueRestore.TrySetResult(true);
        }
        try{
            await Wait(async()=>!writing&&saving==initialSaving&&await Run("!window.federBusy()&&document.body.inert")=="true",
                "failed matching restore releases only its own reservation and retains prior inert state");
            Check(Hash(path)==savedHash,"invalid history restore preserves original bytes");
        }finally{await Run("document.body.inert=false");File.Delete(broken);}
        File.AppendAllText("qa32.log",$"TOTAL STORAGE {pass} pass 0 fail\n");
    }
}
#endif