#if TEST
using System.Text.Json;

partial class Desk {
    internal async Task TestUpdateLifecycle5108(){
        int pass=0,fail=0;
        void Check(bool ok,string label){Log((ok?"PASS ":"FAIL ")+"UPDATE LIFECYCLE "+label);if(ok)pass++;else fail++;}
        var t=active??throw new InvalidOperationException("Missing viewer");
        string id=NewUpdateId();
        void Act(string action,string? requestId=null,bool skip=false,FederWindow? from=null){
            ReceiveUpdateUi(from??t,JsonSerializer.Serialize(new{id=requestId??updateUi.id,action,skip}));
        }
        using var token=new CancellationTokenSource();
        updateCancel=token;updateBusy=true;
        SetUpdateUi(new(id,"downloading",true,percent:42,bytesText:DownloadSize(42000000,100000000),indicator:"Downloading",cancel:"Cancel"));
        Act("hide","stale");
        Check(updateUi.open,"stale transaction id rejected");
        Act("hide");
        Check(!updateUi.open&&!token.IsCancellationRequested&&updateUi.percent==42&&updateBusy,"hide keeps transfer and progress live");
        Act("cancel");
        Check(!token.IsCancellationRequested,"hidden panel cannot submit stale cancel");
        await CheckUpdates(true);
        Check(updateUi.open&&updateUi.percent==42&&!token.IsCancellationRequested,"manual update search reopens active transfer");
        var inactive=Add(null);
        Act("cancel",from:inactive);
        Check(!token.IsCancellationRequested,"inactive viewer cannot cancel active transfer");
        Drop(inactive);
        Act("cancel");
        Check(token.IsCancellationRequested&&updateUi.cancel=="","explicit cancel alone cancels transfer");
        updateCancel=null;
        UpdateIdle();

        var synthetic=new FederUpdates.Offer(new Version(99,8,7,0),"v99.8.7","Feder_PDF_Setup_99.8.7.exe",
            new Uri("https://github.com/Yaroora/Feder-PDF/releases/download/v99.8.7/Feder_PDF_Setup_99.8.7.exe"),new string('A',64),1024);
        updateOffer=synthetic;
        SetUpdateUi(new(NewUpdateId(),"offer",true,skipLabel:"Skip"));
        Act("later",skip:true);
        Check(updateUi.kind=="idle"&&UpdateNotificationPreference.IsSkipped(folder,synthetic.Tag),"later persists skip for exact version");
        UpdateNotificationPreference.Set(folder,synthetic.Tag,false);

        updateOffer=synthetic;
        string original=Path.Combine(folder,"fake-invalid-update-fixture.exe");
        File.WriteAllBytes(original,new byte[1024]);updateInstaller=original;
        UpdateReady(true);
        Act("hide");
        Check(updateUi.kind=="ready"&&!updateUi.open&&pendingUpdate==null&&!UpdateWorkInProgress,"ready update hides without restart");
        await CheckUpdates(true);
        Check(updateUi.kind=="ready"&&updateUi.open&&pendingUpdate==null,"manual search reopens ready update");
        verifyingRestart=true;restartRequested=true;
        SetUpdateUi(updateUi with{kind="verifying"});
        Act("hide");
        Check(!restartRequested&&!updateUi.open,"hide during restart verification withdraws restart intent");
        verifyingRestart=false;
        UpdateReady(true);
        pendingUpdate=original;UpdateCloseFailed();
        Check(updateUi.kind=="ready"&&updateUi.open&&updateInstaller==original&&pendingUpdate==null,"save failure retains ready installer without arming later close");
        // Verify the real download digest with a disposable file, but never launch it.
        // ModalOpen deliberately prevents the installation exit in both code paths.
        var modalFixture=new ModalRequest{Tab=t};
        modal=modalFixture;
        try{
            updateOffer=synthetic with{Sha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(original)))};
            UpdateReady(true);
            await RestartUpdate();
            Check(updateUi.kind=="ready"&&updateUi.open&&updateInstaller==original&&pendingUpdate==null&&!modalFixture.Completion.Task.IsCompleted,"verified restart blocked by existing modal leaves it open and installer ready");
            pendingUpdate=original;UpdateReady(false);
            Close();
            Check(!IsDisposed&&!exiting&&!checking&&modalFixture.Completion.Task.IsCompletedSuccessfully&&pendingUpdate==null&&updateUi.kind=="ready"&&updateUi.open&&updateInstaller==original,"modal-blocked FormClosing consumes installation intent and retains retry");
        }finally{modal=null;pendingUpdate=null;updateOffer=synthetic;UpdateReady(true);}
        await RestartUpdate();
        Check(updateUi.kind=="error"&&pendingUpdate==null&&updateInstaller==null,"invalid digest fails closed without restart");
        try{File.Delete(original);}catch{}

        using var stopFixture=new CancellationTokenSource();
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        updateCancel=stopFixture;updateOperationDone=done;
        using(var registration=stopFixture.Token.Register(()=>done.TrySetResult(true)))await StopUpdateForExit();
        Check(stopFixture.IsCancellationRequested&&done.Task.IsCompletedSuccessfully,"confirmed app exit cancels and awaits cleanup");
        updateCancel=null;updateOperationDone=null;
        UpdateIdle();
        Log("UPDATE LIFECYCLE TOTAL "+pass+" pass "+fail+" fail");
    }
}
#endif
