#if TEST
// Historical native-dialog regression only; release updater now uses the inline Feder UI.
using System.Drawing.Drawing2D;

internal sealed class FederUpdateDialog : Form {
    readonly Label heading=new(), body=new(), detail=new(), percentage=new();
    readonly Button dismiss=new(), primary=new(), secondary=new();
    readonly CheckBox skip=new();readonly bool showSkip;
    internal bool SkipUpdate=>showSkip&&skip.Checked;
    readonly FederProgress bar;
    readonly bool transfer;
    readonly FederDialogPalette palette;
    int headerDivider,footerDivider;
    bool busy, completed, cancelling;
    internal event Action? CancelRequested;
    internal FederUpdateDialog(Form owner,string title,string description,string action,string? alternative=null,bool progress=false,bool skipOption=false,bool skipInitially=false){
        transfer=progress;busy=progress;showSkip=skipOption&&!progress;
        bool dark=owner.BackColor.GetBrightness()<0.52f;
        palette=new FederDialogPalette(dark);BackColor=palette.Surface;
        ForeColor=palette.Text;Text=FederLocale.T("Feder PDF \u2013 Update");
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.CenterParent;
        ShowInTaskbar=false; AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",10f); DoubleBuffered=true; KeyPreview=true;
        AccessibleName=Text; AccessibleRole=AccessibleRole.Dialog;
        SetupLabel(heading,title,12.5f,FontStyle.Bold,palette.Text);
        SetupLabel(body,description,10f,FontStyle.Regular,palette.Text);
        SetupLabel(detail,"",9f,FontStyle.Regular,palette.Muted);
        SetupLabel(percentage,"",9f,FontStyle.Regular,palette.Text);percentage.TextAlign=ContentAlignment.MiddleRight;
        palette.CloseButton(dismiss);dismiss.AccessibleName=FederLocale.T("Schliessen");
        dismiss.Click+=(_,_)=>RequestDismiss();
        palette.Button(primary,action,!progress);primary.Click+=(_,_)=>{if(busy)RequestDismiss();else {DialogResult=DialogResult.OK;Close();}};
        palette.Button(secondary,alternative??"",false);secondary.Visible=alternative!=null;
        secondary.Click+=(_,_)=>RequestDismiss();
        skip.Text=FederLocale.T("Dieses Update überspringen");skip.AccessibleName=skip.Text;skip.AutoSize=false;skip.Checked=skipInitially;
        skip.Visible=showSkip;skip.FlatStyle=FlatStyle.Flat;skip.BackColor=BackColor;skip.ForeColor=palette.Text;
        skip.FlatAppearance.BorderColor=palette.Strong;skip.FlatAppearance.CheckedBackColor=palette.Raised;skip.UseVisualStyleBackColor=false;
        bar=new FederProgress(palette.Accent,palette.Raised){Visible=progress,TabStop=false,AccessibleName=title};
        AcceptButton=progress?null:primary;
        Controls.AddRange(new Control[]{heading,body,detail,percentage,bar,dismiss,skip,secondary,primary});
        dismiss.TabIndex=0;skip.TabIndex=1;secondary.TabIndex=2;primary.TabIndex=3;
        detail.Visible=progress;percentage.Visible=progress;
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
    int Dip(int x)=>Math.Max(1,(int)Math.Round(x*DeviceDpi/96d));
    int HeightFor(Label label,int width)=>Math.Max(Dip(20),TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,width),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(4));
    int ButtonWidth(Button button)=>Math.Max(Dip(86),TextRenderer.MeasureText(button.Text,button.Font).Width+Dip(24));
    void LayoutContent(Form? owner=null){
        var screen=Screen.FromControl(owner??Owner??this).WorkingArea;
        int margin=Dip(20),gap=Dip(8),width=Math.Min(Dip(480),Math.Max(Dip(240),screen.Width-Dip(24)));
        int available=width-margin*2,headWidth=Math.Max(1,available-Dip(40));
        int headHeight=HeightFor(heading,headWidth),headerHeight=Math.Max(Dip(50),headHeight+Dip(20));
        dismiss.SetBounds(width-margin-Dip(30),(headerHeight-Dip(30))/2,Dip(30),Dip(30));
        heading.SetBounds(margin,(headerHeight-headHeight)/2,headWidth,headHeight);
        headerDivider=headerHeight;
        int y=headerHeight+Dip(16);
        body.SetBounds(margin,y,available,HeightFor(body,available));y=body.Bottom+gap;
        if(transfer){
            int pctWidth=string.IsNullOrEmpty(percentage.Text)?0:Math.Max(Dip(42),TextRenderer.MeasureText(percentage.Text,percentage.Font).Width+Dip(4));
            int pctHeight=Math.Max(Dip(20),HeightFor(percentage,Math.Max(1,pctWidth)));
            bar.SetBounds(margin,y+(pctHeight-Dip(7))/2,Math.Max(1,available-(pctWidth>0?pctWidth+gap:0)),Dip(7));
            if(pctWidth>0)percentage.SetBounds(width-margin-pctWidth,y,pctWidth,pctHeight);
            y+=pctHeight;
            if(!string.IsNullOrWhiteSpace(detail.Text)){
                detail.SetBounds(margin,y,available,HeightFor(detail,available));y=detail.Bottom;
            }
            y+=gap;
        }
        if(showSkip){
            int checkboxHeight=Math.Max(Dip(24),TextRenderer.MeasureText(skip.Text,skip.Font,new Size(Math.Max(1,available-Dip(30)),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(6));
            skip.SetBounds(margin,y,available,checkboxHeight);y=skip.Bottom+gap;
        }
        footerDivider=y+Dip(7);y=footerDivider+Dip(12);
        int bw1=Math.Min(available,ButtonWidth(primary)),bw2=Math.Min(available,ButtonWidth(secondary)),bh=Dip(34);
        bool hasSecond=secondary.Visible||!string.IsNullOrEmpty(secondary.Text);
        if(hasSecond&&bw1+bw2+gap>available){
            secondary.SetBounds(margin,y,available,bh);
            primary.SetBounds(margin,secondary.Bottom+gap,available,bh);
            y=primary.Bottom;
        }else{
            primary.SetBounds(width-margin-bw1,y,bw1,bh);
            if(hasSecond)secondary.SetBounds(primary.Left-gap-bw2,y,bw2,bh);
            y=primary.Bottom;
        }
        FederPrompt.RoundControl(primary,Dip(7));if(hasSecond)FederPrompt.RoundControl(secondary,Dip(7));
        FederPrompt.RoundControl(dismiss,Dip(7));ClientSize=new Size(width,y+Dip(12));Invalidate();
    }
    internal void SetStage(string title,string description,string status="",double? actual=null){
        if(IsDisposed||cancelling||completed)return;
        heading.Text=title;body.Text=description;bar.AccessibleName=title;
        // Keep actual progress and byte counts separate. Never add a decorative separator.
        percentage.Text=actual.HasValue?Math.Floor(Math.Clamp(actual.Value,0,100)).ToString()+"%":"";
        detail.Text=status;
        if(actual.HasValue&&!string.IsNullOrEmpty(status)){
            var split=status.IndexOfAny(new[]{'·','•'});
            if(split>=0)detail.Text=status[(split+1)..].Trim();
            else if(string.Equals(status.Trim(),percentage.Text,StringComparison.Ordinal))detail.Text="";
        }
        if(actual.HasValue)bar.SetActual(actual.Value);else bar.SetIndeterminate();
        LayoutContent();
    }
    void RequestDismiss(){
        if(busy&&!completed){
            if(cancelling)return;cancelling=true;
            primary.Enabled=false;dismiss.Enabled=false;
            primary.Text=FederLocale.T("Abbruch läuft …").TrimEnd('\u2026','.',' ');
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
        base.OnPaint(e);palette.Paint(e.Graphics,ClientSize,headerDivider,footerDivider,Dip(12));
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
        FederPrompt.Show(owner,text,title);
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
#endif
