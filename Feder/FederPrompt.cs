using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

/* Keep the WinForms fallback on the exact same design tokens as studio.css.
   The installer shares these tokens too, without relying on WebView2. */
internal sealed class FederDialogPalette {
    internal readonly Color Surface,Top,Raised,Field,Hover,Line,Strong,Text,Muted,Accent,AccentHover,On;
    internal FederDialogPalette(bool dark){
        Surface=dark?Hex("#202a2e"):Color.White;
        Top=dark?Hex("#182226"):Hex("#f4f8f6");
        Raised=dark?Hex("#263237"):Hex("#f1f6f4");
        Field=dark?Hex("#192327"):Hex("#f6f9f8");
        Hover=dark?Hex("#2d3b40"):Hex("#e6efeb");
        Line=dark?Hex("#36464b"):Hex("#d1dfd9");
        Strong=dark?Hex("#586e72"):Hex("#7c9892");
        Text=dark?Hex("#eef5f3"):Hex("#172b29");
        Muted=dark?Hex("#acbebb"):Hex("#506862");
        Accent=dark?Hex("#99e3c9"):Hex("#166955");
        AccentHover=dark?Hex("#b6f2de"):Hex("#115846");
        On=dark?Hex("#122e28"):Color.White;
    }
    static Color Hex(string value){return ColorTranslator.FromHtml(value);}
    internal void Button(Button button,string label,bool emphasized,float fontSize=9.5f){
        button.Text=label;button.AccessibleName=label;button.UseMnemonic=false;
        button.Font=new Font("Segoe UI",fontSize,FontStyle.Regular);
        button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderColor=Line;button.FlatAppearance.BorderSize=0;
        button.BackColor=emphasized?Accent:Raised;button.ForeColor=emphasized?On:Text;
        button.FlatAppearance.MouseOverBackColor=emphasized?AccentHover:Hover;
        button.FlatAppearance.MouseDownBackColor=emphasized?AccentHover:Hover;
        button.UseVisualStyleBackColor=false;
    }
    internal void CloseButton(Button button){
        Button(button,"×",false,13f);
        button.BackColor=Surface;button.ForeColor=Muted;
        button.FlatAppearance.BorderSize=0;button.TabStop=false;
        button.FlatAppearance.MouseOverBackColor=Hover;button.FlatAppearance.MouseDownBackColor=Hover;
    }
    internal void Paint(Graphics g,Size size,int header,int footer,int radius){
        if(size.Width<2||size.Height<2)return;
        using(var fill=new SolidBrush(Top)){
            if(footer>0&&footer<size.Height)g.FillRectangle(fill,0,footer,size.Width,size.Height-footer);
        }
        using(var pen=new Pen(Line)){
            if(header>0)g.DrawLine(pen,0,header,size.Width,header);
            if(footer>header)g.DrawLine(pen,0,footer,size.Width,footer);
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=FederPrompt.Round(new Rectangle(0,0,Math.Max(1,size.Width-1),Math.Max(1,size.Height-1)),radius))
        using(var pen=new Pen(Line,1))g.DrawPath(pen,path);
    }
}
internal sealed class FederPrompt : Form {
    readonly Label heading=new Label(), body=new Label();
    readonly TextBox longBody=new TextBox(), input=new TextBox();
    readonly Button close=new Button();
    readonly List<Button> actions=new List<Button>();
    readonly FederDialogPalette palette;
    int headerDivider,footerDivider;
    readonly bool hasInput;
    readonly Control parent;
    internal string InputText { get { return input.Text; } }
    internal Button InitialAction { get; private set; }
    internal static string T(string value) {
#if FEDER_SETUP
        return value;
#else
        return FederLocale.T(value);
#endif
    }
    internal FederPrompt(Control owner,string title,string description,string primary, DialogResult primaryResult,
        string secondary=null, DialogResult secondaryResult=DialogResult.Cancel,string third=null,
        DialogResult thirdResult=DialogResult.Cancel,string value=null,bool safeDefault=true) {
        parent=owner;
        Form ownerForm=owner==null?null:owner.FindForm();
        bool dark=ownerForm==null || ownerForm.BackColor.GetBrightness()<0.52f;
        palette=new FederDialogPalette(dark);BackColor=palette.Surface;
        ForeColor=palette.Text;Text=title;AccessibleName=title;AccessibleRole=AccessibleRole.Dialog;
        FormBorderStyle=FormBorderStyle.None;StartPosition=ownerForm==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
        ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;
        Font=new Font("Segoe UI",10f);
        LabelStyle(heading,title=="Feder PDF"?T("Hinweis"):title,12.5f,FontStyle.Bold,palette.Text);
        LabelStyle(body,description??"",10f,FontStyle.Regular,palette.Text);
        longBody.Multiline=true;longBody.ReadOnly=true;longBody.ScrollBars=ScrollBars.Vertical;longBody.WordWrap=true;
        longBody.BorderStyle=BorderStyle.FixedSingle;longBody.Font=body.Font;longBody.BackColor=palette.Field;longBody.ForeColor=palette.Text;
        longBody.Text=body.Text;longBody.AccessibleName=T("Meldung");longBody.TabStop=false;
        hasInput=value!=null;
        input.Text=value??"";input.BackColor=palette.Field;input.ForeColor=palette.Text;input.BorderStyle=BorderStyle.FixedSingle;
        input.AccessibleName=T("Eingabe");input.Visible=hasInput;
        palette.CloseButton(close);close.AccessibleName=T("Schliessen");
        close.Click+=delegate{Finish(DialogResult.Cancel);};
        Controls.AddRange(new Control[]{heading,body,longBody,input,close});
        // Actions are ordered visually from least consequential to primary.
        if(third!=null)AddAction(third,thirdResult,false);
        if(secondary!=null)AddAction(secondary,secondaryResult,false);
        AddAction(primary,primaryResult,true);
        InitialAction=safeDefault&&actions.Count>1?actions[0]:actions[actions.Count-1];
        AcceptButton=InitialAction;
        if(actions.Count>1)CancelButton=actions[0];
        if(hasInput)AcceptButton=actions[actions.Count-1];
        Shown+=delegate{Arrange();if(hasInput){input.Focus();input.SelectAll();}else InitialAction.Focus();};
        HandleCreated+=delegate{Arrange();};
        Resize+=delegate{RoundControl(this,Dip(12));};
        Arrange();
    }
    void LabelStyle(Label l,string text,float size,FontStyle weight,Color color){
        l.Text=text;l.Font=new Font("Segoe UI",size,weight);l.ForeColor=color;l.BackColor=Color.Transparent;l.AutoSize=false;l.UseMnemonic=false;
    }
    void AddAction(string label,DialogResult result,bool primary){
        var b=new Button();palette.Button(b,label,primary);b.Tag=result;b.TabIndex=actions.Count+2;
        b.Click+=delegate{Finish(result);};actions.Add(b);Controls.Add(b);
    }
    void Finish(DialogResult result){DialogResult=result;Close();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==Keys.Escape){Finish(DialogResult.Cancel);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
#if TEST
    internal int TestDpiReads;
    internal void TestArrangePrompt(){Arrange();}
#endif
    float ReadDpi(){
#if TEST
        TestDpiReads++;
#endif
        if(!IsHandleCreated)return 96;
        using(var g=CreateGraphics())return g.DpiX;
    }
    static int Dip(int n,float dpi){return Math.Max(1,(int)Math.Round(n*dpi/96.0));}
    int Dip(int n){return Dip(n,ReadDpi());}
    int HeightFor(Label label,int width,float dpi){
        return TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,width),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(6,dpi);
    }
    void Arrange(){
        if(actions.Count==0)return;
        // Screen.FromControl may create this dialog's handle. Keep its
        // original ordering before sampling one actual DPI for this layout.
        Rectangle work=Screen.FromControl(parent??this).WorkingArea;
        float dpi=ReadDpi();
        int margin=Dip(20,dpi),gap=Dip(8,dpi),width=Math.Min(Dip(480,dpi),Math.Max(Dip(220,dpi),work.Width-Dip(24,dpi)));
        int w=width-margin*2;
        int headW=Math.Max(1,w-Dip(40,dpi)),headH=HeightFor(heading,headW,dpi);
        int headerHeight=Math.Max(Dip(50,dpi),headH+Dip(20,dpi));
        close.SetBounds(width-margin-Dip(30,dpi),(headerHeight-Dip(30,dpi))/2,Dip(30,dpi),Dip(30,dpi));
        heading.SetBounds(margin,(headerHeight-headH)/2,headW,headH);
        headerDivider=headerHeight;
        int y=headerHeight+Dip(16,dpi);
        int buttonH=Dip(34,dpi),total=gap*(actions.Count-1);
        var sizes=new List<int>();
        foreach(Button b in actions){
            int bw=Math.Min(w,Math.Max(Dip(86,dpi),TextRenderer.MeasureText(b.Text,b.Font).Width+Dip(24,dpi)));
            sizes.Add(bw);total+=bw;
        }
        bool stack=total>w;
        int buttonsHeight=stack?actions.Count*buttonH+(actions.Count-1)*gap:buttonH;
        int inputHeight=hasInput?Dip(28,dpi)+gap:0;
        // Only the body scrolls. The title, actions and input remain in reach.
        int availableBody=Math.Max(Dip(54,dpi),work.Height-Dip(24,dpi)-y-buttonsHeight-inputHeight-Dip(40,dpi));
        int bodyHeight=HeightFor(body,w,dpi);
        bool overflow=bodyHeight>availableBody;
        body.Visible=!overflow;longBody.Visible=overflow;
        // Long readonly messages must be reachable by keyboard for scrolling
        // or selecting recovery details; a short ordinary label is skipped.
        longBody.TabStop=overflow;
        if(overflow){longBody.SetBounds(margin,y,w,availableBody);y=longBody.Bottom+gap;}
        else{body.SetBounds(margin,y,w,bodyHeight);y=body.Bottom+gap;}
        if(hasInput){input.SetBounds(margin,y,w,Dip(28,dpi));y=input.Bottom+gap;}
        footerDivider=y+Dip(7,dpi);y=footerDivider+Dip(12,dpi);
        if(stack){
            for(int i=0;i<actions.Count;i++){actions[i].SetBounds(margin,y,w,buttonH);y+=buttonH+gap;}
            y-=gap;
        }else{
            int x=width-margin-total;
            for(int i=0;i<actions.Count;i++){actions[i].SetBounds(x,y,sizes[i],buttonH);x+=sizes[i]+gap;}
            y+=buttonH;
        }
        foreach(Button b in actions)RoundControl(b,Dip(7,dpi));RoundControl(close,Dip(7,dpi));
        var size=new Size(width,y+Dip(12,dpi));
        if(ClientSize!=size)ClientSize=size; // Unchanged layout need not trigger another native resize/DPI query.
        Invalidate();
    }
    internal static GraphicsPath Round(Rectangle bounds,int radius){
        var p=new GraphicsPath();int d=Math.Min(Math.Min(bounds.Width,bounds.Height),radius*2);
        if(d<2){p.AddRectangle(bounds);return p;}
        p.AddArc(bounds.Left,bounds.Top,d,d,180,90);p.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
        p.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);p.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    internal static void RoundControl(Control c,int radius){
        if(c.Width<2||c.Height<2)return;
        using(var p=Round(new Rectangle(0,0,c.Width,c.Height),radius)){var old=c.Region;c.Region=new Region(p);if(old!=null)old.Dispose();}
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);palette.Paint(e.Graphics,ClientSize,headerDivider,footerDivider,Dip(12));
    }
    internal DialogResult Present(Control owner){
        Form f=owner==null?null:owner.FindForm();
        return f!=null&&!f.IsDisposed&&f.Visible?ShowDialog(f):ShowDialog();
    }
    internal static DialogResult Show(Control owner,string text,string title="Feder PDF",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None){
        if(buttons==MessageBoxButtons.YesNoCancel)return Choose(owner,title,text,T("Ja"),DialogResult.Yes,T("Nein"),DialogResult.No,T("Abbrechen"),DialogResult.Cancel);
        if(buttons==MessageBoxButtons.YesNo)return Choose(owner,title,text,T("Ja"),DialogResult.Yes,T("Nein"),DialogResult.No);
        if(buttons==MessageBoxButtons.OKCancel)return Choose(owner,title,text,T("OK"),DialogResult.OK,T("Abbrechen"),DialogResult.Cancel);
        return Choose(owner,title,text,T("OK"),DialogResult.OK);
    }
    internal static DialogResult Show(string text,string title="Feder PDF",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None){
        return Show(null,text,title,buttons,icon);
    }
    internal static DialogResult Choose(Control owner,string title,string text,string action,DialogResult result,
        string secondary=null,DialogResult secondaryResult=DialogResult.Cancel,string third=null,DialogResult thirdResult=DialogResult.Cancel){
        using(var dlg=new FederPrompt(owner,title,text,action,result,secondary,secondaryResult,third,thirdResult))return dlg.Present(owner);
    }
    internal static bool Ask(Control owner,string title,string text,string action,string alternative){
        return Choose(owner,title,text,action,DialogResult.Yes,alternative,DialogResult.Cancel)==DialogResult.Yes;
    }
    internal static bool TryInput(Control owner,string title,string text,string initial,out string value){
        using(var dlg=new FederPrompt(owner,title,text,T("OK"),DialogResult.OK,T("Abbrechen"),DialogResult.Cancel,value:initial??"")){
            bool accepted=dlg.Present(owner)==DialogResult.OK;value=accepted?dlg.InputText:"";return accepted;
        }
    }
}
