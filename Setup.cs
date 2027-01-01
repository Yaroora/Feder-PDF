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
    Label desc;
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
        Text="Feder PDF 5.10.7";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;
        MaximizeBox=false;ClientSize=new Size(510,336);Font=new Font("Segoe UI",10);
        BackColor=Color.FromArgb(22,30,35);ForeColor=Color.FromArgb(229,239,237);DoubleBuffered=true;KeyPreview=true;Resize+=delegate{FederPrompt.RoundControl(this,12);};FederPrompt.RoundControl(this,12);
        Controls.Add(new Label{Left=0,Top=0,Width=510,Height=78,BackColor=Color.FromArgb(24,34,38),ForeColor=Color.FromArgb(153,227,201),Text="    Feder PDF",Font=new Font("Segoe UI",22,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft});
        desc=new Label{Left=28,Top=98,Width=460,Height=61,Text="Installation für dein Windows-Konto.\nZum Anzeigen der PDFs wird Microsoft WebView2 benötigt."};
        desktop=new CheckBox{Left=28,Top=164,Width=450,Height=28,Checked=true,Text="Desktop-Verknüpfung erstellen"};
        defaults=new CheckBox{Left=28,Top=198,Width=460,Height=28,Text="Danach Windows-Einstellungen für Standard-Apps öffnen"};
        install=new Button{Left=296,Top=257,Width=184,Height=46,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(151,226,201),ForeColor=Color.FromArgb(15,40,33),Text="Installieren"};
        var cancel=new Button{Left=28,Top=257,Width=119,Height=46,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(32,46,50),ForeColor=ForeColor,Text="Abbrechen"};
        cancel.Click+=delegate{Close();};install.Click+=delegate{Run();};cancel.FlatAppearance.BorderColor=Color.FromArgb(64,88,84);install.FlatAppearance.BorderSize=0;CancelButton=cancel;AcceptButton=install;
        FederPrompt.RoundControl(install,7);FederPrompt.RoundControl(cancel,7);var quit=new Button{Text="×",Bounds=new Rectangle(464,20,32,32),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(32,46,50),ForeColor=ForeColor,AccessibleName="Schliessen"};quit.FlatAppearance.BorderSize=0;FederPrompt.RoundControl(quit,7);quit.Click+=delegate{Close();};Controls.AddRange(new Control[]{desc,desktop,defaults,install,cancel,quit});quit.BringToFront();
    }
    void Shortcut(Environment.SpecialFolder folder){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(folder),"Feder PDF.lnk"));
        link.TargetPath=dest;link.WorkingDirectory=Path.GetDirectoryName(dest);link.IconLocation=dest+",0";link.Save();
    }
    void Reg(string path,string key,string value){Registry.SetValue(@"HKEY_CURRENT_USER\Software\"+path,key,value);}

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
            bool first;
            using(var gate=new System.Threading.Mutex(true,@"Local\FederPDF.Desktop."+Process.GetCurrentProcess().SessionId,out first)){
                if(!first)throw new IOException("Feder ist bereits wieder geöffnet. Bitte versuche es später.");
                try{
                    var current=FileVersionInfo.GetVersionInfo(dest);
                    Version oldVersion;
                    if(!Version.TryParse(current.FileVersion,out oldVersion)||oldVersion>=new Version(5,10,7,0))throw new IOException("Die installierte Version ist gleich oder neuer.");
                    using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Feder.exe"))
                    using(Stream d=File.Create(temp))s.CopyTo(d);
                    var newVersion=FileVersionInfo.GetVersionInfo(temp).FileVersion;
                    if(newVersion!="5.10.7.0")throw new IOException("Der Installer enthält eine andere Version.");
                    File.Replace(temp,dest,backup);swapped=true;
                    Reg(@"Microsoft\Windows\CurrentVersion\Uninstall\FederPDF","DisplayVersion","5.10.7");
                }finally{gate.ReleaseMutex();}
            }
        }catch(Exception e){
            if(swapped){try{File.Replace(backup,dest,null);}catch{}}
            Environment.ExitCode=1;
            FederPrompt.Show("Update fehlgeschlagen. "+e.Message+"\nDeine PDFs wurden nicht vom Installer verändert. Öffne Feder erneut.","Feder PDF",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
        try{Process.Start(dest);}catch(Exception e){FederPrompt.Show("Update installiert. Bitte öffne Feder manuell. "+e.Message,"Feder PDF");}
    }

    void Run(bool update=false){
        try{
            System.Threading.Mutex busy;
            if(System.Threading.Mutex.TryOpenExisting(@"Local\FederPDF.Desktop."+Process.GetCurrentProcess().SessionId,out busy)){
                busy.Dispose();
                throw new InvalidOperationException("Bitte speichere deine PDFs und schliesse alle Feder-Fenster vor dem Update.");
            }
            install.Enabled=false;install.Text="Installiere …";install.Refresh();
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            string temp=dest+"."+Guid.NewGuid()+".tmp";
            using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Feder.exe"))
            using(Stream d=File.Create(temp))s.CopyTo(d);
            try{if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);}
            finally{if(File.Exists(temp))File.Delete(temp);}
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
            Reg(u,"DisplayName","Feder PDF");Reg(u,"DisplayVersion","5.10.7");Reg(u,"DisplayIcon",q);Reg(u,"UninstallString",q+" --uninstall");
            Shortcut(Environment.SpecialFolder.Programs);if(!update&&desktop.Checked)Shortcut(Environment.SpecialFolder.DesktopDirectory);
            if(!update){Process.Start(dest);if(defaults.Checked)Process.Start("ms-settings:defaultapps");Close();}
        }catch(Exception e){if(update){Environment.ExitCode=1;return;}FederPrompt.Show(this,e.Message,"Installation fehlgeschlagen");install.Enabled=true;install.Text="Erneut versuchen";}
    }
}
