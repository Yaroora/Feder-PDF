#if TEST
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
partial class Desk {
    sealed record SpareBudgetProcess(int pid,long start,string kind,long privateCommitBytes,long workingSetBytes,double cpuMs);
    sealed record SpareBudgetPoint(double atMs,SpareBudgetProcess[] processes,int unavailable,int tabs,bool sparePresent,long privateCommitBytes,long workingSetBytes,long managedHeapEstimate);
    async Task TestSpareBudget5112(){
        var cwd=Path.GetFullPath(Environment.CurrentDirectory);
        if(!Path.GetFileName(cwd).StartsWith("qa-spare-",StringComparison.OrdinalIgnoreCase)||
           !File.Exists("sparebudget.allow")||File.ReadAllText("sparebudget.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
           tabs.Count!=1||active?.FilePath!=null)throw new Exception("Fresh isolated synthetic spare-budget session required");
        var paths=new[]{"spare-a.pdf","spare-b.pdf","spare-c.pdf"}.Select(n=>Path.Combine(cwd,n)).ToArray();
        const string fixtureHash="482D84AC68FD1801EBEEE7CB96D7762808B2C957F0A4A1257711B9A70E9E2558";
        static string Hash(string p){using var f=File.OpenRead(p);return Convert.ToHexString(SHA256.HashData(f));}
        if(paths.Any(p=>!File.Exists(p)||Hash(p)!=fixtureHash))throw new Exception("Synthetic spare-budget fixture hash mismatch");
        var blank=active!;var env=blank.Core.Environment;var browser=blank.Core.BrowserProcessId;
        var expectedProfile=Path.GetFullPath(Path.Combine(cwd,"test-state","TestProfile"));
        if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(env.UserDataFolder)),Path.TrimEndingDirectorySeparator(expectedProfile),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Refusing process sampling outside isolated TestProfile");
        int pass=0;var clock=Stopwatch.StartNew();var points=new List<object>();
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL SPARE "+label);Log("PASS SPARE "+label);pass++;}
        async Task Wait(Func<Task<bool>> test,string label,int timeout=30000){
            var until=Environment.TickCount64+timeout;
            do{if(await test())return;await Task.Delay(40);}while(Environment.TickCount64<until);
            throw new Exception("FAIL SPARE timeout "+label);
        }
        SpareBudgetPoint Point(){
            var owned=env.GetProcessInfos().ToArray();
            if(!owned.Any(x=>x.ProcessId==browser))throw new Exception("Isolated browser missing from owned environment");
            var pids=owned.Select(x=>(pid:(int)x.ProcessId,kind:x.Kind.ToString())).Append((pid:Environment.ProcessId,kind:"FederHost")).DistinctBy(x=>x.pid);
            var rows=new List<SpareBudgetProcess>();int unavailable=0;
            foreach(var item in pids){
                try{using var p=Process.GetProcessById(item.pid);rows.Add(new(item.pid,p.StartTime.ToUniversalTime().Ticks,item.kind,p.PrivateMemorySize64,p.WorkingSet64,p.TotalProcessorTime.TotalMilliseconds));}
                catch(ArgumentException){unavailable++;}catch(InvalidOperationException){unavailable++;}catch(System.ComponentModel.Win32Exception){unavailable++;}
            }
            return new(clock.Elapsed.TotalMilliseconds,rows.ToArray(),unavailable,tabs.Count,spare!=null,rows.Sum(p=>p.privateCommitBytes),rows.Sum(p=>p.workingSetBytes),GC.GetTotalMemory(false));
        }
        SpareBudgetPoint Capture(string label){var point=Point();points.Add(new{label,point});Log("SPARE SAMPLE "+JsonSerializer.Serialize(new{label,point}));File.WriteAllText("spare-budget-results.json",JsonSerializer.Serialize(points,new JsonSerializerOptions{WriteIndented=true}));return point;}
        const ulong MiB=1024UL*1024;
        var os=SpareMemoryBudget.Read();Log("SPARE OS MEMORY "+JsonSerializer.Serialize(os));
        Need(os.HasValue&&os.Value.MemoryLoad<=100&&os.Value.AvailablePhysical>0,"actual Win32 memory status query valid");
        Need(SpareMemoryBudget.Decide(null)==SpareMemoryDecision.Warm&&SpareMemoryBudget.Decide(new(101,0))==SpareMemoryDecision.Warm,"invalid/failed telemetry retains prior warm behavior");
        Need(SpareMemoryBudget.Decide(new(85,1536*MiB))==SpareMemoryDecision.Warm&&SpareMemoryBudget.Decide(new(86,1536*MiB))==SpareMemoryDecision.Keep,"healthy threshold inclusive and middle hysteresis");
        Need(SpareMemoryBudget.Decide(new(91,1024*MiB))==SpareMemoryDecision.Keep&&SpareMemoryBudget.Decide(new(92,8*1024*MiB))==SpareMemoryDecision.Release&&SpareMemoryBudget.Decide(new(40,1024*MiB-1))==SpareMemoryDecision.Release,"high-load and low-available release boundaries");
        SpareMemorySnapshot? memory=null;spareMemoryOverride=()=>memory;
        try{
            Prepare();await Wait(()=>Task.FromResult(spare?.CanReleaseWarmSpare==true),"query failure warm spare initialized");
            var warm=spare!;await Ready(warm,false);
            Need(!warm.Visible&&!tabs.Contains(warm)&&warm.FilePath==null&&warm.CanReleaseWarmSpare&&active==blank,"failed telemetry retains exactly one clean hidden unattached spare");
            memory=new(89,1280*MiB);Prepare();Need(spare==warm&&!warm.IsDisposed,"middle hysteresis retains existing spare");
            await Task.Delay(500);var before=Capture("warm-before-pressure");
            memory=new(95,384*MiB);Prepare();Need(spare==null&&warm.IsDisposed&&active==blank&&!blank.IsDisposed&&tabs.Count==1,"pressure releases only ready unused spare");
            await Task.Delay(2000);Capture("pressure-after-2s");await Task.Delay(3000);var after=Capture("pressure-after-5s");
            Log("SPARE MEMORY DELTA "+JsonSerializer.Serialize(new{beforePrivateCommitBytes=before.privateCommitBytes,afterPrivateCommitBytes=after.privateCommitBytes,beforeWorkingSetBytes=before.workingSetBytes,afterWorkingSetBytes=after.workingSetBytes,exited=before.processes.Where(p=>!after.processes.Any(q=>q.pid==p.pid&&q.start==p.start)).Select(p=>new{p.pid,p.kind})}));
            memory=new(89,1280*MiB);for(int i=0;i<20;i++)Prepare();Need(spare==null,"middle hysteresis does not repeatedly create speculative spare");
            memory=new(50,8*1024*MiB);Prepare();var initializing=spare!;Need(initializing!=null&&!initializing.CanReleaseWarmSpare,"healthy policy starts one new spare");
            memory=new(96,256*MiB);Prepare();Need(spare==initializing&&!initializing.IsDisposed,"in-flight spare initialization not interrupted by memory pressure");
            await Wait(()=>Task.FromResult(spare==null&&initializing.IsDisposed),"ready callback rechecks pressure and safely releases now-ready spare");
            for(int i=0;i<20;i++)Prepare();Need(spare==null&&tabs.Count==1,"no speculative rewarm during sustained pressure");

            // Actual document opens/edits must work even with no speculative spare.
            Open(paths[0]);var a=active!;await Ready(a);
            Need(spare==null&&a.FilePath==paths[0]&&a.Visible&&tabs.Count==1,"real first PDF opens normally under pressure");
            await a.Run("localStorage.federAuto='off';window.dispatchEvent(new StorageEvent('storage',{key:'federAuto'}));document.getElementById('mouse').click();const spV=PDFViewerApplication.pdfViewer;spV.currentScaleValue='page-fit';spV.currentPageNumber=1;spV.scrollPageIntoView({pageNumber:1});spV.update()");
            await Wait(async()=>await a.Run("PDFViewerApplication.pdfViewer.currentPageNumber===1&&PDFViewerApplication.pdfViewer.getPageView(0).renderingState===3")=="true","first page raster");
            await a.Run("document.getElementById('textTool').click()");
            await Wait(async()=>await a.Run("PDFViewerApplication.pdfViewer.annotationEditorMode===3&&PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager.getLayer(0)?.federTextReady()")=="true","actual text tool ready");
            var xy=JsonSerializer.Deserialize<double[]>(await a.Run("(()=>{const r=PDFViewerApplication.pdfViewer.getPageView(0).div.getBoundingClientRect();return [r.left+r.width*.3,r.top+r.height*.4]})()"))!;
            for(int i=0;i<2;i++){
                foreach(var type in new[]{"mousePressed","mouseReleased"})await a.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=xy[0],y=xy[1],button="left",buttons=type=="mousePressed"?1:0,clickCount=1}));
                await Task.Delay(160);if(await a.Run("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')")=="true")break;
            }
            Need(await a.Run("document.activeElement.matches('.freeTextEditor .internal[contenteditable=true]')")=="true","actual text field focus under injected pressure");
            await a.Core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text="Spare budget keeps this edit"}));
            await Wait(async()=>await a.Run("document.activeElement.innerText==='Spare budget keeps this edit'")=="true","actual text contents");
            await a.Run("window.spProofDoc=PDFViewerApplication.pdfDocument;document.getElementById('mouse').click()");
            await Wait(async()=>a.Changed&&await a.Run("federDirty(false)")=="true","native and renderer dirty state established");
            Capture("dirty-document-pressure");var openWatch=Stopwatch.StartNew();Open(paths[1]);var b=active!;await Ready(b);
            Need(b!=a&&b.FilePath==paths[1]&&tabs.Contains(a)&&!a.IsDisposed&&!a.Visible&&spare==null,"second actual PDF opens under pressure without unloading edited hidden tab");
            Log("SPARE COLD OPEN MS "+openWatch.Elapsed.TotalMilliseconds);
            Capture("two-actual-documents-pressure");
            CloseOne(b);await Wait(()=>Task.FromResult(b.IsDisposed&&!checking&&active==a),"close clean active document under pressure");
            Need(!a.IsDisposed&&a.Visible&&spare==null&&tabs.Count==1&&await a.Run("PDFViewerApplication.pdfDocument===spProofDoc&&federDirty(false)&&[...PDFViewerApplication.pdfViewer._layerProperties.annotationEditorUIManager.getEditors(0)].some(e=>!e.deleted&&!e.isEmpty()&&(e.editorDiv?.innerText==='Spare budget keeps this edit'||e.serialize(true)?.value==='Spare budget keeps this edit'))")=="true","same hidden dirty document, actual edit retained on return");

            memory=null;Prepare();await Wait(()=>Task.FromResult(spare?.CanReleaseWarmSpare==true),"fallback after pressure creates warm spare");var focusSpare=spare!;
            // Change only injected telemetry while the actual TEST window is
            // minimized. Returning to Feder must evict an existing unused
            // spare without a tab click or touching the dirty document.
            int activations=0;void ObserveActivation(object? sender,EventArgs args)=>activations++;
            Activated+=ObserveActivation;
            try{
                memory=new(89,1280*MiB);WindowState=FormWindowState.Minimized;await Task.Delay(200);
                Need(WindowState==FormWindowState.Minimized&&spare==focusSpare,"actual minimized window retains existing spare in middle band");
                activations=0;memory=new(95,384*MiB);RestoreFromMinimized();Activate();
                await Wait(()=>Task.FromResult(activations>0&&spare==null&&focusSpare.IsDisposed),"actual window Activated releases existing spare under pressure");
                Need(WindowState!=FormWindowState.Minimized&&active==a&&!a.IsDisposed&&a.Changed&&await a.Run("PDFViewerApplication.pdfDocument===spProofDoc&&federDirty(false)")=="true","real window recovery keeps same dirty document");
                memory=new(50,8*1024*MiB);WindowState=FormWindowState.Minimized;await Task.Delay(200);activations=0;RestoreFromMinimized();Activate();
                await Wait(()=>Task.FromResult(activations>0),"actual healthy window activation received");await Task.Delay(250);
                Need(spare==null&&active==a&&!a.IsDisposed,"focus return alone never prewarms a new spare");
            }finally{Activated-=ObserveActivation;}
            Prepare();await Wait(()=>Task.FromResult(spare?.CanReleaseWarmSpare==true),"explicit healthy Prepare warms spare");var reusable=spare!;
            for(int i=0;i<8;i++)Prepare();Need(spare==reusable,"healthy repeated prepare keeps one spare");
            openWatch.Restart();Open(paths[2]);var c=active!;await Ready(c);
            Need(c==reusable&&c.FilePath==paths[2]&&tabs.Contains(c)&&!c.CanReleaseWarmSpare&&spare!=c,"real new tab reuses exact healthy spare, which is no longer releasable");
            Log("SPARE WARM OPEN MS "+openWatch.Elapsed.TotalMilliseconds);Capture("healthy-spare-reused");
            CloseOne(c);await Wait(()=>Task.FromResult(c.IsDisposed&&!checking&&active==a),"close reused clean document normally");
            await a.Run("document.getElementById('write').click()");await Wait(async()=>await a.Run("!federBusy()&&!federDirty(false)&&document.querySelector('#status').dataset.state==='saved'")=="true","actual retained edit saved to disposable source",60000);
            Need(Hash(paths[0])!=fixtureHash&&Hash(paths[1])==fixtureHash&&Hash(paths[2])==fixtureHash,"only authorized disposable edited source changed");
            CloseOne(a);await Wait(()=>Task.FromResult(a.IsDisposed&&!checking&&tabs.Count==1&&active?.FilePath==null),"saved edited tab closes normally");
            Open(paths[0]);var reopened=active!;await Ready(reopened);
            await reopened.Run("window.spSaved=null;void(async()=>spSaved=(await(await PDFViewerApplication.pdfDocument.getPage(1)).getAnnotations()).filter(x=>x.subtype==='FreeText').map(x=>x.contentsObj?.str))()");
            await Wait(async()=>await reopened.Run("spSaved?.includes('Spare budget keeps this edit')")=="true","retained edit present in actual native saved/reopened PDF");
            Need(await reopened.Run("window.errors.length===0&&!federDirty(false)")=="true","native reopened doc clean and error-free");
            Log("SPARE TOTAL "+pass+" pass 0 fail; synthetic memory-status values, actual WebView/process samples");
        }finally{spareMemoryOverride=null;}
    }
}
#endif
