partial class FederWindow {
    const int HistoryPageSize=64;
    sealed record HistoryItem(string id,long size);
    sealed record HistoryNames(string Path,long FileGeneration,string? Baseline,string[] Names);
    sealed record HistoryScan(string Path,long FileGeneration,string? Baseline,Task<string[]> Work);
    HistoryNames? historyNames;
    HistoryScan? historyScan;
    long historyQuery;
#if TEST
    int historyNameScans,historyMetadataReads;
#endif
    void ClearHistorySnapshot(){historyNames=null;historyQuery++;}
    static bool SameHistoryOwner(string a,string b,long ag,long bg,string? ah,string? bh)=>
        ag==bg&&ah==bh&&string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    async Task<string[]> GetHistoryNamesAsync(string path,long generation,string? hash){
        // Only filenames are retained while a history panel is open. A fresh
        // first page always re-enumerates, sharing at most the active scan.
        var scan=historyScan;
        if(scan==null||!SameHistoryOwner(path,scan.Path,generation,scan.FileGeneration,hash,scan.Baseline)){
            var folder=VersionsFor(path);
#if TEST
            historyNameScans++;
#endif
            scan=new HistoryScan(path,generation,hash,Task.Run(()=>ScanHistoryNames(folder)));
            historyScan=scan;
        }
        try{return await scan.Work;}
        finally{if(ReferenceEquals(historyScan,scan))historyScan=null;}
    }
    static string[] ScanHistoryNames(string folder){
        if(!Directory.Exists(folder))return [];
        if(!AppCleanup.SafePath(folder,true))throw new IOException(FederLocale.T("Version ist nicht mehr verfügbar."));
        var options=new EnumerationOptions{AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        return new DirectoryInfo(folder).EnumerateFiles("*.pdf",options).Select(f=>f.Name).OrderDescending().ToArray();
    }
    HistoryItem[] ReadHistoryRows(string folder,string[] names,int? page){
        var rows=new List<HistoryItem>();
        var selected=page.HasValue?names.Skip(page.Value*HistoryPageSize).Take(HistoryPageSize):names.AsEnumerable();
        foreach(var name in selected){
            var file=Path.Combine(folder,name);
            // A version can disappear between name enumeration and its page.
            // Keep other rows reachable, and never follow redirected files.
#if TEST
            Interlocked.Increment(ref historyMetadataReads);
#endif
            if(!AppCleanup.SafePath(file,false))continue;
            try{rows.Add(new HistoryItem(name,new FileInfo(file).Length));}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return rows.ToArray();
    }
    async Task HandleHistoryRequest(string req){
        string? request=null;int? page=null;
        if(req!="history"){
            var args=req[8..].Split(':');
            if(args.Length is <1 or >2||args[0].Length>20||!long.TryParse(args[0],out long id)||id<1)return;
            request=args[0];
            if(args.Length==2){
                if(!int.TryParse(args[1],out int index)||index<0||index>int.MaxValue/HistoryPageSize-1)return;
                page=index;
            }
        }
        var path=current;
        if(path==null){if(request!=null)Reply(new{action="history",request,page=page??0,more=false,list=Array.Empty<HistoryItem>()});return;}
        long generation=fileLoadGeneration,query=++historyQuery;
        var hash=baseline;var folder=VersionsFor(path);
        bool Owns()=>!IsDisposed&&!rendererExited&&generation==fileLoadGeneration&&string.Equals(current,path,StringComparison.OrdinalIgnoreCase);
        try{
            var cached=historyNames;
            var names=page is >0&&cached!=null&&SameHistoryOwner(path,cached.Path,generation,cached.FileGeneration,hash,cached.Baseline)
                ?cached.Names:await GetHistoryNamesAsync(path,generation,hash);
            if(!Owns())return;
            var list=await Task.Run(()=>ReadHistoryRows(folder,names,page));
#if TEST
            accessHistoryReceived++;var historyHold=accessHistoryHold;if(historyHold!=null)await historyHold.Task;
#endif
            if(!Owns())return;
            // Older requests keep their own tagged reply for compatibility;
            // only the newest request can retain a pagination snapshot.
            if(page.HasValue&&query==historyQuery&&hash==baseline)historyNames=new HistoryNames(path,generation,hash,names);
            Reply(new{action="history",request,page=page??0,more=page.HasValue&&(page.Value+1L)*HistoryPageSize<names.Length,list});
#if TEST
            accessHistorySent++;
#endif
        }catch(Exception ex){
            if(Owns())Reply(new{action="history-error",request,message=ex.Message});
        }
    }
}
