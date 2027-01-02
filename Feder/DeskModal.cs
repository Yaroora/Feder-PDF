using System.Text.Json;
partial class Desk {
    sealed record ModalAction(string label,string value,bool primary);
    sealed class ModalRequest {
        internal string Id=Guid.NewGuid().ToString("N");
        internal FederWindow Tab=null!;
        internal HashSet<string> Allowed=new();
        internal TaskCompletionSource<DialogResult> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> RendererFailure=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    ModalRequest? modal;
    internal bool ModalOpen=>modal!=null;
    internal void CancelRendererModal(FederWindow source){
        var m=modal;if(m==null||m.Tab!=source)return;
        // Unblock immediately even if the renderer cannot complete either JS call.
        modal=null;if(!IsDisposed)strip.Enabled=true;
        m.RendererFailure.TrySetResult(true);
        m.Completion.TrySetResult(DialogResult.Cancel);
    }
    static async Task ObserveModalTask(Task task){try{await task;}catch{}}
    internal void ReceiveModal(FederWindow source,string json){
        var m=modal;if(m==null||source!=m.Tab||json.Length>24000)return;
        try{
            using var doc=JsonDocument.Parse(json);var r=doc.RootElement;
            if(r.GetProperty("id").GetString()!=m.Id)return;
            string value=r.GetProperty("value").GetString()??"";
            if(!m.Allowed.Contains(value)||!Enum.TryParse<DialogResult>(value,out var choice))return;
            m.Completion.TrySetResult(choice);
        }catch{}
    }
    internal async Task<DialogResult> PromptAsync(string title,string description,string action,DialogResult result,
        string? secondary=null,DialogResult secondaryResult=DialogResult.Cancel,string? third=null,DialogResult thirdResult=DialogResult.Cancel){
        if(modal!=null)return DialogResult.Cancel;
        var t=active;
        if(t==null||!t.DialogReady||!Visible||!Enabled||exiting)
            return FederPrompt.Choose(this,title,description,action,result,secondary,secondaryResult,third,thirdResult);
        var actions=new List<ModalAction>();
        if(third!=null)actions.Add(new(third,thirdResult.ToString(),false));
        if(secondary!=null)actions.Add(new(secondary,secondaryResult.ToString(),false));
        actions.Add(new(action,result.ToString(),true));
        var request=new ModalRequest{Tab=t,Allowed=new HashSet<string>(actions.Select(x=>x.value)){DialogResult.Cancel.ToString()}};
        modal=request;
        try{
            var model=new{id=request.Id,title,description,buttons=actions,cancelValue=DialogResult.Cancel.ToString(),initialValue=actions[0].value,closeLabel=FederLocale.T("Schliessen")};
            // Native QA shows that disabling the strip blurs a legitimate
            // WebView control to BODY before showModal can remember it.
            // Capture the exact DOM reference first. ModalOpen already
            // blocks native tab actions during this single renderer call.
            var preparing=t.Run("window.federModal?.prepare?.("+JsonSerializer.Serialize(request.Id)+")===true");
            if(await Task.WhenAny(preparing,request.RendererFailure.Task)!=preparing){_=ObserveModalTask(preparing);return DialogResult.Cancel;}
            await preparing;
            if(request.RendererFailure.Task.IsCompleted||modal!=request||IsDisposed||active!=t||request.Completion.Task.IsCompleted)return DialogResult.Cancel;
            strip.Enabled=false;
            var opening=t.Run("window.federModal?.open("+JsonSerializer.Serialize(model)+")===true");
            if(await Task.WhenAny(opening,request.RendererFailure.Task)!=opening){_=ObserveModalTask(opening);return DialogResult.Cancel;}
            string opened=await opening;
            if(request.RendererFailure.Task.IsCompleted)return DialogResult.Cancel;
            if(opened!="true")return FederPrompt.Choose(this,title,description,action,result,secondary,secondaryResult,third,thirdResult);
            return await request.Completion.Task.WaitAsync(stop.Token);
        }catch(OperationCanceledException){return DialogResult.Cancel;}
        catch{return DialogResult.Cancel;}
        finally{
            if(!t.IsDisposed&&!t.RendererExited)try{
                var closing=t.Run("window.federModal?.close("+JsonSerializer.Serialize(request.Id)+")");
                if(await Task.WhenAny(closing,request.RendererFailure.Task)==closing)await closing;
                else _=ObserveModalTask(closing); // A temporarily stalled viewer may recover and dismiss the old id.
            }catch{}
            if(modal==request){modal=null;if(!IsDisposed)strip.Enabled=true;}
        }
    }
    internal async Task NoticeAsync(string title,string description){
        await PromptAsync(title=="Feder PDF"?FederLocale.T("Hinweis"):title,description,FederLocale.T("OK"),DialogResult.OK);
    }
}
partial class FederWindow {
    internal bool DialogReady=>ready&&!IsDisposed&&!rendererExited&&view.CoreWebView2!=null;
    internal void PostUpdateUi(object model,bool authoritative=false){if(DialogReady)Reply(new{action="federUpdateUI",model,authoritative});}
}
