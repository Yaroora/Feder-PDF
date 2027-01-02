using System.Diagnostics;
partial class Desk {
    bool restartLanguage;
    internal async Task RequestLanguage(string code){
        // The persisted preference is app-wide and authoritative. Rejecting a
        // request must also acknowledge the unchanged choice so it can be retried.
        if(!FederLocale.IsValid(code)||code==FederLocale.Choice||ModalOpen){active?.PublishLanguageChoice();return;}
        if(UpdateWorkInProgress||checking||exiting){active?.PublishLanguageChoice();await NoticeAsync("Feder PDF",FederLocale.T("Bitte warte, bis das Update beendet ist."));return;}
        if(!FederLocale.SaveChoice(code)){active?.PublishLanguageChoice();await NoticeAsync("Feder PDF",FederLocale.T("Sprache konnte nicht gespeichert werden."));return;}
        foreach(var tab in tabs)tab.PublishLanguageChoice();spare?.PublishLanguageChoice();
#if TEST
        Log("LANGUAGE choice saved "+code);if(!testLanguagePrompt)return;
#endif
        if(code==FederLocale.Code)return;
        if(await PromptAsync(FederLocale.T("Sprache ändern"),FederLocale.T("Die Sprache wird nach dem Neustart angewendet. Deine offenen PDFs werden gespeichert."),FederLocale.T("Jetzt neu starten"),DialogResult.Yes,FederLocale.T("Später"))==DialogResult.Yes){
#if TEST
            Log("LANGUAGE restart requested");
#else
            restartLanguage=true;Close();
#endif
        }
    }
    void LaunchLanguageRestart(){
        if(!restartLanguage)return;
        var start=new ProcessStartInfo(Application.ExecutablePath){UseShellExecute=true};
        start.ArgumentList.Add("--restart-after");start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if(Process.Start(start)==null)throw new IOException(FederLocale.T("Sprache konnte nicht gespeichert werden."));
        restartLanguage=false;
    }
    static bool WaitForRestart(string[] args){
        if(args.Length!=2||!int.TryParse(args[1],out int pid)||pid<=0||pid==Environment.ProcessId)return false;
        try{
            using var previous=Process.GetProcessById(pid);
            if(!string.Equals(previous.MainModule?.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return false;
            return previous.WaitForExit(60000);
        }catch(ArgumentException){return true;}catch{return false;}
    }
}
partial class FederWindow {
    internal void PublishLanguageChoice(){
        if(!DialogReady)return;
        try{Reply(new{action="languageChoice",choice=FederLocale.Choice});}
        catch(ObjectDisposedException){}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.COMException){}
    }
}
