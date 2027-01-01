using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed class FederPrompt : Form {
    readonly Label brand=new Label(), heading=new Label(), body=new Label();
    readonly TextBox longBody=new TextBox(), input=new TextBox();
    readonly Button close=new Button();
    readonly List<Button> actions=new List<Button>();
    readonly Color ink, muted, accent, outline, surface, buttonInk;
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
        BackColor=dark?Color.FromArgb(22,30,35):Color.FromArgb(250,252,251);
        ink=dark?Color.FromArgb(229,239,237):Color.FromArgb(26,42,39);
        muted=dark?Color.FromArgb(169,187,183):Color.FromArgb(70,92,85);
        accent=dark?Color.FromArgb(151,226,201):Color.FromArgb(24,100,83);
        outline=dark?Color.FromArgb(64,88,84):Color.FromArgb(177,200,191);
        surface=dark?Color.FromArgb(32,46,50):Color.FromArgb(232,241,238);
        buttonInk=dark?Color.FromArgb(15,40,33):Color.White;
        ForeColor=ink;Text=title;AccessibleName=title;AccessibleRole=AccessibleRole.Dialog;
        FormBorderStyle=FormBorderStyle.None;StartPosition=ownerForm==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
        ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;
        Font=new Font("Segoe UI",10f);
        LabelStyle(brand,"Feder PDF",10,FontStyle.Bold,muted);
        LabelStyle(heading,title=="Feder PDF"?T("Hinweis"):title,17,FontStyle.Bold,accent);
        LabelStyle(body,description??"",10.5f,FontStyle.Regular,ink);
        longBody.Multiline=true;longBody.ReadOnly=true;longBody.ScrollBars=ScrollBars.Vertical;longBody.WordWrap=true;
        longBody.BorderStyle=BorderStyle.FixedSingle;longBody.Font=body.Font;longBody.BackColor=BackColor;longBody.ForeColor=ink;
        longBody.Text=body.Text;longBody.AccessibleName=T("Meldung");longBody.TabStop=false;
        hasInput=value!=null;
        input.Text=value??"";input.BackColor=surface;input.ForeColor=ink;input.BorderStyle=BorderStyle.FixedSingle;
        input.AccessibleName=T("Eingabe");input.Visible=hasInput;
        ButtonStyle(close,"×",false);close.AccessibleName=T("Schliessen");close.TabStop=false;
        close.Click+=delegate{Finish(DialogResult.Cancel);};
        Controls.AddRange(new Control[]{brand,heading,body,longBody,input,close});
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
        Resize+=delegate{RoundControl(this,12);};
        Arrange();
    }
    void LabelStyle(Label l,string text,float size,FontStyle weight,Color color){
        l.Text=text;l.Font=new Font("Segoe UI",size,weight);l.ForeColor=color;l.BackColor=Color.Transparent;l.AutoSize=false;l.UseMnemonic=false;
    }
    void ButtonStyle(Button b,string label,bool emphasized){
        b.Text=label;b.AccessibleName=label;b.UseMnemonic=false;b.Font=new Font("Segoe UI",10f,FontStyle.Bold);
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=outline;b.FlatAppearance.BorderSize=emphasized?0:1;
        b.BackColor=emphasized?accent:surface;b.ForeColor=emphasized?buttonInk:ink;
        b.FlatAppearance.MouseOverBackColor=emphasized?ControlPaint.Light(accent,.12f):ControlPaint.Light(surface,.15f);
        b.FlatAppearance.MouseDownBackColor=emphasized?ControlPaint.Dark(accent,.1f):ControlPaint.Dark(surface,.03f);
        b.UseVisualStyleBackColor=false;
    }
    void AddAction(string label,DialogResult result,bool primary){
        var b=new Button();ButtonStyle(b,label,primary);b.Tag=result;b.TabIndex=actions.Count+2;
        b.Click+=delegate{Finish(result);};actions.Add(b);Controls.Add(b);
    }
    void Finish(DialogResult result){DialogResult=result;Close();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==Keys.Escape){Finish(DialogResult.Cancel);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    int Dip(int n){
        float dpi=96;
        if(IsHandleCreated){using(var g=CreateGraphics())dpi=g.DpiX;}
        return Math.Max(1,(int)Math.Round(n*dpi/96.0));
    }
    int HeightFor(Label label,int width){
        return TextRenderer.MeasureText(label.Text,label.Font,new Size(Math.Max(1,width),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+Dip(6);
    }
    void Arrange(){
        if(actions.Count==0)return;
        Rectangle work=Screen.FromControl(parent??this).WorkingArea;
        int margin=Dip(24),gap=Dip(10),width=Math.Min(Dip(540),Math.Max(Dip(220),work.Width-Dip(30)));
        int w=width-margin*2,y=Dip(16);
        close.SetBounds(width-margin-Dip(32),y,Dip(32),Dip(32));
        brand.SetBounds(margin,y+Dip(4),w-Dip(48),Dip(28));
        y+=Dip(46);int headH=HeightFor(heading,w);
        heading.SetBounds(margin,y,w,headH);y=heading.Bottom+Dip(8);
        int buttonH=Dip(42),total=gap*(actions.Count-1);
        var sizes=new List<int>();
        foreach(Button b in actions){int bw=Math.Min(w,Math.Max(Dip(112),TextRenderer.MeasureText(b.Text,b.Font).Width+Dip(26)));sizes.Add(bw);total+=bw;}
        bool stack=total>w;int buttonsHeight=stack?actions.Count*buttonH+(actions.Count-1)*gap:buttonH;
        int inputHeight=hasInput?Dip(36)+gap:0;
        int availableBody=Math.Max(Dip(72),work.Height-Dip(50)-y-buttonsHeight-inputHeight-margin-gap*2);
        int bodyHeight=HeightFor(body,w);
        bool overflow=bodyHeight>availableBody;
        body.Visible=!overflow;longBody.Visible=overflow;
        if(overflow){longBody.SetBounds(margin,y,w,availableBody);y=longBody.Bottom+gap;}
        else{body.SetBounds(margin,y,w,bodyHeight);y=body.Bottom+gap;}
        if(hasInput){input.SetBounds(margin,y,w,Dip(36));y=input.Bottom+gap;}
        if(stack){
            for(int i=0;i<actions.Count;i++){actions[i].SetBounds(margin,y,w,buttonH);y+=buttonH+gap;}y-=gap;
        }else{
            int x=width-margin-total;
            for(int i=0;i<actions.Count;i++){actions[i].SetBounds(x,y,sizes[i],buttonH);x+=sizes[i]+gap;}y+=buttonH;
        }
        foreach(Button b in actions)RoundControl(b,Dip(7));RoundControl(close,Dip(7));ClientSize=new Size(width,y+margin);Invalidate();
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
        base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Round(new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1)),Dip(12)))
        using(var pen=new Pen(outline,1))e.Graphics.DrawPath(pen,p);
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
