using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using DeckZ.Classes;
using WindowShelf;

// Exercise only the argument parser, page preflight and pre-load queue.
// No App, Window, real profile, native event, pipe or launcher.
static class CrossCheck {
    static int Main(string[] args) {
        string root=Path.GetFullPath(args[0]);
        if(Directory.Exists(root))return 2;
        Directory.CreateDirectory(root);
        string exe=Path.Combine(root,"DeckZ.exe");
        File.WriteAllBytes(exe,new byte[0]);
        File.WriteAllBytes(Path.Combine(root,"deckz-show-v2.flag"),new byte[0]);
        var cfg=new AppSettings{DeckZHome=true,DeckZWinX=true,DeckZPath=exe};
        var results=new List<string>();
        if(args.Length>1) {
            var bundle=new AppSettings{DeckZHome=true,DeckZWinX=true,DeckZPath=Path.GetFullPath(args[1])};
            foreach(bool right in new[]{false,true}) {
                var info=DesktopEntry.Request(bundle,right,true);
                if(info==null||info.FileName!=bundle.DeckZPath||info.UseShellExecute||
                    Activation.Parse(new[]{info.FileName,info.Arguments})!=(right?LaunchRequest.WinXIfEnabled:LaunchRequest.Home))
                    throw new Exception("Delivered launcher rejected");
                results.Add("Real package marker and parser, no execution / "+info.Arguments);
            }
        }
        var serializer=new JavaScriptSerializer();
        foreach(bool loaded in new[]{false,true})
        foreach(bool hotkey in new[]{false,true})
        foreach(string state in new[]{"enabled","hidden","missing","first-run","pending","unreadable"}) {
            string label=(loaded?"running":"cold")+" / "+state+" / simulated Alt+X="+hotkey;
            string profile=Path.Combine(root,"profile-"+results.Count);
            string cache=Path.Combine(profile,"UserCache");
            Directory.CreateDirectory(cache);
            const string tab="{\"id\":\"deckz-winx\",\"hidden\":false}";
            var tabs=state=="missing"?"":state=="hidden"?tab.Replace("false","true"):tab;
            string file=Path.Combine(cache,"tabs.json");
            if(state!="first-run")
                File.WriteAllText(file,state=="unreadable"?"{":"{\"tabs\":["+tabs+"],\"AltXRegistered\":"+(hotkey?"true":"false")+"}",new UTF8Encoding(false));
            if(state=="pending")File.WriteAllText(Path.Combine(profile,"pending-save"),"1");
            string original=File.Exists(file)?File.ReadAllText(file):null;
            var queue=new LaunchQueue();
            if(loaded)queue.Loaded();
            var actions=new List<LaunchRequest>();
            int? preflight=null;
            Func<System.Diagnostics.ProcessStartInfo,int?> receive=info=>{
                var parsed=Activation.Parse(new[]{info.FileName,info.Arguments});
                if(parsed==LaunchRequest.WinXIfEnabled) {
                    preflight=WinXAvailability.Check(profile);
                    if(preflight!=0)return preflight;
                } else if(parsed!=LaunchRequest.Home)throw new Exception("Unknown command");
                var action=queue.Receive(parsed);
                if(action.HasValue)actions.Add(action.Value);
                return 0;
            };
            int expected=state=="enabled"?0:state=="pending"||state=="unreadable"?1:3;
            bool ok=DesktopEntry.Dispatch(cfg,true,true,receive);
            if(ok!=(expected==0)||preflight!=expected)throw new Exception("right / "+label);
            if(!loaded) {
                var item=queue.Loaded();if(item.HasValue)actions.Add(item.Value);
            }
            if(expected==0?!actions.SequenceEqual(new[]{LaunchRequest.WinXIfEnabled}):actions.Count!=0)
                throw new Exception("right handoff / "+label);
            if(!DesktopEntry.Dispatch(cfg,false,true,receive)||actions.Last()!=LaunchRequest.Home)
                throw new Exception("left / "+label);
            if(original!=(File.Exists(file)?File.ReadAllText(file):null))throw new Exception("profile mutated");
            results.Add(label);
        }
        var pending=new LaunchQueue();
        pending.Receive(Activation.Parse(new[]{exe,DesktopEntry.Request(cfg,true,true).Arguments}));
        pending.Receive(Activation.Parse(new[]{exe,DesktopEntry.Request(cfg,false,true).Arguments}));
        if(pending.Loaded()!=LaunchRequest.Home)throw new Exception("last selection while loading");
        results.Add("right then left during load selects home");
        var home=new LaunchQueue();
        home.Receive(Activation.Parse(new[]{exe,DesktopEntry.Request(cfg,false,true).Arguments}));
        if(home.Loaded()!=LaunchRequest.Home)throw new Exception("cold home");
        results.Add("left while cold selects home");
        if(Activation.Parse(new[]{exe,"--show"})!=LaunchRequest.Show||Activation.Parse(new[]{exe,"--show-winx"})!=LaunchRequest.WinX)return 3;
        results.Add("DeckZ v1 parser remains compatible");
        File.WriteAllText(Path.Combine(root,"interop.json"),serializer.Serialize(new {passed=results.Count,tests=results,desktop=false}),new UTF8Encoding(false));
        Console.WriteLine("PASS "+results.Count+" cross-project protocol cases");
        return 0;
    }
}
