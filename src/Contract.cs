using System;
using System.Collections.Generic;

namespace WindowShelf {
#if SETTINGS_UI
internal sealed class Preferences { public bool Pinned=false; }
#endif
// Shared by the .NET Framework owner and its WinUI companion.
public sealed class MonitorItem {
    public string Id="",Label="",Tag="";
    public bool Primary=false;
}
public sealed class GroupItem {
    public string Key="",Name="",Avatar="",Apps="";
}
public sealed class Request {
    public string Action="",Key="",Value="",Assign="",Path="";
    public int Revision,Groups;
    public bool Flag,StartEnabled,StartHighest;
    public AppSettings Data;
    public GroupItem Item;
}
public sealed class Packet {
    public string SettingsFolder="",Kind="",Error="",Key,Assign="",Value="";
    public int Revision,Groups;
    public bool Pinned,StartEnabled,StartHighest,StartKnown,Elevated;
    public AppSettings Data;
    public Dictionary<string,string> Labels,Languages;
    public MonitorItem[] Monitors;
    public string[] Running,Excluded;
    public GroupItem[] Custom;
    public bool NeverAll;
}
internal static class PageLayout {
    internal static int NormalizeClose(int n){return n==1||n==2?n:0;}
    public static readonly string[] Pages={"sideTab","groupPage","desktopTab","appearance","themeTab","settingsFile","about"};
    public static readonly int[] Modes={3,1,4,2};
    public static string ModeKey(int n){return n==3?"modeOpen":n==4?"modeClosed":n==2?"modeRead":"modeFloat";}
    public const int OpenAt=960,CompactAt=680,PaneWidth=216;
    public static int InitialExtent(int available,double dpiScale,int target,int minimum,int margin){
        double dips=Math.Min(target,Math.Max(minimum,available/dpiScale-margin));
        return Math.Min(available,(int)Math.Round(dips*dpiScale));
    }
    public static int Columns(double available,int count,double cell) {
        return Math.Max(1,Math.Min(count,(int)((available+8)/(cell+8))));
    }
    public static int ModeColumns(double width) {int n=Columns(width,4,142);return n==3?2:n;}
    public static int Inset(double width){return width<570?14:width<740?22:32;}
    public static string[] ColorNames={"Background","Header","Text","Border","Active","Hover","Secondary","SecondaryActive","Accent","Close","CloseHover","GroupLine","GroupBadge","GroupCue"};
}
}
