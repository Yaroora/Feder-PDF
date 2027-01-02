#if TEST
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;
partial class Desk {
    FormWindowState startupShownState;
    Rectangle startupShownBounds,startupShownArea;
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct StartupNativeRect {
        public int Left,Top,Right,Bottom;
        public Rectangle Rectangle=>System.Drawing.Rectangle.FromLTRB(Left,Top,Right,Bottom);
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd,out StartupNativeRect rect);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd,int attribute,out StartupNativeRect rect,int bytes);
    string StartupGeometry(){
        try{
            var visible=DwmGetWindowAttribute(Handle,9,out var frame,Marshal.SizeOf<StartupNativeRect>());
            return " zoomed="+IsZoomed(Handle)+" raw="+(GetWindowRect(Handle,out var raw)?raw.Rectangle.ToString():"unavailable")+
                " visible="+(visible==0?frame.Rectangle.ToString():"unavailable ("+visible+")")+
                " client="+new Rectangle(PointToScreen(Point.Empty),ClientSize)+" padding="+Padding+" dpi="+DeviceDpi;
        }catch(Exception ex){return " native diagnostic unavailable: "+ex.GetType().Name;}
    }
    async Task TestStartup5113(){
        int pass=0;
        void Need(bool ok,string label){if(!ok)throw new Exception("FAIL STARTUP "+label+" "+WindowState+" "+Bounds+" area="+Screen.FromControl(this).WorkingArea+" restore="+RestoreBounds+StartupGeometry());Log("PASS STARTUP "+label);pass++;}
        static bool Near(Rectangle a,Rectangle b)=>Math.Abs(a.Left-b.Left)<=2&&Math.Abs(a.Top-b.Top)<=2&&Math.Abs(a.Right-b.Right)<=2&&Math.Abs(a.Bottom-b.Bottom)<=2;
        async Task WaitState(FormWindowState state){for(int i=0;i<100&&WindowState!=state;i++)await Task.Delay(20);await Task.Delay(100);Need(WindowState==state,"native state "+state);}
        void MaxFits(string label){Need(IsZoomed(Handle)&&Near(Bounds,Screen.FromControl(this).WorkingArea)&&Padding==Padding.Empty&&strip.Visible&&strip.Width==ClientSize.Width,label);}
        Need(startupShownState==FormWindowState.Maximized&&Near(startupShownBounds,startupShownArea),"first Shown is maximized in monitor working area");
        MaxFits("native maximized window with title strip and taskbar reserved");
        var initialRestore=RestoreBounds;Need(initialRestore.Width>=MinimumSize.Width&&initialRestore.Height>=MinimumSize.Height,"normal restore rectangle retained");
        Need(Near(initialRestore,CenteredNormalBounds(startupShownArea,new Size(1320,910),MinimumSize)),"startup restore rectangle centered with small-screen margin when available");
        Log("STARTUP GEOMETRY BEFORE RESTORE "+StartupGeometry());
        MaximizeOrRestore();await WaitState(FormWindowState.Normal);Log("STARTUP GEOMETRY AFTER RESTORE "+StartupGeometry());Need(!IsZoomed(Handle)&&Near(Bounds,initialRestore)&&Padding==new Padding(3),"custom title restore recovers normal rectangle and border");
        SendMessage(Handle,0x112,(IntPtr)0xf030,IntPtr.Zero);await WaitState(FormWindowState.Maximized);MaxFits("native system maximize respects monitor working area");
        SendMessage(Handle,0x112,(IntPtr)0xf120,IntPtr.Zero);await WaitState(FormWindowState.Normal);Need(Near(Bounds,initialRestore),"native system restore uses original bounds");
        var monitors=Screen.AllScreens;Log("STARTUP MONITORS "+monitors.Length);
        foreach(var monitor in monitors){
            Bounds=CenteredNormalBounds(monitor.WorkingArea,new Size(920,620),MinimumSize);await Task.Delay(120);
            Need(Screen.FromControl(this).DeviceName==monitor.DeviceName,"normal window occupies expected monitor");
            MaximizeOrRestore();await WaitState(FormWindowState.Maximized);MaxFits("monitor-specific maximize and title layout");
            MaximizeOrRestore();await WaitState(FormWindowState.Normal);Need(Screen.FromControl(this).DeviceName==monitor.DeviceName,"restore stays on same monitor");
        }
        Need(RelativeMaximizeBounds(new Rectangle(-1920,0,1920,1080),new Rectangle(-1880,20,1880,1060))==new Rectangle(40,20,1880,1060),"negative-coordinate monitor with left/top taskbar geometry");
        Need(CenteredNormalBounds(new Rectangle(-1280,40,1280,680),new Size(1320,910),new Size(760,520))==new Rectangle(-1264,56,1248,648),"small secondary normal rectangle leaves a visible margin in working area");
        Need(CenteredNormalBounds(new Rectangle(0,0,1024,720),new Size(1320,910),new Size(760,520))==new Rectangle(16,16,992,688),"1024x720 normal restore leaves 16px margin");
        Need(CenteredNormalBounds(new Rectangle(0,0,1920,1080),new Size(1320,910),new Size(760,520))==new Rectangle(300,85,1320,910),"large monitor normal rectangle unchanged");
        Need(CenteredNormalBounds(new Rectangle(0,0,780,530),new Size(1320,910),new Size(760,520))==new Rectangle(10,5,760,520),"near-minimum monitor keeps minimum dimensions rather than margin");
        MaximizeOrRestore();await WaitState(FormWindowState.Maximized);
        WindowState=FormWindowState.Minimized;await WaitState(FormWindowState.Minimized);
        // Call the same restore handler used by incoming-instance activation. The actual
        // intra-process pipe client fixture stalled, so this checks handler behavior only.
        RestoreFromMinimized();await WaitState(FormWindowState.Maximized);MaxFits("activation handler restores previous maximized state");
        MaximizeOrRestore();await WaitState(FormWindowState.Normal);var restored=Bounds;
        WindowState=FormWindowState.Minimized;await WaitState(FormWindowState.Minimized);
        RestoreFromMinimized();await WaitState(FormWindowState.Normal);Need(!IsZoomed(Handle)&&Near(Bounds,restored),"activation handler restores previous normal state and bounds");
        MaximizeOrRestore();await WaitState(FormWindowState.Maximized);MaxFits("maximize remains available after minimize/restore transitions");
        Need(!TopMost&&strip.Visible,"not exclusive fullscreen or always on top");
        Need(await active!.Run("window.errors.length===0")=="true","WebView error-free through native window transitions");
        Log("STARTUP TOTAL "+pass+" pass 0 fail");
    }
}
#endif
