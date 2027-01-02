using System.IO.Pipes;
using System.Text.Json;
using System.Diagnostics;

internal sealed partial class Desk:Form {
#if TEST
    static readonly string folder=Path.Combine(Environment.CurrentDirectory,"test-state");
    const string instance="FederPDF.TestTabs510";
#else
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FederPDF");
    const string instance="FederPDF.Desktop";
#endif
    static readonly string session=Path.Combine(folder,"tabs.json");
    readonly SessionFile sessionFile=new(session);
    bool sessionPersistenceBlocked;
    static readonly string channel=instance+"."+Process.GetCurrentProcess().SessionId;
    record Slot(string? File,string? View,TabGroup? Group=null);
    FederWindow? spare;
#if TEST
    Func<SpareMemorySnapshot?>? spareMemoryOverride;
#endif
    SpareMemorySnapshot? ReadSpareMemory(){
#if TEST
        if(spareMemoryOverride!=null)return spareMemoryOverride();
#endif
        return SpareMemoryBudget.Read();
    }
    internal void Prepare(){
        if(exiting||IsDisposed||!IsHandleCreated)return;
        var decision=SpareMemoryBudget.Decide(ReadSpareMemory());
        if(decision==SpareMemoryDecision.Release){
            // Only the fully initialized, unattached speculative blank may be
            // disposed. Never close a real tab (including edited/hidden PDFs),
            // and never interrupt an in-flight WebView initialization.
            if(spare is FederWindow warm&&warm.CanReleaseWarmSpare&&warm!=active&&!tabs.Contains(warm)){
                spare=null;host.Controls.Remove(warm);warm.Dispose();
            }
            return;
        }
        if(spare!=null||decision!=SpareMemoryDecision.Warm)return;
        spare=new FederWindow(this,null){Visible=false};
        host.Controls.Add(spare);spare.Wake();
    }
    internal void RecheckReadySpare(FederWindow t){
        if(spare!=t||exiting||IsDisposed||!IsHandleCreated)return;
        // Pressure may have risen while the spare initialized. Dispose only
        // after its current WebView ready callback has returned, if still warm.
        BeginInvoke(new Action(()=>{if(spare==t)Prepare();}));
    }
    internal bool DiscardFailedSpare(FederWindow t){
        if(spare!=t)return false;
        spare=null;host.Controls.Remove(t);t.Dispose();return true;
    }
    internal void PreserveGroup(FederWindow t){
        if(t.Group is TabGroup group&&tabs.Count(v=>v.Group==group)==1)
            Add(null,null,tabs.IndexOf(t)).Group=group;
    }
    internal void MoveGroup(TabGroup group,FederWindow anchor,bool after){
        if(anchor.Group==group||!tabs.Contains(anchor))return;
        var block=tabs.Where(t=>t.Group==group).ToList();
        tabs.RemoveAll(t=>t.Group==group);
        int index=anchor.Group==null?tabs.IndexOf(anchor)+(after?1:0):
            after?tabs.FindLastIndex(t=>t.Group==anchor.Group)+1:tabs.FindIndex(t=>t.Group==anchor.Group);
        tabs.InsertRange(index,block);
        Schedule();
    }
    // Unlike explicit menu Assign, a drag never changes the destination fold state.
    internal void MoveTab(FederWindow source,FederWindow anchor,bool after,TabGroup? destination){
        if(source==anchor||!tabs.Contains(source)||!tabs.Contains(anchor))return;
        if(destination!=null&&(destination.Collapsed||anchor.Group!=destination))return;
        if(source.Group!=destination)PreserveGroup(source);
        tabs.Remove(source);
        source.Group=destination;
        int index=tabs.IndexOf(anchor);
        if(destination==null&&anchor.Group!=null)
            index=after?tabs.FindLastIndex(t=>t.Group==anchor.Group)+1:tabs.FindIndex(t=>t.Group==anchor.Group);
        else if(after)index++;
        tabs.Insert(index,source);
        Schedule();
    }
    internal void Assign(FederWindow t,TabGroup? g){
        if(!tabs.Contains(t)||t.Group==g)return;
        PreserveGroup(t);tabs.Remove(t);t.Group=g;
        int i=g==null?-1:tabs.FindLastIndex(x=>x.Group==g);
        if(g!=null)g.Collapsed=false;
        tabs.Insert(i<0?tabs.Count:i+1,t);
        strip.Reveal();Schedule();
    }
    internal void Split(TabGroup g){
        foreach(var t in tabs)if(t.Group==g)t.Group=null;
        strip.Reveal();Schedule();
    }
    record State(List<Slot> Tabs,int Active,int PaletteVersion=0);
    readonly Panel host=new(){Dock=DockStyle.Fill,BackColor=Color.FromArgb(22,30,35)};
    readonly Strip strip;
    internal void Theme(bool light){
        strip.Theme(light);
        host.BackColor=BackColor=ColorTranslator.FromHtml(light?"#E9EFED":"#161E23");
    }
    internal readonly List<FederWindow> tabs=new();
    internal FederWindow? active;
    readonly Stack<Slot> closed=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=500};
    bool checking,exiting,restoring;
    readonly CancellationTokenSource stop=new();
    [STAThread]static void Main(string[] args){
        if(args.FirstOrDefault()=="--restart-after"){
            if(!WaitForRestart(args))return;
            args=Array.Empty<string>();
        }
        FederLocale.Initialize(folder);
        ApplicationConfiguration.Initialize();
        if(args.FirstOrDefault()=="--uninstall"){FederWindow.RemoveApp();return;}
        var files=args.Where(IsPdf).Select(Path.GetFullPath).ToArray();
        using var gate=new Mutex(true,@"Local\"+channel,out var first);
        if(!first){
            try{
                using var pipe=new NamedPipeClientStream(".",channel,PipeDirection.Out);
                pipe.Connect(7000);
                using var writer=new StreamWriter(pipe);
                writer.WriteLine(JsonSerializer.Serialize(files));
                return;
            }catch{FederPrompt.Show(FederLocale.T("Das erste Feder-Fenster reagiert noch nicht. Bitte erneut öffnen."),"Feder PDF");return;}
        }
        Application.Run(new Desk(files));
        gate.ReleaseMutex();
    }
    static bool IsPdf(string? p)=>p!=null&&p.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)&&File.Exists(p);
    async Task Listen(){
        while(!stop.IsCancellationRequested){
            try{
                using var pipe=new NamedPipeServerStream(channel,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop.Token);
                using var reader=new StreamReader(pipe);
                var line=await reader.ReadLineAsync(stop.Token);
                var files=JsonSerializer.Deserialize<string[]>(line??"[]")??[];
                while((checking||ModalOpen)&&!exiting)await Task.Delay(50,stop.Token);
                if(exiting)return;
                RestoreFromMinimized();
                Activate();BringToFront();
                OpenBatch(files.Where(IsPdf));
            }catch(OperationCanceledException){return;}catch{await Task.Delay(80);}
        }
    }
    Desk(string[] files){
        Text="Feder PDF";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        MinimumSize=new Size(760,520);StartPosition=FormStartPosition.Manual;
        var startupScreen=Screen.FromPoint(Cursor.Position);
        Bounds=CenteredNormalBounds(startupScreen.WorkingArea,new Size(1320,910),MinimumSize);
        FormBorderStyle=FormBorderStyle.None;BackColor=Color.FromArgb(22,30,35);Padding=new Padding(3);

        strip=new Strip(this){Dock=DockStyle.Top};
        Controls.Add(host);Controls.Add(strip);
        // Re-evaluate an existing ready spare when the user returns to Feder.
        // Activation never creates a speculative renderer or polls in the background.
        Activated+=(_,_)=>{if(spare?.CanReleaseWarmSpare==true)Prepare();};
        // A same-tab reselect normally only returns keyboard focus. After the
        // whole window was hidden, minimized or inactive, preserve the renderer
        // refresh that an explicit reselect has always requested.
        Deactivate+=(_,_)=>rendererActivationPending=true;
        VisibleChanged+=(_,_)=>{if(!Visible)rendererActivationPending=true;};
        Resize+=(_,_)=>{
            if(WindowState==FormWindowState.Minimized){rendererActivationPending=true;return;}
            lastNonMinimized=WindowState;
            var padding=new Padding(WindowState==FormWindowState.Maximized?0:3);
            if(Padding!=padding)Padding=padding;
            if(WindowState==FormWindowState.Normal&&IsHandleCreated)ApplyMaximizedBounds(Screen.FromControl(this));
            strip.Invalidate();
        };
        LocationChanged+=(_,_)=>{if(WindowState==FormWindowState.Normal&&IsHandleCreated)ApplyMaximizedBounds(Screen.FromControl(this));};
        // Set the real native window state before the first visible frame, never fake fullscreen.
        // Keep a centered, usable normal rectangle so Restore and title-bar drag still work.
        ApplyMaximizedBounds(startupScreen);
        lastNonMinimized=FormWindowState.Maximized;
        WindowState=FormWindowState.Maximized;
        Padding=Padding.Empty;
        timer.Tick+=(_,_)=>Persist();
        Shown+=(_,_)=>{
#if TEST
            startupShownState=WindowState;startupShownBounds=Bounds;startupShownArea=Screen.FromControl(this).WorkingArea;
#endif
            Directory.CreateDirectory(folder);
            restoring=true;
            State? last=null;
            bool damaged=false;
            byte[]? sessionBytes=null;
            try{sessionBytes=sessionFile.ReadInitial();}catch{sessionPersistenceBlocked=true;}
            if(sessionBytes!=null){
                try {
                    last=SessionFile.Decode<State>(sessionBytes);
                    damaged=last?.Tabs==null||last.Tabs.Any(slot=>slot==null);
                } catch { damaged=true; }
                if(damaged){
                    try { sessionFile.BackupDamaged(sessionBytes); }
                    catch { sessionPersistenceBlocked=true; }
                }
            }
            FederWindow? selected=null;
            if(last?.Tabs!=null){
                for(int i=0;i<last.Tabs.Count;i++){
                    var slot=last.Tabs[i];if(slot==null)continue;
                    bool valid=IsPdf(slot.File);
                    if(!valid&&slot.Group==null)continue;
                    var t=Add(valid?slot.File:null,valid?slot.View:null);
                    if(slot.Group is TabGroup g){
                        if(last.PaletteVersion==0)g.ColorIndex=new[]{11,15,14,13,11,10,5,6,1}[Math.Clamp(g.ColorIndex,0,8)];
                        t.Group=tabs.Select(v=>v.Group).FirstOrDefault(z=>z?.Id==g.Id)??g;
                    }
                    if(i==last.Active)selected=t;
                }
            }
            foreach(var file in files)selected=Find(file)??Add(file);
            restoring=false;
            SelectTab(selected??tabs.FirstOrDefault()??Add(null),files.Length==0);
            _=Listen();
#if !TEST
            _=StartUpdateChecks();
#endif
#if TEST
            Test();
#endif
        };
        FormClosing+=async (_,e)=>{
            if(exiting)return;
            e.Cancel=true;if(ModalOpen){UpdateCloseFailed();modal?.Completion.TrySetResult(DialogResult.Cancel);return;}if(checking)return;
            checking=true;Enabled=false;
            await Task.Yield();
            try{
                foreach(var t in tabs.ToArray()){
                    if(!await t.CanClose(true)){
                        Enabled=true;SelectTab(t);
                        FederPrompt.Show(this,"„"+Path.GetFileName(t.FilePath)+FederLocale.T("“ konnte nicht vollständig gespeichert werden. Feder bleibt geöffnet. Prüfe den Speicherort oder speichere eine Kopie."),FederLocale.T("Speichern fehlgeschlagen"));
                        return;
                    }
                }
                if(!Persist(true)){FederPrompt.Show(this,FederLocale.T("Die Sitzung konnte nicht gespeichert werden. Feder bleibt geöffnet."));return;}
                await StopUpdateForExit();if(pendingUpdate!=null)await LaunchPendingUpdate();else LaunchLanguageRestart();exiting=true;stop.Cancel();Close();
            }catch(Exception ex){if(pendingUpdate!=null)FederPrompt.Show(this,ex.Message,FederLocale.T("Update-Prüfung nicht erfolgreich."));else FederPrompt.Show(this,ex.Message,"Feder PDF");}finally{checking=false;if(!exiting&&!IsDisposed){UpdateCloseFailed();restartLanguage=false;Enabled=true;}}
        };
        FormClosed+=(_,_)=>{stop.Cancel();timer.Dispose();};
    }
    internal void Schedule(){if(!exiting&&!restoring){timer.Stop();timer.Start();}}
    bool Persist(bool durable=false){
        timer.Stop();
        if(sessionPersistenceBlocked)return false;
        try{
            var docs=tabs.Where(t=>t.FilePath!=null||t.Group!=null).ToList();
            var list=docs.Select(t=>new Slot(t.FilePath,t.Position,t.Group)).ToList();
            var snapshot=JsonSerializer.SerializeToUtf8Bytes(new State(list,active==null?0:Math.Max(0,docs.IndexOf(active)),1));
            return sessionFile.Write(snapshot,durable);
        }catch{return false;}
    }
    FederWindow? Find(string file)=>tabs.FirstOrDefault(t=>string.Equals(t.FilePath,file,StringComparison.OrdinalIgnoreCase));
    FederWindow Add(string? file,string? pos=null,int index=-1,bool useSpare=true){
        if(spare is {StartupFailed:true} failed)DiscardFailedSpare(failed);
        var warm=useSpare?spare:null;
        var t=warm??new FederWindow(this,file,pos){Visible=false};
        if(warm!=null){spare=null;t.Attach(file,pos);}
        tabs.Insert(index<0?tabs.Count:index,t);
        if(t.Parent==null)host.Controls.Add(t);return t;
    }
    void Drop(FederWindow t){
        CancelRendererModal(t);tabs.Remove(t);host.Controls.Remove(t);t.Dispose();
        if(t==active)active=null;
    }
    internal void RefreshTabs(){
        if(active==null)return;
        Text=(active.Changed?"* ":"")+(active.FilePath==null?"Start":Path.GetFileName(active.FilePath))+"   |   Feder PDF";
        strip.Invalidate();
    }
    internal void SelectTab(FederWindow t,bool retainFold=false){
        if(ModalOpen&&active!=t)return;
        if(!tabs.Contains(t))return;
        if(!retainFold&&t.Group!=null)t.Group.Collapsed=false;
        if(spare is {StartupFailed:true}||spare is {RendererExited:true})DiscardFailedSpare(spare);
        if(!checking&&t.StartupFailed){
            // The failed control never opened a document. Recreate only this tab
            // on explicit selection, preserving its path, view, group and order.
            int index=tabs.IndexOf(t);var file=t.FilePath;var pos=t.Position;var group=t.Group;
            Drop(t);t=Add(file,pos,index);t.Group=group;
        }
        if(!checking&&active!=t&&spare!=null&&!t.Started&&t.FilePath!=null){
            var i=tabs.IndexOf(t);var fresh=spare;spare=null;
            fresh.Group=t.Group;tabs[i]=fresh;fresh.Attach(t.FilePath,t.Position);
            host.Controls.Remove(t);t.Dispose();t=fresh;
        }
        bool changedTab=active!=t;
        if(changedTab){
            var old=active;active=t;t.Visible=true;t.BringToFront();
            if(old!=null){old.DeactivateTool();old.Visible=false;}
        }
        var activateRenderer=changedTab||rendererActivationPending||!t.Visible||WindowState==FormWindowState.Minimized;
        rendererActivationPending=false;t.Wake(activateRenderer);PublishUpdateUi(t,changedTab);t.PublishLanguageChoice();strip.Reveal();RefreshTabs();Schedule();
    }
    FederWindow QueueOpen(string path,FederWindow? blank,bool lazy,out bool attachedBlank){
        attachedBlank=false;
        var found=Find(path);
        if(found!=null)return found;
        int index=blank!=null&&blank.FilePath==null?tabs.IndexOf(blank):-1;
        if(index>=0&&blank!=null){
            if(blank.Started&&!blank.StartupFailed&&!blank.RendererExited){
                blank.Attach(path,null);attachedBlank=true;return blank;
            }
            var g=blank.Group;Drop(blank);
            var fresh=Add(path,null,index,!lazy);fresh.Group=g;return fresh;
        }
        return Add(path,useSpare:!lazy);
    }
    internal void Open(string path,FederWindow? source=null){
        if(!IsPdf(path)){_=NoticeAsync(FederLocale.T("PDF nicht verfügbar."),path);return;}
        var target=QueueOpen(Path.GetFullPath(path),source??active,false,out bool attachedBlank);
        // An already started blank can finish opening even after the user
        // switched tabs; do not unexpectedly steal their focus.
        if(!attachedBlank)SelectTab(target);
    }
    internal void OpenBatch(IEnumerable<string> paths,TabGroup? group=null,FederWindow? source=null){
        // Close/restart may already be evaluating a snapshot of the tabs.
        // A delayed picker callback cannot add documents to that snapshot.
        if(IsDisposed||exiting||checking||ModalOpen)return;
        // A file picker result may arrive after its originating tab changed.
        // Keep the requested documents, but never steal a newer active tab.
        if(source!=null&&(!tabs.Contains(source)||source.IsDisposed||source.RendererExited))return;
        bool reveal=source==null||source==active;
        var blank=source??active;
        FederWindow? last=null;
        var missing=new List<string>();
        foreach(var path in paths){
            if(!IsPdf(path)){missing.Add(path);continue;}
            // Add unopened documents without consuming the warm renderer or
            // selecting each intermediate tab. The last target is activated
            // once, exactly as at session startup.
            var target=QueueOpen(Path.GetFullPath(path),blank,true,out _);
            if(blank!=null&&(blank.FilePath!=null||!tabs.Contains(blank)))blank=null;
            // Assign the actual successfully queued document, never whichever
            // unrelated tab happens to be active after a failed open.
            if(group!=null)Assign(target,group);
            last=target;
        }
        if(last!=null){
            if(reveal)SelectTab(last);
            else{strip.Reveal();RefreshTabs();Schedule();}
        }
        if(missing.Count>0){
            var title=FederLocale.T("PDF nicht verfügbar.");
            var description=string.Join("\n",missing.Take(3))+(missing.Count>3?"\n…":"");
            var target=reveal?active:source;
            // A renderer notice is nonmodal: an invalid drop must not cancel
            // focus or an ongoing edit in whichever tab is open.
            if(target?.TryBatchOpenNotice(title+"\n"+description)!=true&&reveal)
                _=NoticeAsync(title,description);
        }
    }
    internal void AddBlank()=>SelectTab(Add(null));
    internal void Choose(){
        BeginInvoke(new Action(()=>{
            using var d=new OpenFileDialog{Filter="PDF|*.pdf",Multiselect=true};
            if(d.ShowDialog(this)==DialogResult.OK)OpenBatch(d.FileNames);
        }));
    }
    internal void Reload(FederWindow t){
        var index=tabs.IndexOf(t);if(index<0)return;
        var file=t.FilePath;var pos=t.Position;var g=t.Group;Drop(t);var fresh=Add(file,pos,index);fresh.Group=g;SelectTab(fresh);
    }
    internal async void CloseOne(FederWindow t){
        if(checking||ModalOpen||!tabs.Contains(t))return;
        checking=true;
        try{
            if(t.Changed||t.RendererExited)SelectTab(t,true);
            if(!await t.CanClose())return;
            int index=tabs.IndexOf(t);if(index<0)return;
            if(t.FilePath!=null)closed.Push(new Slot(t.FilePath,t.Position,t.Group));
            if(t.Group!=null&&tabs.Count(x=>x.Group==t.Group)==1){
                if(t.FilePath==null)return;
                PreserveGroup(t);
                index=tabs.IndexOf(t)-1;
            }
            Drop(t);
            if(active==null)SelectTab(tabs.Count==0?Add(null):tabs[Math.Min(index,tabs.Count-1)],true);
            else{strip.Reveal();RefreshTabs();}
            Persist();
        }catch(Exception ex){await NoticeAsync("Feder PDF",ex.Message);}finally{checking=false;}
    }
    internal void Shortcut(string command){
        if(checking||ModalOpen||active==null)return;
        int i=tabs.IndexOf(active),n=tabs.Count;
        switch(command){
            case "group":strip.NewGroup(active);break;
            case "new":AddBlank();break;
            case "close":CloseOne(active);break;
            case "next":SelectTab(tabs[(i+1)%n]);break;
            case "prev":SelectTab(tabs[(i+n-1)%n]);break;
            case "reopen":
                while(closed.TryPop(out var item)){
                    if(!IsPdf(item.File))continue;
                    var restored=Find(item.File!)??Add(item.File,item.View);
                    if(item.Group!=null&&tabs.Any(t=>t.Group==item.Group)){
                        var vacant=tabs.FirstOrDefault(t=>t.Group==item.Group&&t.FilePath==null);
                        Assign(restored,item.Group);
                        if(vacant!=null)Drop(vacant);
                    }
                    SelectTab(restored);break;
                }break;
            default:if(int.TryParse(command,out int k)&&k>=1&&(k<=n||k==9))SelectTab(tabs[k==9?n-1:k-1]);break;
        }
    }
    bool rendererActivationPending=true;
    FormWindowState lastNonMinimized=FormWindowState.Normal;
    static Rectangle CenteredNormalBounds(Rectangle area,Size desired,Size minimum){
        // On a small monitor a normal window must still be visibly distinct
        // from its maximized state. Keep a modest inner margin when there is
        // room, without shrinking below the application's normal minimum size.
        const int margin=16;
        int w=Math.Max(minimum.Width,Math.Min(desired.Width,area.Width-2*margin)),h=Math.Max(minimum.Height,Math.Min(desired.Height,area.Height-2*margin));
        return new Rectangle(area.Left+Math.Max(0,(area.Width-w)/2),area.Top+Math.Max(0,(area.Height-h)/2),w,h);
    }
    static Rectangle RelativeMaximizeBounds(Rectangle monitor,Rectangle area){area.Offset(-monitor.Left,-monitor.Top);return area;}
    void ApplyMaximizedBounds(Screen screen){
        var area=RelativeMaximizeBounds(screen.Bounds,screen.WorkingArea);
        if(MaximizedBounds!=area)MaximizedBounds=area;
    }
    void RestoreFromMinimized(){if(WindowState==FormWindowState.Minimized)WindowState=lastNonMinimized;}
    internal void MaximizeOrRestore(){
        if(WindowState!=FormWindowState.Maximized)ApplyMaximizedBounds(Screen.FromControl(this));
        WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
        strip.Invalidate();
    }
    protected override void WndProc(ref Message m){
        // System-menu/keyboard maximize must also use the monitor where the normal window is now.
        if(m.Msg==0x112&&(m.WParam.ToInt64()&0xfff0)==0xf030)ApplyMaximizedBounds(Screen.FromHandle(m.HWnd));
        base.WndProc(ref m);
        if(m.Msg==0x84&&WindowState==FormWindowState.Normal){
            var p=PointToClient(new Point((short)(m.LParam.ToInt64()&65535),(short)(m.LParam.ToInt64()>>16)));
            int x=p.X<5?-1:p.X>=Width-5?1:0,y=p.Y<5?-1:p.Y>=Height-5?1:0;
            if(x!=0||y!=0)m.Result=(IntPtr)(y<0?(x<0?13:x>0?14:12):y>0?(x<0?16:x>0?17:15):x<0?10:11);
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape&&strip.CancelDrag())return true;
        string? action=key switch{
            Keys.Control|Keys.G=>"group",Keys.Control|Keys.T=>"new",Keys.Control|Keys.Shift|Keys.T=>"reopen",
            Keys.Control|Keys.W=>"close",Keys.Control|Keys.Tab or Keys.Control|Keys.PageDown=>"next",
            Keys.Control|Keys.Shift|Keys.Tab or Keys.Control|Keys.PageUp=>"prev",_=>null};
        if(action==null)return base.ProcessCmdKey(ref msg,key);
        BeginInvoke(new Action(()=>Shortcut(action)));return true;
    }
}
