#if TEST
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;
partial class FederWindow{
 internal CoreWebView2 Core=>view.CoreWebView2;
}
partial class Desk{
 static void Log(object? x)=>File.AppendAllText("qa32.log",x+"\n");
 static async Task Ready(FederWindow t,bool pdf=true){
  var clock=Stopwatch.StartNew();
  // A newly provisioned Windows runner may cold-start WebView2 slowly.
  // Wait for real readiness rather than calling ExecuteScript on an uninitialized control.
  await Task.Delay(70);while(clock.ElapsedMilliseconds<30000){
    if(t.IsDisposed||t.RendererExited)throw new Exception("TEST viewer disposed or renderer exited before readiness");
    if(t.Core!=null&&t.Core.Source.StartsWith("https")&&await t.Run(pdf?"!!(window.federTabState && PDFViewerApplication.pagesCount && document.querySelector('.page canvas') && document.querySelector('.annotationEditorLayer'))":"!!window.federTabState")=="true"){
        Log("ready "+Path.GetFileName(t.FilePath)+" "+clock.ElapsedMilliseconds);return;
    }
    await Task.Delay(25);
  }
  var diagnostic=t.Core==null?"CoreWebView2 uninitialized; startupFailed="+t.StartupFailed:await t.Run("[document.title,window.errors,document.body.innerText.slice(0,180)]");
  throw new Exception("TEST viewer readiness timeout "+t.Core?.Source+" "+diagnostic);
 }
 async Task Snap(string name){
   using var f=File.Create(name+".png");await active!.Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
 }
 void Bar(string name){
   using var b=new Bitmap(strip.Width,strip.Height);strip.DrawToBitmap(b,strip.ClientRectangle);b.Save(name+".png");
 }
 async Task Script(string file){
   foreach(var line in File.ReadAllLines(file)){
    if(string.IsNullOrWhiteSpace(line))continue;
    var c=active!.Core;
    if(line.StartsWith("wait "))await Task.Delay(int.Parse(line[5..]));
    else if(line=="dragwidth"){
      var q=await c.ExecuteScriptAsync("(()=>{let r=document.querySelector('.federTextWidth').getBoundingClientRect();return [r.x+r.width/2,r.y+r.height/2]})()");
      var pos=JsonSerializer.Deserialize<double[]>(q)!;
      foreach(var type in new[]{"mousePressed","mouseMoved","mouseReleased"}){
        var x=type=="mousePressed"?pos[0]:pos[0]-Math.Min(390,pos[0]/2);
        await c.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x,y=pos[1],button=type=="mouseMoved"?"none":"left",buttons=type=="mouseReleased"?0:1,clickCount=type=="mouseMoved"?0:1}));
      }
    }
    else if(line.StartsWith("screen "))await Snap(line[7..]);
        else if(line.StartsWith("point ")){
 var q=line.Split(' ');
 await c.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=q[1],pointerType=q.Length>7?q[7]:"mouse",x=int.Parse(q[2]),y=int.Parse(q[3]),button=q[4],buttons=q[1]=="mouseReleased"?0:q[4]=="right"?2:q[4]=="none"?0:1,modifiers=q.Length>5?int.Parse(q[5]):0,clickCount=q.Length>6?int.Parse(q[6]):1}));
}else if(line.StartsWith("key ")){
 var q=line.Split(' ');
 foreach(var type in new[]{"rawKeyDown","keyUp"})await c.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key=q[1],code=q[1].Length>1?q[1]:"Key"+q[1].ToUpper(),windowsVirtualKeyCode=int.Parse(q[2]),modifiers=q.Length>3?int.Parse(q[3]):0}));
}else if(line=="pinch"||line=="unpinch"){
      await c.CallDevToolsProtocolMethodAsync("Input.synthesizePinchGesture",JsonSerializer.Serialize(new{x=605,y=385,scaleFactor=(line=="pinch"?1.4:0.72),gestureSourceType="mouse"}));
    }else if(line.StartsWith("wheel ")){
      var q=line.Split(' ');
      await c.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x=600,y=460,deltaX=0,deltaY=int.Parse(q[1]),modifiers=q.Length>2?2:0}));
    }else if(line.StartsWith("touch ")){
      var q=line.Split(' ');
      var touchPoints=Enumerable.Range(0,(q.Length-2)/3).Select(i=>new{id=i+1,x=int.Parse(q[2+i*3]),y=int.Parse(q[3+i*3]),radiusX=int.Parse(q[4+i*3]),radiusY=int.Parse(q[4+i*3])}).ToArray();
      await c.CallDevToolsProtocolMethodAsync("Input.dispatchTouchEvent",JsonSerializer.Serialize(new{type=q[1],touchPoints}));
    }else if(line.StartsWith("pen ")){
      var q=line.Split(' ');
      await c.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=q[1],pointerType="pen",x=int.Parse(q[2]),y=int.Parse(q[3]),button=q.Length>4?"none":"left",buttons=q.Length>4||q[1]=="mouseReleased"?0:1,force=q.Length>4||q[1]=="mouseReleased"?0:0.6,clickCount=1}));
    }
