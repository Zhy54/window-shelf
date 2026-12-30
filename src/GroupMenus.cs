using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    readonly Dictionary<string,Bitmap> avatars=new Dictionary<string,Bitmap>();
    void ClearAvatars(){foreach(var bmp in avatars.Values)if(bmp!=null)bmp.Dispose();avatars.Clear();}
    Bitmap HeaderIcon(string key,Bitmap fallback) {
        var group=Model.Pref.Rules.Find(key);
        if(group==null||String.IsNullOrEmpty(group.Avatar))return fallback;
        Bitmap bmp;
        if(!avatars.TryGetValue(key,out bmp))avatars[key]=bmp=UserGroup.Decode(group.Avatar);
        return bmp??fallback;
    }
    static bool StillAlive(string id) {
        var parts=id.Split(':');long handle;int pid;
        if(parts.Length!=3||!Int64.TryParse(parts[2],out handle)||!Int32.TryParse(parts[0],out pid))return false;
        var h=new IntPtr(handle);
        return Native.IsWindow(h)&&Native.Pid(h)==pid;
    }
    internal void Regroup(bool notify=true) {
        foreach(var view in Host.mirrors.Values.Concat(new[]{Host})) {
            view.ClearAvatars();view.ClearStrip();view.ClearGroupHover();view.ResetList();
        }
        if(notify)Host.Save(); // SettingsService already committed its own group changes.
        Host.RefreshWindows();
        if(notify&&Host.settingsForm!=null)Host.settingsForm.RefreshGroups();
    }
    internal void EditUserGroup(UserGroup original,WindowItem assign,IWin32Window owner=null) {
        Host.OpenEditor(original==null?"":original.Key,assign);
    }
    internal void RemoveGroup(UserGroup group,IWin32Window owner) {
        Host.OpenEditor(group.Key,null,true);
    }
    static string Caption(string name){return name.Replace("&","&&");}
    ToolStripMenuItem GroupManager() {
        var rules=Model.Pref.Rules;
        var menu=new ToolStripMenuItem(L.T("manageGroups"));
        menu.DropDownItems.Add(L.T("newGroup"),null,delegate{EditUserGroup(null,null);});
        foreach(var group in rules.Custom.ToArray()) {
            var entry=new ToolStripMenuItem(Caption(group.Name));
            entry.DropDownItems.Add(L.T("editGroup"),null,delegate{EditUserGroup(group,null);});
            entry.DropDownItems.Add(L.T("removeGroup"),null,delegate{RemoveGroup(group,this);});
            menu.DropDownItems.Add(entry);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem(L.T("neverAll"),null,delegate{rules.NeverAll=!rules.NeverAll;Regroup();}){Checked=rules.NeverAll});
        foreach(var app in rules.Never.ToArray())
            menu.DropDownItems.Add(Caption(L.F("allowApp",app)),null,delegate{rules.ToggleNever(app);Regroup();});
        return menu;
    }
    void AddAssignment(ContextMenuStrip menu,WindowItem w) {
        var rules=Model.Pref.Rules;
        var app=GroupRules.Application(w);
        var target=new ToolStripMenuItem(L.T("assignGroup")){Enabled=!rules.Blocked(w)};
        target.DropDownItems.Add(L.T("newGroup"),null,delegate{EditUserGroup(null,w);});
        foreach(var group in rules.Custom)
            target.DropDownItems.Add(Caption(group.Name),null,delegate{rules.Overrides[w.Id]=group.Key;Regroup();});
        menu.Items.Add(target);
        if(!rules.Blocked(w)&&!w.Group.StartsWith("solo:",StringComparison.Ordinal)&&
           (rules.Find(w.Group)!=null||Host.allWindows.Count(x=>x.Group==w.Group)>1))
            menu.Items.Add(L.T("detach"),null,delegate{rules.Overrides[w.Id]=GroupRules.Detached;Regroup();});
        if(rules.Overrides.ContainsKey(w.Id))
            menu.Items.Add(L.T("resumeRules"),null,delegate{rules.Overrides.Remove(w.Id);Regroup();});
        menu.Items.Add(new ToolStripMenuItem(Caption(L.F("neverApp",app)),null,delegate{rules.ToggleNever(app);Regroup();}){
            Checked=rules.Never.Contains(app,StringComparer.OrdinalIgnoreCase)});
        if(rules.NeverAll)menu.Items.Add(GroupManager());
    }
}
}
