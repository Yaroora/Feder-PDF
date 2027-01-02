using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
class Setup:Form{
    readonly string dest=PdfDocumentIcon.InstalledApp;
    CheckBox desktop,defaults;
    Button install;
    Label desc,setupTitle;
    readonly FederDialogPalette palette=new FederDialogPalette(true);
    [STAThread]static void Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==2 && args[0]=="--apply-update"){
            using(var setup=new Setup())setup.ApplyUpdate(args[1]);
            return;
        }
        if(args.Length==1 && args[0]=="--update"){
            using(var setup=new Setup()){
                if(!File.Exists(setup.dest)){Environment.ExitCode=2;return;}
                setup.Run(true);
            }
            return;
        }
        Application.Run(new Setup());
    }
    Setup(){
        Text="Feder PDF 5.11.1";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AccessibleName=Text;AccessibleRole=AccessibleRole.Dialog;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;
        MaximizeBox=false;AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(480,249);Font=new Font("Segoe UI",10f);
        BackColor=palette.Surface;ForeColor=palette.Text;DoubleBuffered=true;KeyPreview=true;
        setupTitle=new Label{Left=20,Top=10,Width=390,Height=30,Text="Feder PDF installieren",Font=new Font("Segoe UI",12.5f,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,ForeColor=palette.Text};
        desc=new Label{Left=20,Top=66,Width=440,Height=44,Text="Installation für dein Windows-Konto.\nZum Anzeigen von PDFs wird Microsoft WebView2 benötigt."};
        desktop=new CheckBox{Left=20,Top=119,Width=440,Height=26,Checked=true,Text="Desktop-Verknüpfung erstellen"};
        defaults=new CheckBox{Left=20,Top=149,Width=440,Height=26,Text="Danach Windows-Einstellungen für Standard-Apps öffnen"};
        foreach(var check in new[]{desktop,defaults}){
            check.FlatStyle=FlatStyle.Flat;check.FlatAppearance.BorderColor=palette.Strong;
            check.FlatAppearance.CheckedBackColor=palette.Raised;check.ForeColor=palette.Text;
        }
        install=new Button{Bounds=new Rectangle(320,203,140,34)};palette.Button(install,"Installieren",true);
        var cancel=new Button{Bounds=new Rectangle(207,203,105,34)};palette.Button(cancel,"Abbrechen",false);
        var quit=new Button{Bounds=new Rectangle(430,10,30,30)};palette.CloseButton(quit);quit.AccessibleName="Schliessen";
        var versionLabel=new Label{Bounds=new Rectangle(20,203,170,34),Text=Text.Substring("Feder PDF ".Length),ForeColor=palette.Muted,BackColor=palette.Top,Font=new Font("Segoe UI",9f),TextAlign=ContentAlignment.MiddleLeft};
        cancel.Click+=delegate{Close();};quit.Click+=delegate{Close();};install.Click+=delegate{Run();};CancelButton=cancel;AcceptButton=install;
        Controls.AddRange(new Control[]{setupTitle,desc,desktop,defaults,versionLabel,cancel,install,quit});
        Action round=delegate{
            float scale=1F;
            if(IsHandleCreated){using(var graphics=CreateGraphics())scale=graphics.DpiX/96F;}
            FederPrompt.RoundControl(this,Math.Max(1,(int)Math.Round(12*scale)));
            int radius=Math.Max(1,(int)Math.Round(7*scale));
            FederPrompt.RoundControl(install,radius);FederPrompt.RoundControl(cancel,radius);FederPrompt.RoundControl(quit,radius);
            Invalidate();
        };
        Resize+=delegate{round();};Shown+=delegate{round();};round();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(setupTitle==null||install==null)return;
        int margin=Math.Max(1,setupTitle.Top);
        palette.Paint(e.Graphics,ClientSize,setupTitle.Bottom+margin,install.Top-(int)Math.Round(margin*1.2),Math.Max(1,(int)Math.Round(margin*1.2)));
    }
    void Shortcut(Environment.SpecialFolder folder){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(folder),"Feder PDF.lnk"));
        link.TargetPath=dest;link.WorkingDirectory=Path.GetDirectoryName(dest);link.IconLocation=dest+",0";link.Save();
    }
    void Reg(string path,string key,string value){Registry.SetValue(@"HKEY_CURRENT_USER\Software\"+path,key,value);}
    static string InstanceGateName(){using(var process=Process.GetCurrentProcess())return @"Local\FederPDF.Desktop."+process.SessionId;}
    // Match Desk.Main's lifetime mutex: reject any existing named instance,
    // keep ownership through all installer changes, and dispose before launch.
    // The action overload also allows a synthetic test without touching the app.
    internal static void WithInstallerGate(string name,string busyMessage,Action action){
        bool first;
        using(var gate=new System.Threading.Mutex(true,name,out first)){
            if(!first)throw new IOException(busyMessage);
            try{action();}finally{gate.ReleaseMutex();}
        }
    }

    // The app has already saved all documents and authenticated the release
    // asset's SHA-256. Wait for the exact installed process to exit.
    void ApplyUpdate(string pidText){
        int pid;if(!int.TryParse(pidText,out pid)||pid<=0){Environment.ExitCode=2;return;}
        string backup=dest+".previous",temp=dest+"."+Guid.NewGuid()+".tmp";
        bool swapped=false;
        try{
            if(!File.Exists(dest))throw new IOException("Feder ist nicht installiert.");
            Process old=null;
            try{old=Process.GetProcessById(pid);}catch(ArgumentException){}
            if(old!=null){using(old){
                if(!old.HasExited){
                    if(!string.Equals(old.MainModule.FileName,dest,StringComparison.OrdinalIgnoreCase))throw new IOException("Unerwarteter Update-Prozess.");
                    if(!old.WaitForExit(60000))throw new IOException("Feder wurde nicht geschlossen.");
                }
            }}
            WithInstallerGate(InstanceGateName(),"Feder ist bereits wieder geöffnet. Bitte versuche es später.",delegate{
                try{
                    var current=FileVersionInfo.GetVersionInfo(dest);
                    Version oldVersion;
                    if(!Version.TryParse(current.FileVersion,out oldVersion)||oldVersion>=new Version(5,11,1,0))throw new IOException("Die installierte Version ist gleich oder neuer.");
                    using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Feder.exe"))
                    using(Stream d=File.Create(temp))s.CopyTo(d);
                    var newVersion=FileVersionInfo.GetVersionInfo(temp).FileVersion;
                    if(newVersion!="5.11.1.0")throw new IOException("Der Installer enthält eine andere Version.");
                    File.Replace(temp,dest,backup);swapped=true;
                    Reg(@"Microsoft\Windows\CurrentVersion\Uninstall\FederPDF","DisplayVersion","5.11.1");
                }catch{
                    // Roll back before releasing the app gate, not while a
                    // newly launched Feder could already be opening documents.
                    if(swapped){try{File.Replace(backup,dest,null);swapped=false;}catch{}}
                    throw;
                }
            });
        }catch(Exception e){
            Environment.ExitCode=1;
            FederPrompt.Show("Update fehlgeschlagen. "+e.Message+"\nDeine PDFs wurden nicht vom Installer verändert. Öffne Feder erneut.","Feder PDF",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
        try{Process.Start(dest);}catch(Exception e){FederPrompt.Show("Update installiert. Bitte öffne Feder manuell. "+e.Message,"Feder PDF");}
    }

    void Run(bool update=false){
        try{
            WithInstallerGate(InstanceGateName(),"Bitte speichere deine PDFs und schliesse alle Feder-Fenster vor dem Update.",delegate{
            install.Enabled=false;install.Text="Installiere …";install.Refresh();
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            string temp=dest+"."+Guid.NewGuid()+".tmp";
            try{
                using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Feder.exe"))
                using(Stream d=File.Create(temp))s.CopyTo(d);
                if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
            }finally{if(File.Exists(temp))File.Delete(temp);}
            string q="\""+dest+"\"";
            Reg(@"Classes\FederPDF.Document","","Feder PDF");
            Reg(@"Classes\FederPDF.Document\shell\open\command","",q+" \"%1\"");
            Reg(@"Classes\.pdf\OpenWithProgids","FederPDF.Document","");
            Reg(@"FederPDF\Capabilities","ApplicationName","Feder PDF");
            Reg(@"FederPDF\Capabilities","ApplicationDescription","PDFs lesen, markieren und bearbeiten");
            Reg(@"FederPDF\Capabilities\FileAssociations",".pdf","FederPDF.Document");
            Reg("RegisteredApplications","Feder PDF",@"Software\FederPDF\Capabilities");
            PdfDocumentIcon.Apply(dest);
            string u=@"Microsoft\Windows\CurrentVersion\Uninstall\FederPDF";
            Reg(u,"DisplayName","Feder PDF");Reg(u,"DisplayVersion","5.11.1");Reg(u,"DisplayIcon",q);Reg(u,"UninstallString",q+" --uninstall");
            Shortcut(Environment.SpecialFolder.Programs);if(!update&&desktop.Checked)Shortcut(Environment.SpecialFolder.DesktopDirectory);
            });
            if(!update){Process.Start(dest);if(defaults.Checked)Process.Start("ms-settings:defaultapps");Close();}
        }catch(Exception e){if(update){Environment.ExitCode=1;return;}FederPrompt.Show(this,e.Message,"Installation fehlgeschlagen");install.Enabled=true;install.Text="Erneut versuchen";}
    }
}
