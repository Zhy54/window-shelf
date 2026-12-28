using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowShelf {
sealed class WorkArea : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Bar { public int Size; public IntPtr Handle; public uint Callback,Edge; public Native.RECT Rect; public IntPtr Param; }
    internal delegate UIntPtr Send(uint message,ref Bar data);
    readonly Send send;
    public WorkArea():this(SHAppBarMessage){Recreated=RegisterWindowMessage("TaskbarCreated");}
    internal WorkArea(Send callback){send=callback;}
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint message,ref Bar data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    readonly int Recreated;
    const int Change=0x8000+402;
    Bar bar;
    bool registered,dirty,busy;
    Rectangle lastScreen,position;
    int lastWidth;
    public void Notice(Message m) {
        if(m.Msg==Recreated){registered=false;dirty=true;}
        if(!busy && m.Msg==Change && m.WParam.ToInt32()==1)dirty=true;
    }
    public Rectangle Place(IntPtr handle,Rectangle monitor,bool right,int width) {
        if(width<=0){Dispose();return Rectangle.Empty;}
        uint edge=right?2u:0u;
        if(registered && (bar.Handle!=handle||bar.Edge!=edge||lastScreen!=monitor))Dispose();
        if(registered && lastWidth==width && !dirty)return position;
        busy=true;
        try {
            if(!registered) {
                bar=new Bar{Size=Marshal.SizeOf(typeof(Bar)),Handle=handle,Callback=Change,Edge=edge};
                registered=send(0,ref bar)!=UIntPtr.Zero;
                if(!registered)return Rectangle.Empty;
            }
            bar.Rect=new Native.RECT{L=right?monitor.Right-width:monitor.Left,T=monitor.Top,
                R=right?monitor.Right:monitor.Left+width,B=monitor.Bottom};
            if(send(2,ref bar)==UIntPtr.Zero){Dispose();return Rectangle.Empty;}
            if(right)bar.Rect.L=bar.Rect.R-width;
            else bar.Rect.R=bar.Rect.L+width;
            if(lastScreen!=monitor || position!=bar.Rect.Rect || lastWidth!=width)
                if(send(3,ref bar)==UIntPtr.Zero){Dispose();return Rectangle.Empty;}
            lastScreen=monitor;
            lastWidth=width;
            dirty=false;
            return position=bar.Rect.Rect;
        } finally {busy=false;}
    }
    public void Dispose() {
        if(registered)send(1,ref bar);
        registered=false;
        lastWidth=0;
        position=Rectangle.Empty;
    }
}
partial class ShelfForm {
    ShelfForm root;
    readonly Dictionary<string,ShelfForm> mirrors=new Dictionary<string,ShelfForm>();
    readonly WorkArea reservation=new WorkArea();
    string display;
    int anchor;
    int roomForExpansion=Int32.MaxValue;
    int ExpandedPixels {get{return ReadingGeometry.Expanded(IconRailWidth(),S(settings.ExpandedWidth),roomForExpansion);}}
    bool cover;
    List<WindowItem> allWindows=new List<WindowItem>();
    ShelfForm Host {get{return root??this;}}
    internal static string ScreenLabel(Screen screen) {
        return screen.DeviceName.Replace(@"\\.\","")+(screen.Primary?" · "+L.T("primaryScreen"):"")+
            "  "+screen.Bounds.Width+"×"+screen.Bounds.Height;
    }
    internal static string Scope(AppSettings options,string device,bool primary) {
        string value;
        return options.Displays.TryGetValue(device,out value)&&(value=="all"||value=="local"||value=="off")
            ? value : primary?"all":"off";
    }
    static List<WindowItem> Filter(List<WindowItem> source,string mode,string device) {
        return source.Where(w=>mode=="all" || (mode=="local"&&w.Display==device)).ToList();
    }
    void RefreshViews() {
        if(testMode)return;
        display=Screen.PrimaryScreen.DeviceName;
        var enabled=Screen.AllScreens.Where(s=>!s.Primary&&Scope(settings,s.DeviceName,false)!="off").ToArray();
        foreach(var name in mirrors.Keys.Where(k=>!enabled.Any(s=>s.DeviceName==k)).ToArray()) {
            var old=mirrors[name];
            mirrors.Remove(name);
            old.Close();
            old.Dispose();
        }
        ApplyView(true);
        foreach(var screen in enabled) {
            ShelfForm view;
            if(!mirrors.TryGetValue(screen.DeviceName,out view)) {
                view=new ShelfForm(System.IO.Path.GetDirectoryName(statePath),true);
                view.root=this;
                view.testMode=false;
                view.Model.Pref=Model.Pref;
                view.display=screen.DeviceName;
                mirrors.Add(view.display,view);
            }
            view.ApplyView(false);
        }
    }
    void ApplyView(bool primary) {
        if(settings!=Host.settings) {
            ClearStrip();
            hoverExpanded=false;
            settings=Host.settings;
            SetFonts(scale);
        }
        RefreshTheme(DateTime.Now);
        SelectTasks();
        BuildRows();
        Invalidate();
    }
    void TogglePause() {
        var host=Host;
        host.paused=!host.paused;
        host.timer.Interval=host.paused?1800:300;
        host.tick=0;
        if(!host.paused){
            host.lastScan=DateTime.UtcNow;
            host.RefreshWindows();
        }
        host.UpdatePlacement();
        host.WriteStatus();
    }
    void UpdateMirrors() {
        foreach(var view in mirrors.Values) {
            view.paused=paused;
            view.RefreshTheme(DateTime.Now);
            view.UpdatePlacement();
        }
    }
    void ShutMirrors() {
        foreach(var view in mirrors.Values.ToArray()){view.Close();view.Dispose();}
        mirrors.Clear();
    }
    static bool Overlay(Rectangle monitor,Rectangle bar,bool right) {
        return bar.Width>0&&bar.Width<bar.Height && bar.Height>=monitor.Height/2 &&
            Math.Abs(right?bar.Right-monitor.Right:bar.Left-monitor.Left)<=4;
    }
    static int Reserve(AppSettings options,bool pinned,int rail,int wide,bool overlay) {
        return Reserve(options.ReserveSpace,pinned,rail,wide,overlay);
    }
    internal static int Reserve(bool enabled,bool pinned,int rail,int wide,bool overlay) {
        if(!enabled)return 0;
        return Math.Max(0,(pinned?Math.Max(rail,wide):rail)-(overlay?rail:0));
    }
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
    bool GetGeometry() {
        var screen=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==display);
        if(screen==null||Scope(settings,display,screen.Primary)=="off")return false;
        var b=screen.Bounds;
        bool right=RightEdge;
        Native.RECT r;
        IntPtr h=IntPtr.Zero;
        string cls=screen.Primary?"Shell_TrayWnd":"Shell_SecondaryTrayWnd";
        while((h=Native.FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero) {
            if(Native.IsWindowVisible(h)&&Screen.FromHandle(h).DeviceName==display)break;
        }
        taskbarHandle=h;
        Rectangle task=h!=IntPtr.Zero&&Native.GetWindowRect(h,out r)?r.Rect:Rectangle.Empty;
        cover=Overlay(b,task,right);
        uint dx,dy;
        float dpi=h!=IntPtr.Zero?Native.GetDpiForWindow(h)/96f:
            (GetDpiForMonitor(MonitorFromPoint(b.Location,2),0,out dx,out dy)==0?dx/96f:1);
        if(dpi>0&&Math.Abs(dpi-scale)>.02)SetFonts(dpi);
        int rail=cover?task.Width:S(settings.RailWidth);
        if(cover && screen.Primary && Native.FindWindowEx(h,IntPtr.Zero,"TrayNotifyWnd",null)==IntPtr.Zero)return false;
        int reserve=Reserve(Reserves,Pinned,rail,ReadingGeometry.Expanded(rail,S(settings.ExpandedWidth),b.Width),cover);
        Rectangle slot=reservation.Place(Handle,b,right,reserve);
        reservedSlot=cover?slot:Rectangle.Empty;
        if(cover) {
            taskRect=task;
            anchor=right?task.Right:task.Left;
            IntPtr notify=Native.FindWindowEx(h,IntPtr.Zero,"TrayNotifyWnd",null);
            if(notify==IntPtr.Zero && !screen.Primary)notify=Native.FindWindowEx(h,IntPtr.Zero,"ClockButton",null);
            if(notify!=IntPtr.Zero && Native.GetWindowRect(notify,out r) && r.Rect.IntersectsWith(task) && r.T>task.Top)
                trayRect=r.Rect;
            else {
                // A missing tray boundary must not cover clock/notification icons.
                if(screen.Primary)return false;
                trayRect=new Rectangle(task.Left,task.Bottom-Math.Min(task.Height/3,S(96)),rail,0);
            }
        } else {
            var area=slot.IsEmpty?screen.WorkingArea:slot;
            anchor=slot.IsEmpty?(right?b.Right:b.Left):(right?slot.Right:slot.Left);
            taskRect=new Rectangle(right?anchor-rail:anchor,area.Top,rail,area.Height);
            trayRect=new Rectangle(taskRect.Left,area.Bottom,rail,0);
        }
        roomForExpansion=right?anchor-b.Left:b.Right-anchor;
        return true;
    }
    void AddMove(ContextMenuStrip menu,WindowItem w) {
        var targets=Screen.AllScreens.Where(s=>s.DeviceName!=w.Display).ToArray();
        if(targets.Length<2){menu.Items.Add(L.T("moveOtherDisplay"),null,delegate{MoveToOtherScreen(w);});return;}
        var move=new ToolStripMenuItem(L.T("moveOtherDisplay"));
        foreach(var screen in targets) {
            string destination=screen.DeviceName;
            move.DropDownItems.Add(ScreenLabel(screen),null,delegate{
                string error;
                if(!WindowMover.Move(w,true,out error,destination))tip.Show(error,this,8,headerHeight,3500);
                else Host.RefreshWindows();
            });
        }
        menu.Items.Add(move);
    }
}
}
