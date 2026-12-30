using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WindowShelf {
static class ShelfPolicy {
    internal const string Name="Window Shelf 1.1.4";
    internal const string Instance=@"Local\WindowShelfPrototype";
    internal static string Data(string local) {return Path.Combine(local,"WindowShelf");}
    internal static bool Standard() {
        try {
            using(var user=WindowsIdentity.GetCurrent())
                return !user.IsSystem&&!new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
        } catch {return false;}
    }
    internal static bool DailyActive() {
        return OtherActive(@"Local\WindowShelf_1_1_4_Beta_11")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_10")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_9")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_8")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_7")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_6")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_5")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_4")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_3")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_2")||OtherActive(@"Local\WindowShelf_1_1_4_Beta_1")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_5_2")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_2")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_3")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_4")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_5")||OtherActive(@"Local\WindowShelf_1_1_3_Beta_5_1");
    }
    static bool OtherActive(string instance) {
        try {
            Mutex other;
            if(!Mutex.TryOpenExisting(instance,MutexRights.Synchronize,out other))return false;
            using(other)return true;
        } catch(WaitHandleCannotBeOpenedException){return false;}
          catch {return true;}
    }
}
static class DesktopEntry {
    internal static bool SearchHost(string name) {
        return String.Equals(name,"SearchHost",StringComparison.OrdinalIgnoreCase)||
            String.Equals(name,"SearchApp",StringComparison.OrdinalIgnoreCase)||
            String.Equals(name,"SearchUI",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool HideForShell(string name,bool coexist,bool panelKnown,bool covers) {
        if(SearchHost(name))return !coexist||!panelKnown;
        return name=="StartMenuExperienceHost"||covers;
    }
    internal static ProcessStartInfo Request(AppSettings settings,bool right,bool standard) {
        if(!standard||!settings.DeckEnabled(right)||String.IsNullOrWhiteSpace(settings.DeckZPath))return null;
        try {
            string file=settings.DeckZPath.Trim();
            if(file.Length<4||file[1]!=':'||file[2]!='\\'||file.IndexOf(':',2)>=0||
               !String.Equals(Path.GetFileName(file),"DeckZ.exe",StringComparison.OrdinalIgnoreCase))return null;
            file=Path.GetFullPath(file);
            string folder=Path.GetDirectoryName(file);
            if(new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed||!File.Exists(file))return null;
            var flag=new FileInfo(Path.Combine(folder,"deckz-show-v2.flag"));
            if(!flag.Exists||flag.Length!=0)return null;
            return new ProcessStartInfo(file,right?"--show-winx-if-enabled":"--show-home"){UseShellExecute=false,WorkingDirectory=folder};
        } catch {return null;}
    }
    // An inconclusive launch should not also open Windows over a pending DeckZ request.
    // Exit 3 explicitly means Win+X is disabled. Never infer this from the Alt+X hotkey.
    internal static bool Accepted(int? exitCode){return !exitCode.HasValue||exitCode.Value==0;}
    internal static bool Dispatch(AppSettings settings,bool right,bool standard,Func<ProcessStartInfo,int?> launch,Func<ProcessStartInfo,bool,Delivery> send=null) {
        var info=Request(settings,right,standard);
        if(info==null)return false;
        var outcome=(send??DeckZLink.Send)(info,right);
        if(outcome!=Delivery.Start)return outcome==Delivery.Handled || outcome==Delivery.Unconfirmed;
        try{return Accepted(launch(info));}catch{return false;}
    }
    internal static int? Launch(ProcessStartInfo info) {
        if(!ShelfPolicy.Standard())return 1;
        using(var process=Process.Start(info)) {
            if(process==null)return 1;
            try{return process.WaitForExit(8000)?(int?)process.ExitCode:null;}
            catch {return null;} // a process was created; do not send a second request on lost acknowledgement
        }
    }
    internal static int FromDesktop(bool right) {
        if(!ShelfPolicy.Standard())return 2;
        var folder=ShelfPolicy.Data(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        if(!Dispatch(AppSettings.Load(folder,false),right,true,Launch))
            return Native.SendWindowsShortcut(right?(ushort)Keys.X:(ushort)0)?0:1;
        return 0;
    }
    internal static bool Open(AppSettings settings,bool right,bool standard,Func<bool,bool> relay) {
        if(standard)return Dispatch(settings,right,true,Launch);
        if(!settings.DeckEnabled(right))return false;
        return relay(right);
    }
    internal static string Tooltip(AppSettings settings) {
        return L.T(settings.DeckEnabled(false)?"deckLeft":"nativeLeft")+" · "+
            L.T(settings.DeckEnabled(true)?"deckRight":"nativeRight");
    }
}
partial class ShelfForm {
    async void StartEntry(bool right) {
        if(testMode)return;
        if(settings.DeckEnabled(right)) {
            var current=settings;
            bool sent=await System.Threading.Tasks.Task.Run(()=>DesktopEntry.Open(current,right,ShelfPolicy.Standard(),DesktopShell.StartDeck));
            if(sent||IsDisposed||Disposing||paused)return;
        }
        OpenShellShortcut(right?(ushort)Keys.X:(ushort)0);
    }
    Rectangle searchPanel;
    void RefreshSearchPanel(IntPtr h) {
        Rectangle next=Rectangle.Empty;
        Native.RECT rect;
        if(settings.SearchCoexist&&h!=IntPtr.Zero&&Native.IsWindowVisible(h)&&!Native.IsIconic(h)&&
            DesktopEntry.SearchHost(Path.GetFileNameWithoutExtension(Native.PathOf(Native.Pid(h))))&&
            !Native.Cloaked(h)&&Native.GetWindowRect(h,out rect)&&rect.R>rect.L&&rect.B>rect.T)
            next=rect.Rect;
        if(next==searchPanel)return;
        searchPanel=next;ClipView();
        foreach(var view in mirrors.Values)view.ClipView();
    }
    DisplayOptions ViewOptions {get{return settings.ForScreen(display);}}
    bool Pinned {get{return ViewOptions.Pinned(settings,Model.Pref);}}
    bool CompactOnly {get{return ViewOptions.Mode(settings,Model.Pref)==4;}}
    bool RightEdge {get{return ViewOptions.Right(settings);}}
    bool Reads {get{return ViewOptions.Read(settings);}}
    bool Reserves {get{return ViewOptions.Reserve(settings);}}
    void ToggleWidth() {
        if(testMode||String.IsNullOrEmpty(display)){Model.Pref.Pinned=!Model.Pref.Pinned;ResetViews();return;}
        try {
            var next=ViewOptions.Toggled(settings,Model.Pref);
            var path=Path.Combine(Path.GetDirectoryName(statePath),"settings.json");
            var old=File.Exists(path)?File.ReadAllText(path):null;
            var json=new JavaScriptSerializer();
            var data=old==null?new System.Collections.Generic.Dictionary<string,object>():
                json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(old);
            object saved;
            var options=data.TryGetValue("ScreenOptions",out saved)?saved as System.Collections.Generic.Dictionary<string,object>:null;
            if(options==null)options=new System.Collections.Generic.Dictionary<string,object>();
            options[display]=next;data["ScreenOptions"]=options;
            string current=json.Serialize(data);
            LocalFile.Save(path,old,current);
            settings.ScreenOptions[display]=next;
            if(Host.settingsForm!=null&&!Host.settingsForm.IsDisposed)
                Host.settingsForm.PushChange(old,current);
            ClearStrip();ClearGroupHover();hoverExpanded=false;enteredAt=DateTime.MinValue;
            BuildRows();Invalidate();UpdatePlacement();
        } catch(Exception e){tip.Show(L.T("appearanceError")+e.Message,this,8,headerHeight,3500);}
    }
}

}
