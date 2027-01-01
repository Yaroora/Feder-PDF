#if TEST
partial class Desk {
    async Task TestUpdateUi5106(){
        int pass=0,fail=0;
        void Check(bool ok,string label){Log((ok?"PASS ":"FAIL ")+"UPDATEUI "+label);if(ok)pass++;else fail++;}
        string profile=Path.Combine(folder,"update-notification-test-"+Guid.NewGuid().ToString("N"));
        Check(!UpdateNotificationPreference.Suppress(profile,"v5.10.6",false,null),"new release offered on clean profile");
        Check(UpdateNotificationPreference.Set(profile,"v5.10.6",true),"skip selection persisted atomically");
        Check(UpdateNotificationPreference.Suppress(profile,"v5.10.6",false,null),"same exact tag suppressed on next launch");
        Check(!UpdateNotificationPreference.Suppress(profile,"v5.10.7",false,null),"different newer tag offered");
        Check(!UpdateNotificationPreference.Suppress(profile,"v5.10.6",true,"v5.10.6"),"manual check still offers skipped release");
        Check(UpdateNotificationPreference.Suppress(profile,"v5.10.7",false,"v5.10.7"),"unskipped later stays quiet during current session");
        Check(UpdateNotificationPreference.Set(profile,"v5.10.6",false)&&!UpdateNotificationPreference.IsSkipped(profile,"v5.10.6"),"explicit uncheck re-enables skipped tag");
        Check(!UpdateNotificationPreference.Set(profile,"v5.10.6-beta",true),"invalid stable tag rejected");
        foreach(var dark in new[]{true,false}){
            using var owner=new Form{BackColor=dark?Color.FromArgb(22,30,35):Color.White};
            var longTitle="Eine besonders lange übersetzte Überschrift für die neu verfügbare Version von Feder PDF";
            var longBody=string.Join(" ",Enumerable.Repeat("Die PDF-Dateien bleiben lokal, während der Installer heruntergeladen und vollständig überprüft wird.",5));
            using(var dlg=new FederUpdateDialog(owner,longTitle,longBody,"Aktualisierung jetzt herunterladen und installieren","Später aktualisieren und zurückkehren",skipOption:true,skipInitially:true)){
                _=dlg.Handle;
                var labels=dlg.Controls.OfType<Label>().Where(l=>!string.IsNullOrEmpty(l.Text)).ToArray();
                Check(dlg.FormBorderStyle==FormBorderStyle.None&&dlg.Region!=null,"custom chrome and rounded region");
                Check((dlg.BackColor.GetBrightness()<0.52)==dark,"theme follows owner");
                Check(labels.All(l=>l.Bottom<=dlg.ClientRectangle.Bottom&&TextRenderer.MeasureText(l.Text,l.Font,new Size(l.Width,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height<=l.Height),"long labels measured without clipping");
                var buttons=dlg.Controls.OfType<Button>().Where(b=>!string.IsNullOrEmpty(b.Text)).ToArray();
                var checkbox=dlg.Controls.OfType<CheckBox>().Single();
                Check(dlg.SkipUpdate&&checkbox.TabStop&&checkbox.AccessibleName==FederLocale.T("Dieses Update überspringen")&&dlg.ClientRectangle.Contains(checkbox.Bounds)&&buttons.All(b=>!b.Bounds.IntersectsWith(checkbox.Bounds)),"skip option accessible, reflected and non-overlapping");
                checkbox.Checked=false;Check(!dlg.SkipUpdate,"explicit uncheck reflected");
                Check(buttons.All(b=>dlg.ClientRectangle.Contains(b.Bounds)&&TextRenderer.MeasureText(b.Text,b.Font).Width<=b.Width),"long button text fits");
                Check(buttons.SelectMany((a,i)=>buttons.Skip(i+1).Select(b=>!a.Bounds.IntersectsWith(b.Bounds))).All(x=>x),"buttons do not overlap");
                Check(dlg.AcceptButton==buttons.Last()&&buttons.Any(b=>b.AccessibleName==FederLocale.T("Schliessen")),"accessible acceptance and close");
            }
            using(var dlg=new FederUpdateDialog(owner,"Downloading",longBody,"Cancel",progress:true)){
                _=dlg.Handle;
                var bar=dlg.Controls.Cast<Control>().Single(c=>c.AccessibleRole==AccessibleRole.ProgressBar);
                var field=bar.GetType().GetField("shown",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
                var advance=bar.GetType().GetMethod("Advance",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
                dlg.SetStage("Downloading","Actual downloaded bytes","25%",25);
                await Task.Delay(220);advance.Invoke(bar,null);double first=(double)field.GetValue(bar)!;
                dlg.SetStage("Downloading","Actual downloaded bytes","60%",60);
                await Task.Delay(55);advance.Invoke(bar,null);double second=(double)field.GetValue(bar)!;
                await Task.Delay(220);advance.Invoke(bar,null);double last=(double)field.GetValue(bar)!;
                Check(first==25&&second>=25&&second<=60&&last==60,"smooth progress stays within actual byte percentage");
                dlg.SetStage("Checking","SHA-256 verification");
                Check(bar.AccessibleName=="Checking","verification has distinct accessible status");
                int cancels=0;dlg.CancelRequested+=()=>cancels++;
                dlg.Close();dlg.Close();Check(cancels==1&&!dlg.IsDisposed,"close requests cancellation once and waits");
                dlg.Complete();
            }
        }
        Log("UPDATEUI TOTAL "+pass+" pass "+fail+" fail");
    }
}
#endif
