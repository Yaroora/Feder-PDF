using System.Text.Json;
partial class Desk {
    sealed record ModalAction(string label,string value,bool primary);
    sealed record ModalResult(DialogResult Choice,string Input);
    sealed class ModalRequest {
        internal string Id=Guid.NewGuid().ToString("N");
        internal FederWindow Tab=null!;
        internal HashSet<string> Allowed=new();
        internal TaskCompletionSource<ModalResult> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    ModalRequest? modal;
    internal bool ModalOpen=>modal!=null;
    internal void ReceiveModal(FederWindow source,string json){
        var m=modal;if(m==null||source!=m.Tab||json.Length>24000)return;
        try{
            using var doc=JsonDocument.Parse(json);var r=doc.RootElement;
            if(r.GetProperty("id").GetString()!=m.Id)return;
            string value=r.GetProperty("value").GetString()??"";
            if(!m.Allowed.Contains(value)||!Enum.TryParse<DialogResult>(value,out var choice))return;
            string input=r.TryGetProperty("input",out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
            m.Completion.TrySetResult(new(choice,input));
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
        modal=request;strip.Enabled=false;
        try{
            var model=new{id=request.Id,title,description,buttons=actions,cancelValue=DialogResult.Cancel.ToString(),initialValue=actions[0].value,closeLabel=FederLocale.T("Schliessen")};
            string opened=await t.Run("window.federModal?.open("+JsonSerializer.Serialize(model)+")===true");
            if(opened!="true")return FederPrompt.Choose(this,title,description,action,result,secondary,secondaryResult,third,thirdResult);
            var reply=await request.Completion.Task.WaitAsync(stop.Token);
            return reply.Choice;
        }catch(OperationCanceledException){return DialogResult.Cancel;}
        catch{return DialogResult.Cancel;}
        finally{
            if(!t.IsDisposed)try{await t.Run("window.federModal?.close("+JsonSerializer.Serialize(request.Id)+")");}catch{}
            if(modal==request){modal=null;if(!IsDisposed)strip.Enabled=true;}
        }
    }
    internal async Task NoticeAsync(string title,string description){
        await PromptAsync(title=="Feder PDF"?FederLocale.T("Hinweis"):title,description,FederLocale.T("OK"),DialogResult.OK);
    }
}
partial class FederWindow {
    internal bool DialogReady=>ready&&!IsDisposed&&view.CoreWebView2!=null;
    internal void PostUpdateUi(object model){if(DialogReady)Reply(new{action="federUpdateUI",model});}
}
