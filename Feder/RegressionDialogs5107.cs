#if TEST
partial class Desk {
    bool testLanguagePrompt;
    async Task TestDialogs5107(){
        int pass=0,fail=0;
        void Check(bool success,string name){Log((success?"PASS ":"FAIL ")+"DIALOG "+name);if(success)pass++;else fail++;}
        DialogResult Drive(FederPrompt dlg,Control owner,DialogResult result,bool close=false){
            using var timer=new System.Windows.Forms.Timer{Interval=100};
            timer.Tick+=(_,_)=>{if(!dlg.Visible)return;timer.Stop();if(close){dlg.Close();return;}var b=dlg.Controls.OfType<Button>().Single(x=>x.Tag is DialogResult r&&r==result);b.PerformClick();};
            timer.Start();return dlg.Present(owner);
        }
        foreach(bool dark in new[]{true,false}){
            using var owner=new Form{BackColor=dark?Color.FromArgb(22,30,35):Color.White};
            foreach(var result in new[]{DialogResult.Yes,DialogResult.No,DialogResult.Cancel}){
                using var dlg=new FederPrompt(owner,"Änderungen speichern?",new string('x',2400),"Speichern",DialogResult.Yes,"Nicht speichern",DialogResult.No,"Abbrechen",DialogResult.Cancel);
                _=dlg.Handle;
                var buttons=dlg.Controls.OfType<Button>().Where(b=>b.Tag is DialogResult).ToArray();
                Check(dlg.FormBorderStyle==FormBorderStyle.None&&dlg.Region!=null&&(dlg.BackColor.GetBrightness()<.52)==dark,"custom chrome and theme");
                Check(dlg.InitialAction.Tag is DialogResult initial&&initial==DialogResult.Cancel&&dlg.AcceptButton==dlg.InitialAction,"safe default for unsaved changes");
                Check(buttons.Length==3&&buttons.All(x=>dlg.ClientRectangle.Contains(x.Bounds))&&buttons.SelectMany((a,i)=>buttons.Skip(i+1).Select(b=>!a.Bounds.IntersectsWith(b.Bounds))).All(x=>x),"three action buttons fit");
                Check(dlg.Height<=Screen.FromControl(owner).WorkingArea.Height,"long warning fits monitor");
                Check(Drive(dlg,owner,result)==result,"explicit "+result+" result");
            }
            using(var dlg=new FederPrompt(owner,"Restart","Restart now?","Restart",DialogResult.Yes,"Later",DialogResult.Cancel)){
                Check(Drive(dlg,owner,DialogResult.Cancel,true)==DialogResult.Cancel,"closing window cancels");
            }
        }
        async Task<string> Browser(string js,DialogResult choice,string? input=null){
            using var timer=new System.Windows.Forms.Timer{Interval=80};
            bool handled=false;
            timer.Tick+=(_,_)=>{
                var dlg=Application.OpenForms.OfType<FederPrompt>().LastOrDefault(x=>x.Visible);
                if(dlg==null)return;
                handled=true;timer.Stop();
                if(input!=null)dlg.Controls.OfType<TextBox>().Single(x=>!x.ReadOnly).Text=input;
                var b=dlg.Controls.OfType<Button>().FirstOrDefault(x=>x.Tag is DialogResult r&&r==choice);
                if(b!=null)b.PerformClick();else dlg.Close();
            };
            timer.Start();
            var result=await active!.Run(js);
            Check(handled,"WebView routed into Feder modal");
            return result;
        }
        Check(await Browser("confirm('Test confirm')",DialogResult.Yes)=="true","browser confirm accepted");
        Check(await Browser("confirm('Test confirm')",DialogResult.Cancel)=="false","browser confirm cancelled");
        Check(await Browser("prompt('Test input','default')",DialogResult.OK,"new input")==System.Text.Json.JsonSerializer.Serialize("new input"),"browser prompt value");
        Check(await Browser("prompt('Test input','default')",DialogResult.Cancel)=="null","browser prompt cancelled");
        Check(await Browser("(()=>{alert('Test alert');return true})()",DialogResult.OK)=="true","browser alert returns");
        foreach(var skin in new[]{"dark","light"}){
            var js="(()=>{const root=document.documentElement;root.dataset.skin='"+skin+"';const marker=document.createElement('span');marker.style.backgroundColor='var(--f-surface)';document.body.append(marker);const surface=getComputedStyle(marker).backgroundColor;marker.style.backgroundColor='var(--f-accent)';const accent=getComputedStyle(marker).backgroundColor;marker.remove();const ids=['passwordDialog','documentPropertiesDialog','altTextDialog','newAltTextDialog','altTextSettingsDialog','addSignatureDialog','editSignatureDescriptionDialog','commentManagerDialog','printServiceDialog'];return ids.every(id=>{const d=document.getElementById(id);return d&&getComputedStyle(d).backgroundColor===surface&&parseFloat(getComputedStyle(d).borderRadius)>0&&[...d.querySelectorAll('.primaryButton')].every(b=>getComputedStyle(b).backgroundColor===accent&&parseFloat(getComputedStyle(b).borderRadius)>0)})})()";
            Check(await active!.Run(js)=="true","all nine PDF.js dialogs themed in "+skin);
        }
        await active!.Run("document.documentElement.dataset.skin='dark'");
        bool sawLanguage=false;
        string next=FederLocale.Code=="de"?"en":"de";
        using(var timer=new System.Windows.Forms.Timer{Interval=80}){
            timer.Tick+=(_,_)=>{
                var dlg=Application.OpenForms.OfType<FederPrompt>().LastOrDefault(x=>x.Visible);
                if(dlg==null)return;timer.Stop();
                sawLanguage=dlg.Text==FederLocale.T("Sprache ändern")&&dlg.Controls.OfType<Button>().Any(b=>b.Text==FederLocale.T("Jetzt neu starten"));
                using var bmp=new Bitmap(dlg.Width,dlg.Height);dlg.DrawToBitmap(bmp,new Rectangle(Point.Empty,dlg.Size));bmp.Save("language-prompt.png",System.Drawing.Imaging.ImageFormat.Png);
                dlg.Controls.OfType<Button>().Single(b=>b.Tag is DialogResult r&&r==DialogResult.Cancel).PerformClick();
            };
            timer.Start();testLanguagePrompt=true;RequestLanguage(next);testLanguagePrompt=false;
        }
        Check(sawLanguage&&FederLocale.Choice==next&&!restartLanguage,"actual language restart prompt and later");
        Log("DIALOG TOTAL "+pass+" pass "+fail+" fail");
    }
}
#endif
