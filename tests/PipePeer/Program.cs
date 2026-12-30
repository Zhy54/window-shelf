using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.Generic;
using WindowShelf;

// Console peer only. Uses the actual .NET 8 Settings client and the shared schema.
// No references to WinUI, window handles, keyboard, mouse, or the user's data.
class Peer {
    static async Task<int> Main(string[] args) {
        var passed=new List<string>();
        var root=AppContext.BaseDirectory;
        string log=Path.Combine(root,"peer.json");
        void Check(bool yes,string label){
            if(!yes)throw new Exception(label);passed.Add(label);
        }
        try {
            using var peer=new Client(args[0]);
            await peer.Connect();
            async Task<Packet> Send(Request r,string expected){
                peer.Send(r);
                var p=await peer.Next();
                Check(p.Kind==expected,r.Action+" => "+expected+" "+passed.Count);
                return p;
            }
            var first=await peer.Next();
            peer.Ready();
            Check(first.Kind=="init"&&first.Labels["sideTab"]=="侧栏"&&first.Languages.ContainsKey("en"),"Chinese initial state and both languages");
            Check(first.Monitors.Length==2&&first.Monitors[0].Primary&&first.Monitors[1].Id=="secondary","two fixture screens");
            Check(first.Running.Length==2&&first.Custom.Length==0&&first.Data.UseDeckZ,"legacy settings and apps");
            Check(first.Data.ReadingClosePosition==0&&first.Data.CompactClosePosition==0,"old settings default to Between");
            var show=await peer.Next();
            Check(show.Kind=="show"&&show.Key==""&&show.Assign=="window:fake","new group from window route");
            var data=first.Data;
            string exported=ConfigJson.Export(data);
            var copy=ConfigJson.Stage(data,exported,out var diff);
            Check(diff.Length==0&&exported==ConfigJson.Export(copy),"export and import round trip");
            var patch=ConfigJson.Stage(data,"{\"DefaultLayout\":2,\"Neighbours\":4,\"ExpandedWidth\":360}",out diff);
            Check(patch.Reading&&patch.Neighbours==4&&patch.ExpandedWidth==360&&data.ExpandedWidth!=360,"AI partial draft, original untouched");
            var tinted=ConfigJson.Stage(patch,"{\"Colors\":{\"Text\":\"#ABCDEF\"},\"ScreenOptions\":{\"primary\":{\"Side\":2}}}",out diff);
            Check(tinted.ForScreen("primary").Side==2&&tinted.Colors.Background==data.Colors.Background&&tinted.Colors.Text=="#ABCDEF","nested merge");
            var directory=Directory.CreateDirectory(Path.Combine(root,"copies")).FullName;
            var original=File.ReadAllText(Path.Combine(root,"settings.json"));
            var savedFile=await ConfigJson.ExportCopyAsync(directory,data,tinted,false);
            var draftFile=await ConfigJson.ExportCopyAsync(directory,data,tinted,true);
            Check(File.ReadAllText(savedFile)==exported&&File.ReadAllText(draftFile)==ConfigJson.Export(tinted),
                "default export excludes draft, explicit export includes staged changes");
            Check(first.Labels["jsonExportNote"].Contains("不含未应用的更改")&&first.Labels["jsonDraft"]=="导出草稿"&&
                first.Labels["reloadNote"].Contains("settings.json"),"separate export and disk reload labels");
            var again=await ConfigJson.ExportCopyAsync(directory,data,tinted,true);
            Check(again!=draftFile&&File.Exists(draftFile)&&File.ReadAllText(again)==File.ReadAllText(draftFile)
                &&Directory.GetFiles(directory).Length==3,"exports never replace existing files");
            Check(File.ReadAllText(Path.Combine(root,"settings.json"))==original&&ConfigJson.Export(data)==exported,
                "export never commits the draft or touches the source file");
            foreach(var bad in new[]{"{","[]","{\"ExpandedWidth\":1}","{\"Width\":360}","{\"ExpandedWidth\":\"360\"}",
                "{\"Language\":\"en\",\"Language\":\"zh-CN\"}","{\"Colors\":{\"Text\":\"#12\"}}","{\"Themes\":{\"Mode\":\"fake\"}}",
                "{\"Displays\":{\"primary\":\"bad\"}}","{\"ScreenOptions\":{\"primary\":{\"Layout\":5}}}","{\"Colors\":null}"}){
                bool rejected=false;
                try{ConfigJson.Stage(data,bad,out _);}catch(JsonException){rejected=true;}
                Check(rejected,"reject "+bad);
            }
            Check(ConfigJson.Export(data)==exported,"failed edits leave draft untouched");
            var current=new AppSettings();
            var local=new AppSettings{RightSide=true};
            var external=new AppSettings{GroupMode=GroupDisplay.Expanded};
            external.ForScreen("A").Layout=3;
            local.ForScreen("A").Layout=2;
            Check(!ConfigJson.MergeSide(current,local,external)&&local.GroupMode==GroupDisplay.Folded&&local.ForScreen("A").Layout==2,
                "pin conflict preserves the full draft");
            local.ForScreen("A").Layout=0;local.ForScreen("A").Side=1;
            Check(ConfigJson.MergeSide(current,local,external)&&local.RightSide&&local.ForScreen("A").Side==1&&
                local.ForScreen("A").Layout==3&&local.GroupMode==GroupDisplay.Expanded,"merge non-overlapping changes");
            local.GroupMode=GroupDisplay.Custom;
            Check(!ConfigJson.MergeSide(current,local,external)&&local.GroupMode==GroupDisplay.Custom,"group display conflict");
            var noop=await Send(new(){Action="apply",Data=data},"applied");
            Check(noop.Revision==0,"unchanged sparse legacy settings keep revision");
            var broken=ConfigJson.Stage(data,"{\"DeckZPath\":\"invalid\"}",out _);
            var denied=await Send(new(){Action="apply",Data=broken},"error");
            Check(denied.Error==first.Labels["wrongDeck"],"invalid new DeckZ target rejected before write");
            var colors=data.Colors;colors.Text="1234567";
            var failed=await Send(new(){Action="apply",Data=data},"error");
            Check(failed.Error==first.Labels["badColor"],"bad color rejected by owner");
            colors.Text="a1c2d3";data.Language="en";data.WheelPages=.5m;data.ContinuousScroll=true;
            data.DeckZHome=true;data.DeckZWinX=false;data.SearchCoexist=false;
            data=ConfigJson.Stage(data,"{\"CompactClosePosition\":1,\"ReadingClosePosition\":2,\"ExpandedWidth\":358}",out diff);
            data.ForScreen("primary").Layout=4;data.ForScreen("secondary").Side=2;
            data.ForScreen("secondary").Layout=2;data.ForScreen("secondary").Space=1;
            data.Displays["secondary"]="local";data.DefaultLayout=3;
            data.FontSize=28;data.RowHeight=31;data.IconSize=48;data.GroupMode=GroupDisplay.Custom;
            var custom=data.Themes.Add("测试 · "+new string('W',50),colors);
            data.Themes.Mode=ShelfThemes.Schedule;data.Themes.DarkId=custom.Id;
            data.Themes.DarkStartMinute=1100;data.Themes.LightStartMinute=400;
            var saved=await Send(new(){Action="apply",Data=data},"applied");
            Check(saved.Labels["sideTab"]!="侧栏"&&saved.Data.Language=="en","language switched on commit");
            Check(saved.Data.Colors.Text=="#A1C2D3"&&saved.Data.RowHeight==60&&saved.Data.GroupMode==GroupDisplay.Custom,"appearance normalized and group display intact");
            Check(saved.Data.ContinuousScroll&&saved.Data.WheelPages==.5m&&saved.Data.DeckEnabled(false)&&!saved.Data.DeckEnabled(true)&&!saved.Data.SearchCoexist,"desktop and scrolling settings");
            Check(saved.Data.ScreenOptions["secondary"].Space==1&&saved.Data.ScreenOptions["primary"].Layout==4&&saved.Data.Displays["secondary"]=="local","per-monitor overrides");
            Check(saved.Data.ExpandedWidth==358&&saved.Data.ReadingClosePosition==2&&saved.Data.CompactClosePosition==1,"independent close positions and shared expanded width round-trip");
            Check(saved.Data.Themes.DarkId==custom.Id&&saved.Data.Themes.Resolve(saved.Data.Colors,new DateTime(2025,1,1,23,0,0),_=>1).Text=="#A1C2D3","custom schedule through midnight");
            await Send(new(){Action="apply",Data=data,Revision=0},"error");
            await Send(new(){Action="deck",Path="invalid"},"error");
            await Send(new(){Action="avatar",Path=Path.Combine(root,"missing.png")},"error");
            var avatar=await Send(new(){Action="avatar",Path=Path.Combine(root,"avatar.png")},"avatar");
            var draft=new GroupItem{Name="套件 · Suite",Apps="EXCEL.exe;WINWORD.exe\nPOWERPNT.exe",Avatar=avatar.Value};
            var g=await Send(new(){Action="put",Item=draft,Assign=show.Assign},"groupSaved");
            Check(g.Custom.Single().Apps.Split('\n').Length==3&&g.Custom[0].Avatar.Length>10,"Office rules and avatar");
            await Send(new(){Action="put",Item=draft,Groups=g.Groups},"error");
            await Send(new(){Action="put",Item=new(){Name="conflict",Apps="excel.exe"},Groups=g.Groups},"error");
            draft.Key=g.Custom[0].Key;draft.Name="Edited";
            g=await Send(new(){Action="put",Item=draft,Groups=g.Groups},"groupSaved");
            Check(g.Custom[0].Name=="Edited","edit persists");
            await Send(new(){Action="remove",Key=draft.Key,Groups=0},"error");
            g=await Send(new(){Action="exclude",Value="ExampleApp.exe",Flag=true,Groups=g.Groups},"groupSaved");
            Check(g.Excluded.Length==1,"block app");
            g=await Send(new(){Action="never",Flag=true,Groups=g.Groups},"groupSaved");
            Check(g.NeverAll&&g.Custom.Length==1,"global exclusion is reversible");
            g=await Send(new(){Action="never",Flag=false,Groups=g.Groups},"groupSaved");
            g=await Send(new(){Action="exclude",Value="ExampleApp.exe",Flag=false,Groups=g.Groups},"groupSaved");
            Check(!g.NeverAll&&g.Excluded.Length==0,"unblock");
            g=await Send(new(){Action="remove",Key=draft.Key,Groups=g.Groups},"groupSaved");
            Check(g.Custom.Length==0,"dissolve");
            var fresh=await Send(new(){Action="reload"},"init");
            Check(fresh.Data.Themes.Items.Last().Name==custom.Name,"long theme name round-trip");
            peer.Send(new(){Action="languages"}); // host substitutes a fixture pin event, never ShellExecute
            var pushed=await peer.Next();
            Check(pushed.Kind=="changed"&&pushed.Data.ScreenOptions["secondary"].Layout==3,"live pin event");
            Check((await peer.Next()).Kind=="done","event ordering");
            await Send(new(){Action="apply",Data=data,Revision=fresh.Revision},"error");
            await Send(new(){Action="list"},"groups");
            var refreshed=await Send(new(){Action="reload"},"init");
            var theme=refreshed.Data.Themes;
            theme.Remove(theme.Items.Last());
            Check(theme.DarkId==ShelfThemes.Original,"theme removal fallback");
            await Send(new(){Action="apply",Data=refreshed.Data,Revision=refreshed.Revision},"applied");
            File.WriteAllText(log,JsonSerializer.Serialize(new{passed=passed.Count,tests=passed,desktop=false}));
            return 0;
        }catch(Exception e){File.WriteAllText(log+".error",e.ToString());return 1;}
    }
}
