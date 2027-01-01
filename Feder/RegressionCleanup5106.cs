#if TEST
internal static class RegressionCleanup5106 {
    public static void Run(string isolatedDirectory) {
        string local=Path.Combine(isolatedDirectory,Guid.NewGuid().ToString("N"),"Local");
        string root=Path.Combine(local,"FederPDF"),app=Path.Combine(local,"Programs","FederPDF");
        string current=Path.Combine(app,"Feder.exe"),asset=Path.Combine(root,Guid.NewGuid().ToString());
        Directory.CreateDirectory(app); Directory.CreateDirectory(Path.Combine(asset,"web"));
        File.WriteAllText(Path.Combine(asset,"web","viewer.html"),"fixture");
        string Write(string p,string value="fixture") { Directory.CreateDirectory(Path.GetDirectoryName(p)!);File.WriteAllText(p,value);return p; }
        var v=new Version(5,10,6,0);
        Write(current,v.ToString());
        string old=Write(current+".previous","5.10.5.0");
        string temp=Write(current+"~RFabcdef12.TMP","5.10.4.0");
        string future=Write(current+"~RFabcdef13.TMP","5.10.7.0");
        string locked=Write(current+"~RFabcdef14.TMP","5.10.5.0");
        string wrong=Write(current+"~RFabcdef15.TMP","not feder");
        string personal=Write(Path.Combine(root,"Feder2","Versionen","test.pdf"));
        string pathUnknown=Write(Path.Combine(app,"private.pdf"));
        string updates=Path.Combine(root,"Updates");
        string U(string name)=>Path.Combine(updates,Guid.NewGuid().ToString("N"),name);
        string Pe(string p) {Directory.CreateDirectory(Path.GetDirectoryName(p)!);var buffer=new byte[2048];buffer[0]=0x4d;buffer[1]=0x5a;buffer[0x3c]=0x80;buffer[0x80]=0x50;buffer[0x81]=0x45;File.WriteAllBytes(p,buffer);return p;}
        string installer=Pe(U("Feder_PDF_Setup_5.10.6.exe"));
        string oldInstaller=Pe(U("Feder_PDF_Setup_5.10.4.exe"));
        string newerInstaller=Pe(U("Feder_PDF_Setup_5.10.7.exe"));
        string incomplete=Write(U("Feder_PDF_Setup_5.10.5.exe.part"));
        string unknown=Write(U("Feder_PDF_Setup_5.10.5.exe"));
        string mixed=Pe(U("Feder_PDF_Setup_5.10.5.exe"));
        string mixedOther=Write(Path.Combine(Path.GetDirectoryName(mixed)!,"private.pdf"));
        string wrongDir=Pe(Path.Combine(updates,"not-a-guid","Feder_PDF_Setup_5.10.4.exe"));
        string oldCache=Write(Path.Combine(root,Guid.NewGuid().ToString(),"private.pdf"));
        Version? Reader(string p)=>Version.TryParse(File.ReadAllText(p),out var read)?read:null;
        using(var lockHandle=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            var bad=AppCleanup.CleanForTest(root,current,asset,new Version(5,10,9),Reader);
            if(bad.FilesRemoved!=0 || !File.Exists(old))throw new Exception("Wrong version must fail closed");
            var result=AppCleanup.CleanForTest(root,current,asset,v,Reader);
            if(result.FilesRemoved!=4 || result.DirectoriesRemoved!=2) throw new Exception($"Expected 4 files and 2 dirs, got {result.FilesRemoved}/{result.DirectoriesRemoved}");
            foreach(var path in new[]{old,temp,installer,oldInstaller})if(File.Exists(path))throw new Exception("Should remove: "+path);
            foreach(var path in new[]{current,future,locked,wrong,personal,pathUnknown,newerInstaller,incomplete,unknown,mixed,mixedOther,wrongDir,oldCache})if(!File.Exists(path))throw new Exception("Should retain: "+path);
        }
        var retry=AppCleanup.CleanForTest(root,current,asset,v,Reader);
        if(retry.FilesRemoved!=1 || File.Exists(locked))throw new Exception("Previously locked file should be removed only after release");
        var stable=AppCleanup.CleanForTest(root,current,asset,v,Reader);
        if(stable.FilesRemoved!=0)throw new Exception("Cleanup should be idempotent");
        Console.WriteLine("Feder cleanup synthetic checks passed: wrong version, known backups, locked, invalid metadata, current/future versions, complete installers, incomplete .part, non-PE, mixed/unowned directories, private/history/old cache files, retry and idempotence.");
    }
}
#endif
