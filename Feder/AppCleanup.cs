using System.Diagnostics;
using System.Text.RegularExpressions;

// Only disposable, recognized installer/program artifacts. No document data.
internal static class AppCleanup {
    internal sealed class CleanupReport {
        public int FilesRemoved { get; internal set; }
        public int DirectoriesRemoved { get; internal set; }
        public long BytesRemoved { get; internal set; }
    }
    private static readonly Regex BackupName = new(@"^Feder\.exe(?:\.previous|~RF[0-9a-f]{8,32}\.TMP)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex InstallerName = new(@"^Feder_PDF_Setup_([0-9]+\.[0-9]+\.[0-9]+)\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static bool Same(string a,string b)=>StringComparer.OrdinalIgnoreCase.Equals(a,b);
    private static string Full(string p)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
    private static string Parent(string p)=>Path.GetDirectoryName(p) ?? "";
    private static bool IsGuid(string s)=>Guid.TryParseExact(s,"D",out _) || Guid.TryParseExact(s,"N",out _);
    internal static bool SafePath(string p,bool directory) {
        try {
            for(string? at=p; at!=null; at=Path.GetDirectoryName(at)) {
                var attrs=File.GetAttributes(at);
                if((attrs&FileAttributes.ReparsePoint)!=0) return false;
                if(at==p && ((attrs&FileAttributes.Directory)!=0)!=directory) return false;
                if(at!=p && (attrs&FileAttributes.Directory)==0) return false;
            }
            return true;
        } catch { return false; }
    }
    private static Version Normalize(Version v)=>new(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
    private static Version? ReadFederVersion(string p) {
        try {
            var info=FileVersionInfo.GetVersionInfo(p);
            if(!Same(info.ProductName ?? "", "Feder PDF") || !Version.TryParse(info.FileVersion,out var v))return null;
            return Normalize(v);
        } catch { return null; }
    }
    // Acquire a read/delete handle that excludes writers. A running installer or another
    // process holding the file prevents removal; recheck identity before delete.
    private static void RemoveFile(string p, CleanupReport report, Func<bool> verify) {
        try {
            if(!SafePath(p,false) || !verify())return;
            using var handle=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(!SafePath(p,false) || !verify())return;
            long size=handle.Length;
            File.Delete(p);
            report.FilesRemoved++; report.BytesRemoved+=size;
        } catch { /* A locked, changed, or unavailable file is left alone. */ }
    }
    private static bool IsPe(string p) {
        try {
            using var stream=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var reader=new BinaryReader(stream);
            if(stream.Length<1024 || reader.ReadUInt16()!=0x5a4d)return false;
            stream.Position=0x3c; int pe=reader.ReadInt32();
            if(pe<64 || pe>stream.Length-4)return false;
            stream.Position=pe; return reader.ReadUInt32()==0x4550;
        } catch {return false;}
    }
    internal static CleanupReport Clean(string root,string currentExe,string currentAssetDir,Version currentVersion)
        =>CleanCore(root,currentExe,currentAssetDir,currentVersion,ReadFederVersion);

#if TEST
    internal static CleanupReport CleanForTest(string root,string currentExe,string assetDir,Version version,Func<string,Version?> readVersion)
        =>CleanCore(root,currentExe,assetDir,version,readVersion);
#endif
    private static CleanupReport CleanCore(string root,string currentExe,string currentAssetDir,Version currentVersion,Func<string,Version?> readVersion) {
        var report=new CleanupReport();
        try {
            root=Full(root); currentExe=Full(currentExe); currentAssetDir=Full(currentAssetDir);
            currentVersion=Normalize(currentVersion);
            string app=Parent(currentExe),local=Parent(root),programs=Parent(app);
            if(!Same(Path.GetFileName(root),"FederPDF") || !Same(Path.GetFileName(app),"FederPDF") ||
                !Same(Path.GetFileName(programs),"Programs") || !Same(Parent(programs),local) ||
                !Same(Path.GetFileName(currentExe),"Feder.exe") || !Same(Parent(currentAssetDir),root) ||
                !Guid.TryParseExact(Path.GetFileName(currentAssetDir),"D",out _) ||
                !SafePath(root,true) || !SafePath(app,true) || !SafePath(currentExe,false) ||
                !SafePath(currentAssetDir,true) || !SafePath(Path.Combine(currentAssetDir,"web","viewer.html"),false) ||
                readVersion(currentExe) is not Version verified || Normalize(verified)!=currentVersion) return report;
            bool IsOlder(string p)=>readVersion(p) is Version old && Normalize(old)<currentVersion;
            foreach(string p in Directory.EnumerateFiles(app)) {
                if(!BackupName.IsMatch(Path.GetFileName(p)))continue;
                RemoveFile(p,report,()=>IsOlder(p));
            }
            string updates=Path.Combine(root,"Updates");
            if(!SafePath(updates,true))return report;
            foreach(string dir in Directory.EnumerateDirectories(updates)) {
                if(!IsGuid(Path.GetFileName(dir)) || !SafePath(dir,true))continue;
                var entries=Directory.GetFileSystemEntries(dir);
                // Unexpected entries, incomplete .part downloads, mixed content,
                // and future release installers all remain untouched.
                if(entries.Length!=1)continue;
                string file=entries[0];
                var match=InstallerName.Match(Path.GetFileName(file));
                if(!match.Success || !Version.TryParse(match.Groups[1].Value,out var v) || Normalize(v)>currentVersion)continue;
                RemoveFile(file,report,()=>IsPe(file));
                try {
                    if(SafePath(dir,true) && !Directory.EnumerateFileSystemEntries(dir).Any()) {
                        Directory.Delete(dir,false); report.DirectoriesRemoved++;
                    }
                } catch {}
            }
        } catch { /* Cleanup must never block app startup. */ }
        return report;
    }
}
