using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
internal sealed class TabGroup{
 public Guid Id{get;set;}=Guid.NewGuid();
 public string Name{get;set;}=FederLocale.T("Gruppe");
 public int ColorIndex{get;set;}
 public bool Collapsed{get;set;}
 public Color Tint()=>Strip.Palette[Math.Clamp(ColorIndex,0,15)];
}
internal sealed class Strip:Control{
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
 internal static readonly Color[] Palette=Array.ConvertAll(new[]{"#15191e","#677383","#b7c2ca","#ffffff","#dd293e","#fa7919","#ffdf32","#915026","#34bd53","#087243","#13c9c4","#188be6","#2549ce","#7834ce","#ce38bc","#ff88ac"},ColorTranslator.FromHtml);
 readonly System.Windows.Forms.Timer animation=new(){Interval=15};
 readonly Dictionary<TabGroup,(long start,double from)> motion=new();
 readonly List<TabGroup> expiredMotion=new();
 double Openness(TabGroup g)=>Openness(g,Environment.TickCount64);
 double Openness(TabGroup g,long now){
  double target=g.Collapsed?0:1;
  if(!motion.TryGetValue(g,out var m))return target;
  double t=Math.Min(1,(now-m.start)/165.0);
  return target+(m.from-target)*Math.Pow(1-t,3);
 }
 readonly Desk desk;
 readonly List<Item> items=new();
 // Reuse per-layout scratch storage. A single timestamp and factor per
 // contiguous group keep width/count/paint rectangles in the same frame.
 readonly List<(TabGroup? g,FederWindow? t,int w,double factor)> layout=new();
 readonly GroupHeaderWidthCache groupWidths=new();
 record Item(Rectangle Box,string Kind,FederWindow? Tab=null,TabGroup? Group=null);
 record TabDrop(FederWindow Anchor,bool After,TabGroup? Group,int MarkerX);
 TabDrop? tabDrop; Point dragPoint;
 Item? down,hover;
 int offset,total,left,right,downX;
 bool dragging,dragFromMax,hoverClose;
 long lastTime,slideStart;readonly Dictionary<object,int> slides=new();
 Point lastClick;
 int U(int n)=>(int)Math.Round(n*DeviceDpi/96.0);
 bool light;
 sealed record StripColors(Color Bg,Color Fg,Color Muted,Color Surface,Color Line,Color Hover,Color Selected,Color Accent);
 static readonly StripColors darkColors=new(ColorTranslator.FromHtml("#161E23"),ColorTranslator.FromHtml("#EEF5F3"),ColorTranslator.FromHtml("#ACBEBB"),ColorTranslator.FromHtml("#202A2E"),ColorTranslator.FromHtml("#36464B"),ColorTranslator.FromHtml("#2D3B40"),ColorTranslator.FromHtml("#182226"),ColorTranslator.FromHtml("#99E3C9"));
 static readonly StripColors lightColors=new(ColorTranslator.FromHtml("#E9EFED"),ColorTranslator.FromHtml("#172B29"),ColorTranslator.FromHtml("#506862"),ColorTranslator.FromHtml("#FFFFFF"),ColorTranslator.FromHtml("#D1DFD9"),ColorTranslator.FromHtml("#E6EFEB"),ColorTranslator.FromHtml("#F4F8F6"),ColorTranslator.FromHtml("#166955"));
 Color bg=>(light?lightColors:darkColors).Bg;
 Color fg=>(light?lightColors:darkColors).Fg;
 Color muted=>(light?lightColors:darkColors).Muted;
 Color surface=>(light?lightColors:darkColors).Surface;
 Color line=>(light?lightColors:darkColors).Line;
 Color hoverFill=>(light?lightColors:darkColors).Hover;
 Color sel=>(light?lightColors:darkColors).Selected;
 Color accentLine=>(light?lightColors:darkColors).Accent;
 internal void Theme(bool value){
  if(light==value)return;
  light=value;BackColor=bg;Invalidate();
 }
 internal Strip(Desk owner){
  desk=owner;
  animation.Tick+=(_,_)=>{
   long now=Environment.TickCount64;
   foreach(var entry in motion)if(now-entry.Value.start>=165)expiredMotion.Add(entry.Key);
   foreach(var g in expiredMotion)motion.Remove(g);expiredMotion.Clear();
   if(slides.Count>0&&now-slideStart>=160)slides.Clear();if(motion.Count==0&&slides.Count==0)animation.Stop();
   Arrange(false);UpdateTabDrop(dragPoint);Invalidate();
  };
  DoubleBuffered=true;Height=U(41);BackColor=bg;
  Font=new Font("Segoe UI",9.8f);AllowDrop=true;
  AccessibleName=FederLocale.T("Tabgruppen und Fenster");AccessibleRole=AccessibleRole.PageTabList;
 }
 protected override void OnDpiChangedAfterParent(EventArgs e){base.OnDpiChangedAfterParent(e);Height=U(41);Reveal();}
 protected override void Dispose(bool disposing){if(disposing){animation.Dispose();}base.Dispose(disposing);}
 protected override void OnResize(EventArgs e){base.OnResize(e);if(desk!=null)Reveal();}
 void Arrange(bool reveal){
  items.Clear();layout.Clear();int fixedW=0;double count=0;
  TabGroup? prev=null;double previousFactor=1;long now=Environment.TickCount64;
  foreach(var t in desk.tabs){
   var g=t.Group;
   if(g!=null&&prev!=g){
    int w=Math.Clamp(groupWidths.Get(g.Name,Font,DeviceDpi)+U(30),U(62),U(174));
    layout.Add((g,null,w,0));fixedW+=w;
   }
   var factor=g==null?1:g==prev?previousFactor:Openness(g,now);
   prev=g;previousFactor=factor;
   if(factor>0){layout.Add((g,t,0,factor));count+=factor;}
  }
  int cw=U(45),cap=Width-3*cw;
  left=U(32);right=cap-U(68);
  int tabW=(int)Math.Clamp((right-left-fixedW)/Math.Max(count,1),U(119),U(218));
  int TabSize(double factor)=>(int)Math.Round(tabW*factor);
  total=fixedW+(int)Math.Round(count*tabW);
  bool scroll=total>right-left;
  if(scroll){left+=U(27);right-=U(26);}
  if(reveal){
   int xx=0;
   foreach(var v in layout){
    int w=v.t==null?v.w:TabSize(v.factor);
    if(v.t==desk.active&&v.t!=null||v.t==null&&v.g?.Collapsed==true&&v.g==desk.active?.Group){
     if(xx<offset)offset=xx;else if(xx+w>offset+right-left)offset=xx+w-right+left;
     break;
    }
    xx+=w;
   }
  }
  offset=Math.Clamp(offset,0,Math.Max(0,total-right+left));
  int x=left-offset;
  foreach(var v in layout){
   int w=v.t==null?v.w:TabSize(v.factor);
   if(x+w>left&&x<right)items.Add(new Item(new(x,0,w,Height),v.t==null?"group":"tab",v.t,v.g));
   x+=w;
  }
  void Icon(string kind,int x,int w)=>items.Add(new Item(new(x,0,w,Height),kind));
  Icon("menu",0,U(32));
  if(scroll){Icon("left",U(32),U(27));Icon("right",right,U(26));}
  Icon("add",Math.Min(x,right)+(scroll?U(26):0),U(36));
  Icon("min",cap,cw);Icon("max",cap+cw,cw);Icon("quit",cap+2*cw,cw);
  layout.Clear(); // Keep capacity, not references to tabs that may later close.
 }
 internal void Reveal(){Arrange(true);Invalidate();}
 Item? Hit(Point p){
  for(int i=items.Count-1;i>=0;i--){var item=items[i];if(item.Box.Contains(p)&&(item.Kind is not ("tab" or "group")||p.X>=left&&p.X<right))return item;}
  return null;
 }
#if TEST
 internal Rectangle TestGroupBox(TabGroup g){Arrange(false);return items.First(i=>i.Kind=="group"&&i.Group==g).Box;}
 internal Rectangle TestTabBox(FederWindow t){Arrange(false);return items.First(i=>i.Kind=="tab"&&i.Tab==t).Box;}
 internal (TabGroup? Group,int X,Color Color)? TestDragPreview(FederWindow source,Point target){
  Arrange(false);
  var r=TestTabBox(source);
  OnMouseDown(new(MouseButtons.Left,1,r.Left+r.Width/2,Height/2,0));
  OnMouseMove(new(MouseButtons.Left,1,target.X,target.Y,0));
  return tabDrop is TabDrop drop?(drop.Group,drop.MarkerX,drop.Group?.Tint()??accentLine):null;
 }
 internal void TestDrop(Point target)=>OnMouseUp(new(MouseButtons.Left,1,target.X,target.Y,0));
 internal void TestOtherButton(Point target,MouseButtons button,bool pressed){
  var e=new MouseEventArgs(button,1,target.X,target.Y,0);if(pressed)OnMouseDown(e);else OnMouseUp(e);
 }
 // The previous static layout algorithm is a TEST oracle only. Use the same
 // cached group measurement, viewport, offset and reused destination buffer.
 void TestLegacyLayout(List<Item> result){
  result.Clear();
  var list=new List<(TabGroup? g,FederWindow? t,int w)>();int fixedW=0;double count=0;TabGroup? prev=null;
  foreach(var t in desk.tabs){
   var g=t.Group;
   if(g!=null&&prev!=g){int w=Math.Clamp(groupWidths.Get(g.Name,Font,DeviceDpi)+U(30),U(62),U(174));list.Add((g,null,w));fixedW+=w;}
   prev=g;var factor=g==null?1:Openness(g);if(factor>0){list.Add((g,t,0));count+=factor;}
  }
  int cw=U(45),cap=Width-3*cw,l=U(32),r=cap-U(68);
  int tabW=(int)Math.Clamp((r-l-fixedW)/Math.Max(count,1),U(119),U(218));
  int TabSize(TabGroup? group)=>group==null?tabW:(int)Math.Round(tabW*Openness(group));
  int total=fixedW+(int)Math.Round(count*tabW);bool scroll=total>r-l;
  if(scroll){l+=U(27);r-=U(26);}
  int x=l-Math.Clamp(offset,0,Math.Max(0,total-r+l));
  foreach(var v in list){int w=v.t==null?v.w:TabSize(v.g);if(x+w>l&&x<r)result.Add(new Item(new(x,0,w,Height),v.t==null?"group":"tab",v.t,v.g));x+=w;}
  void Icon(string kind,int x,int w)=>result.Add(new Item(new(x,0,w,Height),kind));
  Icon("menu",0,U(32));if(scroll){Icon("left",U(32),U(27));Icon("right",r,U(26));}
  Icon("add",Math.Min(x,r)+(scroll?U(26):0),U(36));Icon("min",cap,cw);Icon("max",cap+cw,cw);Icon("quit",cap+2*cw,cw);
 }
 internal bool TestLayoutParity(){
  Arrange(false);var legacy=new List<Item>();TestLegacyLayout(legacy);if(!items.SequenceEqual(legacy))return false;
  for(int x=-1;x<=Width;x++)foreach(int y in new[]{0,Height/2,Height-1}){
   var p=new Point(x,y);if(Hit(p)!=legacy.LastOrDefault(i=>i.Box.Contains(p)&&(i.Kind is not ("tab" or "group")||p.X>=left&&p.X<right)))return false;
  }
  return true;
 }
 internal bool TestAnimationWidths(TabGroup g){
  bool wasCollapsed=g.Collapsed;g.Collapsed=false;motion[g]=(Environment.TickCount64-55,0);
  try{Arrange(false);var widths=items.Where(i=>i.Tab!=null&&i.Group==g).Select(i=>i.Box.Width).ToArray();return widths.Length>=2&&widths.All(w=>w==widths[0]);}
  finally{motion.Remove(g);g.Collapsed=wasCollapsed;Arrange(false);}
 }
 internal bool TestThemeColors(bool expectedLight){
  Theme(expectedLight);var actual=new[]{bg,fg,muted,surface,line,hoverFill,sel,accentLine};
  var expected=expectedLight?new[]{"#E9EFED","#172B29","#506862","#FFFFFF","#D1DFD9","#E6EFEB","#F4F8F6","#166955"}:new[]{"#161E23","#EEF5F3","#ACBEBB","#202A2E","#36464B","#2D3B40","#182226","#99E3C9"};
  return actual.SequenceEqual(expected.Select(ColorTranslator.FromHtml));
 }
 internal (long legacyBytes,long actualBytes,long legacyTicks,long actualTicks) TestLayoutBudget(int count){
  var legacy=new List<Item>();for(int i=0;i<12;i++){TestLegacyLayout(legacy);Arrange(false);}
  static (long bytes,long ticks) Measure(Action run,int n){long before=GC.GetAllocatedBytesForCurrentThread(),time=System.Diagnostics.Stopwatch.GetTimestamp();for(int i=0;i<n;i++)run();return (GC.GetAllocatedBytesForCurrentThread()-before,System.Diagnostics.Stopwatch.GetTimestamp()-time);}
  var a=Measure(()=>TestLegacyLayout(legacy),count);var b=Measure(()=>Arrange(false),count);
  return (a.bytes,b.bytes,a.ticks,b.ticks);
 }
 internal Rectangle TestAddBox(){Arrange(false);return items.First(i=>i.Kind=="add").Box;}
 internal void TestFilesDrop(string[] paths,Point p){
  var data=new DataObject();data.SetData(DataFormats.FileDrop,paths);
  var screen=PointToScreen(p);
  OnDragDrop(new DragEventArgs(data,0,screen.X,screen.Y,DragDropEffects.Copy,DragDropEffects.Copy));
 }
 internal void TestHover(Point p){OnMouseMove(new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0));}
 internal void TestMove(TabGroup g,TabGroup target){
  Arrange(false);
  int X(TabGroup a)=>items.First(i=>i.Kind=="group"&&i.Group==a).Box.Left+8;
  OnMouseDown(new(MouseButtons.Left,1,X(g),15,0));OnMouseMove(new(MouseButtons.Left,1,X(target),15,0));OnMouseUp(new(MouseButtons.Left,1,X(target),15,0));
 }
