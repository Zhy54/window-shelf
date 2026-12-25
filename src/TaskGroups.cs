using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace WindowShelf {
sealed class UserGroup {
    public string Key="group:"+Guid.NewGuid().ToString("N"), Name="", Avatar="";
    public List<string> Apps=new List<string>();

    internal static string Encode(string filename) {
        if(new FileInfo(filename).Length>8388608)throw new InvalidDataException();
        using(var stream=File.OpenRead(filename))
        using(var source=Image.FromStream(stream,false,true))
        using(var result=new Bitmap(64,64))
        using(var buffer=new MemoryStream()) {
            if(source.Width>4096||source.Height>4096)throw new InvalidDataException();
            using(var g=Graphics.FromImage(result)) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float scale=64f/Math.Max(source.Width,source.Height);
                float w=source.Width*scale,h=source.Height*scale;
                g.DrawImage(source,(64-w)/2,(64-h)/2,w,h);
            }
            result.Save(buffer,ImageFormat.Png);
            return Convert.ToBase64String(buffer.ToArray());
        }
    }
    internal static Bitmap Decode(string data) {
        if(String.IsNullOrEmpty(data)||data.Length>32768)return null;
        try {
            using(var stream=new MemoryStream(Convert.FromBase64String(data)))
            using(var bmp=new Bitmap(stream))return bmp.Size==new Size(64,64)?new Bitmap(bmp):null;
        } catch {return null;}
    }
}

sealed class GroupRules {
    public List<UserGroup> Custom=new List<UserGroup>();
    public List<string> Never=new List<string>();
    public bool NeverAll=false;
    // Window handles are meaningful only during this instance. Rules survive restarts.
    [ScriptIgnore] public Dictionary<string,string> Overrides=new Dictionary<string,string>();
    internal const string Detached="-";
    internal const string Office="WINWORD.exe\r\nEXCEL.exe\r\nPOWERPNT.exe";
    internal static string Application(WindowItem w) {
        // A frame host represents different apps. Match its resolved application ID.
        string file=Path.GetFileName(w.Path);
        if(String.IsNullOrEmpty(file)||String.Equals(file,"ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase))
            return "id:"+(w.NativeGroup??w.Group);
        return file.ToLowerInvariant();
    }
    internal static List<string> Parse(string text) {
        return text.Split(new[]{'\n','\r',';',',','；','，'},StringSplitOptions.RemoveEmptyEntries)
            .Select(v=>v.Trim()).Where(v=>v.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
    internal static bool ValidApp(string app) {
        return !String.IsNullOrWhiteSpace(app)&&
            ((app.StartsWith("id:",StringComparison.OrdinalIgnoreCase)&&app.Length>3)||
             (app.Length>4&&app.IndexOfAny(Path.GetInvalidFileNameChars())<0&&app.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)));
    }
    internal string Problem(UserGroup value) {
        if(String.IsNullOrWhiteSpace(value.Name)||value.Name.Length>60||
           Custom.Any(g=>g.Key!=value.Key&&String.Equals(value.Name,g.Name,StringComparison.OrdinalIgnoreCase)))return "badGroup";
        foreach(var app in value.Apps) {
            if(!ValidApp(app))return "badApp";
            if(Custom.Any(g=>g.Key!=value.Key&&g.Apps.Contains(app,StringComparer.OrdinalIgnoreCase)))return "appConflict";
        }
        return null;
    }
    internal void Put(UserGroup value) {
        string error=Problem(value);
        if(error!=null)throw new ArgumentException(error);
        int index=Custom.FindIndex(g=>g.Key==value.Key);
        if(index<0)Custom.Add(value);else Custom[index]=value;
    }
    internal void Delete(string key,Preferences pref) {
        Custom.RemoveAll(g=>g.Key==key);
        foreach(var id in Overrides.Where(p=>p.Value==key).Select(p=>p.Key).ToArray())Overrides.Remove(id);
        pref.WindowOrder.Remove(key);pref.GroupOrder.Remove(key);pref.GroupAliases.Remove(key);
        pref.CustomExceptions.Remove(key);pref.Collapsed.Remove(key);
    }
    internal UserGroup Find(string key){return Custom.Find(g=>g.Key==key);}
    internal bool Blocked(WindowItem w){return NeverAll||Never.Contains(Application(w),StringComparer.OrdinalIgnoreCase);}
    internal void ToggleNever(string app) {
        if(Never.RemoveAll(v=>String.Equals(v,app,StringComparison.OrdinalIgnoreCase))==0)Never.Add(app);
    }
    internal string Resolve(WindowItem w) {
        if(w.NativeGroup==null)w.NativeGroup=w.Group;
        string single="solo:"+w.Id;
        if(Blocked(w))return single;
        string key;
        if(Overrides.TryGetValue(w.Id,out key)) {
            if(key==Detached)return single;
            if(Find(key)!=null)return key;
        }
        string app=Application(w);
        var match=Custom.Find(g=>g.Apps.Contains(app,StringComparer.OrdinalIgnoreCase));
        return match==null?w.NativeGroup:match.Key;
    }
    internal void Apply(List<WindowItem> windows,Func<string,bool> alive) {
        var ids=new HashSet<string>(windows.Select(w=>w.Id));
        foreach(var id in Overrides.Keys.Where(k=>!ids.Contains(k)&&!alive(k)).ToArray())Overrides.Remove(id);
        foreach(var w in windows)w.Group=Resolve(w);
    }
    internal static void Normalize(Preferences pref) {
        if(pref.Rules==null)pref.Rules=new GroupRules();
        var rules=pref.Rules;
        if(rules.Never==null)rules.Never=new List<string>();
        rules.Never.RemoveAll(String.IsNullOrWhiteSpace);
        if(rules.Custom==null)rules.Custom=new List<UserGroup>();
        rules.Custom.RemoveAll(g=>g==null||String.IsNullOrWhiteSpace(g.Key)||String.IsNullOrWhiteSpace(g.Name));
        foreach(var g in rules.Custom)if(g.Apps==null)g.Apps=new List<string>();
    }
}
}
