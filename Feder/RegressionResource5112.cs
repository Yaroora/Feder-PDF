#if TEST
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

partial class FederWindow {
    internal async Task<object> SaveResourceFixture5112(string fixture){
        if(current!=fixture||!string.Equals(Path.GetDirectoryName(Path.GetFullPath(fixture)),Path.GetFullPath(Environment.CurrentDirectory),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Resource test requires its generated working-directory fixture");
        if(new FileInfo(fixture).Length<=2*1024*1024)throw new Exception("Fixture is not a multi-chunk PDF");
        string hash=Hash(fixture);
        if(hash!=baseline||writing||saving!=0)throw new Exception("Fixture is not idle with expected baseline");
        // Real production save pipeline, unchanged original data, not a direct C# protocol injection.
        if(await Run("PDFViewerApplication.pdfDocument.annotationStorage.size")!="0")throw new Exception("Unexpected fixture annotations");
        int versionsBefore=Directory.Exists(Versions)?Directory.EnumerateFiles(Versions,"*.pdf").Count():0;
        var hold=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock=Stopwatch.StartNew();
        holdBeforeCommit=()=>hold.Task;
        long received=0;
        double receiveMs=0;
        var originalSize=new FileInfo(fixture).Length;
        var allocationStart=GC.GetTotalAllocatedBytes(true);
        try{
            await Run("window.federModified();void window.federSave()");
            while(writeOperation?.Phase!=WritePhase.Committing && clock.ElapsedMilliseconds<60000)await Task.Delay(10);
            if(writeOperation?.Phase!=WritePhase.Committing)throw new Exception("Large bridge save did not enter commit");
            receiveMs=clock.Elapsed.TotalMilliseconds;
            var op=writeOperation;
            received=new FileInfo(op.Staged).Length;
            if(received!=originalSize||Hash(op.Staged)!=hash)throw new Exception("Staged bridge bytes differ from fixture");
        }finally{holdBeforeCommit=null;hold.TrySetResult(true);}
        while(clock.ElapsedMilliseconds<90000){
            if(!writing&&saving==0&&await Run("!window.federBusy()&&!window.federDirty(false)")=="true")break;
            await Task.Delay(25);
        }
        if(writing||saving!=0||await Run("!window.federBusy()&&!window.federDirty(false)")!="true")throw new Exception("Large save did not complete");
        if(Hash(fixture)!=hash||baseline!=hash)throw new Exception("Large round-trip hash differs");
        if(Directory.EnumerateFiles(Versions,"*.pdf").Count()!=versionsBefore)throw new Exception("Unchanged large save produced a redundant version");
        return new {bytes=received, minimumChunks=(received+524287)/524288,receiveMs,totalMs=clock.Elapsed.TotalMilliseconds,
            hostAllocatedBytes=GC.GetTotalAllocatedBytes(true)-allocationStart,sha256=hash};
    }
}
partial class Desk {
    sealed record ResourceProcess(int pid,long startTicks,string kind,long privateBytes,long workingSetBytes,double cpuMs);
    sealed record ResourcePoint(double elapsedMs,ResourceProcess[] processes,int unavailable);
    static string ResourceHash(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
    static void MakeResourceFixture(string path,int payload){
        using var fs=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        void W(string s)=>fs.Write(Encoding.ASCII.GetBytes(s));
        var offsets=new long[7];
        void Obj(int i,string value){offsets[i]=fs.Position;W($"{i} 0 obj\n{value}\nendobj\n");}
        W("%PDF-1.4\n");
        Obj(1,"<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2,"<< /Type /Pages /Count 1 /Kids [3 0 R] >>");
        Obj(3,"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << >> /Contents 4 0 R >>");
        string content="0.2 0.5 0.8 rg\n40 40 532 712 re f\n";
        Obj(4,$"<< /Length {content.Length} >>\nstream\n{content}endstream");
        Obj(5,"<< /Producer (Feder synthetic resource benchmark) >>");
        offsets[6]=fs.Position;W($"6 0 obj\n<< /Length {payload} >>\nstream\n");
        // Unreferenced data stream: realistic multi-chunk transfer without decoding a huge image.
        var random=new Random(5112);var bytes=new byte[65536];
        while(payload>0){random.NextBytes(bytes);int n=Math.Min(payload,bytes.Length);fs.Write(bytes,0,n);payload-=n;}
        W("\nendstream\nendobj\n");
        long xref=fs.Position;
        W("xref\n0 7\n0000000000 65535 f \n");
        for(int i=1;i<offsets.Length;i++)W(offsets[i].ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        W($"trailer\n<< /Size 7 /Root 1 0 R /Info 5 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
    async Task TestResourceBudget5112(){
        // The harness must be launched from a new expressly disposable working directory.
        if(!File.Exists("resourcebudget.allow")||File.ReadAllText("resourcebudget.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
           tabs.Count!=1||active!.FilePath!=null)throw new Exception("Use fresh isolated blank TEST run with resourcebudget.allow marker");
        var env=active.Core.Environment;
        var expectedFolder=Path.GetFullPath(Path.Combine(Environment.CurrentDirectory,"test-state","TestProfile"));
        if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(env.UserDataFolder)),Path.TrimEndingDirectorySeparator(expectedFolder),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Refusing process sampling outside isolated TestProfile");
        int browser=(int)active.Core.BrowserProcessId;
        var clock=Stopwatch.StartNew();
        ResourcePoint Point(){
            var own=env.GetProcessInfos().ToArray();
            if(!own.Any(x=>x.ProcessId==browser))throw new Exception("Isolated browser missing from its environment process set");
            var pids=own.Select(x=>(pid:x.ProcessId,kind:x.Kind.ToString())).Append((pid:Environment.ProcessId,kind:"FederHost")).DistinctBy(x=>x.pid);
            var rows=new List<ResourceProcess>();int unavailable=0;
            foreach(var entry in pids){
                try{
                    using var p=Process.GetProcessById(entry.pid);
                    rows.Add(new(entry.pid,p.StartTime.ToUniversalTime().Ticks,entry.kind,p.PrivateMemorySize64,p.WorkingSet64,p.TotalProcessorTime.TotalMilliseconds));
                }catch(ArgumentException){unavailable++;}catch(InvalidOperationException){unavailable++;}catch(System.ComponentModel.Win32Exception){unavailable++;}
            }
            return new(clock.Elapsed.TotalMilliseconds,rows.ToArray(),unavailable);
        }
        void Report(string phase,ResourcePoint a,ResourcePoint b){
            var prior=a.processes.ToDictionary(x=>(x.pid,x.startTicks));
            var shared=b.processes.Where(x=>prior.ContainsKey((x.pid,x.startTicks))).ToArray();
            double elapsed=b.elapsedMs-a.elapsedMs;
            double cpu=shared.Sum(x=>Math.Max(0,x.cpuMs-prior[(x.pid,x.startTicks)].cpuMs));
            Log("RESOURCE "+JsonSerializer.Serialize(new{phase,elapsedMs=elapsed,matchedCpuMs=cpu,matchedCorePercent=100*cpu/Math.Max(1,elapsed),
                newProcesses=b.processes.Length-shared.Length,exitedProcesses=a.processes.Length-shared.Length,privateBytes=b.processes.Sum(x=>x.privateBytes),
                workingSetBytes=b.processes.Sum(x=>x.workingSetBytes),hostPrivateBytes=b.processes.Where(x=>x.kind=="FederHost").Sum(x=>x.privateBytes),
                start=a,end=b}));
        }
        async Task Idle(string phase){
            await Task.Delay(1500);
            var a=Point();await Task.Delay(5000);Report(phase,a,Point());
        }
        string Fixture(int i)=>Path.GetFullPath($"resource5112-{i:D2}.pdf");
        for(int i=0;i<10;i++)MakeResourceFixture(Fixture(i),i==0?8*1024*1024+137:0);
        string fixture=Fixture(0);
        string hash=ResourceHash(fixture);
        var openClock=Stopwatch.StartNew();
        Open(fixture);var large=active!;await Ready(large);
        Log("RESOURCE OPEN "+JsonSerializer.Serialize(new{phase="first-document-from-ready-blank",ms=openClock.Elapsed.TotalMilliseconds}));
        await Idle("one-tab");
        for(int i=1;i<10;i++){SelectTab(Add(Fixture(i)));await Ready(active!);}
        SelectTab(large);await Ready(large);
        if(tabs.Count!=10||tabs.Any(t=>!t.Started||t.RendererExited))throw new Exception("Expected ten started live tabs");
        await Idle("ten-tabs");
        for(int i=0;i<3;i++){
            var before=Point();var result=await large.SaveResourceFixture5112(fixture);
            Report($"save-{i+1}",before,Point());
            Log("RESOURCE SAVE "+JsonSerializer.Serialize(result));
        }
        Reload(large);await Ready(active!);
        if(ResourceHash(fixture)!=hash||await active!.Run("PDFViewerApplication.pdfDocument.numPages")!="1")
            throw new Exception("Large fixture failed reopen");
        Log("PASS RESOURCE: ten live documents, three byte-identical multi-chunk bridge saves and verified reopen");
        await Idle("ten-tabs-after-saves");
        // No process kill, GC forcing, program installation, update or user profile access.
        Log("RESOURCE COMPLETE");
    }
}
#endif