#endif
 // Preview and commit share the same drop decision. Folded groups are atomic.
 TabDrop? ResolveTabDrop(FederWindow source,Point p){
  if(!desk.tabs.Contains(source)||p.Y<0||p.Y>=Height||p.X<left||p.X>=Width-3*U(45))return null;
  var h=Hit(p);
  if(h==null||h.Kind=="add"){
   if(p.X>=right&&h?.Kind!="add")return null;
   var last=desk.tabs.LastOrDefault(t=>t!=source);
   if(last==null)return null;
   var lastVisible=items.LastOrDefault(i=>i.Kind is "tab" or "group");
   if(lastVisible==null||p.X<Math.Min(lastVisible.Box.Right,right))return null;
   return new(last,true,null,Math.Min(lastVisible.Box.Right,right-1));
  }
  if(h.Kind is not ("tab" or "group"))return null;
  if(h.Group is TabGroup group){
   var first=desk.tabs.First(t=>t.Group==group);
   var last=desk.tabs.Last(t=>t.Group==group);
   if(group.Collapsed){
    bool after=h.Kind=="tab"||p.X>=h.Box.Left+h.Box.Width/2;
    var visible=after?items.Last(i=>i.Group==group):items.First(i=>i.Group==group);
    return new(after?last:first,after,null,after?visible.Box.Right:visible.Box.Left);
   }
   if(h.Kind=="group"){
    // On an expanded subject insert immediately after its chip.
    if(first==source)return null;
    return new(first,false,group,h.Box.Right);
   }
  }
  if(h.Tab is not FederWindow target||target==source)return null;
  bool trailing=p.X>=h.Box.Left+h.Box.Width/2;
  return new(target,trailing,target.Group,trailing?h.Box.Right:h.Box.Left);
 }
 void UpdateTabDrop(Point p){
  dragPoint=p;tabDrop=dragging&&down?.Tab is FederWindow source?ResolveTabDrop(source,p):null;
 }
 protected override void OnMouseWheel(MouseEventArgs e){if(desk.ModalOpen)return;offset-=Math.Sign(e.Delta)*U(165);Arrange(false);UpdateTabDrop(dragPoint);Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  if(desk.ModalOpen){CancelDrag();return;}
  if((down!=null||dragging||dragFromMax)&&(e.Button&MouseButtons.Left)==0)CancelDrag();
  if(dragFromMax&&e.Button==MouseButtons.Left){
   var pos=PointToScreen(e.Location);
   if(Math.Abs(pos.X-lastClick.X)+Math.Abs(pos.Y-lastClick.Y)<U(6))return;
   double fraction=Math.Clamp(e.X/(double)Width,0.05,0.95);
   dragFromMax=false;lastTime=0;ReleaseCapture();desk.MaximizeOrRestore();
   desk.Location=new Point(pos.X-(int)(desk.Width*fraction),pos.Y-Height/2);
   SendMessage(desk.Handle,0xA1,(IntPtr)2,(IntPtr)((pos.Y<<16)|(pos.X&65535)));return;
  }
  var h=Hit(e.Location);
  if((down?.Tab!=null||down?.Kind=="group")&&e.Button==MouseButtons.Left&&Math.Abs(e.X-downX)>U(6))dragging=true;
  bool close=h?.Kind=="tab"&&e.X>=h.Box.Right-U(29);
  if(dragging){UpdateTabDrop(e.Location);Invalidate();}if(h==hover&&close==hoverClose)return;
  hover=h;hoverClose=close;Invalidate();
 }
 internal bool CancelDrag(){
  if(down==null&&!dragging&&!dragFromMax)return false;
  down=null;tabDrop=null;dragging=false;dragFromMax=false;
  Capture=false;Invalidate();return true;
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  // OnMouseUp clears down before releasing capture, preserving normal drops.
  if(!Capture&&(down!=null||dragFromMax))CancelDrag();
 }
 protected override void OnMouseLeave(EventArgs e){hover=null;hoverClose=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  if(desk.ModalOpen){CancelDrag();return;}
  // A secondary button during an existing left-button operation must not
  // replace its pressed tab, open a menu, or close another tab mid-drag.
  if(e.Button!=MouseButtons.Left&&(down!=null||dragging||dragFromMax))return;
  var h=Hit(e.Location);
  if(e.Button==MouseButtons.Right){if(h?.Kind=="group")Edit(h.Group!,h.Box.Left);else MenuFor(h?.Tab??desk.active,e.X);return;}
  if(e.Button==MouseButtons.Middle&&h?.Tab!=null){desk.CloseOne(h.Tab);return;}
  if(e.Button!=MouseButtons.Left)return;
  if(h==null){
   var pos=PointToScreen(e.Location);
   long now=Environment.TickCount64;
   if(now-lastTime<SystemInformation.DoubleClickTime&&Math.Abs(pos.X-lastClick.X)<SystemInformation.DoubleClickSize.Width&&Math.Abs(pos.Y-lastClick.Y)<SystemInformation.DoubleClickSize.Height){
    lastTime=0;desk.MaximizeOrRestore();
   }else{
    lastTime=now;lastClick=pos;
    if(desk.WindowState==FormWindowState.Maximized){dragFromMax=true;Capture=true;return;}
    ReleaseCapture();
    SendMessage(desk.Handle,0xA1,(IntPtr)2,(IntPtr)((pos.Y<<16)|(pos.X&65535)));
   }
   return;
  }
  down=h;downX=e.X;tabDrop=null;Capture=true;
  if(h.Tab!=null&&e.X<h.Box.Right-U(29)){desk.SelectTab(h.Tab);down=h with {Tab=desk.active};}
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(desk.ModalOpen){CancelDrag();return;}
  if(e.Button!=MouseButtons.Left)return;
  dragFromMax=false;var d=down;var h=Hit(e.Location);var drop=dragging&&d?.Tab is FederWindow source?ResolveTabDrop(source,e.Location):null;down=null;tabDrop=null;Capture=false;
  if(dragging){
   dragging=false;
   if(d?.Kind=="group"&&d.Group!=null){
    var anchor=h?.Tab??(h?.Group!=null?desk.tabs.FirstOrDefault(t=>t.Group==h.Group):h?.Kind=="add"?desk.tabs.LastOrDefault():null);
    if(anchor!=null&&anchor.Group!=d.Group){
     var previous=items.Where(i=>i.Kind is "group" or "tab").ToList();
     desk.MoveGroup(d.Group,anchor,h!.Kind=="add"||e.X>=h.Box.Left+h.Box.Width/2);
     Arrange(false);slides.Clear();
     foreach(var item in items.Where(i=>i.Kind is "group" or "tab")){
      var prev=previous.FirstOrDefault(a=>a.Tab==item.Tab&&a.Group==item.Group);
      if(prev!=null)slides[(object?)item.Tab??item.Group!]=prev.Box.X-item.Box.X;
     }
     slideStart=Environment.TickCount64;animation.Start();
    }
   }else if(d?.Tab is FederWindow src&&drop!=null){
    desk.MoveTab(src,drop.Anchor,drop.After,drop.Group);
    Reveal();
   }
   Invalidate();return;
  }
  if(h==null||d==null||h.Kind!=d.Kind||h.Tab!=d.Tab||h.Group!=d.Group)return;
  switch(h.Kind){
   case "group":Toggle(h.Group!);break;
   case "tab":if(e.X>=h.Box.Right-U(29)&&downX>=d.Box.Right-U(29))desk.CloseOne(h.Tab!);break;
   case "min":desk.WindowState=FormWindowState.Minimized;break;
   case "max":desk.MaximizeOrRestore();break;
   case "quit":desk.Close();break;
   case "menu":MenuFor(desk.active,4,true);break;
   case "add":desk.AddBlank();break;
   default:offset+=U(180)*(h.Kind=="left"?-1:1);Arrange(false);Invalidate();break;
  }
 }
 internal void Toggle(TabGroup g){
  double current=Openness(g);g.Collapsed=!g.Collapsed;
  if(SystemInformation.IsMenuAnimationEnabled){
   motion[g]=(Environment.TickCount64,current);animation.Start();
  }
  Arrange(false);Invalidate();desk.Schedule();
 }
 internal void NewGroup(FederWindow t){
  int ordinal=desk.tabs.Where(t=>t.Group!=null).Select(t=>t.Group).Distinct().Count();int color=(10+ordinal*5)%Palette.Length;
  var g=new TabGroup{Name=FederLocale.T("Gruppe ")+(ordinal+1),ColorIndex=color};
  desk.PreserveGroup(t);t.Group=g;
  int index=desk.tabs.IndexOf(t);
  if(index>0&&index+1<desk.tabs.Count&&desk.tabs[index-1].Group!=null&&desk.tabs[index-1].Group==desk.tabs[index+1].Group){
    var prior=desk.tabs[index-1].Group;desk.tabs.Remove(t);desk.tabs.Insert(desk.tabs.FindLastIndex(v=>v.Group==prior)+1,t);
  }
  Reveal();desk.Schedule();Edit(g,items.FirstOrDefault(i=>i.Group==g)?.Box.Left??6);
 }
 ContextMenuStrip Popup(){
  var m=new ContextMenuStrip{BackColor=surface,ForeColor=fg,ShowImageMargin=false,Font=Font,Padding=new Padding(6),Renderer=new MenuPaint(hoverFill,line)};
  m.Closed+=(_,_)=>BeginInvoke(new Action(()=>m.Dispose()));return m;
 }
 sealed class MenuPaint(Color over,Color border):ToolStripProfessionalRenderer{
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   if(e.Item.Selected){using var fill=new SolidBrush(over);e.Graphics.FillRectangle(fill,new Rectangle(Point.Empty,e.Item.Size));}
  }
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)=>ControlPaint.DrawBorder(e.Graphics,e.AffectedBounds,border,ButtonBorderStyle.Solid);
 }
 void MenuFor(FederWindow? t,int x,bool all=false){
  if(t==null)return;
  var menu=Popup();
  void Add(string text,Action f){
    var b=menu.Items.Add(text.Replace("&","&&"),null,(_,_)=>f());b.ForeColor=fg;b.Padding=new Padding(10,6,10,6);
  }
  Add(FederLocale.T("Neuer Tab    Strg+T"),desk.AddBlank);
  Add(FederLocale.T("Neue Gruppe    Strg+G"),()=>NewGroup(t));
  if(t.Group!=null){Add(FederLocale.T("Gruppe bearbeiten"),()=>Edit(t.Group,x));Add(FederLocale.T("Aus Gruppe lösen"),()=>desk.Assign(t,null));}
  foreach(var group in desk.tabs.Select(v=>v.Group).OfType<TabGroup>().Distinct().Where(v=>v!=t.Group)){
   Add(FederLocale.T("Zu  ")+group.Name,()=>desk.Assign(t,group));
  }
  Add(FederLocale.T("Tab schließen    Strg+W"),()=>desk.CloseOne(t));
  Add(FederLocale.T("Tab wieder öffnen"),()=>desk.Shortcut("reopen"));
  if(all)foreach(var v in desk.tabs)Add((v==desk.active?"✓  ":"    ")+(Path.GetFileName(v.FilePath)??FederLocale.T("Neuer Tab")),()=>desk.SelectTab(v));
  menu.Show(this,new Point(x,Height));
 }
 internal void Edit(TabGroup g,int x){
  var pop=new Form{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,BackColor=surface,ForeColor=fg,ClientSize=new Size(U(307),U(215)),KeyPreview=true};
  var origin=PointToScreen(new Point(x,Height));var work=Screen.FromPoint(origin).WorkingArea;
  pop.Location=new Point(Math.Clamp(origin.X,work.Left,work.Right-pop.Width),Math.Min(origin.Y,work.Bottom-pop.Height));
  var name=new TextBox{Text=g.Name,MaxLength=48,BorderStyle=BorderStyle.None,BackColor=pop.BackColor,ForeColor=fg,Font=new Font("Segoe UI",11),Bounds=new Rectangle(U(21),U(20),U(265),U(24))};
  pop.Controls.Add(name);
  name.TextChanged+=(_,_)=>{var value=name.Text.Trim();if(value.Length==0||value==g.Name)return;g.Name=value;Reveal();desk.Schedule();};
  pop.Paint+=(_,e)=>{
   var gr=e.Graphics;gr.SmoothingMode=SmoothingMode.AntiAlias;
   using var pen=new Pen(accentLine,Math.Max(1,U(1)));using var box=new GraphicsPath();
   box.AddArc(U(12),U(12),U(16),U(16),180,90);box.AddArc(U(278),U(12),U(16),U(16),270,90);
   box.AddArc(U(278),U(32),U(16),U(16),0,90);box.AddArc(U(12),U(32),U(16),U(16),90,90);box.CloseFigure();gr.DrawPath(pen,box);
   for(int i=0;i<Palette.Length;i++){
    using var fill=new SolidBrush(Palette[i]);int r=U(i==g.ColorIndex?6:10),xx=U(34+34*(i%8)),yy=U(70+30*(i/8));
    gr.FillEllipse(fill,xx-r,yy-r,r*2,r*2);pen.Color=Color.FromArgb(120,255,255,255);gr.DrawEllipse(pen,xx-r,yy-r,r*2,r*2);if(i==g.ColorIndex){pen.Color=accentLine;gr.DrawEllipse(pen,xx-U(10),yy-U(10),U(20),U(20));}
   }
  };
  pop.MouseDown+=(_,e)=>{int n=(e.X-U(17))/U(34)+(e.Y<U(85)?0:8);if(e.X>=U(17)&&e.X<U(289)&&e.Y>U(55)&&e.Y<U(115)&&n>=0&&n<16){g.ColorIndex=n;pop.Invalidate();Invalidate();desk.Schedule();}};
  void ActionButton(string label,int y,Action action){
   var b=new Button{Text=label,Bounds=new Rectangle(U(10),U(y),U(287),U(28)),ForeColor=fg,FlatStyle=FlatStyle.Flat,Font=Font,TextAlign=ContentAlignment.MiddleLeft};
   b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=hoverFill;
   b.Click+=(_,_)=>{pop.Close();action();};pop.Controls.Add(b);
  }
  ActionButton(FederLocale.T("Neuer Tab in Gruppe"),122,()=>{desk.AddBlank();desk.Assign(desk.active!,g);});
  ActionButton(g.Collapsed?FederLocale.T("Gruppe aufklappen"):FederLocale.T("Gruppe zuklappen"),151,()=>Toggle(g));
  ActionButton(FederLocale.T("Gruppe auflösen"),180,()=>desk.Split(g));
  pop.KeyDown+=(_,e)=>{if(e.KeyCode is Keys.Enter or Keys.Escape){e.SuppressKeyPress=true;pop.Close();}};
  pop.Deactivate+=(_,_)=>{if(!pop.IsDisposed&&pop.Visible)pop.BeginInvoke(new Action(()=>{
   if(pop.IsDisposed||pop.ContainsFocus)return;
   // External Alt-Tab is not an in-app dismissal. The existing owner/modeless
   // window remains alive; never re-activate it or bring it above another app.
   var foreground=GetForegroundWindow();
   if(foreground!=IntPtr.Zero&&foreground!=pop.Handle&&GetWindowThreadProcessId(foreground,out uint pid)!=0&&pid==(uint)Environment.ProcessId)pop.Close();
  }));};
  pop.Show(desk);name.Focus();name.SelectAll();
 }
 protected override void OnDragEnter(DragEventArgs e){if(e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;}
 protected override void OnDragDrop(DragEventArgs e){
  var g=Hit(PointToClient(new(e.X,e.Y)))?.Group;
  if(e.Data?.GetData(DataFormats.FileDrop) is string[] files)desk.OpenBatch(files.Where(f=>f.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)),g);
 }
 protected override void OnPaint(PaintEventArgs e){
  var gr=e.Graphics;gr.SmoothingMode=SmoothingMode.AntiAlias;
  int cy=Height/2;
  using var pen=new Pen(fg,Math.Max(1,DeviceDpi/85f));
  void Round(Rectangle r,Color color,int radius){
   int d=radius*2;using var path=new GraphicsPath();using var brush=new SolidBrush(color);
   path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();gr.FillPath(brush,path);
  }
  void Label(string s,Rectangle r,Color color)=>TextRenderer.DrawText(gr,s,Font,r,color,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.PreserveGraphicsClipping);
  foreach(var item in items){
   var r=item.Box;
   if(((object?)item.Tab??item.Group) is object key&&slides.TryGetValue(key,out var slideX))
    r.X+=(int)(slideX*Math.Pow(Math.Max(0,1-(Environment.TickCount64-slideStart)/160d),3));
   int x=r.Left,w=r.Width,m=x+w/2,z=U(5);var g=item.Group;bool hot=hover==item;
   if(dragging&&down?.Kind=="group"&&hot&&item.Kind is ("tab" or "group")){
    int mark=PointToClient(Cursor.Position).X<m?r.Left:r.Right-2;
    gr.FillRectangle(Brushes.Aquamarine,mark,U(6),U(2),Height-U(12));
   }
   pen.Color=fg;
   if(item.Kind is "tab" or "group")gr.SetClip(new Rectangle(left,0,right-left,Height));
   if(item.Kind=="group"){
    var chip=new Rectangle(x+U(3),cy-U(11),w-U(6),U(22));
    var accent=g!.Tint();
    // The assigned subject colour now tints the entire compact chip.
    static Color Mix(Color a,Color b,double n)=>Color.FromArgb((int)Math.Round(a.R+(b.R-a.R)*n),(int)Math.Round(a.G+(b.G-a.G)*n),(int)Math.Round(a.B+(b.B-a.B)*n));
    static double Linear(int c){double x=c/255d;return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);}
    var fill=Mix(surface,accent,hot ? .83 : .68);
    double lum=.2126*Linear(fill.R)+.7152*Linear(fill.G)+.0722*Linear(fill.B);
    var ink=lum>.179?Color.Black:Color.White;
    Round(chip,fill,U(5));
    Label(g.Name,new(x+U(8),chip.Y,w-U(30),chip.Height),ink);
    int cx=r.Right-U(14),a=U(4);double angle=Openness(g)*Math.PI/2;
    Point Arrow(int u,int v)=>new(cx+(int)Math.Round(u*Math.Cos(angle)-v*Math.Sin(angle)),cy+(int)Math.Round(v*Math.Cos(angle)+u*Math.Sin(angle)));
    using var arrowPen=new Pen(ink,Math.Max(1.2f,U(2))){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
    gr.DrawLines(arrowPen,new[]{Arrow(-a/2,-a),Arrow(a/2,0),Arrow(-a/2,a)});
    if(g.Collapsed&&desk.active?.Group==g){using var brush=new SolidBrush(accent);gr.FillRectangle(brush,x+U(9),Height-U(3),w-U(18),U(2));}
   }else if(item.Tab is FederWindow t){
    if(w<U(12)){gr.ResetClip();continue;}
    gr.IntersectClip(r);
    if(t==desk.active||hot)Round(new(x+1,U(4),w-2,Height+U(5)),t==desk.active?sel:hoverFill,U(6));
    else{pen.Color=line;gr.DrawLine(pen,r.Right-1,cy-U(8),r.Right-1,cy+U(8));}
    if(g!=null){using var brush=new SolidBrush(g.Tint());gr.FillRectangle(brush,x,Height-U(3),w,U(2));}
    
    int l=x+U(12);pen.Color=fg;
    if(t.FilePath==null){
     pen.Color=accentLine;gr.DrawLines(pen,new[]{new Point(l,cy+7),new(l+4,cy-5),new(l+14,cy-8),new(l+11,cy+3),new(l,cy+7)});gr.DrawLine(pen,l,cy+7,l+8,cy-1);
    }else{
     pen.Color=t==desk.active?fg:muted;
     gr.DrawLines(pen,new[]{new Point(l,cy-U(8)),new Point(l+U(8),cy-U(8)),new Point(l+U(13),cy-U(3)),new Point(l+U(13),cy+U(8)),new Point(l,cy+U(8)),new Point(l,cy-U(8))});
     gr.DrawLines(pen,new[]{new Point(l+U(8),cy-U(8)),new Point(l+U(8),cy-U(3)),new Point(l+U(13),cy-U(3))});
    }
    if(w<U(75)){gr.ResetClip();continue;}
    TextRenderer.DrawText(gr,Path.GetFileName(t.FilePath)??FederLocale.T("Neuer Tab"),Font,new Rectangle(x+U(34),U(3),w-U(65),Height-U(3)),fg,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.PreserveGraphicsClipping);
    m=r.Right-U(16);z=U(4);pen.Color=fg;
    if(hot&&hoverClose)Round(new Rectangle(m-U(10),cy-U(10),U(20),U(20)),light?Color.FromArgb(215,223,221):Color.FromArgb(70,80,84),U(5));
    if(t.Changed&&!hot)gr.FillEllipse(Brushes.Aquamarine,m-z,cy-z,2*z,2*z);
    else{gr.DrawLine(pen,m-z,cy-z,m+z,cy+z);gr.DrawLine(pen,m+z,cy-z,m-z,cy+z);}
   }else{
    if(hot)Round(new(x+1,2,w-2,Height-4),item.Kind=="quit"?Color.Firebrick:hoverFill,4);
    if(hot&&item.Kind=="quit")pen.Color=Color.White;
    switch(item.Kind){
     case "add":gr.DrawLine(pen,m-U(7),cy,m+U(7),cy);gr.DrawLine(pen,m,cy-U(7),m,cy+U(7));break;
     case "min":gr.DrawLine(pen,m-z,cy,m+z,cy);break;
     case "max":
       if(desk.WindowState==FormWindowState.Maximized){gr.DrawRectangle(pen,m-z+2,cy-z-2,z*2,z*2);using var b=new SolidBrush(hot?sel:bg);gr.FillRectangle(b,m-z,cy-z+1,2*z,2*z);}
       gr.DrawRectangle(pen,m-z,cy-z+1,z*2,z*2);break;
     case "quit":gr.DrawLine(pen,m-z,cy-z,m+z,cy+z);gr.DrawLine(pen,m+z,cy-z,m-z,cy+z);break;
     case "menu":gr.DrawLines(pen,new Point[]{new(m-z,cy-2),new(m,cy+3),new(m+z,cy-2)});break;
     default:
       int direction=item.Kind=="left"?-1:1;
       using(var chevron=new Pen(fg,Math.Max(1.2f,U(2))){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        gr.DrawLines(chevron,new[]{new Point(m-direction*U(2),cy-U(5)),new Point(m+direction*U(2),cy),new Point(m-direction*U(2),cy+U(5))});
       break;
    }
   }
   gr.ResetClip();
  }
  if(dragging&&tabDrop is TabDrop drop){
   // Paint after all tabs, so the marker cannot be covered by a neighbor.
   int x=Math.Clamp(drop.MarkerX,left,right-1);
   int width=Math.Max(U(3),2);
   using var brush=new SolidBrush(drop.Group?.Tint()??accentLine);
   gr.SetClip(new Rectangle(left,0,right-left,Height));
   gr.FillRectangle(brush,x-width/2,U(6),width,Height-U(12));
   gr.ResetClip();
  }
 }
}

