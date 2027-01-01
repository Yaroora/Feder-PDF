using System.Drawing.Drawing2D;

internal sealed class FederUpdateDialog : Form {
    readonly Label brand=new(), heading=new(), body=new(), detail=new();
    readonly Button dismiss=new(), primary=new(), secondary=new();
    readonly CheckBox skip=new();readonly bool showSkip;
    internal bool SkipUpdate=>showSkip&&skip.Checked;
    readonly FederProgress bar;
    readonly bool transfer;
    readonly Color ink, muted, accent, outline, surface, buttonInk;
    bool busy, completed, cancelling;
    internal event Action? CancelRequested;
    internal FederUpdateDialog(Form owner,string title,string description,string action,string? alternative=null,bool progress=false,bool skipOption=false,bool skipInitially=false){
        transfer=progress;busy=progress;showSkip=skipOption&&!progress;
        bool dark=owner.BackColor.GetBrightness()<0.52f;
        BackColor=dark?Color.FromArgb(22,30,35):Color.FromArgb(250,252,251);
        ink=dark?Color.FromArgb(229,239,237):Color.FromArgb(26,42,39);
        muted=dark?Color.FromArgb(169,187,183):Color.FromArgb(70,92,85);
        accent=dark?Color.FromArgb(151,226,201):Color.FromArgb(24,100,83);
        outline=dark?Color.FromArgb(64,88,84):Color.FromArgb(177,200,191);
        surface=dark?Color.FromArgb(32,46,50):Color.FromArgb(232,241,238);
        buttonInk=dark?Color.FromArgb(15,40,33):Color.White;
        ForeColor=ink; Text=FederLocale.T("Feder PDF – Update");
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterParent;
        ShowInTaskbar=false; AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",10f); DoubleBuffered=true; KeyPreview=true;
        AccessibleName=Text; AccessibleRole=AccessibleRole.Dialog;
        SetupLabel(brand,Text,10f,FontStyle.Bold,muted);
        SetupLabel(heading,title,17f,FontStyle.Bold,accent);
        SetupLabel(body,description,10.5f,FontStyle.Regular,ink);
        SetupLabel(detail,"",9.5f,FontStyle.Regular,muted);
        SetupButton(dismiss,"×",false);dismiss.AccessibleName=FederLocale.T("Schliessen");
        dismiss.Click+=(_,_)=>RequestDismiss();
        SetupButton(primary,action,!progress);primary.Click+=(_,_)=>{if(busy)RequestDismiss();else {DialogResult=DialogResult.OK;Close();}};
        SetupButton(secondary,alternative??"",false);secondary.Visible=alternative!=null;
        secondary.Click+=(_,_)=>RequestDismiss();
        skip.Text=FederLocale.T("Dieses Update überspringen");skip.AccessibleName=skip.Text;skip.AutoSize=false;skip.Checked=skipInitially;
        skip.Visible=showSkip;skip.FlatStyle=FlatStyle.Flat;skip.BackColor=BackColor;skip.ForeColor=ink;
        skip.FlatAppearance.BorderColor=outline;skip.FlatAppearance.CheckedBackColor=surface;skip.UseVisualStyleBackColor=false;
        bar=new FederProgress(accent,surface){Visible=progress,TabStop=false,AccessibleName=title};
        AcceptButton=progress?null:primary;
        Controls.AddRange(new Control[]{brand,heading,body,detail,bar,dismiss,skip,secondary,primary});
        dismiss.TabIndex=0;skip.TabIndex=1;secondary.TabIndex=2;primary.TabIndex=3;
        detail.Visible=progress;
        FormClosing+=(_,e)=>{if(busy&&!completed){e.Cancel=true;RequestDismiss();}};
        DpiChanged+=(_,_)=>LayoutContent();
        HandleCreated+=(_,_)=>LayoutContent();
        Shown+=(_,_)=>{LayoutContent();if(primary.CanFocus)primary.Focus();};
        LayoutContent(owner);
    }
    void SetupLabel(Label label,string value,float size,FontStyle style,Color color){
        label.Text=value;label.Font=new Font("Segoe UI",size,style);label.ForeColor=color;
        label.BackColor=Color.Transparent;label.AutoSize=false;label.UseMnemonic=false;
    }
    void SetupButton(Button button,string value,bool emphasized){
        button.Text=value;button.UseMnemonic=false;button.Font=new Font("Segoe UI",10f,FontStyle.Bold);
        button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderColor=outline;
        button.FlatAppearance.BorderSize=emphasized?0:1;
        button.BackColor=emphasized?accent:surface;button.ForeColor=emphasized?buttonInk:ink;
        button.FlatAppearance.MouseOverBackColor=emphasized?ControlPaint.Light(accent,.12f):ControlPaint.Light(surface,.15f);
        button.FlatAppearance.MouseDownBackColor=emphasized?ControlPaint.Dark(accent,.1f):ControlPaint.Dark(surface,.03f);
        button.UseVisualStyleBackColor=false;
    }
    int Dip(int x)=>Math.Max(1,(int)Math.Round(x*DeviceDpi/96d));
    int HeightFor(Label label,int width)=>Math.Max(Dip(20),TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,width),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(4));
    int ButtonWidth(Button button)=>Math.Max(Dip(112),TextRenderer.MeasureText(button.Text,button.Font).Width+Dip(26));
    void LayoutContent(Form? owner=null){
        var screen=Screen.FromControl(owner??Owner??this).WorkingArea;
        int margin=Dip(24), gap=Dip(12);
        int width=Math.Min(Dip(540),Math.Max(Dip(240),screen.Width-Dip(40)));
        int available=width-margin*2, y=Dip(16);
        dismiss.SetBounds(width-margin-Dip(32),y,Dip(32),Dip(32));
        brand.SetBounds(margin,y+Dip(4),Math.Max(1,available-Dip(48)),Dip(28));
        y+=Dip(48);
        heading.SetBounds(margin,y,available,HeightFor(heading,available));y=heading.Bottom+Dip(8);
        body.SetBounds(margin,y,available,HeightFor(body,available));y=body.Bottom+gap;
        if(transfer){
            detail.SetBounds(margin,y,available,HeightFor(detail,available));y=detail.Bottom+Dip(8);
            bar.SetBounds(margin,y,available,Dip(12));y=bar.Bottom+Dip(16);
        }
        if(showSkip){
            int checkboxHeight=Math.Max(Dip(26),TextRenderer.MeasureText(skip.Text,skip.Font,new Size(Math.Max(1,available-Dip(30)),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(6));
            skip.SetBounds(margin,y,available,checkboxHeight);y=skip.Bottom+gap;
        }
        int bw1=Math.Min(available,ButtonWidth(primary)),bw2=Math.Min(available,ButtonWidth(secondary));
        int bh=Dip(42);
        bool hasSecond=secondary.Visible||!string.IsNullOrEmpty(secondary.Text);
        if(hasSecond&&bw1+bw2+gap>available){
            primary.SetBounds(margin,y,available,bh);
            secondary.SetBounds(margin,primary.Bottom+Dip(8),available,bh);
            y=secondary.Bottom;
        } else{
            primary.SetBounds(width-margin-bw1,y,bw1,bh);
            if(hasSecond)secondary.SetBounds(primary.Left-gap-bw2,y,bw2,bh);
            y=primary.Bottom;
        }
        FederPrompt.RoundControl(primary,Dip(7));if(hasSecond)FederPrompt.RoundControl(secondary,Dip(7));FederPrompt.RoundControl(dismiss,Dip(7));ClientSize=new Size(width,y+margin);
        Invalidate();
    }
    internal void SetStage(string title,string description,string status="",double? actual=null){
        if(IsDisposed||cancelling||completed)return;
        heading.Text=title;body.Text=description;detail.Text=status;bar.AccessibleName=title;
        if(actual.HasValue)bar.SetActual(actual.Value);else bar.SetIndeterminate();
        LayoutContent();
    }
    void RequestDismiss(){
        if(busy&&!completed){
            if(cancelling)return;cancelling=true;
            primary.Enabled=false;dismiss.Enabled=false;
            primary.Text=FederLocale.T("Abbruch läuft …");
            LayoutContent();CancelRequested?.Invoke();return;
        }
        DialogResult=DialogResult.Cancel;Close();
    }
    internal void Complete(){completed=true;busy=false;Close();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==Keys.Escape){RequestDismiss();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);if(Width<2||Height<2)return;
        using var path=Rounded(new Rectangle(0,0,Width,Height),Dip(12));var previous=Region;Region=new Region(path);previous?.Dispose();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=Rounded(new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1)),Dip(12));
        using var pen=new Pen(outline,1);e.Graphics.DrawPath(pen,path);
    }
    internal static GraphicsPath Rounded(Rectangle bounds,int radius){
        var path=new GraphicsPath();int d=Math.Min(Math.Min(bounds.Width,bounds.Height),radius*2);
        if(d<2){path.AddRectangle(bounds);return path;}
        path.AddArc(bounds.X,bounds.Y,d,d,180,90);
        path.AddArc(bounds.Right-d,bounds.Y,d,d,270,90);
        path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
        path.AddArc(bounds.X,bounds.Bottom-d,d,d,90,90);path.CloseFigure();return path;
    }
    internal static void Notice(Form owner,string title,string text){
        using var dlg=new FederUpdateDialog(owner,title,text,FederLocale.T("OK"));
        dlg.ShowDialog(owner);
    }
    sealed class FederProgress:Control {
        readonly Color fill, track;
        readonly System.Windows.Forms.Timer timer=new(){Interval=16};
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        double from,shown,target;long started;bool indeterminate=true;
        internal FederProgress(Color fill,Color track){
            this.fill=fill;this.track=track;AccessibleRole=AccessibleRole.ProgressBar;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            timer.Tick+=(_,_)=>{Advance();if(Visible)Invalidate();};timer.Start();
        }
        void Advance(){
            if(indeterminate)return;
            var t=Math.Clamp((clock.ElapsedMilliseconds-started)/180d,0,1);
            shown=Math.Clamp(from+(target-from)*t*t*(3-2*t),0,target);
        }
        internal void SetActual(double value){
            Advance();value=Math.Clamp(value,0,100);
            if(indeterminate){shown=0;target=0;}
            indeterminate=false;if(value<=target)return;
            from=shown;target=value;started=clock.ElapsedMilliseconds;Invalidate();
        }
        internal void SetIndeterminate(){indeterminate=true;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            int width=Width-1, height=Height-1;if(width<=0||height<=0)return;
            var area=new Rectangle(0,0,width,height);
            using var clip=Rounded(area,height/2);using var bg=new SolidBrush(track);using var fg=new SolidBrush(fill);
            e.Graphics.FillPath(bg,clip);e.Graphics.SetClip(clip);
            if(indeterminate){
                double phase=(clock.ElapsedMilliseconds%1500)/1500d;
                int segment=Math.Max(1,width/4);
                int x=(int)((width+segment)*phase)-segment;e.Graphics.FillRectangle(fg,x,0,segment,height);
            } else {int painted=(int)Math.Floor(width*shown/100d);if(painted>0)e.Graphics.FillRectangle(fg,0,0,painted,height);}
        }
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    }
}
