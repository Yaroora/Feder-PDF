#if TEST
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
partial class Desk {
    async Task TestReactivation5112(){
        var observe=File.ReadAllText("step32").Trim()=="reactivateobserve5112";
        var cwd=Path.GetFullPath(Environment.CurrentDirectory);
        if(!Path.GetFileName(cwd).StartsWith("qa-reactivate-",StringComparison.OrdinalIgnoreCase)||
           !File.Exists("reactivate.allow")||File.ReadAllText("reactivate.allow").Trim()!="FEDER-SYNTHETIC-ONLY"||
           tabs.Count!=1||active?.FilePath!=null)throw new Exception("Fresh isolated synthetic reactivation session required");
        var path=Path.Combine(cwd,"two-blank-pages.pdf");
        string Hash(){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
        const string fixtureHash="482D84AC68FD1801EBEEE7CB96D7762808B2C957F0A4A1257711B9A70E9E2558";
        if(!File.Exists(path)||Hash()!=fixtureHash)throw new Exception("Synthetic reactivation fixture mismatch");
        int pass=0;
        void Need(bool condition,string label){if(!condition)throw new Exception("FAIL REACTIVATE "+label);Log("PASS REACTIVATE "+label);pass++;}
        async Task Wait(Func<Task<bool>> condition,string label,int timeout=15000){
            var until=Environment.TickCount64+timeout;
            do{if(await condition())return;await Task.Delay(35);}while(Environment.TickCount64<until);
            throw new Exception("FAIL REACTIVATE timeout "+label);
        }
        Open(path);var doc=active!;await Ready(doc);
        Need(doc.Visible&&WindowState!=FormWindowState.Minimized&&await doc.Run("document.visibilityState==='visible'&&PDFViewerApplication.pagesCount===2")=="true","real visible two-page WebView document");
        await doc.Run("(()=>{const v=PDFViewerApplication.pdfViewer;v.currentScaleValue='1.25';v.currentPageNumber=2;document.querySelector('#pen').click();return true})()");
        await Wait(async()=>await doc.Run("PDFViewerApplication.pdfViewer.annotationEditorMode===15&&PDFViewerApplication.pdfViewer.currentPageNumber===2&&document.querySelector('.page[data-page-number=\"2\"] canvas')!==null")=="true","pen mode and second page raster");
        SelectTab(doc);await Task.Delay(400); // settle any initial activation/recovery
        Need(await doc.Run("(()=>{const app=PDFViewerApplication,v=app.pdfViewer;window.rsDoc=app.pdfDocument;window.rs={activate:0,updates:0};const update=v.update;v.update=function(...args){rs.updates++;return update.apply(this,args)};chrome.webview.addEventListener('message',({data})=>{if(data?.action==='activate')rs.activate++});document.body.tabIndex=-1;document.body.focus();return true})()")=="true","observe actual host activation traffic and viewer update calls");
        async Task<int[]> Counts()=>JsonSerializer.Deserialize<int[]>(await doc.Run("[rs.activate,rs.updates]"))!;
        async Task<bool> SameState(bool pen)=>await doc.Run("PDFViewerApplication.pdfDocument===rsDoc&&PDFViewerApplication.pdfViewer.currentPageNumber===2&&PDFViewerApplication.pdfViewer.currentScale===1.25&&document.querySelector('.page[data-page-number=\"2\"] canvas')!==null"+(pen?"&&PDFViewerApplication.pdfViewer.annotationEditorMode===15":""))=="true";
        void ClickTab(){
            var r=strip.TestTabBox(doc);int x=r.Left+r.Width/3,y=r.Top+r.Height/2;
            var pos=(IntPtr)((y<<16)|(x&0xffff));
            // Actual WinForms window messages, scoped solely to the TEST strip HWND.
            // No cursor movement or global keystroke injection.
            SendMessage(strip.Handle,0x201,(IntPtr)1,pos);
            SendMessage(strip.Handle,0x202,IntPtr.Zero,pos);
        }
        var measurements=new List<object>();
        var before=await Counts();var sw=Stopwatch.StartNew();
        const int clicks=20;
        for(int i=0;i<clicks;i++)ClickTab();
        await Task.Delay(300);var after=await Counts();
        measurements.Add(new{caseName="current-tab-win32-mouse",requests=clicks,activate=after[0]-before[0],viewerUpdates=after[1]-before[1],elapsedMs=sw.Elapsed.TotalMilliseconds});
        Need(active==doc&&tabs.Count==1&&await SameState(true),"twenty native same-tab clicks preserve active document, page zoom and pen mode");
        Need(after[0]-before[0]==(observe?clicks:0),"twenty current-tab native clicks "+(observe?"baseline activations observed":"no redundant renderer activations"));
        int delivered=0;
        void Observe(object? sender,CoreWebView2WebMessageReceivedEventArgs e){try{if(e.TryGetWebMessageAsString()=="tab:next")delivered++;}catch(ArgumentException){}}
        doc.Core.WebMessageReceived+=Observe;
        before=await Counts();sw.Restart();
        const int keys=10;
        for(int i=0;i<keys;i++){
            foreach(var type in new[]{"rawKeyDown","keyUp"})await doc.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key="Tab",code="Tab",windowsVirtualKeyCode=9,modifiers=2}));
        }
        await Wait(()=>Task.FromResult(delivered==keys),"actual Ctrl+Tab renderer messages delivered");await Task.Delay(300);after=await Counts();doc.Core.WebMessageReceived-=Observe;
        measurements.Add(new{caseName="one-tab-trusted-ctrl-tab",requests=keys,delivered,activate=after[0]-before[0],viewerUpdates=after[1]-before[1],elapsedMs=sw.Elapsed.TotalMilliseconds});
        Need(active==doc&&tabs.Count==1&&await SameState(true),"actual one-tab Ctrl+Tab preserves document, page zoom and pen mode");
        Need(after[0]-before[0]==(observe?keys:0),"ten Ctrl+Tab bridge messages "+(observe?"baseline activations observed":"avoid redundant renderer activation"));
        // Cover the native host shortcut path as well as the real WebView keyboard route.
        before=after;var keyMessage=Message.Create(Handle,0x100,(IntPtr)9,IntPtr.Zero);
        Need(ProcessCmdKey(ref keyMessage,Keys.Control|Keys.Tab),"native host Ctrl+Tab command recognized");
        await Task.Delay(300);after=await Counts();
        Need(after[0]-before[0]==(observe?1:0)&&active==doc,"native host shortcut reselect policy equivalent");
        before=after;AddBlank();var other=active!;await Ready(other,false);
        Need(other!=doc&&!doc.Visible&&other.Visible&&tabs.Count==2,"actual hidden-tab transition");
        SelectTab(doc);await Wait(async()=>await doc.Run("document.visibilityState==='visible'&&rs.activate>"+before[0])=="true","actual reactivation received after tab switch");await Task.Delay(250);after=await Counts();
        measurements.Add(new{caseName="hide-show-tab",requests=1,activate=after[0]-before[0],viewerUpdates=after[1]-before[1]});
        Need(after[0]-before[0]==1&&active==doc&&doc.Visible&&!other.Visible&&await SameState(false),"real tab switch refreshes renderer exactly once and preserves document state");
        before=after;WindowState=FormWindowState.Minimized;await Task.Delay(200);Need(WindowState==FormWindowState.Minimized,"real TEST window minimized");
        RestoreFromMinimized();await Task.Delay(250);Need(WindowState!=FormWindowState.Minimized&&doc.Visible,"real TEST window restored");
        ClickTab();await Wait(async()=>await doc.Run("document.visibilityState==='visible'&&rs.activate>"+before[0])=="true","renderer refreshed after window recovery");await Task.Delay(250);after=await Counts();
        measurements.Add(new{caseName="restore-window-reselect",requests=1,activate=after[0]-before[0],viewerUpdates=after[1]-before[1]});
        Need(after[0]-before[0]==1&&await SameState(false),"first explicit selection after minimize refreshes exactly once");
        before=after;ClickTab();await Task.Delay(250);after=await Counts();
        Need(after[0]-before[0]==(observe?1:0)&&await SameState(false),"ordinary same-tab click restores optimized policy after recovery");
        Need(!doc.IsDisposed&&!other.IsDisposed&&tabs.Count==2&&active==doc&&Hash()==fixtureHash&&await doc.Run("window.errors.length===0")=="true","both tabs, source bytes and WebView state intact");
        var result=new{observe,measurements,pass,fail=0};
        File.WriteAllText("reactivate-results.json",JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
        Log("REACTIVATE RESULTS "+JsonSerializer.Serialize(result));Log("REACTIVATE TOTAL "+pass+" pass 0 fail");
    }
}
#endif
