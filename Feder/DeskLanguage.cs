using System.Diagnostics;
partial class Desk {
    bool restartLanguage;
    internal void RequestLanguage(string code){
        if(!FederLocale.IsValid(code)||code==FederLocale.Choice)return;
        if(updateBusy||checking||exiting){FederPrompt.Show(this,FederLocale.T("Bitte warte, bis das Update beendet ist."),"Feder PDF");return;}
        if(!FederLocale.SaveChoice(code)){FederPrompt.Show(this,FederLocale.T("Sprache konnte nicht gespeichert werden."),"Feder PDF");return;}
#if TEST
        Log("LANGUAGE choice saved "+code);if(!testLanguagePrompt)return;
#endif
        if(code==FederLocale.Code)return;
        if(FederPrompt.Ask(this,FederLocale.T("Sprache ändern"),FederLocale.T("Sprache gespeichert. Feder jetzt neu starten?")+"\n\n"+FederLocale.T("Feder speichert die offenen PDFs vor dem Neustart."),FederLocale.T("Jetzt neu starten"),FederLocale.T("Später"))){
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