else if(line=="ctrlS"){foreach(var type in new[]{"rawKeyDown","keyUp"})await c.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",JsonSerializer.Serialize(new{type,key="s",code="KeyS",windowsVirtualKeyCode=83,modifiers=2}));}else if(line.StartsWith("type "))await c.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text=line[5..]}));else if(line.StartsWith("mouse ")){
      var q=line.Split(' ');
      var target=await c.ExecuteScriptAsync($"(()=>{{let r=document.querySelector('{q[2]}').getBoundingClientRect();if(!r.width)return window.lastXY;return window.lastXY=[r.left+{q[3]},r.top+r.height/2]}})()");
      var xy=JsonSerializer.Deserialize<double[]>(target)!;
      await c.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type=q[1],x=xy[0],y=xy[1],button=q.Length>5?q[5]:"left",buttons=q[1]=="mouseReleased"||q.Length>5&&q[5]=="none"?0:q.Length>5&&q[5]=="right"?2:1,clickCount=q.Length>6?int.Parse(q[6]):1,modifiers=q.Length>4?int.Parse(q[4]):0}));
    }else Log((await c.ExecuteScriptAsync("(()=>{try{return "+line+"}catch(e){return e.stack}})()")));
   }
 }
 async void Test(){
  try{
   await Ready(active!,active!.FilePath!=null);
   var task=File.ReadAllText("step32").Trim();
   void Report()=>Log(string.Join("|",tabs.Select(t=>$"{t.Group?.Name}/{t.Group?.ColorIndex}/{Path.GetFileName(t.FilePath)}")));
   if(task=="tabs50"){
    var a=new TabGroup{Name="Englisch",ColorIndex=5};var b=new TabGroup{Name="Deutsch",ColorIndex=3};
    Assign(active!,a);
    SelectTab(Add(Path.GetFullPath("beta50.pdf")));await Ready(active!);Assign(active!,b);
    await Task.Delay(350);Report();strip.TestMove(b,a);await Task.Delay(300);Report();
    CloseOne(active!);while(checking)await Task.Delay(30);Report();
    CloseOne(active!);while(checking)await Task.Delay(30);Report();
    SelectTab(tabs.Last());await Ready(active!);
    await active!.Run("localStorage.saveDelay=60");await Script("short50.js");
    Log("dirty1 "+await active.Run("federDirty()"));
    SelectTab(Add(Path.GetFullPath("gamma50.pdf")));await Ready(active!);var temp=new TabGroup{Name="Alt"};Assign(active!,temp);Split(temp);
    await Script("short50.js");Log("dirty2 "+await active!.Run("federDirty()"));Report();
    using(var f=File.OpenRead(active!.FilePath!)){Log("blocked="+!await active.CanClose(true));}
    Log("dirty after lock "+await active.Run("federDirty()"));
    await active.Run("localStorage.removeItem('saveDelay')");
    Log("closing");Close();return;
   }else if(task=="restart50"){
    Report();for(int i=0;i<30;i++)SelectTab(tabs[i%tabs.Count]);await Task.Delay(500);Report();
   }else if(task=="bench"){
     await Task.Delay(2800);
     var sw=Stopwatch.StartNew();Open(Path.GetFullPath("zwei.pdf"));await Ready(active!);Log("open "+sw.ElapsedMilliseconds);
     await Task.Delay(500);sw.Restart();
     for(int i=0;i<30;i++)SelectTab(tabs[i%2]);
     Log("switch30 "+sw.Elapsed.TotalMilliseconds);
   }else if(task=="groups"){
     var first=active!;
     strip.NewGroup(first);
     var pop=OwnedForms.Single();var input=pop.Controls.OfType<TextBox>().Single();
     input.Text="Chemie";
     typeof(Control).GetMethod("OnMouseDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(pop,new object[]{new MouseEventArgs(MouseButtons.Left,1,204,100,0)});
     using(var b=new Bitmap(pop.Width,pop.Height)){pop.DrawToBitmap(b,pop.ClientRectangle);b.Save("pop32.png");}
     pop.Close();
     var g=first.Group!;
     Log("edit "+g.Name+" "+g.ColorIndex);
     await Task.Delay(2500);
     Open(Path.GetFullPath("zwei.pdf"));await Ready(active!);Assign(active!,g);
     var t=Add(Path.GetFullPath("rich32.pdf"));Assign(t,new TabGroup{Name="Biologie",ColorIndex=7,Collapsed=true});
     strip.Toggle(t.Group!);await Task.Delay(200);Bar("strip32");
     var sw=Stopwatch.StartNew();
     for(int j=0;j<100;j++)strip.Toggle(g);
     Log("100 toggles "+sw.Elapsed.TotalMilliseconds);
     strip.Toggle(g);await Task.Delay(60);Bar("mid33");await Task.Delay(200);Bar("fold32");
     MaximizeOrRestore();Log(WindowState+" "+Bounds);MaximizeOrRestore();Log(WindowState+" "+Bounds);
   }else if(task=="skippref5112"){TestSkipPreference5112();
   }else if(task=="nativepromptaccess5112"){await TestNativePromptAccess5112();
   }else if(task=="dialogsource5112"){await TestDialogSource5112();
   }else if(task=="shellclean5112"){await TestShellClean5112();
   }else if(task=="languageack5112"){await TestLanguageAck5112();
   }else if(task=="updaterlease5112"){await TestUpdaterLease5112();
   }else if(task=="richoverride5112"||task=="richoverrideobserve5112"){await TestRichOverrides5112();
   }else if(task=="printcancel5112"){await TestPrintCancel5112();
   }else if(task=="previewcache5112"){await TestPreviewCache5112();
   }else if(task=="gesture5112"){await TestGestureSettlement5112();
   }else if(task=="activepointer5112"){await TestActivePointerRelease5112();
   }else if(task=="saveserial5112"){await TestSaveSerialize5112();
   }else if(task=="editintegrity5112"){await TestEditIntegrity5112();
   }else if(task=="documentowner5112"){await TestDocumentOwner5112();
   }else if(task=="rasterowner5112"){await TestRasterOwner5112();
   }else if(task=="thumblifecycle5112"){await TestThumbLifecycle5112();
   }else if(task=="copyall5112"||task=="copyallobserve5112"){await TestCopyAllIdentity5112();
   }else if(task=="rendertail5112"){await TestRenderTail5112();
   }else if(task=="host5111"){await TestHost5111();
   }else if(task=="batchopen5111"){await TestBatchOpen5111();
   }else if(task=="selectionux5111"){await TestSelectionUX5111();
   }else if(task=="access5111"){await TestAccess5111();
   }else if(task=="modeintent5111"){await TestModeIntent5111();
   }else if(task=="toolthrough5111"||task=="toolobserve5111"){await TestToolThrough5111();
   }else if(task=="textshape5111"||task=="textshapeobserve5111"){await TestTextOverShapes5111();
   }else if(task=="restore"){
     Log("tabs "+tabs.Count+" "+active!.Group?.Name+" "+active.Group?.ColorIndex+" "+active.Group?.Collapsed+" shared="+(tabs[0].Group==tabs[1].Group));
     Bar("restore32");SelectTab(tabs[0]);await Ready(active!);Bar("unfold32");
   }else if(task=="clipboardgeometry5113"){await TestClipboardGeometry5113();
   }else if(task=="grouptranslation5113"){await TestGroupTranslation5113();
   }else if(task=="startup5113"){await TestStartup5113();
   }else if(task=="tabsource5113"){await TestTabSource5113();
   }else if(task=="textclear5113"||task=="textclearfinal5113"){await TestTextClearDisposition5113();
   }else if(task=="textzoom5113"){await TestTextZoomPreserve5113();
   }else if(task=="renderasync5113"){await TestRenderAsync5113();
   }else if(task=="adjacentanchor5113"){await TestAdjacentAnchor5113();
   }else if(task=="zoomanchor5112"){await TestZoomAnchor5112();
   }else if(task=="zoomdraft5112"){await TestZoomDraft5112();
   }else if(task=="zoomannotations5112"){await TestZoomAnnotations5112();
   }else if(task=="wheel5112"){await TestWheel5112();
   }else if(task=="zoomperf5112"||task=="zoomburst5112"){await TestZoomPerf5112();
   }else if(task=="renderqueue5112"){await TestRenderQueue5112();
   }else if(task=="render5111"){await TestRender5111();
   }else if(task=="textdragfocus5111"){await TestTextDragFocus5111();
   }else if(task=="textsafety5111"){await TestTextSafety5111();
   }else if(task=="groupwidths5112"){await TestGroupWidths5112();
   }else if(task=="reactivate5112"||task=="reactivateobserve5112"){await TestReactivation5112();
   }else if(task=="resource5112"){await TestResourceBudget5112();
   }else if(task=="workload5112"){await TestWorkload5112();
   }else if(task=="filehashcancel5112"){await TestFileHashCancel5112();
   }else if(task=="session5112"){await TestSession5112();
   }else if(task=="inkunchanged5112"){await TestInkUnchanged5112();
   }else if(task=="layoutnoop5112"){await TestLayoutNoop5112();
   }else if(task=="imageidentity5112"){await TestImageIdentity5112();
   }else if(task=="backupread5112"){await TestBackupRead5112();
   }else if(task=="imeguard5112"){await TestImeGuard5112();
   }else if(task=="unicodenfd5112"){await TestUnicodeNfd5112();
   }else if(task=="rotatededge5112"){await TestRotatedEdge5112();
   }else if(task=="sparebudget5112"){await TestSpareBudget5112();
   }else if(task=="historyowner5112"){await TestHistoryOwner5112();
   }else if(task=="saveerror5112"){await TestSaveError5112();
   }else if(task=="saveowner5112"){await TestSaveOwner5112();
   }else if(task=="historypages5112"){await TestHistoryPages5112();
   }else if(task=="restoreowner5112"){await TestRestoreOwner5112();
   }else if(task=="sharedusage5112"){await TestSharedUsage5112();
   }else if(task=="transportmap5112"){await TestTransportMap5112();
   }else if(task=="searchpriority5112"){await TestSearchPriority5112();
   }else if(task=="historyclock5112"){await TestHistoryClock5112();
   }else if(task=="savebytes5112"){await TestSaveBytes5112();
   }else if(task=="passwordownerprobe5112"){await TestPasswordOwner5112(true);
   }else if(task=="passwordowner5112"){await TestPasswordOwner5112();
   }else if(task=="mixedstamp5112"){await TestMixedStampPaste5112();
   }else if(task=="failedattach5112"){await TestFailedBatchAttach5112();
   }else if(task=="pendingimage5112"){await TestPendingImage5112();
   }else if(task=="stampbitmap5112"){await TestStampBitmap5112();
   }else if(task=="stampdimensions5112"){await TestStampDimensions5112();
   }else if(task=="stampdecodeowner5112"){await TestStampDecodeOwner5112();
   }else if(task=="printowner5112"){await TestPrintOwner5112();
   }else if(task=="viewowner5112"){await TestViewOwner5112();
   }else if(task=="modalclipboard5112"){await TestModalClipboard5112();
   }else if(task=="imageshareddecode5112"){await TestImageSharedDecode5112();
   }else if(task=="cutowner5112"){await TestCutOwner5112();
   }else if(task=="opengeneration5112"){await TestOpenGeneration5112();
   }else if(task=="imagesvgsettle5112"){await TestImageSvgSettlement5112();
   }else if(task=="fileassociationprobe5112"){await TestFileAssociation5112(true);
   }else if(task=="fileassociation5112"){await TestFileAssociation5112();
   }else if(task=="eagerstructural5112"){await TestEagerStructural5112();
   }else if(task=="coldpageclone5112"){await TestColdPageClone5112();
   }else if(task=="mixedpage5112"){await TestMixedPage5112();
   }else if(task=="atomicstorage5112"){await TestAtomicStorage5112();
   }else if(task=="fileticket5112"){await TestFileTicket5112();
   }else if(task=="versionprune5112"){await active!.TestVersionPrune5112();
   }else if(task=="memory5112"){await active!.TestMemory5112();
   }else if(task=="storagebounty5113"){await active!.TestStorageBounty5113();
   }else if(task=="storage5111"){await active!.TestStorage5111();
   }else if(task=="arrows5110"){await TestArrows5110();
   }else if(task=="perf5110"){await TestPerf5110();
   }else if(task=="focus5109"){await TestFocus5109();
   }else if(task=="crossactivation5112"){await TestCrossActivation5112();
   }else if(task=="updaterfocus5112"){await TestUpdaterFocus5112();
   }else if(task=="inlineui5108"){await TestIntegratedUi5108();
    }else if(task=="updaterlease5112"){await TestUpdaterLease5112();
   }else if(task=="updatelifecycle5108"){await TestUpdateLifecycle5108();
    }else if(task=="modalkeys5112"){ await TestModalKeys5112();
    }else if(task=="dialogs5107"){ await TestDialogs5107();
    }else if(task=="languageack5112"){ await TestLanguageAck5112();
    }else if(task=="localelabels5112"){await TestLocaleLabels5112();
    }else if(task=="language5106"){ await TestLanguage5106();
   }else if(task=="updateui5106"){ await TestUpdateUi5106();
   }else if(task=="cleanup5106"){ RegressionCleanup5106.Run(Path.Combine(Environment.CurrentDirectory,"cleanup-fixtures"));Log("CLEANUP PASS");
   }else if(task=="layout5105"){ await TestTextLayout5105();
   }else if(task=="clipboard5104"){ await TestClipboard5104();await TestUpdateService();
   }else if(task=="rich510"){ await TestRich510();
   }else if(task=="web510"){ await TestWeb510();
   }else if(task=="tabs510"){ await TestTabs510();
   }else if(task=="feder59"){
     await TestFeder59();
   }else if(task=="focus34"){
     var initial=active!;
     await Task.Delay(450);
     async Task Input(string type,int count){
        await initial.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type,x=610,y=450,button="left",buttons=type=="mousePressed"?1:0,modifiers=2,clickCount=count}));
     }
     for(int i=1;i<=2;i++){await Input("mousePressed",i);await Input("mouseReleased",i);}
     await Task.Delay(400);
     await initial.Core.CallDevToolsProtocolMethodAsync("Input.insertText","{\"text\":\"Tabwechsel\"}");
     Log(await initial.Run("[document.activeElement.className,document.activeElement.innerText.slice(0,20),PDFViewerApplication.pdfViewer.annotationEditorMode]"));
     AddBlank();await Ready(active!,false);await Task.Delay(350);SelectTab(initial);await Task.Delay(500);
     Log(await initial.Run("[PDFViewerApplication.pdfViewer.annotationEditorMode,document.getElementById('mouse').getAttribute('aria-pressed'),document.querySelector('.freeTextEditor .internal')?.innerText,PDFViewerApplication.pdfViewer.currentScale]"));
     await initial.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",JsonSerializer.Serialize(new{type="mouseWheel",x=610,y=450,deltaX=0,deltaY=-120,modifiers=2}));
     await Task.Delay(450);
     Log(await initial.Run("[PDFViewerApplication.pdfViewer.currentScale,document.body.className,!!document.getElementById('shelf')]"));
   }else await Script(task);
   await Task.Delay(180);Log(await active!.Run("errors"));Persist();
  }catch(Exception e){Log(e);}
  exiting=true;stop.Cancel();Close();
 }
}
#endif





