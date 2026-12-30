using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.1.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.4.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.1.4")]
[assembly: System.Reflection.AssemblyProduct("Window Shelf")]
[assembly: System.Reflection.AssemblyTitle("Window Shelf 1.1.4")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ShelfChecks")]
[assembly: System.Reflection.AssemblyCompany("Zhy54")]

namespace WindowShelf {
static class Native {
    internal static readonly int SelfId=ReadSelfId();
    static int ReadSelfId(){using(var process=Process.GetCurrentProcess())return process.Id;}
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; public Rectangle Rect { get { return Rectangle.FromLTRB(L,T,R,B); } } }
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int command);
    public const int SW_SHOWNORMAL = 1;
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flag);
    [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct KeyInput { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct MouseInput { public int X,Y; public uint Data,Flags,Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)] struct InputData {
        [FieldOffset(0)] public KeyInput Key;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint Kind; public InputData Data; }
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] inputs,int size);
    static Input Key(ushort key,bool release){return new Input{Kind=1,Data=new InputData{Key=new KeyInput{Key=key,Flags=release?2u:0u}}};}
    public static bool SendWindowsShortcut(ushort key){
        var keys=key!=0?new[]{Key(0x5b,false),Key(key,false),Key(key,true),Key(0x5b,true)}:new[]{Key(0x5b,false),Key(0x5b,true)};
        int size=Marshal.SizeOf(typeof(Input));uint sent=SendInput((uint)keys.Length,keys,size);
        if(sent==keys.Length)return true;
        if(sent>0){var releases=key!=0?new[]{Key(key,true),Key(0x5b,true)}:new[]{Key(0x5b,true)};SendInput((uint)releases.Length,releases,size);}
        return false;
    }
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    public const uint ForegroundChanged=0x0003, ObjectsReordered=0x8004;
    public delegate void WinEventHandler(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEventHandler handler,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
    public static bool IsAbove(IntPtr window,IntPtr other){
        if(window==IntPtr.Zero||other==IntPtr.Zero||window==other)return false;
        var seen=new HashSet<IntPtr>();
        for(IntPtr h=GetWindow(other,3);h!=IntPtr.Zero&&seen.Add(h);h=GetWindow(h,3))if(h==window)return true;
        return false;
    }
    internal const string OverflowClass="TopLevelWindowForOverflowXamlIsland";
    internal static bool WaitForOverflow(bool visible,bool sameShell,bool barAbovePopup,Rectangle shelf,Rectangle panel){
        return visible && sameShell && barAbovePopup && shelf.IntersectsWith(panel);
    }
    internal static bool OverflowVisible(IntPtr window,IntPtr taskbar,IntPtr popup,out bool closing){
        closing=false;
        RECT area,panel;
        if(popup==IntPtr.Zero || !IsWindowVisible(popup) || Cloaked(popup) ||
           !GetWindowRect(window,out area) || !GetWindowRect(popup,out panel))return false;
        bool same=Pid(popup)==Pid(taskbar);
        if(!same || !area.Rect.IntersectsWith(panel.Rect))return false;
        closing=WaitForOverflow(true,same,IsAbove(taskbar,popup),area.Rect,panel.Rect);
        return true;
    }
    public static bool KeepAboveTaskbar(IntPtr window,IntPtr taskbar){
        if(!IsWindow(window)||!IsWindow(taskbar)||!IsWindowVisible(taskbar)||!IsAbove(taskbar,window))return false;
        // Insert directly above the taskbar, below existing menus/flyouts. Do not activate,
        // move, resize, or reorder its hidden owner. Explorer need not be foreground.
        IntPtr previous=GetWindow(taskbar,3);
        SetWindowPos(window,previous==IntPtr.Zero?new IntPtr(-1):previous,0,0,0,0,0x213);
        if(IsAbove(window,taskbar))return true;
        // Hidden tool windows can be unusable insertion anchors. Keep visible flyouts above us.
        previous=GetWindow(taskbar,3);
        while(previous!=IntPtr.Zero&&!IsWindowVisible(previous))previous=GetWindow(previous,3);
        if(previous!=window)SetWindowPos(window,previous==IntPtr.Zero?new IntPtr(-1):previous,0,0,0,0,0x213);
        return IsAbove(window,taskbar);
    }
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder name,ref int size);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern int GetApplicationUserModelId(IntPtr h,ref uint size,StringBuilder name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] public static extern IntPtr GetClassLongPtr(IntPtr h,int n);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] public static extern int SHDefExtractIcon(string path,int index,uint flags,out IntPtr large,out IntPtr small,uint size);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
    [StructLayout(LayoutKind.Sequential)] public struct POINT {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPLACEMENT {public int Length;public uint Flags,ShowCmd;public POINT Min,Max;public RECT Normal;}
    [DllImport("user32.dll",SetLastError=true)] public static extern bool GetWindowPlacement(IntPtr h,ref WINDOWPLACEMENT p);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPlacement(IntPtr h,ref WINDOWPLACEMENT p);
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO {public int Size;public RECT Monitor,Work;public uint Flags;}
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
    public static bool OnSecondaryMonitor(IntPtr h){var monitor=MonitorFromWindow(h,2);var info=new MONITORINFO{Size=Marshal.SizeOf(typeof(MONITORINFO))};return monitor!=IntPtr.Zero&&GetMonitorInfo(monitor,ref info)&&(info.Flags&1)==0;}
    public static string Title(IntPtr h) { var s=new StringBuilder(2048); GetWindowText(h,s,s.Capacity);return s.ToString(); }
    public static string Class(IntPtr h) { var s=new StringBuilder(256);GetClassName(h,s,s.Capacity);return s.ToString(); }
    public static bool Cloaked(IntPtr h) {int v;return DwmGetWindowAttribute(h,14,out v,4)==0 && v!=0;}
    public static int Pid(IntPtr h){uint p;GetWindowThreadProcessId(h,out p);return (int)p;}
    public static string PathOf(int pid) {var h=OpenProcess(0x1000,false,(uint)pid);if(h==IntPtr.Zero)return "";try{int n=2048;var s=new StringBuilder(n);return QueryFullProcessImageName(h,0,s,ref n)?s.ToString():"";}finally{CloseHandle(h);}}
    public static string AppId(int pid) {var h=OpenProcess(0x1000,false,(uint)pid);if(h==IntPtr.Zero)return "";try{uint n=512;var s=new StringBuilder((int)n);return GetApplicationUserModelId(h,ref n,s)==0?s.ToString():"";}catch{return "";}finally{CloseHandle(h);}}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadIcon(IntPtr module,IntPtr resource);
    static readonly IntPtr standardIcon=LoadIcon(IntPtr.Zero,new IntPtr(32512));
    public static Bitmap WindowIcon(IntPtr h,string path,int size,out bool placeholder) {
        placeholder=false;
        Bitmap fallback=null;
        try {IntPtr icon;SendMessageTimeout(h,0x7f,new IntPtr(1),IntPtr.Zero,2,60,out icon);
            if(icon!=IntPtr.Zero&&icon!=standardIcon){using(var clone=(Icon)Icon.FromHandle(icon).Clone())fallback=clone.ToBitmap();if(fallback.Width==size&&fallback.Height==size)return fallback;}
            if(File.Exists(path)){
                IntPtr large=IntPtr.Zero,small=IntPtr.Zero;
                try{if(SHDefExtractIcon(path,0,0,out large,out small,(uint)size)==0&&large!=IntPtr.Zero){using(var copy=(Icon)Icon.FromHandle(large).Clone()){var result=copy.ToBitmap();if(fallback!=null)fallback.Dispose();return result;}}}
                finally{if(large!=IntPtr.Zero)DestroyIcon(large);if(small!=IntPtr.Zero)DestroyIcon(small);}
            }
            if(fallback==null){SendMessageTimeout(h,0x7f,IntPtr.Zero,IntPtr.Zero,2,60,out icon);
                if(icon==IntPtr.Zero||icon==standardIcon)icon=GetClassLongPtr(h,-14);
                if(icon!=IntPtr.Zero&&icon!=standardIcon){using(var clone=(Icon)Icon.FromHandle(icon).Clone())fallback=clone.ToBitmap();}}
        }catch{}
        placeholder=fallback==null;
        return fallback??SystemIcons.Application.ToBitmap();
    }
}
static class FrameApp {
    [StructLayout(LayoutKind.Sequential)] struct PropertyKey {public Guid Format; public uint Id;}
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Variant {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Value;
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface PropertyStore {
        void GetCount(out uint count);
        void GetAt(uint index,out PropertyKey key);
        void GetValue(ref PropertyKey key,out Variant value);
    }
    [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ImageFactory {void GetImage(Size size,uint flags,out IntPtr bitmap);}
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid iid,out PropertyStore store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out ImageFactory item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    public static string Identity(IntPtr window,int hostPid){
        var iid=typeof(PropertyStore).GUID; PropertyStore store;
        if(SHGetPropertyStoreForWindow(window,ref iid,out store)==0){
            try{
                var key=new PropertyKey{Format=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Id=5}; Variant value;
                store.GetValue(ref key,out value);
                try{if(value.Type==31){string id=Marshal.PtrToStringUni(value.Value);if(!String.IsNullOrEmpty(id)&&id.Contains("!"))return id;}}
                finally{PropVariantClear(ref value);}
            }catch(COMException){}finally{Marshal.ReleaseComObject(store);}
        }
        string childId=null;
        Native.EnumChildWindows(window,delegate(IntPtr child,IntPtr unused){
            int pid=Native.Pid(child);
            if(pid!=hostPid&&Native.Class(child)=="Windows.UI.Core.CoreWindow")childId=Native.AppId(pid);
            return String.IsNullOrEmpty(childId);
        },IntPtr.Zero);
        return childId;
    }
    public static Bitmap IconFor(string id,int size){
        var iid=typeof(ImageFactory).GUID;ImageFactory factory;
        if(SHCreateItemFromParsingName(@"shell:AppsFolder\"+id,IntPtr.Zero,ref iid,out factory)!=0)return null;
        IntPtr h=IntPtr.Zero;
        try{
            factory.GetImage(new Size(size,size),4,out h);
            using(var bitmap=Image.FromHbitmap(h)){
                // Shell icon bitmaps carry alpha even when GDI+ reports an RGB format.
                if(Image.GetPixelFormatSize(bitmap.PixelFormat)!=32)return new Bitmap(bitmap);
                var data=bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,bitmap.PixelFormat);
                try{using(var argb=new Bitmap(bitmap.Width,bitmap.Height,data.Stride,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,data.Scan0))return new Bitmap(argb);}
                finally{bitmap.UnlockBits(data);}
            }
        }catch(COMException){return null;}finally{if(h!=IntPtr.Zero)DeleteObject(h);Marshal.ReleaseComObject(factory);}
    }
}
class WindowItem {
    public DateTime IconRefreshAt=DateTime.MaxValue;
    public IntPtr Handle; public int Pid; public string Id,Group,NativeGroup,App,Title,Alias,Path,Display; public Bitmap Icon;public bool Secondary;
    public string Label {get{return String.IsNullOrWhiteSpace(Alias)?Title:Alias;}}
}
static class WindowMover {
    public static Rectangle MapNormalRect(Rectangle rect,Screen source,Screen target){
        // WINDOWPLACEMENT uses workspace coordinates for ordinary top-level windows.
        int x=rect.X+(source.WorkingArea.Left-source.Bounds.Left)-source.WorkingArea.Left;
        int y=rect.Y+(source.WorkingArea.Top-source.Bounds.Top)-source.WorkingArea.Top;
        int width=Math.Min(Math.Max(80,rect.Width),target.WorkingArea.Width),height=Math.Min(Math.Max(60,rect.Height),target.WorkingArea.Height);
        int screenX=target.WorkingArea.Left+Math.Max(0,Math.Min(x,target.WorkingArea.Width-width));
        int screenY=target.WorkingArea.Top+Math.Max(0,Math.Min(y,target.WorkingArea.Height-height));
        return new Rectangle(screenX-(target.WorkingArea.Left-target.Bounds.Left),screenY-(target.WorkingArea.Top-target.Bounds.Top),width,height);
    }
    public static bool Move(WindowItem w,bool reveal,out string error,string destination=null){
        error="";if(!Native.IsWindow(w.Handle)||Native.Pid(w.Handle)!=w.Pid){error=L.T("moveWindowGone");return false;}
        var source=Screen.FromHandle(w.Handle);var target=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName!=source.DeviceName&&(destination==null||s.DeviceName==destination));
        if(target==null){error=L.T("moveNoMonitor");return false;}
        var p=new Native.WINDOWPLACEMENT{Length=Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT))};
        if(!Native.GetWindowPlacement(w.Handle,ref p)){error=L.T("moveReadPosition");return false;}
        bool minimized=Native.IsIconic(w.Handle),maximized=p.ShowCmd==3||(minimized&&(p.Flags&2)!=0);
        Rectangle normal=MapNormalRect(p.Normal.Rect,source,target);
        p.Normal=new Native.RECT{L=normal.Left,T=normal.Top,R=normal.Right,B=normal.Bottom};
        if(minimized)p.ShowCmd=7; // Never restore onto the source/shared monitor first.
        if(!Native.SetWindowPlacement(w.Handle,ref p)){error=L.T("moveDenied");return false;}
        if(!minimized&&maximized){var area=target.WorkingArea;Native.SetWindowPos(w.Handle,IntPtr.Zero,area.X,area.Y,area.Width,area.Height,0x14);}
        if(Screen.FromHandle(w.Handle).DeviceName!=target.DeviceName){error=L.T("moveUnconfirmed");return false;}
        if(reveal){
            var popup=Native.GetLastActivePopup(w.Handle);
            if(popup!=IntPtr.Zero&&popup!=w.Handle&&Native.IsWindow(popup)&&Screen.FromHandle(popup).DeviceName!=target.DeviceName){
                Native.RECT dialog;if(Native.GetWindowRect(popup,out dialog)){var area=target.WorkingArea;Native.SetWindowPos(popup,IntPtr.Zero,area.X+Math.Max(0,(area.Width-dialog.Rect.Width)/2),area.Y+Math.Max(0,(area.Height-dialog.Rect.Height)/2),0,0,0x15);}
                if(Screen.FromHandle(popup).DeviceName!=target.DeviceName){error=L.T("moveDialogUnconfirmed");return false;}
            }
            if(minimized)Native.ShowWindowAsync(w.Handle,maximized?3:9);
            Native.SetForegroundWindow(popup!=IntPtr.Zero&&Native.IsWindowVisible(popup)?popup:w.Handle);
        }
        return true;
    }
}
class Preferences {
    public GroupRules Rules=new GroupRules();
    public bool Expanded=true;
    public int ExpandedWidth=240;
    public int CompactWidth=160;
    public int LayoutVersion=0;
    public bool Pinned=false;
    public int TopInset=96;
    public List<string> GroupOrder=new List<string>();
    public List<string> Collapsed=new List<string>();
    public bool? CustomDefaultOpen;
    public List<string> CustomExceptions=new List<string>();
    public Dictionary<string,string> GroupAliases=new Dictionary<string,string>();
    public Dictionary<string,string> WindowAliases=new Dictionary<string,string>();
    public Dictionary<string,List<string>> WindowOrder=new Dictionary<string,List<string>>();
}
class ShelfModel {
    public Preferences Pref;
    public List<WindowItem> Windows=new List<WindowItem>();
    public ShelfModel(Preferences p){Pref=p;}
    // Use one lookup per layout. Stored order wins, unseen groups follow in stable app order.
    internal IEnumerable<IGrouping<string,WindowItem>> MemberGroups(){
        var groups=Windows.GroupBy(w=>w.Group).ToList();
        var pending=groups.ToDictionary(g=>g.Key);
        foreach(var key in Pref.GroupOrder){
            if(pending.Count==0)yield break;
            IGrouping<string,WindowItem> group;
            if(key==null||!pending.TryGetValue(key,out group))continue;
            pending.Remove(key);
            yield return group;
        }
        if(pending.Count!=0)
            foreach(var group in groups.Where(g=>pending.ContainsKey(g.Key)).OrderBy(g=>g.First().App))yield return group;
    }
    public List<string> Groups(){return MemberGroups().Select(g=>g.Key).ToList();}
    static int Index(List<string> list,string id){int i=list.IndexOf(id);return i<0?Int32.MaxValue:i;}
    public List<WindowItem> Children(string g){return OrderedMembers(g,Windows.Where(w=>w.Group==g));}
    internal List<WindowItem> OrderedMembers(string g,IEnumerable<WindowItem> members){
        List<string> order;
        var collection=members as ICollection<WindowItem>;
        if((collection!=null&&collection.Count<2)||!Pref.WindowOrder.TryGetValue(g,out order)||order==null||order.Count==0)
            return members.ToList();
        return members.OrderBy(w=>Index(order,w.Id)).ToList();
    }
    public string GroupLabel(string g){var custom=Pref.Rules.Find(g);if(custom!=null)return custom.Name;string label;return Pref.GroupAliases.TryGetValue(g,out label)?label:Windows.First(w=>w.Group==g).App;}
    public void Alias(WindowItem w,string text){w.Alias=String.IsNullOrWhiteSpace(text)?null:text.Trim();if(w.Alias==null)Pref.WindowAliases.Remove(w.Id);else Pref.WindowAliases[w.Id]=w.Alias;}
    public void Fold(string g){if(Pref.Collapsed.Contains(g))Pref.Collapsed.Remove(g);else Pref.Collapsed.Add(g);}
    public static void Move(List<string> order,string from,string to,bool after){if(from==to)return;order.Remove(from);int at=order.IndexOf(to);order.Insert(at<0?order.Count:at+(after?1:0),from);}
    public void MoveGroup(string from,string to,bool after){var list=new List<string>(Pref.GroupOrder);foreach(var g in Groups())if(!list.Contains(g))list.Add(g);Move(list,from,to,after);Pref.GroupOrder=list;}
    public void MoveWindow(string g,string from,string to,bool after){List<string> order;var list=Pref.WindowOrder.TryGetValue(g,out order)?new List<string>(order):new List<string>();foreach(var w in Children(g))if(!list.Contains(w.Id))list.Add(w.Id);Move(list,from,to,after);Pref.WindowOrder[g]=list;}
}
class ProcInfo {public string Path,Key,App,Started;}
class WindowCatalog : IDisposable {
    void RefreshIcon(WindowItem window,DateTime now,bool firstRead){
        string path=window.Path;
        if(String.IsNullOrEmpty(path))path=Native.PathOf(window.Pid);
        bool placeholder;
        var next=Native.WindowIcon(window.Handle,path,IconSize,out placeholder);
        if(!placeholder||window.Icon==null){
            var previous=window.Icon;
            window.Icon=next;
            window.Path=path;
            if(previous!=null)previous.Dispose();
        }else next.Dispose();
        // Qt windows may publish their application icon after the top-level window appears.
        window.IconRefreshAt=firstRead?now.AddSeconds(5):placeholder?now.AddSeconds(30):DateTime.MaxValue;
    }
    public int IconSize=32;
    Dictionary<int,ProcInfo> processes=new Dictionary<int,ProcInfo>();
    Dictionary<string,WindowItem> cache=new Dictionary<string,WindowItem>();
    // The separate settings window follows the same window filters as other apps.
    internal static bool IncludeProcess(int pid,int own){return pid>0 && pid!=own;}
    public List<WindowItem> Scan(Preferences pref) {
        var found=new List<WindowItem>();var seenPids=new HashSet<int>();int own=Native.SelfId;
        Native.EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(!Native.IsWindowVisible(h)||Native.Cloaked(h))return true;
            int pid=Native.Pid(h);if(!IncludeProcess(pid,own))return true;
            long ex=Native.GetWindowLongPtr(h,-20).ToInt64();
            if((ex&0x80)!=0 || (ex&0x08000000)!=0)return true;
            if(Native.GetWindow(h,4)!=IntPtr.Zero && (ex&0x40000)==0)return true;
            string cls=Native.Class(h);if(cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||cls=="Progman"||cls=="WorkerW")return true;
            string title=Native.Title(h);if(String.IsNullOrWhiteSpace(title))return true;
            try {
                ProcInfo info;if(!processes.TryGetValue(pid,out info)) {
                    string path=Native.PathOf(pid);string name=System.IO.Path.GetFileNameWithoutExtension(path);
                    if(name=="StartMenuExperienceHost"||DesktopEntry.SearchHost(name)||name=="ShellExperienceHost"||name=="TextInputHost")return true;
                    string started="";try{using(var p=Process.GetProcessById(pid))started=p.StartTime.ToUniversalTime().Ticks.ToString();}catch{}
                    string aid=Native.AppId(pid);
                    string app=name;try{if(File.Exists(path)){var vi=FileVersionInfo.GetVersionInfo(path);if(!String.IsNullOrWhiteSpace(vi.ProductName))app=vi.ProductName;}}catch{}
                    if(String.IsNullOrWhiteSpace(app))app=cls;
                    info=new ProcInfo{Path=path,Key=String.IsNullOrEmpty(aid)?(String.IsNullOrEmpty(path)?cls:path.ToLowerInvariant()):aid,App=app,Started=started};processes[pid]=info;
                }
                seenPids.Add(pid);
                string id=pid+":"+info.Started+":"+h.ToInt64();WindowItem w;
                bool frame=cls=="ApplicationFrameWindow";
                if(!cache.TryGetValue(id,out w)||frame&&(w.NativeGroup??w.Group)==info.Key) {
                    string appId=frame?FrameApp.Identity(h,pid):null;
                    if(w==null||!String.IsNullOrEmpty(appId)){
                        var icon=String.IsNullOrEmpty(appId)?null:FrameApp.IconFor(appId,IconSize);
                        var replacement=new WindowItem{Id=id,Handle=h,Pid=pid,Group=String.IsNullOrEmpty(appId)?info.Key:appId,
                            App=String.IsNullOrEmpty(appId)?info.App:title,Path=info.Path,Icon=icon};
                        if(icon==null)RefreshIcon(replacement,DateTime.UtcNow,true);
                        if(w!=null)w.Icon.Dispose();
                        cache[id]=w=replacement;
                    }
                }
                if(DateTime.UtcNow>=w.IconRefreshAt)RefreshIcon(w,DateTime.UtcNow,false);
                w.Title=title;w.Display=Screen.FromHandle(h).DeviceName;w.Secondary=Native.OnSecondaryMonitor(h);string alias;w.Alias=pref.WindowAliases.TryGetValue(id,out alias)?alias:null;found.Add(w);
            }catch{}return true;
        },IntPtr.Zero);
        var ids=new HashSet<string>(found.Select(w=>w.Id));
        foreach(var k in cache.Keys.Where(k=>!ids.Contains(k)).ToArray()){cache[k].Icon.Dispose();cache.Remove(k);}
        foreach(var k in processes.Keys.Where(k=>!seenPids.Contains(k)).ToArray())processes.Remove(k);
        return found;
    }
    public void Dispose(){foreach(var w in cache.Values)w.Icon.Dispose();cache.Clear();}
}
class ShelfRow {
    public string Group;public WindowItem Window;public bool Header,Child,Inline;public Rectangle Bounds;
    // Shared by one header, its children and its continuation headers for this layout only.
    // Keep live WindowItem references so titles, icons and monitor flags are never copied.
    internal List<WindowItem> Members;
}
partial class ShelfForm : Form {
    string detailGroup,peekFolded,justFolded;
    int detailScroll;
    public ShelfModel Model;
    AppSettings settings;
    ShelfPalette palette;
    DateTime lastScan=DateTime.MinValue;
    WindowCatalog catalog=new WindowCatalog();
    List<ShelfRow> rows=new List<ShelfRow>();
    System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    string pressedWindowId,firstClickId;
    bool doubleClickOnWindow;
    Native.WinEventHandler shellEventHandler;
    IntPtr foregroundHook,reorderHook,taskbarHandle,showHook;
    ToolTip tip=new ToolTip(); NotifyIcon trayIcon;
    SettingsLink settingsForm;
    Icon shelfIcon,notificationIcon;
    string statePath,diagnosticPath; bool testMode,paused,temporarilyHidden,dragging,dragged; int tick,hover=-1,down=-1;Point downPoint;int drop=-1;bool dropAfter;
    Rectangle taskRect,trayRect;float scale=1;Font regular,bold,small;int rowHeight=40,headerHeight=34;IntPtr active;
    TextBox editor;ShelfRow editingRow;bool finishingEdit,hoverExpanded;int openMenus;DateTime enteredAt=DateTime.MinValue,leftAt=DateTime.MinValue;
    public ShelfForm(string dataPath,bool test){
        testMode=test;statePath=Path.Combine(dataPath,"preferences.json");diagnosticPath=Path.Combine(dataPath,"status.json");
        Directory.CreateDirectory(dataPath);
        if(!test)try{SettingsService.HelpFile(dataPath);}catch(IOException){}catch(UnauthorizedAccessException){}
        settings=AppSettings.Load(dataPath,!test);L.Select(settings.Language,dataPath);catalog.IconSize=settings.IconSize;Model=new ShelfModel(LoadPreferences());
        GroupRules.Normalize(Model.Pref);
        if(Model.Pref.CustomExceptions==null)Model.Pref.CustomExceptions=new List<string>();
        if(Model.Pref.LayoutVersion<3){Model.Pref.CompactWidth=0;Model.Pref.ExpandedWidth=280;Model.Pref.Pinned=false;Model.Pref.LayoutVersion=3;}
        if(Model.Pref.LayoutVersion<4){Model.Pref.TopInset=0;Model.Pref.LayoutVersion=4;}
        Text=ShelfPolicy.Name;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=Program.UiVerification;TopMost=true;AutoScaleMode=AutoScaleMode.None;RefreshTheme(DateTime.Now);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
        SetStyle(ControlStyles.StandardDoubleClick,true);
        SetFonts(1);MinimumSize=new Size(1,1);KeyPreview=true;
        tip.InitialDelay=500;tip.ReshowDelay=150;tip.AutoPopDelay=12000;
        MouseWheel+=delegate(object s,MouseEventArgs e){WheelAt(e.Location,e.Delta);};
        KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){dragging=false;Capture=false;Invalidate();}if(e.KeyCode==Keys.F2&&hover>=0&&hover<rows.Count)Rename(rows[hover]);};
        if(!test){
            shelfIcon=new Icon(typeof(ShelfForm),"WindowShelf.ico");
            Icon=shelfIcon;
            notificationIcon=new Icon(shelfIcon,SystemInformation.SmallIconSize);
            trayIcon=new NotifyIcon{Icon=notificationIcon,Text=L.TrayText(),Visible=true};
            trayIcon.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){TogglePause();}else if(e.Button==MouseButtons.Right)ShowMainMenu(Cursor.Position);};
            timer.Interval=300;timer.Tick+=delegate{Tick();};
            Shown+=delegate {
                if(!pauseKey)pauseKey=RegisterHotKey(Handle,1,0x4000|2|4,(uint)Keys.F12);
                shellEventHandler=OnShellOrderChanged;
                foregroundHook=WatchShellEvent(Native.ForegroundChanged);
                reorderHook=WatchShellEvent(Native.ObjectsReordered);
                showHook=WatchShellEvent(0x8002);
                RefreshWindows();UpdatePlacement();timer.Start();
            };
        }
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var c=base.CreateParams;if(!Program.UiVerification)c.ExStyle|=0x80;return c;}}
    Preferences LoadPreferences(){try{if(File.Exists(statePath)){var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(statePath));if(p!=null)return p;}}catch{}return new Preferences();}
    void Save(){if(testMode)return;if(root!=null){root.Save();return;}try{string t=statePath+".new";File.WriteAllText(t,new JavaScriptSerializer().Serialize(Model.Pref),new UTF8Encoding(false));if(File.Exists(statePath))File.Replace(t,statePath,null);else File.Move(t,statePath);}catch{tip.Show(L.T("preferencesError"),this,8,headerHeight,2500);}}
    void SetFonts(float s){scale=s;rowHeight=(int)Math.Round(settings.RowHeight*s);headerHeight=(int)Math.Round(settings.HeaderHeight*s);if(regular!=null){regular.Dispose();bold.Dispose();small.Dispose();}regular=new Font(settings.FontFamily,settings.FontSize*s,FontStyle.Regular,GraphicsUnit.Pixel);bold=new Font(settings.FontFamily,settings.FontSize*s,FontStyle.Bold,GraphicsUnit.Pixel);small=new Font("Microsoft YaHei UI",12*s,FontStyle.Regular,GraphicsUnit.Pixel);Font=regular;}
    int S(int v){return (int)Math.Round(v*scale);}
    static Color C(string hex,string fallback){return ShelfPalette.Parse(hex,fallback);}
    void RefreshTheme(DateTime now) {
        var current = settings.Themes.Resolve(settings.Colors, now);
        if (ReferenceEquals(palette, current)) return;
        palette = current;
        BackColor = C(palette.Background, "#F3F4F6");
        PlaceSearch();
        if (editor != null) {
            editor.BackColor = BackColor;
            editor.ForeColor = C(palette.Text, "#303844");
        }
        Invalidate();
    }
    void ReloadSettings(){
        if(root!=null){root.ReloadSettings();return;}
        string folder=Path.GetDirectoryName(statePath);
        var next=AppSettings.Load(folder,true);
        if(settings.TrayContent!=next.TrayContent) {
            var serializer=new JavaScriptSerializer();
            var previous=serializer.Serialize(settings);
            int content=next.TrayContent;
            next.TrayContent=settings.TrayContent;
            bool onlyContent=previous==serializer.Serialize(next);
            next.TrayContent=content;
            if(onlyContent){
                settings.TrayContent=content;
                foreach(var view in mirrors.Values.Concat(new[]{this}))
                    if(view.Visible&&!view.paused&&!view.temporarilyHidden)view.PlaceBody(view.Width);
                return;
            }
        }
        ClearStrip();hoverExpanded=false;enteredAt=DateTime.MinValue;
        if(editor!=null)FinishRename(true);
        bool modeChanged=settings.GroupMode!=next.GroupMode;
        if(modeChanged)ApplyGroupMode(next.GroupMode,null);
        bool icons=settings.IconSize!=next.IconSize;
        bool metrics=icons||settings.FontSize!=next.FontSize||settings.FontFamily!=next.FontFamily||
            settings.RowHeight!=next.RowHeight||settings.HeaderHeight!=next.HeaderHeight;
        if(next.ContinuousScroll!=settings.ContinuousScroll)
            foreach(var view in mirrors.Values.Concat(new[]{this}))view.ResetList();
        settings=next;
        if(modeChanged)Save();
        L.Select(settings.Language,folder);
        if(trayIcon!=null)trayIcon.Text=L.TrayText();
        tip.SetToolTip(this,null);hover=-1;
        if(icons){catalog.Dispose();catalog=new WindowCatalog{IconSize=settings.IconSize};}
        RefreshTheme(DateTime.Now);
        if(metrics)SetFonts(scale);
        if(icons)RefreshWindows();else RefreshViews();
        UpdatePlacement();Invalidate();
    }
    readonly StatusGate statusGate=new StatusGate();
    readonly CatalogChanges catalogChanges=new CatalogChanges();
    bool? lastEditing,lastPaused,lastBoundary,lastVisible;
    void Tick(){
        if(IsDisposed)return;
        try {
            if((paused||tick%6==0) && ShelfPolicy.DailyActive()){Close();return;}
            if(!paused && HoldForCapture())return;
            tick++;
            if(!paused){
                RefreshTheme(DateTime.Now);
                if((DateTime.UtcNow-lastScan).TotalMilliseconds>=settings.RefreshIntervalMs &&
                   !dragging && editor==null && mirrors.Values.All(v=>!v.dragging&&v.editor==null)){
                    lastScan=DateTime.UtcNow;
                    ScanWindows(true);
                }
                UpdatePlacement(true);
            }
            if(paused && statusGate.HeartbeatPending(DateTime.UtcNow) && lastPaused==true && lastVisible==Visible && lastEditing==(editor!=null))return;
            if(paused || tick%6==0 || lastEditing!=(editor!=null) || lastPaused!=paused ||
               lastBoundary!=temporarilyHidden || lastVisible!=Visible)WriteStatus();
        }catch(Exception e){WriteError(e);}
    }
    void WriteError(Exception e){try{File.WriteAllText(Path.Combine(Path.GetDirectoryName(statePath),"last-error.txt"),e.GetType().Name+": "+e.Message);}catch{}}
    public void RefreshWindows(){ScanWindows(false);}
    void ScanWindows(bool scheduled){
        if(root!=null){root.RefreshWindows();return;}
        var filtered=Model.Windows;
        Model.Windows=allWindows=catalog.Scan(Model.Pref);
        bool changed=false;
        Model.Pref.Rules.Apply(allWindows,StillAlive);
        var current=new HashSet<string>(allWindows.Select(w=>w.Group));
        foreach(var key in Model.Pref.GroupOrder.Where(g=>g.StartsWith("solo:",StringComparison.Ordinal)&&!current.Contains(g)).ToList()){
            Model.Pref.GroupOrder.Remove(key);Model.Pref.WindowOrder.Remove(key);changed=true;
        }
        foreach(var g in Model.Windows.Select(w=>w.Group).Distinct()){
            if(!Model.Pref.GroupOrder.Contains(g)){Model.Pref.GroupOrder.Add(g);changed=true;}
            List<string> order;if(!Model.Pref.WindowOrder.TryGetValue(g,out order)){order=new List<string>();Model.Pref.WindowOrder[g]=order;}
            foreach(var w in Model.Windows.Where(w=>w.Group==g))if(!order.Contains(w.Id)){order.Add(w.Id);changed=true;}
        }
        var ids=new HashSet<string>(Model.Windows.Select(w=>w.Id));
        foreach(var order in Model.Pref.WindowOrder.Values)if(order.RemoveAll(id=>!ids.Contains(id))>0)changed=true;
        foreach(var id in Model.Pref.WindowAliases.Keys.Where(id=>!ids.Contains(id)).ToArray()){Model.Pref.WindowAliases.Remove(id);changed=true;}
        if(changed)Save();
        if(testMode){BuildRows();Invalidate();return;}
        // Scan mutates cached WindowItems in place. Compare immutable values, never the list itself.
        var screens=String.Join("|",Screen.AllScreens.Select(s=>s.DeviceName+(s.Primary?"*":"")));
        var delta=catalogChanges.Compare(allWindows,screens);
        if(scheduled && !changed && !delta.Layout && !Searching && !mirrors.Values.Any(v=>v.Searching)){
            Model.Windows=filtered;
            if(delta.Titles.Count!=0){
                InvalidateTitles(delta.Titles);
                foreach(var mirror in mirrors.Values)mirror.InvalidateTitles(delta.Titles);
            }
            return;
        }
        if(scheduled && !changed && !delta.Layout && delta.Titles.Count==0){
            Model.Windows=filtered;return;
        }
        RefreshViews();
    }
    void InvalidateTitles(HashSet<string> titles) {
        foreach(var row in rows)
            if(!row.Header && row.Window!=null && titles.Contains(row.Window.Id))InvalidateRow(row);
    }
    void InvalidateRow(ShelfRow row){
        if(!RowVisible(row))return;
        var dirty=Rectangle.Intersect(ClientRectangle,row.Bounds);
        // An empty rectangle means invalidate the entire control in WinForms.
        if(dirty.Width>0&&dirty.Height>0)Invalidate(dirty);
    }
    void ChangeHover(int next){
        if(hover==next)return;
        int old=hover;
        hover=next;
        if(old>=0&&old<rows.Count)InvalidateRow(rows[old]);
        if(next>=0&&next<rows.Count)InvalidateRow(rows[next]);
    }
    IntPtr WatchShellEvent(uint kind){
        // Out-of-context events arrive on the form thread. Skip our own reordering.
        const uint skipOwnProcess=2;
        return Native.SetWinEventHook(kind,kind==0x8002?0x8003u:kind,IntPtr.Zero,shellEventHandler,0,0,skipOwnProcess);
    }
    DateTime captureUntil;
    internal static bool CaptureOverlay(string name,string cls,Rectangle bounds,Rectangle screen) {
        return String.Equals(name,"Snipaste",StringComparison.OrdinalIgnoreCase) &&
            cls.StartsWith("Qt",StringComparison.Ordinal) && bounds.Contains(screen);
    }
    bool HoldForCapture(){
        var h=Native.GetForegroundWindow();
        if(h!=IntPtr.Zero){
            string cls=Native.Class(h);
            Native.RECT r;
            if(cls.StartsWith("Qt",StringComparison.Ordinal)&&Native.GetWindowRect(h,out r)){
                var screen=Screen.FromHandle(h).Bounds;
                if(r.Rect.Contains(screen)){
                    int pid=Native.Pid(h);
                    string name=Path.GetFileNameWithoutExtension(Native.PathOf(pid));
                    if(String.IsNullOrEmpty(name))try{using(var proc=Process.GetProcessById(pid))name=proc.ProcessName;}catch{}
                    if(CaptureOverlay(name,cls,r.Rect,screen)){
                        captureUntil=DateTime.UtcNow.AddMilliseconds(700);
                        return true;
                    }
                }
            }
        }
        // After the capture exits, Explorer can still be hidden for a few frames.
        if(DateTime.UtcNow<captureUntil && cover && !Native.IsWindowVisible(taskbarHandle))return true;
        captureUntil=DateTime.MinValue;
        return false;
    }
    void OnShellOrderChanged(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time){
        if(paused||!IsHandleCreated||Disposing)return;
        // Re-stack the already painted strip before any foreground or catalog work.
        if(kind==Native.ObjectsReordered&&window!=taskbarHandle&&window!=Native.GetDesktopWindow()
            && window!=overflow&&!mirrors.Values.Any(v=>v.taskbarHandle==window))return;
        if(kind==Native.ObjectsReordered || kind==Native.ForegroundChanged){
            FastRail();
            foreach(var view in mirrors.Values)view.FastRail();
        }
        // Handle top-level show/hide immediately, including flyouts that lose focus
        // before the hide notification. The placement tick recovers missed events.
        if(kind==0x8002 || kind==0x8003){
            if(objectId==0 && childId==0 && window!=IntPtr.Zero &&
               (window==flyoutWindow || (kind==0x8002 && Native.Class(window)==OneDriveClass))){
                if(!HoldForCapture())RefreshFlyout(window);
                return;
            }
            if(objectId==0 && childId==0 && window!=IntPtr.Zero && Native.Class(window)==Native.OverflowClass){
                if(!HoldForCapture()){
                    if(Visible&&!temporarilyHidden)RestoreOrder();
                    foreach(var view in mirrors.Values)if(view.Visible)view.RestoreOrder();
                }
                return;
            }
            if(kind==0x8003 || (window!=taskbarHandle&&!mirrors.Values.Any(v=>v.taskbarHandle==window)))return;
        }
        if(HoldForCapture())return;
        if(kind==Native.ForegroundChanged){RefreshFlyout(window);RefreshSearchPanel(window);}
        if(Visible&&!temporarilyHidden)RestoreOrder();
        foreach(var view in mirrors.Values)if(view.Visible)view.RestoreOrder();
    }
    bool FullScreenOrShellMenu(){
        IntPtr h=Native.GetForegroundWindow();if(h==IntPtr.Zero||Native.Pid(h)==Native.SelfId)return false;
        string cls=Native.Class(h);if(cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||cls=="Progman"||cls=="WorkerW")return false;
        string path=Native.PathOf(Native.Pid(h));string p=Path.GetFileNameWithoutExtension(path);
        var panel=Host.searchPanel;
        Native.RECT r;
        bool covers=Native.GetWindowRect(h,out r)&&r.Rect.Contains(Screen.FromRectangle(taskRect).Bounds);
        return DesktopEntry.HideForShell(p,settings.SearchCoexist,!panel.IsEmpty,covers);
    }
    public void UpdatePlacement(){UpdatePlacement(false);}
    void UpdatePlacement(bool captureChecked){if(testMode)return;
        if(!captureChecked&&root==null&&!paused&&HoldForCapture())return;
        if(root==null){
            if(!paused){var front=Native.GetForegroundWindow();RefreshFlyout(front);RefreshSearchPanel(front);}
            UpdateMirrors();
        }
        bool valid=!paused&&GetGeometry();
        if(!valid)reservation.Dispose();
        temporarilyHidden=!valid||FullScreenOrShellMenu();
        if(paused||temporarilyHidden){HideSpace();ClearStrip();if(Visible)Hide();return;}
        int top=taskRect.Top+S(settings.TopInset),bottom=trayRect.Top-(cover?S(3):0);
        if(bottom-top<headerHeight+rowHeight){HideSpace();ClearStrip();reservation.Dispose();if(Visible)Hide();return;}
        bool inside=(Bounds.Contains(Cursor.Position)&&(Region==null||Region.IsVisible(PointToClient(Cursor.Position))))||editor!=null||openMenus>0||dragging||thumbDrag||SearchActive;
        DateTime now=DateTime.UtcNow;
        if(SearchActive)hoverExpanded=true;
        if(inside){
            leftAt=DateTime.MinValue;
            if(enteredAt==DateTime.MinValue)enteredAt=now;
            if(KeepCompact(PointToClient(Cursor.Position)))enteredAt=now;
            else if(ViewOptions.HoverOpens(settings,Model.Pref)&&(now-enteredAt).TotalMilliseconds>=settings.HoverExpandDelayMs)hoverExpanded=true;
        }
        else{ClearStrip();enteredAt=DateTime.MinValue;if(leftAt==DateTime.MinValue)leftAt=now;if((now-leftAt).TotalMilliseconds>=settings.HoverCollapseDelayMs)hoverExpanded=false;}
        if(!Reading)ClearStrip();
        int width=Pinned||hoverExpanded?ExpandedPixels:taskRect.Width+strip.Width;
        PlaceBody(width);
        if(!Visible)Show();
        RestoreOrder();
        IntPtr foreground=Native.GetForegroundWindow();IntPtr a=Native.GetAncestor(foreground,3);if(Native.Pid(foreground)!=Native.SelfId&&active!=a){active=a;Invalidate();}
    }
    Rectangle previewBounds;
    int previewOverflow;
    public void BuildRows(){
        previewBounds=Rectangle.Empty;
        previewOverflow=0;
        var source=TaskViews.Rows(Model,Searching,Pinned,detailGroup,peekFolded,InlineGroup);
        int available=Math.Max(0,ListBottom-headerHeight);
        int capacity=Math.Max(1,available/rowHeight);
        rows=ListViewport.Arrange(source,capacity,settings.ContinuousScroll,ref page,out pageCount);
        OpenRows=rows.Count(r=>!DetailRow(r));
        int contentHeight=OpenRows*rowHeight;
        viewport.Measure(contentHeight,available);
        int y=headerHeight+(settings.CenterList&&pageCount==1?Math.Max(0,(available-contentHeight)/2):0)-viewport.Offset;
        int childY=0;
        foreach(var row in rows){
            if(!DetailRow(row)){
                row.Bounds=new Rectangle(0,y,ClientSize.Width,rowHeight);
                if(row.Header&&row.Group==detailGroup&&!row.Inline){
                    int panelHeight=row.Members.Count*rowHeight;
                    int top=Math.Max(headerHeight,Math.Min(y,ListBottom-panelHeight));
                    // Prefer a full panel below or above the header. Scroll a long
                    // preview on the larger side without hiding the header.
                    int bottom=ListBottom;
                    // A preview must not replace the group's close button with a child's.
                    if(Pinned||!AtRailClose(row)){
                        int below=ListBottom-y-rowHeight,above=y-headerHeight;
                        if(below>=panelHeight||below>=above)top=Math.Max(headerHeight,y+rowHeight);
                        else {bottom=Math.Min(ListBottom,y);top=Math.Max(headerHeight,bottom-panelHeight);}
                    }
                    previewBounds=Rectangle.FromLTRB(TextLeft,top,TextRight,bottom);
                    previewOverflow=Math.Max(0,panelHeight-previewBounds.Height);
                    detailScroll=Math.Min(detailScroll,previewOverflow);
                    childY=top-detailScroll;
                }
                y+=rowHeight;
            }else{
                row.Bounds=new Rectangle(TextLeft,childY,Math.Max(0,Width-IconRailWidth()),rowHeight);
                childY+=rowHeight;
            }
        }
        UpdateStrip();PlaceSearch();
    }
    void ScrollAt(Point point,int delta){
        int hit=Hit(point);
        if(hit>=0&&DetailRow(rows[hit])){
            detailScroll=Math.Max(0,Math.Min(previewOverflow,detailScroll+delta));
        }else {
            if(dragging) {
                if((DateTime.UtcNow-lastDragPage).TotalMilliseconds<450)return;
                lastDragPage=DateTime.UtcNow;
            }
            if(settings.ContinuousScroll)ScrollTo(viewport.Offset+Math.Sign(delta)*rowHeight);
            else SetPage(page+Math.Sign(delta));
            return;
        }
        BuildRows();if(Reading)ReadAt(Hit(point));Invalidate();
    }
    int IconRailWidth(){return taskRect.Width>0?taskRect.Width:S(92);}
    enum HeaderButton { Start, Search, Pin, Menu }
    Rectangle HeaderSlot(HeaderButton button){
        if((button==HeaderButton.Start&&!settings.ShowStartButton)||(button==HeaderButton.Search&&!settings.ShowSearchButton))return Rectangle.Empty;
        int count=2+(settings.ShowStartButton?1:0)+(settings.ShowSearchButton?1:0);
        int index=(int)button;
        if(button>HeaderButton.Start&&!settings.ShowStartButton)index--;
        if(button>HeaderButton.Search&&!settings.ShowSearchButton)index--;
        int rail=Math.Min(Width,IconRailWidth()),slot=Math.Min(S(30),rail/count);
        return new Rectangle(RailX+rail-(count-index)*slot,0,slot,headerHeight);
    }
    void DrawHeader(Graphics g){
        using(var brush=new SolidBrush(C(palette.Header,"#E9ECF0")))g.FillRectangle(brush,0,0,Width,headerHeight);
        var color=C(palette.Text,"#303844");var start=HeaderSlot(HeaderButton.Start);
        if(!start.IsEmpty){
            int tile=Math.Max(3,Math.Min(S(6),(start.Width-2)/2)),gap=Math.Max(1,S(2));
            int x=start.Left+(start.Width-tile*2-gap)/2,y=(headerHeight-tile*2-gap)/2;
            using(var brush=new SolidBrush(color))for(int i=0;i<4;i++)g.FillRectangle(brush,x+i%2*(tile+gap),y+i/2*(tile+gap),tile,tile);
        }
        var search=HeaderSlot(HeaderButton.Search);
        if(!search.IsEmpty){
            int size=Math.Max(6,Math.Min(S(10),search.Width-5));
            int x=search.Left+(search.Width-size-S(3))/2,y=(headerHeight-size-S(3))/2;
            using(var pen=new Pen(color,Math.Max(1,S(1)))){g.DrawEllipse(pen,x,y,size,size);g.DrawLine(pen,x+size*0.85f,y+size*0.85f,x+size+S(3),y+size+S(3));}
        }
        var align=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g,Pinned?"•":"↔",bold,HeaderSlot(HeaderButton.Pin),color,align);
        TextRenderer.DrawText(g,"⋯",bold,HeaderSlot(HeaderButton.Menu),color,align);
        int label=TextLeft+S(10);
        if(!Narrow&&TextRight>label)TextAt(g,L.F("windowCount",Model.Windows.Count),bold,new Rectangle(label,0,TextRight-label,headerHeight),color);
    }
    bool DetailRow(ShelfRow r){return r.Child&&!r.Inline;}
    bool RowVisible(ShelfRow r){return !DetailRow(r)||(!Narrow&&r.Group==detailGroup&&r.Bounds.IntersectsWith(previewBounds));}
    bool SecondaryRow(ShelfRow r){return r.Header?r.Members.Exists(w=>w.Secondary):r.Window.Secondary;}
    void DrawAppIcon(Graphics g,Bitmap icon,Rectangle iconBounds){if(icon==null)return;int size=iconBounds.Width,x=iconBounds.X,y=iconBounds.Y;if(icon.Width==size&&icon.Height==size){g.DrawImageUnscaled(icon,x,y);return;}var state=g.Save();g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(icon,new Rectangle(x,y,size,size),new Rectangle(0,0,icon.Width,icon.Height),GraphicsUnit.Pixel);g.Restore(state);}
    int Hit(Point p){if(p.Y<headerHeight || p.Y>=ListBottom || (!strip.IsEmpty && !strip.Contains(p) && (p.X<RailX||p.X>=RailX+IconRailWidth())))return -1;int parent=-1;
        for(int i=0;i<rows.Count;i++)if(RowVisible(rows[i])&&rows[i].Bounds.Contains(p)){
            if(DetailRow(rows[i])){if(previewBounds.Contains(p))return i;}
            else parent=i;
        }
        return parent;
    }
    void TextAt(Graphics g,string text,Font f,Rectangle rect,Color color){ReadingGeometry.DrawTitle(g,text,f,rect,color);}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;bool narrow=Narrow;
        var dirty=e.ClipRectangle;
        int bleed=Math.Max(2,S(4)); // antialiased line ends can cross a row boundary
        var clip=g.Save();g.SetClip(new Rectangle(0,headerHeight,Width,Math.Max(0,ListBottom-headerHeight)),CombineMode.Intersect);
        // Keep the original z-order without sorting and allocating a row index on every paint.
        for(int layer=0;layer<2;layer++)for(int i=0;i<rows.Count;i++){
            var r=rows[i];
            if(DetailRow(r)!=(layer==1)||r.Bounds.Bottom<dirty.Top-bleed||r.Bounds.Top>dirty.Bottom+bleed||
               r.Bounds.Bottom<headerHeight||r.Bounds.Top>Height||!RowVisible(r))continue;
            var rowState=g.Save();if(DetailRow(r)){g.SetClip(Rectangle.Intersect(r.Bounds,previewBounds),CombineMode.Intersect);using(var fill=new SolidBrush(BackColor))g.FillRectangle(fill,r.Bounds);}
            bool selected=r.Window!=null&&r.Window.Handle==active;
            bool secondary=SecondaryRow(r);
            if(secondary){using(var b=new SolidBrush(selected?C(palette.SecondaryActive,"#C5D6EC"):C(palette.Secondary,"#DCE5F2")))g.FillRectangle(b,new Rectangle(3,r.Bounds.Y+1,Width-7,rowHeight-2));
                if(r.Header&&r.Members.Exists(w=>!w.Secondary)){using(var b=new SolidBrush(C(palette.Background,"#F3F4F6")))g.FillRectangle(b,new Rectangle(3,r.Bounds.Y+1,(Width-7)/2,rowHeight-2));}
            }else if(selected||i==hover){using(var b=new SolidBrush(selected?C(palette.Active,"#E2E7ED"):C(palette.Hover,"#E9EDF2")))g.FillRectangle(b,new Rectangle(3,r.Bounds.Y+1,Width-7,rowHeight-2));}
            if(r.Header)PaintGroupCue(g,r);
            GroupMark(g,r);
            if(selected){using(var b=new SolidBrush(C(palette.Accent,"#56759A")))g.FillRectangle(b,new Rectangle(r.Bounds.Left+1,r.Bounds.Y+S(7),S(3),rowHeight-S(14)));}
            var fg=C(palette.Text,"#303844");var iconBounds=IconRect(r);DrawAppIcon(g,r.Header?HeaderIcon(r.Group,r.Members[0].Icon):r.Window.Icon,iconBounds);
            if(r.Header&&settings.ShowGroupCount)Badge(g,r,r.Members.Count);
            if(narrow) {
                if(InStrip(r))TextAt(g,ReadingTitle(r),r.Header?bold:regular,ReadingLabel(r),fg);
            }else{
                int x=LabelX(r);
                if(r.Header)TextAt(g,r.Inline||(!Pinned&&detailGroup==r.Group)?"▾":"▸",regular,new Rectangle(RightEdge?TextRight-S(14):TextLeft,r.Bounds.Y,S(14),rowHeight),fg);
                TextAt(g,r.Header?Model.GroupLabel(r.Group):r.Window.Label,r.Header?bold:regular,new Rectangle(x,r.Bounds.Y,LabelEnd(r)-x,rowHeight),fg);
            }
            PaintClose(g,r,i==hover);
            g.Restore(rowState);
        }
        if(dragging&&drop>=0&&drop<rows.Count){int yy=dropAfter?rows[drop].Bounds.Bottom:rows[drop].Bounds.Top;using(var p=new Pen(C(palette.Accent,"#56759A"),2))g.DrawLine(p,5,yy,Width-6,yy);}
        g.Restore(clip);
        if(dirty.Top<headerHeight+bleed)DrawHeader(g);
        if(rows.Count==0)TextAt(g,L.T(Searching?"newWindowSearch":"emptyList"),regular,new Rectangle(S(8),headerHeight+S(12),Width-S(16),rowHeight),C(palette.Text,"#303844"));
        DrawScroll(g);
        if(dirty.Bottom>FooterBounds.Top-bleed)DrawFooter(g);
    }
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);
        if(thumbDrag){ScrollTo(viewport.Drag(e.Y,Track,viewport.Thumb(Track,S(24)).Height,grip));return;}
        int h=Hit(e.Location);
        if(FooterBounds.Contains(e.Location)&&!dragging&&down<0){
            var hint=FooterHint(e.Location);
            if(tip.GetToolTip(this)!=hint)tip.SetToolTip(this,hint);
            if(hover!=-1||detailGroup!=null){ClearStrip();ClearGroupHover();BuildRows();Invalidate();}
            return;
        }
        if(e.Button==MouseButtons.None) {
            bool inTitle=strip.Contains(e.Location);
            if(Reading&&!inTitle)ReadAt(h);
        }
        if(!Reading && KeepCompact(e.Location))enteredAt=DateTime.UtcNow;
        if(e.Y<headerHeight&&down<0&&!dragging){
            if(Pinned&&openMenus==0&&editor==null){
                justFolded=null;
                if(detailGroup!=null){detailGroup=peekFolded=null;BuildRows();Invalidate();}
            }
            string label=HeaderSlot(HeaderButton.Start).Contains(e.Location)?DesktopEntry.Tooltip(settings):HeaderSlot(HeaderButton.Search).Contains(e.Location)?L.T("searchTooltip"):HeaderSlot(HeaderButton.Pin).Contains(e.Location)?L.T("pinTooltip"):HeaderSlot(HeaderButton.Menu).Contains(e.Location)?L.T("menuTooltip"):"";
            if(tip.GetToolTip(this)!=label)tip.SetToolTip(this,label);
            ChangeHover(-1);
            return;
        }
        if(!Reading&&e.Button==MouseButtons.None&&editor==null&&openMenus==0&&(h<0||!DetailRow(rows[h]))){
            string next=h>=0&&rows[h].Header&&!rows[h].Inline?rows[h].Group:null;
            if(next!=justFolded)justFolded=null;
            if(next!=null&&next==justFolded)next=null;
            if(next!=detailGroup){detailGroup=next;peekFolded=Pinned||Model.Pref.Collapsed.Contains(next)?next:null;detailScroll=0;BuildRows();h=Hit(e.Location);Invalidate();}
        }
        if(Reading&&h>=0){if(hover!=h){ChangeHover(h);tip.SetToolTip(this,null);}}
        else if(h!=hover){ChangeHover(h);tip.SetToolTip(this,h<0?L.T("shelfTooltip"):(rows[h].Header?GroupTip(rows[h].Group):rows[h].Window.Label+(rows[h].Window.Secondary?L.T("secondarySuffix"):"")+(String.IsNullOrEmpty(rows[h].Window.Alias)?"":L.F("originalTitle",rows[h].Window.Title))+L.T("windowHelp")));}
        if(!Searching&&down>=0&&e.Button==MouseButtons.Left){
            if(!dragging&&(Math.Abs(e.X-downPoint.X)>S(5)||Math.Abs(e.Y-downPoint.Y)>S(5))){dragging=true;dragged=true;Capture=true;tip.Hide(this);}
            if(dragging){
                int delta=e.Y>ListBottom-S(16)?rowHeight/2:e.Y<headerHeight+S(12)?-rowHeight/2:0;
                if(delta!=0)ScrollAt(e.Location,delta);
                drop=Hit(e.Location);dropAfter=drop>=0&&e.Y>rows[drop].Bounds.Top+rowHeight/2;Invalidate();
            }
        }
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(!dragging){if(openMenus==0){ClearStrip();justFolded=null;if(peekFolded!=null){detailGroup=peekFolded=null;BuildRows();}}hover=-1;Invalidate();}}
    WindowItem WindowAt(Point point){
        int index=Hit(point);
        if(index<0||rows[index].Header||CloseRect(rows[index]).Contains(point))return null;
        return rows[index].Window;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(GrabTrack(e))return;
        if(editor!=null&&!editor.Bounds.Contains(e.Location))FinishRename(true);
        var window=WindowAt(e.Location);
        pressedWindowId=window==null?null:window.Id;
        doubleClickOnWindow=e.Button==MouseButtons.Left&&e.Clicks==2&&pressedWindowId!=null&&pressedWindowId==firstClickId;
        firstClickId=null;
        down=-1;dragOrigin=null;dragged=false;pressedClose=null;
        if(e.Button!=MouseButtons.Left||e.Y<headerHeight)return;
        int h=Hit(e.Location);
        if(h<0)return;
        var row=rows[h];
        var close=CloseRect(row);
        if(!close.Contains(e.Location)){down=h;dragOrigin=row;downPoint=e.Location;}
        else if(h==hover){pressedClose=row;pressedCloseBounds=RectangleToScreen(close);}
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);int h=Hit(e.Location);var closing=pressedClose;pressedClose=null;
        if(thumbDrag){thumbDrag=false;Capture=false;Invalidate();return;}
        if(dragging){if(dragOrigin!=null&&drop>=0&&drop<rows.Count){var from=dragOrigin;var to=rows[drop];if(!from.Child)Model.MoveGroup(from.Group,to.Group,dropAfter);else if(!to.Header&&from.Group==to.Group)Model.MoveWindow(from.Group,from.Window.Id,to.Window.Id,dropAfter);Save();}dragging=false;Capture=false;drop=-1;down=-1;BuildRows();Invalidate();return;}
        down=-1;if(dragged)return;
        // Consume the release even on cancellation. Never toggle a group or activate
        // a different control if the pointer or the list moved during a close click.
        if(closing!=null&&e.Button==MouseButtons.Left){
            if(h>=0)ReleaseClose(closing,rows[h],e.Location);
            return;
        }
        if(FooterBounds.Contains(e.Location)){FooterClick(e);return;}
        if(HeaderSlot(HeaderButton.Start).Contains(e.Location)&&(e.Button==MouseButtons.Left||e.Button==MouseButtons.Right)){
            StartEntry(e.Button==MouseButtons.Right);
            return;
        }
        if(e.Button==MouseButtons.Right){if(h>=0)ShowRowMenu(rows[h],PointToScreen(e.Location));else ShowMainMenu(PointToScreen(e.Location));return;}
        if(e.Button==MouseButtons.Middle){
            var window=WindowAt(e.Location);
            if(window!=null&&window.Id==pressedWindowId&&IsCurrentWindow(window)){
                Native.ShowWindowAsync(window.Handle,3);
                Native.SetForegroundWindow(window.Handle);
            }
            return;
        }
        if(e.Button!=MouseButtons.Left)return;
        if(e.Y<headerHeight){
            if(HeaderSlot(HeaderButton.Search).Contains(e.Location))OpenShellShortcut((ushort)Keys.S);
            else if(HeaderSlot(HeaderButton.Menu).Contains(e.Location))ShowMainMenu(PointToScreen(e.Location));
            else if(HeaderSlot(HeaderButton.Pin).Contains(e.Location))ToggleWidth();
            return;
        }
        if(h<0)return;var row=rows[h];
        if(CloseRect(row).Contains(e.Location))return;
        if(row.Header){
            if(CompactOnly){CompactMenu(row.Group,PointToScreen(e.Location));return;}
            if(Pinned){TogglePinnedGroup(row.Group);return;}
            bool wasOpen=!Narrow&&detailGroup==row.Group&&peekFolded==null;
            peekFolded=null;
            detailGroup=row.Group;detailScroll=0;
            if(!wasOpen){justFolded=null;ClearStrip();Model.Pref.Collapsed.Remove(row.Group);hoverExpanded=true;UpdatePlacement();}
            else {justFolded=row.Group;detailGroup=null;if(!Model.Pref.Collapsed.Contains(row.Group))Model.Fold(row.Group);}
            Save();BuildRows();Invalidate();
        }else if(row.Window.Id==pressedWindowId&&IsCurrentWindow(row.Window)){
            if(doubleClickOnWindow){
                Native.ShowWindowAsync(row.Window.Handle,6);
            }else{
                ActivateWindow(row.Window);
            }
            firstClickId=doubleClickOnWindow?null:row.Window.Id;
        }
    }
    static bool IsCurrentWindow(WindowItem w){return Native.IsWindow(w.Handle)&&Native.Pid(w.Handle)==w.Pid;}
    void OpenShellShortcut(ushort key){if(!testMode&&!Native.SendWindowsShortcut(key))tip.Show(L.T("shellMenuError"),this,8,headerHeight,2000);}
    static bool IsForeground(WindowItem w){return Native.GetAncestor(Native.GetForegroundWindow(),3)==w.Handle;}
    void TogglePinnedGroup(string group) {
        bool wasOpen=InlineGroup(group);
        if(!Host.ChangeGroupMode(GroupDisplay.Custom,group))return;
        if(wasOpen)justFolded=group;
    }
    // A single click starts from the currently visible preset. Menu presets
    // leave the last custom selection untouched, including apps not running.
    void ApplyGroupMode(GroupDisplay mode,string toggle) {
        var pref=Model.Pref;
        if(mode==GroupDisplay.Custom) {
            if(!pref.CustomDefaultOpen.HasValue||(toggle!=null&&settings.GroupMode!=GroupDisplay.Custom)){
                pref.CustomDefaultOpen=settings.AllMembers;
                pref.CustomExceptions.Clear();
            }
            if(toggle!=null&&!pref.CustomExceptions.Remove(toggle))pref.CustomExceptions.Add(toggle);
        }
        if(mode==GroupDisplay.Folded)pref.Collapsed=(testMode?Model.Windows:allWindows).Select(w=>w.Group).Distinct().ToList();
        foreach(var view in mirrors.Values.Concat(new[]{this}))view.ClearGroupHover();
    }
    void ClearGroupHover(){
        detailGroup=peekFolded=justFolded=null;detailScroll=0;hover=-1;tip.SetToolTip(this,null);
    }
    bool ChangeGroupMode(GroupDisplay mode,string toggle=null) {
        string file=Path.Combine(Path.GetDirectoryName(statePath),"settings.json");
        try {
            if(mode!=settings.GroupMode){
                var json=new JavaScriptSerializer();
                string old=File.Exists(file)?File.ReadAllText(file):null;
                var data=old==null?new Dictionary<string,object>():json.Deserialize<Dictionary<string,object>>(old);
                data["AllMembers"]=mode==GroupDisplay.Expanded;
                data["CustomGroups"]=mode==GroupDisplay.Custom;
                string current=json.Serialize(data);
                if(!testMode)LocalFile.Save(file,old,current);
                if(settingsForm!=null&&!settingsForm.IsDisposed)settingsForm.PushChange(old,current);
            }
            ApplyGroupMode(mode,toggle);
            settings.GroupMode=mode;
            ResetViews();
            return true;
        } catch(Exception ex){tip.Show(L.T("appearanceError")+ex.Message,this,8,headerHeight,3000);return false;}
    }
    void ResetViews(){
        foreach(var v in Host.mirrors.Values.Concat(new[]{Host})){
            v.ClearStrip();v.ClearGroupHover();v.hoverExpanded=false;v.enteredAt=DateTime.MinValue;
            v.BuildRows();v.Invalidate();
        }
        Save();Host.UpdatePlacement();
    }
    internal static bool ShouldMinimize(bool minimized,bool foreground){return !minimized&&foreground;}
    void ActivateWindow(WindowItem w){
        if(!IsCurrentWindow(w))return;
        if(ShouldMinimize(Native.IsIconic(w.Handle),IsForeground(w))){Native.ShowWindowAsync(w.Handle,6);return;}
        BringWindowForward(w);
    }
    void BringWindowForward(WindowItem w){
        var h=Native.GetLastActivePopup(w.Handle);if(h==IntPtr.Zero||!Native.IsWindowVisible(h))h=w.Handle;
        if(Native.IsIconic(w.Handle)){Native.ShowWindowAsync(w.Handle,9);h=w.Handle;}
        if(!Native.SetForegroundWindow(h))tip.Show(L.T("foregroundError"),this,8,headerHeight,2400);
    }
    void ReleaseClose(ShelfRow from,ShelfRow to,Point point) {
        if(from.Header!=to.Header)return;
        if(!ReadingGeometry.Release(from.Header?from.Group:from.Window.Id,to.Header?to.Group:to.Window.Id,
            pressedCloseBounds,RectangleToScreen(CloseRect(to)),PointToScreen(point)))return;
        if(from.Header)CloseGroup(from.Group,from.Members);
        else CloseWindow(to.Window);
    }
    void CloseGroup(string group,List<WindowItem> targets) {
        // The original row holds the full group, including members on other pages.
        // Recheck membership before posting WM_CLOSE, including for the menu action.
        var remainingIds=new HashSet<string>(Model.Windows.Where(w=>w.Group==group).Select(w=>w.Id));
        foreach(var window in targets)
            if(remainingIds.Remove(window.Id))CloseWindow(window);
    }
    void CloseWindow(WindowItem w){if(testMode)return;if(!Native.IsWindow(w.Handle)||Native.Pid(w.Handle)!=w.Pid)return;if(!Native.PostMessage(w.Handle,0x10,IntPtr.Zero,IntPtr.Zero))tip.Show(L.T("closeDenied"),this,8,headerHeight,3000);}
    void MoveToOtherScreen(WindowItem w){string error;if(!WindowMover.Move(w,true,out error))tip.Show(error,this,8,headerHeight,3500);else{RefreshWindows();Invalidate();}}
    void Rename(ShelfRow r){
        if(r.Header&&Model.Pref.Rules.Find(r.Group)!=null){EditUserGroup(Model.Pref.Rules.Find(r.Group),null);return;}
        if(editor!=null)FinishRename(true);editingRow=r;hoverExpanded=true;UpdatePlacement();
        editor=new TextBox{Text=r.Header?Model.GroupLabel(r.Group):r.Window.Label,Font=regular,BorderStyle=BorderStyle.FixedSingle,BackColor=this.BackColor,ForeColor=C(palette.Text,"#303844")};
        Controls.Add(editor);PlaceEditor();tip.Hide(this);
        editor.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;e.Handled=true;FinishRename(e.KeyCode==Keys.Enter);}};
        editor.LostFocus+=delegate{if(!finishingEdit)FinishRename(true);};
        if(!testMode)BeginInvoke(new Action(delegate{if(editor!=null){Activate();editor.Focus();editor.SelectAll();}}));
    }
    void PlaceEditor(){if(editor==null||editingRow==null)return;var r=rows.FirstOrDefault(item=>item.Group==editingRow.Group&&item.Header==editingRow.Header&&(item.Header||item.Window.Id==editingRow.Window.Id));if(r==null)return;editingRow=r;int x=LabelX(r);editor.SetBounds(x,r.Bounds.Y+S(6),Math.Max(S(30),LabelEnd(r)-x),S(28));}
    void FinishRename(bool save){if(editor==null||finishingEdit)return;finishingEdit=true;var control=editor;var row=editingRow;string text=control.Text;editor=null;editingRow=null;
        if(save){if(row.Header){if(String.IsNullOrWhiteSpace(text))Model.Pref.GroupAliases.Remove(row.Group);else Model.Pref.GroupAliases[row.Group]=text.Trim();}else Model.Alias(row.Window,text);Save();}
        Controls.Remove(control);control.Dispose();finishingEdit=false;Invalidate();
    }
    ContextMenuStrip MakeMenu(){var m=new ContextMenuStrip();m.Opened+=delegate{openMenus++;};m.Closed+=delegate{openMenus=Math.Max(0,openMenus-1);};return m;}
    void ShowShelfMenu(ContextMenuStrip menu,Point screenPoint){
        PreparePopup(menu,screenPoint);
        // A normal row click preserves focus. A context menu needs a foreground
        // owner so Windows can dismiss it when the next click goes to another app.
        if(Visible){
            Native.SetForegroundWindow(Handle);
            menu.Show(this,PointToClient(screenPoint));
        }else{
            // The notification icon can open this menu while the shelf is paused.
            menu.Show(screenPoint);
            Native.SetForegroundWindow(menu.Handle);
        }
    }
    void ShowRowMenu(ShelfRow r,Point p) {
        ShowShelfMenu(MakeRowMenu(r),p);
    }
    ContextMenuStrip MakeRowMenu(ShelfRow r) {
        var m=MakeMenu();
        if(r.Header&&Model.Pref.Rules.Find(r.Group)!=null) {
            var group=Model.Pref.Rules.Find(r.Group);
            m.Items.Add(L.T("editGroup"),null,delegate{EditUserGroup(group,null);});
        } else {
            m.Items.Add(L.T("rename"),null,delegate{Rename(r);});
            m.Items.Add(r.Header?L.T("restoreAppName"):L.T("restoreTitle"),null,delegate{
                if(r.Header)Model.Pref.GroupAliases.Remove(r.Group);else Model.Alias(r.Window,null);
                Save();Invalidate();
            });
        }
        if(!r.Header)AddAssignment(m,r.Window);
        else {
            m.Items.Add(GroupManager());
            var rules=Model.Pref.Rules;
            foreach(var app in Model.Children(r.Group).Select(GroupRules.Application).Distinct(StringComparer.OrdinalIgnoreCase))
                m.Items.Add(Caption(L.F("neverApp",app)),null,delegate{rules.ToggleNever(app);Regroup();});
        }
        m.Items.Add(new ToolStripSeparator());
        if(r.Header){
            if(CompactOnly)m.Items.Add(L.T("members"),null,delegate{CompactMenu(r.Group,Cursor.Position);});
            else if(Pinned)m.Items.Add(r.Inline?L.T("collapse"):L.T("expand"),null,delegate{TogglePinnedGroup(r.Group);});
            else m.Items.Add(detailGroup==r.Group?L.T("collapse"):L.T("expand"),null,delegate{
                peekFolded=null;
                if(detailGroup==r.Group){justFolded=r.Group;detailGroup=null;if(!Model.Pref.Collapsed.Contains(r.Group))Model.Fold(r.Group);}
                else{justFolded=null;detailGroup=r.Group;Model.Pref.Collapsed.Remove(r.Group);hoverExpanded=true;UpdatePlacement();}
                Save();BuildRows();Invalidate();
            });
            var targets=Model.Children(r.Group);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(L.F("closeGroup",targets.Count),null,delegate{
                CloseGroup(r.Group,targets);
            });
        }
        else{AddMove(m,r.Window);m.Items.Add(L.T("activateWindow"),null,delegate{ActivateWindow(r.Window);});m.Items.Add(L.T("minimizeWindow"),null,delegate{if(Native.IsWindow(r.Window.Handle)&&Native.Pid(r.Window.Handle)==r.Window.Pid)Native.ShowWindowAsync(r.Window.Handle,6);});m.Items.Add(L.T("closeWindow"),null,delegate{CloseWindow(r.Window);});}
        return m;
    }
    void ShowMainMenu(Point p){var m=MakeMenu();m.Items.Add(Pinned?L.T("unpin"):L.T("pin"),null,delegate{ToggleWidth();});
        m.Items.Add(GroupManager());
        m.Items.Add(new ToolStripMenuItem(L.T("colorLegend")){Enabled=false});
        foreach(var mode in new[]{GroupDisplay.Expanded,GroupDisplay.Folded,GroupDisplay.Custom}) {
            var selected=mode;
            string label=mode==GroupDisplay.Expanded?"expandAll":mode==GroupDisplay.Folded?"collapseAll":"customGroups";
            m.Items.Add(new ToolStripMenuItem(L.T(label),null,delegate{if(Host.ChangeGroupMode(selected)&&selected!=GroupDisplay.Folded&&!Pinned)ToggleWidth();}){
                Checked=settings.GroupMode==mode&&(Pinned||mode==GroupDisplay.Folded)});
        }
        m.Items.Add(new ToolStripSeparator());m.Items.Add((paused?L.T("resume"):L.T("pause"))+(Host.pauseKey?"    Ctrl+Alt+F12":""),null,delegate{TogglePause();});
        m.Items.Add(L.T("settings"),null,delegate{OpenSettings();});
        m.Items.Add(L.T("exit"),null,delegate{Host.Close();});ShowShelfMenu(m,p);
    }
    void OpenSettings(){Host.OpenEditor(null,null);}
    bool pauseKey;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        if(!testMode && root==null && trayIcon!=null && !pauseKey)
            pauseKey=RegisterHotKey(Handle,1,0x4000|2|4,(uint)Keys.F12);
    }
    protected override void OnHandleDestroyed(EventArgs e){
        if(pauseKey){UnregisterHotKey(Handle,1);pauseKey=false;}
        base.OnHandleDestroyed(e);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312&&pauseKey&&m.WParam.ToInt32()==1){TogglePause();return;}
        if(reservation!=null)reservation.Notice(m);
        // Keep the current app in the foreground until the row decides whether to minimize it.
        if(m.Msg==0x21&&editor==null){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        if(settingsForm!=null)settingsForm.Close();
        timer.Stop();reservation.Dispose();ShutMirrors();
        if(foregroundHook!=IntPtr.Zero)Native.UnhookWinEvent(foregroundHook);
        if(reorderHook!=IntPtr.Zero)Native.UnhookWinEvent(reorderHook);
        if(showHook!=IntPtr.Zero)Native.UnhookWinEvent(showHook);
        Save();if(trayIcon!=null){trayIcon.Visible=false;trayIcon.Dispose();}
        if(notificationIcon!=null)notificationIcon.Dispose();
        if(shelfIcon!=null){Icon=null;shelfIcon.Dispose();}
        catalog.Dispose();base.OnFormClosed(e);
    }
    protected override void Dispose(bool disposing) {
        if (disposing){ReleaseRail();ClearAvatars();if(space!=null)space.Dispose();reservation.Dispose();tip.Dispose();}
        base.Dispose(disposing);
    }
    public void WriteStatus(){
        try {
            var snapshot=new {
                visible=Visible,paused=paused,boundaryValid=!temporarilyHidden,
                bounds=new{x=Left,y=Top,width=Width,height=Height},
                tray=new{x=trayRect.X,y=trayRect.Y,width=trayRect.Width,height=trayRect.Height},
                windowCount=Model.Windows.Count,groupCount=Model.Windows.Select(w=>w.Group).Distinct().Count(),rowCount=rows.Count,
                expanded=Pinned||hoverExpanded,pinned=Pinned,inlineEditing=editor!=null,
                compactWidth=Model.Pref.CompactWidth,expandedWidth=settings.ExpandedWidth,hotkey=pauseKey
            };
            var lines=rows.Select(r=>new{header=r.Header,
                handle=(r.Header?r.Members[0].Handle:r.Window.Handle).ToInt64(),
                y=r.Bounds.Y,height=r.Bounds.Height,alias=!r.Header&&!String.IsNullOrEmpty(r.Window.Alias)}).ToArray();
            var fixtures=Model.Windows.Where(w=>w.Title.StartsWith("WindowShelf 验证窗口"))
                .Select(w=>new{handle=w.Handle.ToInt64(),title=w.Title,label=w.Label}).ToArray();
            var now=DateTime.UtcNow;
            if(!statusGate.Due(now,snapshot,lines,fixtures))return;
            var json=new JavaScriptSerializer().Serialize(new {
                utc=now.ToString("o"), snapshot.visible,snapshot.paused,snapshot.boundaryValid,
                snapshot.bounds,snapshot.tray,snapshot.windowCount,snapshot.groupCount,snapshot.rowCount,
                snapshot.expanded,snapshot.pinned,snapshot.inlineEditing,snapshot.compactWidth,
                snapshot.expandedWidth,snapshot.hotkey,rows=lines,fixtures=fixtures
            });
            File.WriteAllText(diagnosticPath,json,new UTF8Encoding(false));
            statusGate.Written(now,snapshot,lines,fixtures);
            lastEditing=editor!=null;lastPaused=paused;lastBoundary=temporarilyHidden;lastVisible=Visible;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        catch(Exception error){Debug.WriteLine(error);}
    }
#if LEGACY_UI_TESTS
    public void RunUiTests(List<string> results){
        var originalSize=ClientSize;ClientSize=new Size(92,700);
        var buttons=(HeaderButton[])Enum.GetValues(typeof(HeaderButton));
        foreach(bool start in new[]{false,true})foreach(bool search in new[]{false,true}){
            settings.ShowStartButton=start;settings.ShowSearchButton=search;ClientSize=new Size(92,700);
            var compactHeader=buttons.Select(HeaderSlot).ToArray();ClientSize=new Size(280,700);
            Assert(compactHeader.SequenceEqual(buttons.Select(HeaderSlot)),"header hit targets stay fixed during hover expansion",results);
            Assert(HeaderSlot(HeaderButton.Start).IsEmpty!=start&&HeaderSlot(HeaderButton.Search).IsEmpty!=search,"hidden header buttons have no hit targets",results);
        }
        ClientSize=originalSize;
        RunZOrderTests(results);
        Assert(ShouldMinimize(false,true),"foreground row click minimizes",results);
        Assert(!ShouldMinimize(true,true),"minimized row click restores",results);
        Assert(!ShouldMinimize(false,false),"background row click activates",results);
        Message activation=Message.Create(Handle,0x21,IntPtr.Zero,IntPtr.Zero);WndProc(ref activation);Assert(activation.Result==new IntPtr(3),"row click does not steal foreground before toggle",results);
        Bounds=new Rectangle(320,160,240,350);Model.Windows=new List<WindowItem>{new WindowItem{Id="a1",Group="a",App="Word",Title="文档甲",Icon=SystemIcons.Application.ToBitmap()},new WindowItem{Id="a2",Group="a",App="Word",Title="文档乙",Icon=SystemIcons.Application.ToBitmap()},new WindowItem{Id="b1",Group="b",App="Code",Title="项目",Icon=SystemIcons.Application.ToBitmap()}};
        Model.Pref.GroupOrder=new List<string>{"a","b"};
        BuildRows();Assert(rows.Count==4,"group rows",results);
        Rename(rows[1]);Assert(editor!=null&&editor.Parent==this&&editor.Bounds.IntersectsWith(rows[1].Bounds),"rename editor stays inside original row",results);editor.Text="行内编辑验证";FinishRename(true);Assert(Model.Windows[0].Alias=="行内编辑验证","inline rename commits",results);
        Rename(rows[1]);editor.Text="不应保存";FinishRename(false);Assert(Model.Windows[0].Alias=="行内编辑验证","cancel inline rename preserves prior alias",results);
        Rename(rows[1]);editor.Text="";FinishRename(true);Assert(Model.Windows[0].Alias==null,"empty inline name follows title",results);
        Model.Alias(Model.Windows[0],"论文正文");Model.Windows[0].Title="文档甲 - 已更新";Assert(Model.Windows[0].Label=="论文正文","alias survives live title change",results);
        Model.Alias(Model.Windows[0],null);Assert(Model.Windows[0].Label=="文档甲 - 已更新","restore follows latest title",results);
        OnMouseMove(new MouseEventArgs(MouseButtons.None,0,12,rows[0].Bounds.Y+10,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,12,rows[0].Bounds.Y+10,0));Assert(rows.Count==2,"click collapse",results);
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,12,rows[0].Bounds.Y+10,0));Assert(rows.Count==4,"click expand",results);
        OnMouseMove(new MouseEventArgs(MouseButtons.None,0,40,rows[0].Bounds.Y+5,0));
        int y1=rows[1].Bounds.Y+10,y2=rows[2].Bounds.Bottom-4;
        Assert(Hit(new Point(40,y1))==0&&Hit(new Point(LabelX(rows[1]),y1))==1,"two columns have independent click targets",results);
        int detailX=LabelX(rows[1])+2;OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,detailX,y1,0));OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,detailX,y2,0));OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,detailX,y2,0));Assert(Model.Children("a")[0].Id=="a2","mouse drag window order",results);
        int yb=rows[3].Bounds.Y+10,yt=rows[0].Bounds.Y+2;OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,50,yb,0));OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,50,yt,0));OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,50,yt,0));Assert(Model.Groups()[0]=="b","mouse drag group order",results);
        Model.Fold("a");BuildRows();Assert(rows.Count==2,"fold survives reorder",results);
        var serialized=new JavaScriptSerializer().Serialize(Model.Pref);var restored=new JavaScriptSerializer().Deserialize<Preferences>(serialized);Assert(restored.GroupOrder[0]=="b"&&restored.Collapsed.Contains("a"),"saved layout roundtrip",results);
        Model.Pref.Collapsed.Clear();BuildRows();ClientSize=new Size(240,100);BuildRows();Assert(MaxScroll()>0,"overflow scroll instead of shrink",results);Assert(rowHeight==44,"larger row height remains fixed",results);
        ClientSize=new Size(280,700);BuildRows();foreach(var r in rows.Where(r=>!r.Header))Assert(CloseRect(r).Right<=Width&&CloseRect(r).Width>=40,"large close target inside expanded row",results);
        Assert(Math.Abs((rows[0].Bounds.Top-headerHeight)-(ClientSize.Height-rows.Last(r=>!DetailRow(r)).Bounds.Bottom))<=1,"expanded rail centered",results);
        var expandedIcons=rows.Where(r=>!DetailRow(r)).ToDictionary(r=>r.Group,r=>IconRect(r));
        ClientSize=new Size(92,700);BuildRows();Assert(rows.Count(RowVisible)==2,"compact mode has one icon per application",results);
        foreach(var r in rows.Where(RowVisible)){Assert(CloseRect(r).IsEmpty,"compact mode has no close target",results);var rect=IconRect(r);Assert(Math.Abs((rect.Left+rect.Right)-ClientSize.Width)<=1,"compact icon centered",results);Assert(rect==expandedIcons[r.Group],"hover resize preserves icon x and y",results);Assert(Hit(new Point(rect.X+16,rect.Y+16))==rows.IndexOf(r),"compact icon click target matches expanded position",results);}
        var parents=rows.Where(r=>!DetailRow(r)).ToList();
        Assert(parents[0].Bounds.Bottom==parents[1].Bounds.Top,"children never leave gaps in the rail",results);
        Assert(Math.Abs((parents[0].Bounds.Top-headerHeight)-(ClientSize.Height-parents.Last().Bounds.Bottom))<=1,"compact rail centered",results);
        Model.Windows[0].Secondary=true;Assert(SecondaryRow(rows.First(r=>r.Group=="a")),"mixed monitor group marked",results);
        ClientSize=new Size(280,700);BuildRows();Assert(SecondaryRow(rows.First(r=>r.Window!=null&&r.Window.Id=="a1")),"secondary window marked",results);Assert(!SecondaryRow(rows.First(r=>r.Window!=null&&r.Window.Id=="a2")),"primary window not marked",results);
        foreach(var r in rows.Where(r=>!DetailRow(r)))Assert(IconRect(r)==expandedIcons[r.Group],"expand roundtrip does not move application icon",results);
        ClientSize=new Size(92,100);BuildRows();scroll=Math.Min(rowHeight,MaxScroll());BuildRows();int priorScroll=scroll;var scrolled=rows.Where(r=>!DetailRow(r)).ToDictionary(r=>r.Group,r=>IconRect(r));ClientSize=new Size(280,100);BuildRows();Assert(scroll==priorScroll,"hover preserves scroll offset",results);foreach(var r in rows.Where(r=>!DetailRow(r)))Assert(IconRect(r)==scrolled[r.Group],"overflow hover preserves icon positions",results);
        ClientSize=new Size(280,700);BuildRows();
    }
    public void RunZOrderTests(List<string> results){
        using(var overlay=new Form{ShowInTaskbar=false,TopMost=true})
        using(var taskbar=new Form{ShowInTaskbar=false,TopMost=true})
        using(var flyout=new Form{ShowInTaskbar=false,TopMost=true}){
            // Non-activating fixtures: no change to the real taskbar or app windows.
            IntPtr a=overlay.Handle,b=taskbar.Handle,c=flyout.Handle;
            foreach (var handle in new[] { a, b, c }) {
                if (!Native.SetWindowPos(handle, new IntPtr(-1), -30000, -30000, 2, 2, 0x250))
                    throw new InvalidOperationException("Could not position a z-order test window.");
            }
            Assert(Native.IsWindowVisible(b)&&Native.IsAbove(b,a)&&Native.IsAbove(c,b),"fixture reproduces background taskbar overlap",results);
            IntPtr foreground=Native.GetForegroundWindow();Native.RECT before,after;Native.GetWindowRect(a,out before);
            Assert(Native.KeepAboveTaskbar(a,b),"repair without taskbar foreground",results);
            Native.GetWindowRect(a,out after);
            Assert(Native.IsAbove(a,b),"overlay restored above taskbar",results);
            Assert(Native.IsAbove(c,a),"existing flyout stays above overlay",results);
            Assert(Native.GetForegroundWindow()==foreground,"z-order repair preserves foreground",results);
            Assert(before.Rect==after.Rect,"z-order repair preserves geometry",results);
            Assert(!Native.KeepAboveTaskbar(a,b),"already-correct z-order is unchanged",results);
            Assert(Native.SetWindowPos(b,new IntPtr(-1),0,0,0,0,0x213),"fixture request to raise the taskbar succeeds",results);
            Assert(Native.IsAbove(b,a)&&Native.IsAbove(b,c),"fixture taskbar actually rises above the overlay and flyout",results);
            Assert(Native.KeepAboveTaskbar(a,b)&&Native.IsAbove(a,b),"repeated taskbar raise recovers",results);

            Assert(Native.SetWindowPos(c,new IntPtr(-1),0,0,0,0,0x213)&&
                Native.SetWindowPos(b,c,0,0,0,0,0x213)&&Native.IsAbove(c,b)&&Native.IsAbove(b,a),
                "fixture taskbar can rise below an existing flyout",results);
            Assert(Native.KeepAboveTaskbar(a,b)&&Native.IsAbove(a,b)&&Native.IsAbove(c,a),
                "repeated raise below a flyout preserves the flyout's position",results);
            Assert(Native.GetForegroundWindow()==foreground&&Native.GetWindowRect(a,out after)&&before.Rect==after.Rect,
                "repeated repairs preserve overlay geometry and foreground",results);
        }
    }
    public void RunMonitorTests(List<string> results){
        if(Screen.AllScreens.Length<2){results.Add("SKIP: second monitor unavailable");return;}
        using(var fixture=new Form{Text="WindowShelf 跨屏验证",ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(Screen.PrimaryScreen.WorkingArea.X+180,Screen.PrimaryScreen.WorkingArea.Y+180,360,180)}){
            var w=new WindowItem{Handle=fixture.Handle,Pid=Native.SelfId};string error;
            Assert(!Native.OnSecondaryMonitor(w.Handle),"primary monitor detected",results);
            Assert(WindowMover.Move(w,false,out error),"normal window move: "+error,results);Assert(Native.OnSecondaryMonitor(w.Handle),"secondary monitor detected after move",results);
            Native.ShowWindowAsync(w.Handle,7);for(int i=0;i<30&&!Native.IsIconic(w.Handle);i++){Application.DoEvents();Thread.Sleep(10);}
            Assert(Native.IsIconic(w.Handle),"fixture minimized before transfer",results);
            Assert(WindowMover.Move(w,false,out error),"minimized transfer: "+error,results);Assert(Native.IsIconic(w.Handle),"transfer does not reveal minimized window",results);Assert(!Native.OnSecondaryMonitor(w.Handle),"minimized restore position now on primary",results);
            Assert(WindowMover.Move(w,true,out error),"move then reveal: "+error,results);for(int i=0;i<30&&Native.IsIconic(w.Handle);i++){Application.DoEvents();Thread.Sleep(10);}
            Assert(!Native.IsIconic(w.Handle)&&Native.OnSecondaryMonitor(w.Handle),"restored only after target monitor set",results);
            Native.ShowWindowAsync(w.Handle,3);Application.DoEvents();Thread.Sleep(100);Application.DoEvents();
            Assert(WindowMover.Move(w,false,out error),"maximized transfer: "+error,results);Assert(!Native.OnSecondaryMonitor(w.Handle),"maximized window moved to primary",results);
            fixture.Close();
        }
    }
    public void RunGestureTests(List<string> results,bool testForeground){
        using(var fixture=new Form{Text="Window Shelf gesture test",ShowInTaskbar=false})
        using(var bitmap=SystemIcons.Application.ToBitmap()){
            var window=new WindowItem{Id="gesture",Group="gesture",Handle=fixture.Handle,Pid=Native.SelfId,Icon=bitmap};
            Show();
            fixture.Show();
            Model.Windows=new List<WindowItem>{window};
            BuildRows();
            var point=new Point(20,rows[0].Bounds.Y+rowHeight/2);
            Action<MouseButtons,int> click=(button,count)=>{
                var e=new MouseEventArgs(button,count,point.X,point.Y,0);
                OnMouseDown(e);OnMouseUp(e);
            };
            Action waitForClick=()=>{
                var watch=Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<SystemInformation.DoubleClickTime+100){Application.DoEvents();Thread.Sleep(10);}
            };
            click(MouseButtons.Middle,1);Application.DoEvents();
            Assert(fixture.WindowState==FormWindowState.Maximized,"middle click maximizes a normal window",results);
            click(MouseButtons.Middle,1);Application.DoEvents();
            Assert(fixture.WindowState==FormWindowState.Maximized,"middle click keeps an already maximized window maximized",results);
            click(MouseButtons.Left,1);click(MouseButtons.Left,2);waitForClick();
            Assert(Native.IsIconic(window.Handle),"double click minimizes and stays minimized",results);
            click(MouseButtons.Left,1);Application.DoEvents();
            Assert(!Native.IsIconic(window.Handle),"first click immediately restores a minimized window",results);
            click(MouseButtons.Left,2);waitForClick();
            Assert(Native.IsIconic(window.Handle),"second click minimizes the restored window",results);
            click(MouseButtons.Left,1);waitForClick();
            Assert(!Native.IsIconic(window.Handle),"single click still restores a minimized window",results);
            fixture.WindowState=FormWindowState.Minimized;Application.DoEvents();
            click(MouseButtons.Middle,1);Application.DoEvents();
            Assert(fixture.WindowState==FormWindowState.Maximized,"middle click maximizes a minimized window",results);
            if(testForeground)using(var other=new Form{Text="Window Shelf background-switch test",ShowInTaskbar=false}){
                other.Show();other.Activate();Application.DoEvents();
                Assert(Native.GetForegroundWindow()==other.Handle,"fixture starts in background",results);
                click(MouseButtons.Left,1);Application.DoEvents();
                Assert(IsForeground(window),"first click brings background window forward immediately",results);
                click(MouseButtons.Left,2);Application.DoEvents();
                Assert(Native.IsIconic(window.Handle),"second click minimizes the activated window",results);
            }
            Hide();
            Model.Windows.Clear();BuildRows();
        }
    }
    public void RunNativeToggleTest(List<string> results){
        IntPtr previous=Native.GetForegroundWindow();
        using(var fixture=new Form{Text="WindowShelf 临时最小化验证",Size=new Size(280,100),StartPosition=FormStartPosition.CenterScreen,ShowInTaskbar=false}){
            fixture.Show();Application.DoEvents();Native.SetForegroundWindow(fixture.Handle);Application.DoEvents();
            Assert(Native.GetAncestor(Native.GetForegroundWindow(),3)==fixture.Handle,"native fixture is foreground",results);
            var w=new WindowItem{Handle=fixture.Handle,Pid=Native.SelfId};
            ActivateWindow(w);for(int i=0;i<40&&!Native.IsIconic(w.Handle);i++){Application.DoEvents();Thread.Sleep(10);}
            Assert(Native.IsIconic(w.Handle),"actual foreground window minimized",results);
            ActivateWindow(w);for(int i=0;i<40&&Native.IsIconic(w.Handle);i++){Application.DoEvents();Thread.Sleep(10);}
            Assert(!Native.IsIconic(w.Handle),"actual minimized window restored",results);
            for(int i=0;i<50&&Native.GetAncestor(Native.GetForegroundWindow(),3)!=w.Handle;i++){Application.DoEvents();Thread.Sleep(10);}
            Assert(Native.GetAncestor(Native.GetForegroundWindow(),3)==w.Handle,"restored window returned to foreground",results);
            fixture.Close();
        }
        if(previous!=IntPtr.Zero&&Native.IsWindow(previous))Native.SetForegroundWindow(previous);
    }
    static void Assert(bool value,string test,List<string> results){if(!value)throw new Exception("FAIL: "+test);results.Add("PASS: "+test);}
#endif
}
static class Program {
    public static readonly bool UiVerification=false;
    [STAThread] static void Main(string[] args) {
        using(var user=System.Security.Principal.WindowsIdentity.GetCurrent())
            if(user.IsSystem||!Environment.UserInteractive){Environment.ExitCode=2;return;}
        if(args.Length==4&&args[0]=="--update-startup"){
            Environment.ExitCode=ShelfStartup.ApplyFromCommandLine(args[1],args[2],args[3]);return;
        }
        if(args.Length==1&&(args[0]=="--deck-home"||args[0]=="--deck-winx")){
            Environment.ExitCode=DesktopEntry.FromDesktop(args[0]=="--deck-winx");return;
        }
        if(args.Length!=0){Environment.ExitCode=2;return;}
        try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool created;
        using(var mutex=new Mutex(true,ShelfPolicy.Instance,out created)) {
            if(!created)return;
            if(ShelfPolicy.DailyActive()) {
                MessageBox.Show(L.T("startupGuard"),ShelfPolicy.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            var data=ShelfPolicy.Data(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            Application.Run(new ShelfForm(data,false));
        }
    }
}
}
