#if TEST
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

partial class FederWindow {
    internal string? workloadCopyTarget;
    internal bool WorkloadCopyIdle=>saving==0&&!writing&&workloadCopyTarget==null;
    string RequireWorkloadCopyTarget(string target){
        string cwd=Path.GetFullPath(Environment.CurrentDirectory);
        if(!Path.GetFileName(cwd).StartsWith("qa-workload-",StringComparison.OrdinalIgnoreCase)||
           !File.Exists("workload.allow")||File.ReadAllText("workload.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
           !string.Equals(current,Path.Combine(cwd,"workload-long.pdf"),StringComparison.OrdinalIgnoreCase)||
           !string.Equals(Path.GetFullPath(target),Path.Combine(cwd,"workload-copy.pdf"),StringComparison.OrdinalIgnoreCase)||
           File.Exists(target)||Directory.Exists(target))
            throw new Exception("Refusing copy outside fresh synthetic workload fixture");
        return Path.GetFullPath(target);
    }
}
partial class Desk {
    sealed record WorkProc(int pid,long start,string kind,long privateCommitBytes,long workingSetBytes,double cpuMs);
    sealed record WorkPoint(double atMs,WorkProc[] processes,int unavailable,int tabs,int startedTabs,long managedAllocatedBytes,long managedHeapEstimate);
    async Task TestWorkload5112(){
        string cwd=Path.GetFullPath(Environment.CurrentDirectory);
        if(!Path.GetFileName(cwd).StartsWith("qa-workload-",StringComparison.OrdinalIgnoreCase)||
           !File.Exists("workload.allow")||File.ReadAllText("workload.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
           tabs.Count!=1||active!.FilePath!=null)throw new Exception("Requires fresh isolated synthetic workload directory");
        const string knownBaselineResizeObserver="ResizeObserver loop completed with undelivered notifications. 0";
        bool allowKnownBaselineSidebar=File.Exists("workload-baseline.allow");
        if(allowKnownBaselineSidebar&&(!Path.GetFileName(cwd).StartsWith("qa-workload-baseline-",StringComparison.OrdinalIgnoreCase)||File.ReadAllText("workload-baseline.allow").Trim()!="FEDER-SYNTHETIC-KNOWN-RESIZEOBSERVER"))throw new Exception("Invalid baseline-only diagnostic allowance");
        bool sidebarTraceOnly=File.Exists("workload-sidebar-trace-only.allow");
        if(sidebarTraceOnly&&File.ReadAllText("workload-sidebar-trace-only.allow").Trim()!="FEDER-SYNTHETIC-TRACE-ONLY")throw new Exception("Invalid focused diagnostic marker");
        string Fixture(string name)=>Path.Combine(cwd,name);
        var longPath=Fixture("workload-long.pdf");var densePath=Fixture("workload-dense.pdf");
        var small=Enumerable.Range(1,3).Select(i=>Fixture($"workload-small-{i}.pdf")).ToArray();
        var fixtures=new[]{longPath,densePath}.Concat(small).ToArray();
        if(fixtures.Any(p=>!File.Exists(p)))throw new Exception("Missing synthetic fixture");
        string copy=Fixture("workload-copy.pdf");
        if(File.Exists(copy)||Directory.Exists(copy))throw new Exception("Copy target must be absent");
        int expectedPages=int.Parse(File.ReadAllText("workload-pages.txt").Trim());
        if(expectedPages is not (100 or 300 or 1000))throw new Exception("Unexpected workload page count");
        static string HashFixture(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
        var hashes=fixtures.ToDictionary(p=>p,HashFixture,StringComparer.OrdinalIgnoreCase);
        string longHash=expectedPages switch{
            100=>"183B9FBA74724B16A44E54F146336BCBC3813F68E8A6C733CCEA8D320A4B3D5B",
            300=>"0EF743997200719FA6D6066ED6CFE78C1DD7F981D6A16EA6E95BBAD07D75253F",
            1000=>"C6E86E41DEECA49362168520FFD55A88D060B18EFBDBED6C83163818DC79EC6F",
            _=>throw new Exception("Invalid synthetic page count")
        };
        if(hashes[longPath]!=longHash||hashes[densePath]!="7B366002C1594A7A862BE5DE5F85930E90F7AE612CBF4155BE0A22E26822E407"||
           small.Any(path=>hashes[path]!="482D84AC68FD1801EBEEE7CB96D7762808B2C957F0A4A1257711B9A70E9E2558"))
            throw new Exception("Synthetic workload fixture hash mismatch; refusing to open");
        int pass=0;var sections=new List<object>();
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL WORKLOAD "+label);Log("PASS WORKLOAD "+label);pass++;}
        async Task Wait(Func<Task<bool>> test,string label,int timeout=30000){
            var until=Environment.TickCount64+timeout;
            do{if(await test())return;await Task.Delay(35);}while(Environment.TickCount64<until);
            throw new Exception("FAIL WORKLOAD timeout "+label);
        }
        var blank=active!;var env=blank.Core.Environment;var blankBrowser=blank.Core.BrowserProcessId;
        string expectedProfile=Path.GetFullPath(Path.Combine(cwd,"test-state","TestProfile"));
        void Profile(FederWindow t){
            if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(t.Core.Environment.UserDataFolder)),
                Path.TrimEndingDirectorySeparator(expectedProfile),StringComparison.OrdinalIgnoreCase)||t.Core.BrowserProcessId!=blankBrowser)
                throw new Exception("Unexpected WebView2 environment/profile");
        }
        Profile(blank);
        Log("WORKLOAD WEBVIEW "+env.BrowserVersionString+" browserPID="+blankBrowser+" pages="+expectedPages);
        var timer=Stopwatch.StartNew();
        WorkPoint Point(){
            var own=env.GetProcessInfos().ToArray();
            if(!own.Any(x=>x.ProcessId==blankBrowser))throw new Exception("Isolated browser missing from WebView environment");
            var pids=own.Select(x=>(pid:(int)x.ProcessId,kind:x.Kind.ToString())).Append((pid:Environment.ProcessId,kind:"FederHost")).DistinctBy(x=>x.pid);
            var rows=new List<WorkProc>();int unavailable=0;
            foreach(var item in pids){
                try{using var p=Process.GetProcessById(item.pid);rows.Add(new(item.pid,p.StartTime.ToUniversalTime().Ticks,item.kind,p.PrivateMemorySize64,p.WorkingSet64,p.TotalProcessorTime.TotalMilliseconds));}
                catch(ArgumentException){unavailable++;}catch(InvalidOperationException){unavailable++;}catch(System.ComponentModel.Win32Exception){unavailable++;}
            }
            return new(timer.Elapsed.TotalMilliseconds,rows.ToArray(),unavailable,tabs.Count,tabs.Count(t=>t.Started),GC.GetTotalAllocatedBytes(false),GC.GetTotalMemory(false));
        }
        void Report(string name,WorkPoint a,WorkPoint b,object? extra=null){
            var prior=a.processes.ToDictionary(x=>(x.pid,x.start));var matched=b.processes.Where(x=>prior.ContainsKey((x.pid,x.start))).ToArray();
            double cpu=matched.Sum(x=>Math.Max(0,x.cpuMs-prior[(x.pid,x.start)].cpuMs)),elapsed=b.atMs-a.atMs;
            var section=new {phase=name,elapsedMs=elapsed,matchedCpuMs=cpu,matchedCorePercent=100*cpu/Math.Max(1,elapsed),
                newProcesses=b.processes.Length-matched.Length,exitedProcesses=a.processes.Length-matched.Length,
                beforePrivateCommitBytes=a.processes.Sum(x=>x.privateCommitBytes),afterPrivateCommitBytes=b.processes.Sum(x=>x.privateCommitBytes),
                beforeWorkingSetBytes=a.processes.Sum(x=>x.workingSetBytes),afterWorkingSetBytes=b.processes.Sum(x=>x.workingSetBytes),
                hostPrivateCommitBytes=b.processes.Where(x=>x.kind=="FederHost").Sum(x=>x.privateCommitBytes),managedAllocatedDelta=b.managedAllocatedBytes-a.managedAllocatedBytes,
                managedHeapEstimate=b.managedHeapEstimate,start=a,end=b,extra};
            sections.Add(section);Log("WORKLOAD "+JsonSerializer.Serialize(section));
            File.WriteAllText("workload-results.json",JsonSerializer.Serialize(sections,new JsonSerializerOptions{WriteIndented=true}));
        }
        async Task Visible(FederWindow t,int pages){
            await Ready(t);Profile(t);
            await Wait(async()=>await t.Run("Boolean(PDFViewerApplication.pdfDocument?.numPages==="+pages+"&&document.visibilityState==='visible'&&PDFViewerApplication.pdfViewer._getVisiblePages().views.length&&PDFViewerApplication.pdfViewer._getVisiblePages().views.every(p=>p.view.renderingState===3))")=="true","visible raster "+pages);
        }
        async Task Proxies(FederWindow t){
            await t.Run("window.wwProxies=false;void PDFViewerApplication.pdfViewer.pagesPromise.then(()=>wwProxies=true)");
            await Wait(async()=>await t.Run("wwProxies===true")=="true","page proxies loaded",60000);
        }
        async Task Idle(string label,int ms){
            await Task.Delay(500);var a=Point();await Task.Delay(ms);Report(label,a,Point());
        }
        await Idle("blank-idle",2500);
        var start=Point();var sw=Stopwatch.StartNew();Open(longPath);var openDispatch=sw.Elapsed.TotalMilliseconds;var large=active!;
        await Visible(large,expectedPages);Report("large-open-visible",start,Point(),new{dispatchMs=openDispatch,visibleMs=sw.Elapsed.TotalMilliseconds});
        start=Point();await Proxies(large);Report("large-page-proxies",start,Point());
        Need(await large.Run("PDFViewerApplication.pdfDocument.annotationStorage.size===0&&!federDirty(false)")=="true","synthetic long PDF opened clean");
        await large.Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click()");
        await large.Core.CallDevToolsProtocolMethodAsync("Performance.enable","{}");
        async Task<Dictionary<string,double>> Metrics(){
            var txt=await large.Core.CallDevToolsProtocolMethodAsync("Performance.getMetrics","{}");
            return JsonDocument.Parse(txt).RootElement.GetProperty("metrics").EnumerateArray().Where(x=>new[]{"LayoutDuration","RecalcStyleDuration","ScriptDuration","TaskDuration","JSHeapUsedSize","LayoutCount","RecalcStyleCount","Nodes"}.Contains(x.GetProperty("name").GetString())).ToDictionary(x=>x.GetProperty("name").GetString()!,x=>x.GetProperty("value").GetDouble());
        }
        Need(await large.Run(File.ReadAllText("workload-profiler.js"))=="true","actual scroll instrumentation installed");
        int mid=expectedPages/2;
        await large.Run($"(()=>{{const v=PDFViewerApplication.pdfViewer;v.currentScale=1.25;v.currentPageNumber={mid};v.scrollPageIntoView({{pageNumber:{mid}}});v.update()}})()");
        await Visible(large,expectedPages);
        async Task Scroll(string target){
            var prepared=await large.Run("wwPrepare("+JsonSerializer.Serialize(target)+")");await Task.Delay(800);
            var before=Point();var perfBefore=await Metrics();var a=JsonDocument.Parse(await large.Run("wwBegin()")).RootElement;
            double x=a.GetProperty("x").GetDouble(),y=a.GetProperty("y").GetDouble();
            var watch=Stopwatch.StartNew();
            for(int i=0;i<32;i+=4){
                var batch=Enumerable.Range(0,4).Select(_=>large.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x,y,deltaX=0,deltaY=120,modifiers=0})));
                await Task.WhenAll(batch);await Task.Delay(16);
            }
            var inputMs=watch.Elapsed.TotalMilliseconds;
            var phase=JsonDocument.Parse(await large.Run("wwFinish(false)")).RootElement;
            await Wait(async()=>await large.Run(target=="sidebar"?"wwQuiet()":"wwQuiet()&&PDFViewerApplication.pdfViewer._getVisiblePages().views.every(p=>p.view.renderingState===3)")=="true","scroll settle "+target,12000);
            await Task.Delay(300);
            var final=JsonDocument.Parse(await large.Run("wwFinish()")).RootElement;var after=await Metrics();
            // Persist all diagnostics before strict checks: a failed baseline gate must
            // distinguish frame starvation, hidden WebView and actual renderer errors.
            if(target=="sidebar"){
                var trace=await large.Run("window.wwResizeTrace?.snapshot()??null");
                if(trace!="null"){File.WriteAllText("workload-resize-observer.json",trace);Log("WORKLOAD RESIZE TRACE "+trace);}
            }
            var diagnostic=new{target,prepared=JsonDocument.Parse(prepared).RootElement,initial=a,phase,final,inputMs,
                observedSettleMs=watch.Elapsed.TotalMilliseconds-inputMs,rendererBefore=perfBefore,rendererAfter=after,
                rendererDelta=after.ToDictionary(p=>p.Key,p=>p.Value-perfBefore.GetValueOrDefault(p.Key))};
            Log("WORKLOAD SCROLL DIAGNOSTIC "+JsonSerializer.Serialize(diagnostic));
            File.WriteAllText("workload-scroll-"+target+".json",JsonSerializer.Serialize(diagnostic,new JsonSerializerOptions{WriteIndented=true}));
            Need(final.GetProperty("deliveredWheels").GetInt32()>0&&final.GetProperty("trustedWheels").GetInt32()==final.GetProperty("deliveredWheels").GetInt32()&&Math.Abs(final.GetProperty("wheelSignedDelta").GetDouble()-3840)<.01&&Math.Abs(final.GetProperty("wheelAbsoluteDelta").GetDouble()-3840)<.01,"trusted actual wheel input "+target);
            Need(final.GetProperty("scrollDelta").GetDouble()>100&&final.GetProperty("scrollEvents").GetInt32()>0,"actual scroll movement "+target);
            Need(phase.GetProperty("frames").GetProperty("n").GetInt32()>1,"actual input phase supplied multiple rAF frames "+target);
            Need(final.GetProperty("final").GetProperty("visibility").GetString()=="visible","WebView remains visible "+target);
            var observedErrors=final.GetProperty("errors").EnumerateArray().Select(e=>e.GetString()).ToArray();
            int knownBaselineWarnings=0;
            if(allowKnownBaselineSidebar&&target=="sidebar"&&observedErrors.Length>0&&observedErrors.All(e=>e==knownBaselineResizeObserver)){
                knownBaselineWarnings=observedErrors.Length;
                Log("WORKLOAD KNOWN BASELINE SIDEBAR RESIZEOBSERVER "+knownBaselineWarnings+" exact warning(s), preserved in diagnostics");
                Need(true,"baseline sidebar has only the exact documented ResizeObserver warning");
            }else Need(observedErrors.Length==0,"zero renderer errors "+target);
            Report("scroll-"+target,before,Point(),new{prepared=JsonDocument.Parse(prepared).RootElement,inputMs,observedSettleMs=watch.Elapsed.TotalMilliseconds-inputMs,initial=a,phase,final,knownBaselineWarnings,rendererDelta=after.ToDictionary(p=>p.Key,p=>p.Value-perfBefore.GetValueOrDefault(p.Key))});
        }
        await Scroll("main");
        async Task Click(string id){
            var a=JsonDocument.Parse(await large.Run("(()=>{const r=document.getElementById("+JsonSerializer.Serialize(id)+").getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()")).RootElement;
            foreach(var type in new[]{"mousePressed","mouseReleased"})await large.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=a.GetProperty("x").GetDouble(),y=a.GetProperty("y").GetDouble(),button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
        }
        var traceStarted=await large.Run("window.wwResizeTrace?.start('thumbnail-open-scroll-close')??null");
        if(sidebarTraceOnly)Need(traceStarted=="true","early ResizeObserver callback trace active");
        start=Point();await Click("viewsManagerToggleButton");
        await Wait(async()=>await large.Run("document.getElementById('viewsManagerToggleButton').getAttribute('aria-expanded')==='true'&&!document.getElementById('thumbnailsView').classList.contains('hidden')&&document.getElementById('thumbnailsView').getClientRects().length>0")=="true","thumbnail sidebar opened");
        await Task.Delay(500);Report("thumbnail-open",start,Point());
        var openTrace=await large.Run("window.wwResizeTrace?.snapshot()??null");
        if(openTrace!="null")File.WriteAllText("workload-resize-observer-open.json",openTrace);
        await Scroll("sidebar");
        await Click("viewsManagerToggleButton");await Wait(async()=>await large.Run("document.getElementById('viewsManagerToggleButton').getAttribute('aria-expanded')==='false'")=="true","sidebar closed");
        if(traceStarted=="true"){
            await Task.Delay(300);var closeTrace=await large.Run("window.wwResizeTrace.snapshot(true)");
            File.WriteAllText("workload-resize-observer-close.json",closeTrace);Log("WORKLOAD RESIZE CLOSE TRACE "+closeTrace);
            var errorsAfterClose=JsonSerializer.Deserialize<string[]>(await large.Run("window.errors"))!;
            if(allowKnownBaselineSidebar&&errorsAfterClose.Length>0&&errorsAfterClose.All(e=>e==knownBaselineResizeObserver)){
                Log("WORKLOAD KNOWN BASELINE SIDEBAR CLOSE TOTAL "+errorsAfterClose.Length+" exact warning(s)");
                Need(true,"baseline sidebar open/scroll/close has only documented warning");
            }else Need(errorsAfterClose.Length==0,"zero renderer errors after sidebar close");
        }
        if(sidebarTraceOnly){
            Need(!File.Exists(copy)&&hashes.All(k=>HashFixture(k.Key)==k.Value)&&await large.Run("!federDirty(false)")=="true","focused diagnostic ends before any copy/edit or multi-tab workload");
            Log("WORKLOAD SIDEBAR TRACE TOTAL "+pass+" pass 0 fail; diagnostic only, not throughput proof");return;
        }
        await Idle("large-after-scroll",2500);
        Need(await large.Run("PDFViewerApplication.pdfDocument.annotationStorage.size===0&&!federDirty(false)")=="true","clean PDF after scrolling");
        start=Point();large.workloadCopyTarget=copy;
        await large.Run("void window.federSave(false,true)");
        await Wait(async()=>File.Exists(copy)&&large.WorkloadCopyIdle&&await large.Run("!federBusy()")=="true","native Save Copy download and final move",90000);
        string copyHash=HashFixture(copy);
        Need(copyHash==hashes[longPath]&&HashFixture(longPath)==hashes[longPath],"real Save Copy output and original exact bytes");
        Report("large-save-copy",start,Point(),new{bytes=new FileInfo(copy).Length,sha256=copyHash});
        var groupA=new TabGroup{Name="Synthetic long QA",ColorIndex=1};Assign(large,groupA);
        var groupB=new TabGroup{Name="Synthetic batch QA",ColorIndex=6};
        start=Point();sw.Restart();OpenBatch(new[]{densePath}.Concat(small),groupB);var batchMs=sw.Elapsed.TotalMilliseconds;
        var selected=active!;await Visible(selected,2);
        Need(tabs.Count==5&&selected.FilePath==small.Last()&&tabs.Count(t=>t.Started)==2&&tabs.Count(t=>t.Group==groupB)==4,"grouped batch keeps three intermediate documents lazy");
        Report("grouped-batch-lazy",start,Point(),new{dispatchMs=batchMs,selectedVisibleMs=sw.Elapsed.TotalMilliseconds});
        await Idle("grouped-lazy-idle",2500);
        var dense=tabs.Single(t=>t.FilePath==densePath);start=Point();SelectTab(dense);dense=active!;await Visible(dense,24);Report("dense-open-visible",start,Point());
        foreach(var path in small.Take(2)){var tab=tabs.Single(t=>t.FilePath==path);start=Point();SelectTab(tab);await Visible(active!,2);Report("lazy-first-visit-"+Path.GetFileNameWithoutExtension(path),start,Point());}
        Need(tabs.All(t=>t.Started&&!t.RendererExited),"every grouped document opened without renderer exit");
        await Idle("all-tabs-warm-idle",2500);
        start=Point();sw.Restart();strip.Toggle(groupA);var foldMs=sw.Elapsed.TotalMilliseconds;await Task.Delay(250);
        sw.Restart();strip.Toggle(groupA);var unfoldMs=sw.Elapsed.TotalMilliseconds;await Task.Delay(250);
        // Both headers must be visible even on a small runner desktop: perform
        // actual reorder while folded, then restore the same expanded state.
        strip.Toggle(groupA);strip.Toggle(groupB);await Task.Delay(250);strip.Reveal();
        sw.Restart();strip.TestMove(groupB,groupA);var moveMs=sw.Elapsed.TotalMilliseconds;await Task.Delay(250);
        strip.Toggle(groupA);strip.Toggle(groupB);await Task.Delay(250);strip.Reveal();
        Need(!groupA.Collapsed&&tabs[0].Group==groupB&&tabs.Last().Group==groupA&&tabs.Take(4).All(t=>t.Group==groupB),"group toggle/reorder preserves membership");
        Report("group-toggle-move",start,Point(),new{foldSyncMs=foldMs,unfoldSyncMs=unfoldMs,moveSyncMs=moveMs});
        var switches=new List<double>();start=Point();
        foreach(var tab in new[]{large,dense,selected,large,dense,selected}){
            sw.Restart();SelectTab(tab);await Visible(tab,tab==large?expectedPages:tab==dense?24:2);switches.Add(sw.Elapsed.TotalMilliseconds);
        }
        Report("warm-tab-switches",start,Point(),new{visibleMs=switches});
        // Open the actual saved copy as a separate document after the measured warm-switch phase.
        start=Point();Open(copy);var copied=active!;await Visible(copied,expectedPages);
        Need(await copied.Run("!federDirty(false)&&window.errors.length===0")=="true","saved copy reopens without edits or runtime errors");
        Report("large-copy-reopen",start,Point());
        start=Point();
        // Close the actual documents with normal close semantics, including grouped placeholders.
        foreach(var tab in tabs.Where(t=>t.FilePath!=null).ToArray()){
            CloseOne(tab);await Wait(()=>Task.FromResult(tab.IsDisposed&&!tabs.Contains(tab)&&!checking),"close clean disposable tab "+Path.GetFileName(tab.FilePath));
        }
        Need(tabs.All(t=>t.FilePath==null)&&!checking,"all disposable documents actually closed");
        Report("close-all-documents",start,Point());
        await Idle("post-close-idle",5000);
        // Group placeholders are a real retained feature. Measure them separately,
        // then return via normal host operations to the comparable one-blank state.
        foreach(var group in tabs.Select(t=>t.Group).Where(g=>g!=null).Distinct().ToArray())Split(group!);
        foreach(var extra in tabs.Where(t=>t!=active).ToArray()){
            CloseOne(extra);await Wait(()=>Task.FromResult(extra.IsDisposed&&!checking),"close surplus blank tab");
        }
        Need(tabs.Count==1&&active!.FilePath==null,"normal group split/close returns to one blank tab");
        await Ready(active!,false);Profile(active!);await Idle("post-close-one-blank-idle",5000);
        Need(hashes.All(k=>HashFixture(k.Key)==k.Value)&&HashFixture(copy)==copyHash,"all synthetic source files and saved copy retained byte-identical");
        Log("WORKLOAD TOTAL "+pass+" pass 0 fail");
    }
}
#endif
