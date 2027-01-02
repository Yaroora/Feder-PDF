using System.Text.Json;
using System.Globalization;
partial class FederWindow{
    async Task Pick(string path){
        var c=view.CoreWebView2;
        if(!File.Exists(path))throw new FileNotFoundException(FederLocale.T("Datei verschoben oder nicht mehr verfügbar."));
        using var doc=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
        int nodeId=doc.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
        using var el=JsonDocument.Parse(await c.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId,selector="#fileInput"})));
        nodeId=el.RootElement.GetProperty("nodeId").GetInt32();
        await c.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId,files=new[]{path}}));
    }
    string Limits=>Path.Combine(root,Profile,"limits.json");
    int[] GetLimits(){
        if(!File.Exists(Limits))return [15,256];
        // An atomic replacement may run while a background prune reads.
        // This handle continues reading the complete previous file.
        using var input=new FileStream(Limits,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        return JsonSerializer.Deserialize<int[]>(input)??throw new IOException(FederLocale.T("Version ist nicht mehr verfügbar."));
    }
    void SaveLimits(int[] values){
        var path=Limits;
        var temp=Path.Combine(Path.GetDirectoryName(path)!,"limits-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(output,values);output.Flush(true);
            }
#if TEST
            beforeLimitsReplace?.Invoke();
#endif
            // Windows Move(overwrite:true) rejects a destination held by
            // a read/delete-sharing reader. ReplaceFile supports the existing
            // target lease; first creation is non-overwriting to avoid a gap.
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{try{File.Delete(temp);}catch{}}
    }
    Task<long>? usageScan;
    static Task<long>? sharedUsageScan;
    static string? sharedUsageFolder;
    int usageRequest;
#if TEST
    Func<string,Task<long>>? usageScanner;
    static Func<string,Task<long>>? sharedUsageScanner;
    Action? beforeLimitsReplace;
#endif
    static Task<long> ScanUsage(string folder)=>Task.Run(()=>{
        if(!Directory.Exists(folder))return 0L;
        if(!AppCleanup.SafePath(folder,true))throw new IOException(FederLocale.T("Version ist nicht mehr verfügbar."));
        // No recursion into junctions/symlinks in the local version store.
        // Preserve ordinary hidden/system PDFs in the total, as before.
        var options=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        return new DirectoryInfo(folder).EnumerateFiles("*.pdf",options).Sum(f=>f.Length);
    });
    Task<long> StartUsageScan(string folder){
#if TEST
        if(usageScanner!=null)return usageScanner(folder); // isolated per-view test override
#endif
        // All live tabs in this profile query the same version directory.
        // Only the outstanding task is shared; a completed result never
        // becomes a stale cache for a later settings request.
        if(sharedUsageScan is {IsCompleted:false} pending&&string.Equals(sharedUsageFolder,folder,StringComparison.OrdinalIgnoreCase))return pending;
        sharedUsageFolder=folder;
        return sharedUsageScan=
#if TEST
            sharedUsageScanner?.Invoke(folder)??
#endif
            ScanUsage(folder);
    }
    async Task Usage(){
        var request=++usageRequest;
        var folder=Path.Combine(root,"Versionen");
        // Each tab keeps its own latest request and limits response. A closed
        // tab never cancels a shared scan that another live tab still needs.
        var scan=usageScan;
        if(scan==null||scan.IsCompleted){scan=StartUsageScan(folder);usageScan=scan;}
        try{
            var bytes=await scan;
            if(request==usageRequest&&!IsDisposed&&!rendererExited)
                Reply(new{action="usage",bytes,limits=GetLimits()});
        }catch when(request!=usageRequest||IsDisposed||rendererExited){
            // Only the newest live waiter owns the error notice, just as it
            // owns the successful result. A shared task may fail only once.
        }finally{
            if(ReferenceEquals(usageScan,scan))usageScan=null;
            if(ReferenceEquals(sharedUsageScan,scan)){sharedUsageScan=null;sharedUsageFolder=null;}
        }
    }
    static bool IsGeneratedVersionName(string name)=>name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)&&
        DateTime.TryParseExact(Path.GetFileNameWithoutExtension(name),"yyyy-MM-dd HH-mm-ss-fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
    void TrimVersions(string versions,string? protectedBackup=null){
        var limits=GetLimits();
        // A corrupt preference, unknown PDF or redirected directory must not
        // expand automatic deletion beyond recognized app-created versions.
        if(limits is not {Length:2}||limits[0] is <1 or >30||limits[1] is <16 or >4096)return;
        versions=Path.GetFullPath(versions);
        var key=Path.GetFileName(versions);
        if(!string.Equals(Path.GetDirectoryName(versions),Path.GetFullPath(Path.Combine(root,"Versionen")),StringComparison.OrdinalIgnoreCase)||
            key.Length!=64||!key.All(Uri.IsHexDigit)||!AppCleanup.SafePath(versions,true))return;
        long sum=0;int n=0;
        // Wall-clock rollback can make the freshly verified preimage sort
        // older than previous names. It is the actual latest backup and must
        // count first under the unchanged retention limits.
        foreach(var file in new DirectoryInfo(versions).GetFiles("*.pdf").OrderByDescending(f=>string.Equals(f.FullName,protectedBackup,StringComparison.OrdinalIgnoreCase)).ThenByDescending(f=>f.Name)){
            if(!IsGeneratedVersionName(file.Name)||!AppCleanup.SafePath(file.FullName,false))continue;
            sum+=file.Length;n++;
            if(n>1&&(n>limits[0]||sum>limits[1]*1048576L)){
                try {
                    if(!AppCleanup.SafePath(file.FullName,false))continue;
                    if(file.IsReadOnly)file.IsReadOnly=false;
                    if(AppCleanup.SafePath(file.FullName,false))file.Delete();
                } catch { }
            }
        }
    }
}
