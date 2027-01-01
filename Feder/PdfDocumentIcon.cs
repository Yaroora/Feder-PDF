using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal static class PdfDocumentIcon {
    const string ProgIcon = @"Software\Classes\FederPDF.Document\DefaultIcon";
    const string AppIcon = @"Software\Classes\Applications\Feder.exe\DefaultIcon";
    const string UserChoice = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\UserChoice";
    const int AssocChanged = 0x08000000;

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    internal static string InstalledApp {
        get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","FederPDF","Feder.exe");
        }
    }
    static string Translate(string text) {
#if FEDER_SETUP
        return text;
#else
        return FederLocale.T(text);
#endif
    }
    static string IconPath(string app) {
        return Path.Combine(Path.GetDirectoryName(app),"Feder-PDF-Dokument.ico");
    }
    static string IconValue(string app) {
        return "\"" + IconPath(app) + "\",0";
    }
    static void SetIcon(string key, string app) {
        using(var k=Registry.CurrentUser.CreateSubKey(key))k.SetValue("",IconValue(app),RegistryValueKind.String);
    }
    internal static void Apply(string app) {
        if(!File.Exists(app))throw new InvalidOperationException(Translate("Feder PDF ist nicht installiert. Verwende zuerst den Feder-Installer."));
        var icon=IconPath(app);
        var temp=icon+"."+Guid.NewGuid()+".tmp";
        try {
            using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("FederPdfDocument.ico")) {
                if(resource==null)throw new IOException(Translate("Das PDF-Symbol fehlt im Installationspaket."));
                using(var dest=File.Create(temp))resource.CopyTo(dest);
            }
            if(File.Exists(icon))File.Replace(temp,icon,null);else File.Move(temp,icon);
        } finally {
            if(File.Exists(temp))File.Delete(temp);
        }
        SetIcon(ProgIcon,app);
        // Explorer can register an app chosen with "Open with" under Applications instead of our ProgID.
        // Never write UserChoice or a global .pdf icon.
        using(var k=Registry.CurrentUser.OpenSubKey(UserChoice,false)){
            if(k!=null&&string.Equals(k.GetValue("ProgId") as string,@"Applications\Feder.exe",StringComparison.OrdinalIgnoreCase))
                SetIcon(AppIcon,app);
        }
        Refresh();
    }
    internal static void Remove(string app) {
        using(var k=Registry.CurrentUser.OpenSubKey(AppIcon,true)){
            if(k!=null&&string.Equals(k.GetValue("") as string,IconValue(app),StringComparison.OrdinalIgnoreCase))
                k.DeleteValue("",false);
        }
        try { File.Delete(IconPath(app)); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        Refresh();
    }
    internal static void Refresh() {
        SHChangeNotify(AssocChanged,0,IntPtr.Zero,IntPtr.Zero);
    }
}
