using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace WindowShelf {
// This is the only side of the connection that can write the shelf's data.
internal sealed class SettingsService {
    readonly string folder,file;
    readonly Preferences pref;
    readonly Action applied,regroup;
    readonly Func<string,bool> alive;
    readonly Func<MonitorItem[]> monitors;
    readonly Func<string[]> running;
    internal Action OpenLanguages;
    internal Action<Preferences> PersistGroups;
    internal readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=16777216};
    int revision,groups;
    string original;
    public SettingsService(string dir,Preferences pref,Action applied,Action regroup,Func<string,bool> alive,Func<MonitorItem[]> monitors,Func<string[]> running){
        folder=dir;file=Path.Combine(dir,"settings.json");this.pref=pref;
        this.applied=applied;this.regroup=regroup;this.alive=alive;this.monitors=monitors;this.running=running;
        original=Read();
    }
    internal static string HelpFile(string dir){
        string path=Path.Combine(dir,"settinghelp.md");
        if(!File.Exists(path)){
            using(var resource=typeof(SettingsService).Assembly.GetManifestResourceStream("WindowShelf.settinghelp.md"))
            using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
                resource.CopyTo(target);
        }
        return path;
    }
    string Read(){return File.Exists(file)?File.ReadAllText(file):null;}
    AppSettings ReadData() {
        var data=original==null?new AppSettings():Json.Deserialize<AppSettings>(original);
        if(data==null)throw new InvalidDataException();
        data.Normalize();
        return data;
    }
    Packet State(string kind) {
        var data=ReadData();
        return new Packet{SettingsFolder=folder,Kind=kind,Data=data,Pinned=pref.Pinned,Revision=revision,
            Labels=L.Export(),Languages=L.Available(folder).ToDictionary(x=>x.Id,x=>x.Name),Monitors=monitors()};
    }
    internal Packet Changed(string before,string after){
        if(original!=before)return new Packet{Kind="conflict",Error=L.T("settingsConflict")};
        original=after;revision++;
        return State("changed");
    }
    internal Packet Groups(string kind) {
        return WithGroups(new Packet{Kind=kind});
    }
    Packet WithGroups(Packet result) {
        result.Groups=groups;result.NeverAll=pref.Rules.NeverAll;
        result.Running=running();result.Excluded=pref.Rules.Never.ToArray();
        result.Custom=pref.Rules.Custom.Select(g=>new GroupItem{Key=g.Key,Name=g.Name,
            Avatar=g.Avatar,Apps=String.Join("\n",g.Apps)}).ToArray();
        return result;
    }
    internal Packet UpdatedGroups(){groups++;return Groups("groups");}
    internal Packet Initial(){return WithGroups(State("init"));}
    static void Merge(Dictionary<string,object> original,Dictionary<string,object> changes) {
        foreach(var pair in changes){
            object prev;
            if(original.TryGetValue(pair.Key,out prev)&&prev is Dictionary<string,object>&&pair.Value is Dictionary<string,object>)
                Merge((Dictionary<string,object>)prev,(Dictionary<string,object>)pair.Value);
            else original[pair.Key]=pair.Value;
        }
    }
    void Save(Request request){
        if(request.Revision!=revision||Read()!=original)throw new IOException(L.T("settingsConflict"));
        var data=request.Data;data.Normalize();
        var before=ReadData();
        if(Json.Serialize(before)==Json.Serialize(data))return;
        foreach(bool right in new[]{false,true})
            if(data.DeckEnabled(right)&&(!before.DeckEnabled(right)||before.DeckZPath!=data.DeckZPath)&&
                DesktopEntry.Request(data,right,true)==null)throw new InvalidDataException(L.T("wrongDeck"));
        foreach(var colors in data.Themes.Items.Select(v=>v.Colors).Concat(new[]{data.Colors}))
            foreach(var field in PageLayout.ColorNames){
                var info=typeof(ShelfPalette).GetField(field);int rgb;
                if(!ShelfPalette.TryInput((string)info.GetValue(colors),out rgb))throw new InvalidDataException(L.T("badColor"));
                info.SetValue(colors,"#"+rgb.ToString("X6"));
            }
        var saved=original==null?new Dictionary<string,object>():Json.Deserialize<Dictionary<string,object>>(original);
        Merge(saved,Json.Deserialize<Dictionary<string,object>>(Json.Serialize(data)));
        string value=Json.Serialize(saved);
        if(original==value)return;
        LocalFile.Save(file,original,value);
        original=value;revision++;
        try{applied();}catch(Exception e){throw new IOException(L.T("savedRefreshError")+" "+e.Message,e);}
    }
    internal Packet Receive(Request r) {
        try {
            switch(r.Action) {
            case "help":case "folder":
                var help=HelpFile(folder);
                var path=r.Action=="folder"?folder:help;
                try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});}
                catch(System.ComponentModel.Win32Exception){
                    if(r.Action!="help")throw;
                    System.Diagnostics.Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+help+"\"");
                }
                return new Packet{Kind="done"};
            case "reload":
                string previous=original;
                try{
                    // The file may already have changed before this editor opened.
                    original=Read();State("validate");
                    applied();original=Read();
                    var reloaded=Initial();reloaded.Revision=++revision;return reloaded;
                }catch{original=previous;throw;}
            case "apply": Save(r);return WithGroups(State("applied"));
            case "languages": if(OpenLanguages!=null)OpenLanguages();return new Packet{Kind="done"};
            case "list": return Groups("groups");
            case "avatar":
                try {return new Packet{Kind="avatar",Value=UserGroup.Encode(r.Path)};}
                catch {throw new InvalidDataException(L.T("badAvatar"));}
            case "deck":
                if(DesktopEntry.Request(new AppSettings{DeckZPath=r.Path,DeckZHome=true},false,true)==null)
                    throw new InvalidDataException(L.T("wrongDeck"));
                return new Packet{Kind="done"};
            }
            if(r.Groups!=groups)throw new IOException(L.T("editConflict"));
            // Stage independent group edits, including deletion side effects, until the file commits.
            var candidate=Json.Deserialize<Preferences>(Json.Serialize(pref));
            var rules=candidate.Rules;
            rules.Overrides=new Dictionary<string,string>(pref.Rules.Overrides);
            switch(r.Action) {
            case "put":
                var item=r.Item;
                var group=new UserGroup{Name=item.Name.Trim(),Apps=GroupRules.Parse(item.Apps),Avatar=item.Avatar??""};
                if(!String.IsNullOrEmpty(item.Key)){
                    if(rules.Find(item.Key)==null)throw new InvalidDataException(L.T("editConflict"));
                    group.Key=item.Key;
                }
                if(group.Avatar!="")using(var image=UserGroup.Decode(group.Avatar))if(image==null)throw new InvalidDataException(L.T("badAvatar"));
                string issue=rules.Problem(group);
                if(issue!=null)throw new InvalidDataException(L.T(issue));
                rules.Put(group);
                if(!String.IsNullOrEmpty(r.Assign)&&alive(r.Assign))rules.Overrides[r.Assign]=group.Key;
                break;
            case "remove":
                if(rules.Find(r.Key)==null)throw new InvalidDataException(L.T("editConflict"));
                rules.Delete(r.Key,candidate);break;
            case "never":
                if(rules.NeverAll==r.Flag)return Groups("groupSaved");
                rules.NeverAll=r.Flag;break;
            case "exclude":
                string app=r.Value.Trim();
                if(!GroupRules.ValidApp(app))throw new InvalidDataException(L.T("badApp"));
                if(rules.Never.Contains(app,StringComparer.OrdinalIgnoreCase)==r.Flag)return Groups("groupSaved");
                rules.ToggleNever(app);
                break;
            default:throw new ArgumentException();
            }
            if(PersistGroups!=null)PersistGroups(candidate);
            pref.Rules=rules;
            if(r.Action=="remove"){
                pref.GroupAliases=candidate.GroupAliases;pref.WindowOrder=candidate.WindowOrder;
                pref.GroupOrder=candidate.GroupOrder;pref.CustomExceptions=candidate.CustomExceptions;
                pref.Collapsed=candidate.Collapsed;
            }
            groups++;regroup();
            return Groups("groupSaved");
        } catch(Exception ex){return new Packet{Kind="error",Error=ex.Message};}
    }
}
}
