using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using WindowShelf;

// Reference the built x64 product. No Application.Run, controls, UI, task scheduler, shell,
// native callbacks, process launching or system settings. Files live under the new fixture directory.
static class ShelfChecks {
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static readonly List<string> passed=new List<string>();
    static string dir;
    static int pageRuns,footerRuns;
    static void Check(bool test,string label) {
        if(!test)throw new InvalidOperationException(label);
        passed.Add(label);
    }
    static WindowItem Window(string id,string exe,string device,string title) {
        return new WindowItem{Id=id,Group=exe.ToLowerInvariant(),Path=@"C:\Fixtures\"+exe,App=Path.GetFileNameWithoutExtension(exe),
            Display=device,Title=title,Secondary=device!="A"};
    }
    static void Performance() {
        var now=DateTime.UtcNow;
        var gate=new StatusGate();
        var empty=new object[0];
        int writes=0;
        for(int i=0;i<19;i++){
            var t=now.AddMilliseconds(1876*i);
            var state=new{visible=true,count=1};
            var lines=new object[]{new{y=3,handle=42}};
            if(gate.Due(t,state,lines,empty)){writes++;gate.Written(t,state,lines,empty);}
        }
        Check(gate.HeartbeatPending(now.AddSeconds(34))&&!gate.HeartbeatPending(now.AddSeconds(61)),"Status / paused and periodic heartbeat");
        Check(writes==2,"Status / 19 identical ticks -> initial plus one heartbeat");
        Check(gate.Due(now.AddSeconds(34),new{visible=false,count=1},empty,empty),"Status / immediate change");
        Check(gate.Due(now.AddSeconds(34),new{visible=true,count=1},new object[]{new{y=5,handle=42}},empty),"Status / row geometry");
        Check(gate.Due(now.AddSeconds(34),new{visible=true,count=1},new object[]{new{y=3,handle=42}},new object[]{"A"}),"Status / fixtures refreshed");
        Check(gate.Due(now,new{visible=true,count=1},new object[]{new{y=3,handle=42}},empty),"Status / clock rollback");
        var a=Window("a","x.exe","A","Sheet");
        var b=Window("b","y.exe","B","Draft");
        var items=new List<WindowItem>{a,b};
        var delta=new CatalogChanges();
        Check(delta.Compare(items,"AB").Layout,"Refresh / first");
        int rebuild=0;
        for(int i=0;i<1000;i++){items.Reverse();if(delta.Compare(items,"AB").Layout)rebuild++;}
        Check(rebuild==0,"Refresh / 1000 stable or z-order changes skip full layout");
        a.Title="Plan";
        Check(!delta.Compare(items,"AB").Layout&&delta.Titles.SetEquals(new[]{"a"}),"Refresh / same object changed title");
        Check(!delta.Compare(items,"AB").Layout&&delta.Titles.Count==0,"Refresh / same title");
        a.Alias="name";Check(delta.Compare(items,"AB").Layout,"Refresh / alias");
        b.Display="C";Check(delta.Compare(items,"AB").Layout,"Refresh / move");
        Check(delta.Compare(items,"AC").Layout,"Refresh / topology");
        items[0]=Window("a","x.exe","A","Plan");
        Check(delta.Compare(items,"AC").Layout,"Refresh / replacement");
        items.RemoveAt(1);Check(delta.Compare(items,"AC").Layout,"Refresh / close");
        var exe=Path.Combine(dir,"Direct","DeckZ.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe));File.WriteAllText(exe,"");
        File.WriteAllText(Path.Combine(dir,"Direct","deckz-show-v2.flag"),"");
        var cfg=new AppSettings{DeckZHome=true,DeckZWinX=true,DeckZPath=exe};
        int starts=0;
        Func<ProcessStartInfo,int?> boot=x=>{starts++;return 0;};
        Check(DesktopEntry.Dispatch(cfg,false,true,boot,(x,right)=>Delivery.Handled)&&starts==0,"Link / direct home without extra process");
        Check(!DesktopEntry.Dispatch(cfg,true,true,boot,(x,right)=>right?Delivery.Native:Delivery.Start)&&starts==0,"Link / native disabled WinX");
        Check(DesktopEntry.Dispatch(cfg,true,true,boot,(x,right)=>Delivery.Unconfirmed)&&starts==0,"Link / no duplicate after missing reply");
        Check(DesktopEntry.Dispatch(cfg,true,true,boot,(x,right)=>Delivery.Start)&&starts==1,"Link / cold fallback once");
        Check(!DesktopEntry.Dispatch(cfg,true,false,boot,(x,right)=>Delivery.Handled)&&starts==1,"Link / elevated blocked before send");
        int relays=0;
        Check(DesktopEntry.Open(cfg,true,false,delegate(bool right){relays++;return right;})&&relays==1,"Link / elevated uses desktop for Win+X");
        Check(!DesktopEntry.Open(cfg,true,false,delegate(bool right){return false;}),"Link / failed relay restores native action");
        Check(ShelfStartup.ApplyFromCommandLine("0","1","x")==2,"Startup / invalid flags rejected");
        Check(ShelfStartup.ApplyFromCommandLine("1","1","wrong")==2,"Startup / requester mismatch rejected");
    }
    static void Groups() {
        var pref=new Preferences();
        var rules=pref.Rules;
        var a=Window("a","winword.exe","A","Budget");
        var b=Window("b","EXCEL.EXE","B","财务分析");
        var c=Window("c","Powerpnt.exe","C","Slides");
        var d=Window("d","WINWORD.exe","A","Draft");
        var e=Window("e","other.exe","A","winword.exe");
        var w=new List<WindowItem>{a,b,c,d,e};
        var model=new ShelfModel(pref){Windows=w};
        Action apply=()=>rules.Apply(w,id=>false);
        apply();
        Check(model.Groups().Count==4&&model.Children(a.Group).Count==2,"Groups / built-in application grouping");
        var office=new UserGroup{Name="Office",Apps=GroupRules.Parse(GroupRules.Office)};
        rules.Put(office);
        var manual=new UserGroup{Name="Manual"};
        rules.Put(manual); apply();
        Check(model.Groups().Count==2&&model.Children(office.Key).Count==4,"Groups / Office preset matches Word, Excel and PowerPoint");
        Check(e.Group=="other.exe"&&e.Group!=a.Group,"Groups / no title substring grouping");
        Check(model.GroupLabel(a.Group)=="Office","Groups / label overrides product metadata");
        Check(rules.Problem(new UserGroup{Name="office"})=="badGroup","Groups / duplicate names rejected");
        Check(rules.Problem(new UserGroup{Name="Different",Apps=new List<string>{"Excel.exe"}})=="appConflict","Groups / conflicting rules rejected");
        Check(rules.Problem(new UserGroup{Name="Different",Apps=new List<string>{"*.exe"}})=="badApp","Groups / wildcard rejected");
        Check(GroupRules.Parse("Demo.exe;demo.EXE, other.exe\r\n").Count==2,"Groups / duplicate and whitespace normalization");
        rules.Overrides[a.Id]=manual.Key;apply();
        Check(a.Group==manual.Key&&d.Group==office.Key,"Groups / only selected Word window changes membership");
        var rows=TaskViews.Rows(model,false,true,null,null,g=>true);
        Check(rows.Any(r=>r.Group==manual.Key&&r.Header)&&rows.Any(r=>r.Group==manual.Key&&r.Child),"Groups / one-member manual group retains heading and child");
        rules.Overrides[a.Id]=GroupRules.Detached;apply();
        Check(a.Group=="solo:a"&&b.Group==office.Key&&d.Group==office.Key,"Groups / detach without moving siblings");
        apply();
        Check(a.Group=="solo:a","Groups / detach holds across periodic scans");
        rules.Overrides.Remove("a");apply();
        Check(a.Group==office.Key,"Groups / immediate restoration");
        rules.Overrides[a.Id]=manual.Key;rules.ToggleNever("winword.exe");apply();
        Check(a.Group!=d.Group&&a.Group=="solo:a"&&d.Group=="solo:d"&&c.Group==office.Key,"Groups / app exclusion overrides manual and automatic matches");
        rules.ToggleNever("WINWORD.EXE");apply();
        Check(a.Group==manual.Key&&d.Group==office.Key,"Groups / undo app exclusion restores both modes");
        rules.NeverAll=true;apply();
        Check(model.Groups().Count==5&&!TaskViews.Rows(model,false,true,null,null,g=>true).Any(r=>r.Header),"Groups / global never suppresses every group");
        rules.NeverAll=false;apply();
        Check(a.Group==manual.Key&&b.Group==office.Key,"Groups / undo global exclusion");
        w.Remove(a);rules.Apply(w,id=>id=="a");
        Check(rules.Overrides.ContainsKey("a"),"Groups / hidden live window retained");
        apply();w.Add(a);apply();
        Check(a.Group==office.Key&&!rules.Overrides.ContainsKey("a"),"Groups / closed window exception expires");
        var hosted=Window("h","ApplicationFrameHost.exe","C","Hosted");hosted.Group="Vendor!Calculator";
        var hostedRule=new UserGroup{Name="Packaged",Apps=new List<string>{"id:Vendor!Calculator"}};
        rules.Put(hostedRule);
        Check(rules.Resolve(hosted)==hostedRule.Key,"Groups / hosted app ID matching");
        hosted.NativeGroup="Vendor!Clock";
        Check(rules.Resolve(hosted)=="Vendor!Clock","Groups / frame host does not combine unrelated apps");
        var png=Path.Combine(dir,"avatar.png");
        using(var bmp=new Bitmap(40,20)) {
            using(var g=Graphics.FromImage(bmp))g.Clear(Color.Blue);
            bmp.Save(png,ImageFormat.Png);
        }
        office.Avatar=UserGroup.Encode(png);
        using(var bmp=UserGroup.Decode(office.Avatar))Check(bmp.Width==64&&bmp.GetPixel(30,30).B==255&&bmp.GetPixel(0,0).A==0,"Groups / image stored proportionally with transparency");
        Check(UserGroup.Decode("not an image")==null,"Groups / invalid avatar fallback");
        rules.Overrides[a.Id]=manual.Key;rules.ToggleNever("other.exe");
        model.Alias(b,"年报");model.MoveWindow(office.Key,"d","b",false);
        model.MoveGroup(office.Key,e.Group,false);
        var raw=json.Serialize(pref);
        var copy=json.Deserialize<Preferences>(raw);
        GroupRules.Normalize(copy);
        Check(!raw.Contains("Overrides")&&!raw.Contains("avatar.png")&&copy.Rules.Overrides.Count==0,"Groups / no live exceptions or original image path serialized");
        Check(copy.Rules.Find(office.Key).Avatar==office.Avatar&&copy.Rules.Never.Single()=="other.exe","Groups / avatars and exclusions persist");
        Check(copy.WindowAliases["b"]=="年报"&&copy.WindowOrder[office.Key][0]=="d"&&copy.GroupOrder[0]==office.Key,"Groups / alias and drag order compatibility");
        rules.Delete(manual.Key,pref);apply();
        Check(a.Group==office.Key&&!rules.Overrides.ContainsKey(a.Id),"Groups / dissolution releases manual windows");
        rules.Delete(office.Key,pref);apply();
        Check(a.Group==d.Group&&b.Group!=a.Group&&w.Count==5&&b.Alias=="年报","Groups / dissolution preserves windows and restores normal grouping");
        var legacy=json.Deserialize<Preferences>("{\"LayoutVersion\":4,\"Pinned\":true,\"CustomDefaultOpen\":true,\"CustomExceptions\":[\"a\"]}");
        GroupRules.Normalize(legacy);
        Check(legacy.Pinned&&legacy.CustomExceptions.Contains("a")&&!legacy.Rules.NeverAll&&legacy.Rules.Custom.Count==0,"Groups / legacy preferences without rules");
    }
    static void Search() {
        var pref=new Preferences();
        var a=Window("1","notes.exe","A","First");
        var b=Window("2","notepad.exe","B","报告");
        var c=Window("3","notepad.exe","B","报告草稿");
        var all=new List<WindowItem>{a,b,c};
        var model=new ShelfModel(pref);
        model.Alias(b,"Project");
        pref.GroupAliases[b.Group]="Editor";
        string[] screens={"A","B","C"};
        Check(TaskViews.Target(null,"local","A",screens)=="A","Screens / local initial filter");
        Check(TaskViews.Target("all","local","A",screens)=="all","Screens / switch to all");
        Check(TaskViews.Target("B","local","A",screens)=="B","Screens / select other display");
        Check(TaskViews.Target("local","all","B",screens)=="B","Screens / mirror selects its own display");
        Check(TaskViews.Target("X","local","A",screens)=="A","Screens / disconnect falls back to local");
        Check(TaskViews.Target("X","all","A",screens)=="all","Screens / disconnect falls back to all");
        Check(TaskViews.Target("B","off","A",screens)=="off","Screens / never reactivate disabled shelf");
        Check(TaskViews.ScreenTag(@"\\.\DISPLAY3",new[]{@"\\.\DISPLAY3",@"\\.\DISPLAY1"})=="D3","Screens / device tag uses Windows display number independently of enumeration order");
        Func<string,string,List<WindowItem>> select=(target,q)=>TaskViews.Select(all,target,q,pref);
        Check(select("A","").Single()==a&&select("all","").Count==3&&select("B","").Count==2,"Search / scoped idle lists");
        Check(select("A","   ").Single()==a,"Search / empty query restores scope");
        Check(select("A","pRoJEct 报告").Single()==b,"Search / multi-word cross-display alias and title");
        Check(select("C","Notepad.ExE").Count==2,"Search / executable case insensitive");
        var slides=Window("4","POWERPNT.EXE","C","Slides");all.Add(slides);
        Check(select("A","PowerPoint").Single()==slides,"Search / PowerPoint friendly name");
        all.Remove(slides);
        Check(select("A","editor").Count==2,"Search / group alias");
        Check(select("off","报告").Count==0,"Search / off view stays off");
        Check(select("A","Fixtures").Count==0,"Search / no filesystem paths in matches");
        var book=new TaskBook(dir);book.Put(-1,"offline-only",false);
        File.WriteAllText(Path.Combine(dir,"offline-only.txt"),"offline-only");
        Check(select("A","offline-only").Count==0,"Search / no files or local to-dos");
        var group=new UserGroup{Name="Research",Apps=new List<string>{"notepad.exe"}};
        pref.Rules.Put(group);pref.Rules.Apply(all,i=>false);
        model.Windows=select("A","research");
        var hits=TaskViews.Rows(model,true,true,null,null,g=>true);
        Check(hits.Count==2&&hits.All(r=>!r.Child&&!r.Header),"Search / flat actionable hits even inside a folded group");
        all.Remove(b);
        Check(select("A","Project").Count==0,"Search / window no longer running disappears");
        c.Display="A";
        Check(select("A","").Count==2,"Search / after moving window, restored scope uses latest screen");
    }
    static void Pages() {
        var pref=new Preferences();
        var model=new ShelfModel(pref);
        for(int i=0;i<90;i++)model.Windows.Add(Window(i.ToString(),(i<4?i:i<71?4:i/3+5)+".exe","A","Page test"));
        for(int capacity=1;capacity<=36;capacity++)
        foreach(bool expand in new[]{true,false})
        foreach(bool search in new[]{true,false}){
            var source=TaskViews.Rows(model,search,true,"4.exe",null,g=>expand);
            var pages=TaskViews.Pages(source,capacity);
            if(pages.Any(p=>p.Count(r=>!r.Child||r.Inline)>capacity)||
                (capacity>=2&&pages.Any(p=>p.Last().Header&&p.Last().Inline))||
                !pages.SelectMany(p=>p).Where(r=>!r.Header).Select(r=>r.Window.Id).SequenceEqual(source.Where(r=>!r.Header).Select(r=>r.Window.Id)))
                throw new Exception("Pagination mismatch "+capacity);
            if(capacity>=2&&pages.Any(p=>p.First().Child))throw new Exception("No header on continuation page");
            pageRuns++;
        }
        Check(pageRuns==144,"Pages / 144 combinations preserve window order and capacity, repeat headers without lost or duplicate children");
        Check(TaskViews.Pages(new List<ShelfRow>(),5).Count==1,"Pages / empty list");
        var rows=TaskViews.Rows(model,true,true,null,null,g=>true);
        Check(TaskViews.Pages(rows,90).Count==1&&TaskViews.Pages(rows,89).Count==2,"Pages / exact fit and single-row overflow");
        foreach(int unit in new[]{32,40,48,64})
        foreach(int logical in new[]{72,92,140,220,275,280,360,800})
        foreach(int pageCount in new[]{1,2,3,8,120})
        foreach(int screenCount in new[]{1,2,3,7})
        foreach(bool searching in new[]{true,false})
        foreach(int index in new[]{0,pageCount/2,pageCount-1}) {
            string[] names=Enumerable.Range(0,screenCount).Select(i=>"D"+i).ToArray();
            int width=logical*unit/32,x=logical<200?300:0;
            var footer=FooterLayout.Build(x,width,1000,unit*2,unit,logical<200,index,pageCount,names[0],"all",names,searching,"All","Here","Find");
            var bounds=footer.Buttons.Select(v=>v.Bounds).Concat(new[]{footer.Search,footer.Clear}).Where(rect=>!rect.IsEmpty).ToList();
            var box=new Rectangle(x,1000-unit*2,width,unit*2);
            if(bounds.Any(rect=>!box.Contains(rect))||bounds.Any(rect=>bounds.Count(other=>rect.IntersectsWith(other))!=1))throw new Exception("Overlapping footer");
            if(logical>=220&&(footer.Search.IsEmpty||pageCount>1&&!footer.Buttons.Any(v=>v.Action=="page:"+index&&v.Selected)))
                throw new Exception("Missing search or selected page");
            if(footer.Buttons.Any(v=>v.Action=="prev"&&v.Disabled!=(index==0)||v.Action=="next"&&v.Disabled!=(index==pageCount-1)))throw new Exception("Page bounds");
            footerRuns++;
        }
        Check(footerRuns==3840,"Footer / 3840 size, DPI, screen-count, page and search cases without collision");
        var nav=FooterLayout.Build(0,275,1100,64,32,false,1,6,"A","B",new[]{"A","B","C"},false,"All","Here","Find");
        Check(nav.Buttons.Where(b=>b.Action.StartsWith("page:")).Select(b=>b.Text).SequenceEqual(new[]{"1","2","3"}),"Footer / middle numbered shortcuts at 275 px");
        Check(nav.Buttons.Single(b=>b.Action=="scope").Bounds.Left==0&&nav.Buttons.Single(b=>b.Action=="device:B").Selected&&nav.Buttons.Any(b=>b.Action=="device:C"),"Footer / left switch and individual right display selectors");
        Check(FooterLayout.Height(120,34,44,32)==32&&FooterLayout.Height(90,34,44,32)==0,"Footer / small areas preserve a complete window row");
    }
    static void Settings() {
        var file=Path.Combine(dir,"settings.json");
        File.WriteAllText(file,"{\"Language\":\"zh-CN\",\"Displays\":{\"A\":\"local\",\"B\":\"all\"},\"CustomGroups\":true,\"Colors\":{\"Header\":\"#123456\"},\"TrayContent\":1}");
        var conf=AppSettings.Load(dir,false);
        var pref=new Preferences();
        Check(conf.GroupMode==GroupDisplay.Custom&&conf.Colors.Header=="#123456"&&conf.TrayContent==1,"Settings / older custom group, theme and calendar still load");
        Check(ShelfForm.Scope(conf,"A",true)=="local"&&ShelfForm.Scope(conf,"B",false)=="all"&&ShelfForm.Scope(conf,"C",false)=="off","Settings / configured scopes and disconnected defaults");
        var primary=conf.ForScreen("A");primary.Side=1;primary.Layout=3;primary.Space=1;
        var secondary=conf.ForScreen("B");secondary.Side=2;secondary.Layout=2;secondary.Space=2;
        Check(!primary.Right(conf)&&primary.Pinned(conf,pref)&&primary.Reserve(conf)&&!primary.Read(conf),"Settings / primary left pinned and reserved");
        Check(secondary.Right(conf)&&!secondary.Pinned(conf,pref)&&secondary.Read(conf)&&!secondary.Reserve(conf),"Settings / secondary right reading overlay");
        var other=json.Serialize(secondary);
        conf.ScreenOptions["A"]=primary.Toggled(conf,pref);
        Check(!conf.ForScreen("A").Pinned(conf,pref)&&json.Serialize(secondary)==other,"Settings / unpin primary leaves secondary unchanged");
        conf.ScreenOptions["A"]=conf.ForScreen("A").Toggled(conf,pref);
        conf.ScreenOptions["B"]=secondary.Toggled(conf,pref);
        Check(conf.ForScreen("B").Pinned(conf,pref)&&conf.ForScreen("A").Pinned(conf,pref),"Settings / independently pin both");
        conf.ScreenOptions["B"]=conf.ForScreen("B").Toggled(conf,pref);
        Check(conf.ForScreen("B").Read(conf)&&conf.ForScreen("A").Pinned(conf,pref)&&!pref.Pinned,"Settings / unpin back to reading preserves primary");
        LocalFile.Save(file,File.ReadAllText(file),json.Serialize(conf));
        var again=AppSettings.Load(dir,false);
        Check(again.ForScreen("B").Read(again)&&again.ForScreen("B").Right(again)&&again.ForScreen("A").Pinned(again,pref),"Settings / per-device round trip");
        Check(ShelfForm.Reserve(true,true,92,275,true)==183&&ShelfForm.Reserve(true,false,92,275,true)==0&&ShelfForm.Reserve(false,true,92,275,false)==0,"Settings / avoid reserving native rail twice");
        int add=0,query=0,set=0,remove=0;
        var monitor=new Rectangle(-1600,0,1600,900);
        using(var area=new WorkArea(delegate(uint message,ref WorkArea.Bar bar){
            switch(message){case 0:add++;break;case 1:remove++;break;case 2:query++;break;case 3:set++;break;}
            return new UIntPtr(1);
        })) {
            for(int i=0;i<6;i++)area.Place(new IntPtr(2),monitor,true,ShelfForm.Reserve(true,false,92,i%2==0?275:92,false));
            Check(add==1&&query==1&&set==1&&remove==0,"Settings / hover cycles do not register or resize work area");
            area.Place(new IntPtr(2),monitor,true,275);
            Check(query==2&&set==2&&add==1,"Settings / pinned width changes exactly once");
        }
        Check(remove==1,"Settings / mocked reservation released once");
        int rgb;
        Check(ShelfPalette.TryInput("#112233",out rgb)&&rgb==0x112233&&!ShelfPalette.TryInput("#1122334",out rgb),"Color / extra typed digit rejected, no valid prefix accepted");
        Check(!ShelfPalette.TryInput("ZZZZZZ",out rgb)&&!ShelfPalette.TryInput("#xyz",out rgb)&&!ShelfPalette.TryInput("#12345678",out rgb),"Color / malformed pasted data rejected");
        Check(ShelfPalette.TryInput(" 0aFbc9 ",out rgb)&&rgb==0xafbc9,"Color / valid mixed-case RGB accepted");
        var palette=new ShelfPalette();
        var themes=conf.Themes;themes.Mode=ShelfThemes.Schedule;
        Check(themes.Resolve(palette,new DateTime(2000,1,1,23,0,0),k=>null)==themes.Items.First(t=>t.Id==ShelfThemes.Night).Colors,"Theme / scheduled selection without reading Windows");
        foreach(var code in new[]{"zh-CN","en"}){
            L.Select(code,dir);
            Check(L.T("settingsTitle")== (code=="zh-CN"?"设置-Shelf":"Settings-Shelf"),"Settings / "+code+" short title");
            Check(L.TrayText().Contains("1.1.4")&&L.TrayText().Length<=63&&!String.IsNullOrWhiteSpace(L.T("manageGroups"))&&L.F("pageHint",2,5).Contains("5"),"Resources / "+code+" version, groups, pagination");
        }
    }
    static void Shell() {
        var bounds=new Rectangle(-1920,-200,1920,1080);
        var menu=new Size(320,410);
        var click=new Point(-1918,64);
        Check(TaskViews.MenuPoint(click,menu,bounds)==click,"Menu / inside reserved strip retains pointer origin");
        var actual=new Rectangle(-1645,click.Y,menu.Width,menu.Height);
        int moved=0;
        Func<Point,bool> reposition=target=>{actual.Location=target;moved++;return true;};
        Check(TaskViews.AdjustPopup(click,bounds,actual,reposition)&&moved==1&&actual.Location==click,"Menu / simulated working area displacement corrected");
        Check(TaskViews.AdjustPopup(click,bounds,actual,reposition)&&moved==1,"Menu / correctly placed icon menu left intact");
        actual.X=-1645;
        Check(TaskViews.AdjustPopup(click,bounds,actual,reposition)&&moved==2&&actual.Location==click,"Menu / second pass after framework reflow");
        Check(!TaskViews.AdjustPopup(click,bounds,new Rectangle(-1645,click.Y,320,410),p=>false),"Menu / native positioning denial remains a failure");
        foreach(var p in new[]{new Point(-1920,-200),new Point(-1,-200),new Point(-1920,879),new Point(-1,879)})
            Check(bounds.Contains(new Rectangle(TaskViews.MenuPoint(p,menu,bounds),menu)),"Menu / clamped to monitor "+p);
        Check(TaskViews.MenuPoint(new Point(-5,80),new Size(2000,1700),bounds)==bounds.Location,"Menu / oversized menu anchored at monitor origin");
        Check(ShelfForm.OneDrivePanel("OneDrive","OneDriveReactNativeWin32WindowClass",0x80)&&
            !ShelfForm.OneDrivePanel("OneDrive","OneDriveReactNativeWin32WindowClass",0)&&
            !ShelfForm.OneDrivePanel("Other","OneDriveReactNativeWin32WindowClass",0x80),"Overlay / original OneDrive panel predicate");
        var main=new Rectangle(0,0,275,1170);
        var calendar=new Rectangle(92,1170,183,270);
        var drive=new Rectangle(104,610,450,800);
        Check(FlyoutClip.Cut(main,drive)==new Rectangle(104,610,171,560),"Overlay / original OneDrive shelf overlap");
        Check(FlyoutClip.Cut(calendar,drive)==new Rectangle(12,0,171,240),"Overlay / original OneDrive calendar overlap");
        Check(FlyoutClip.Cut(bounds,drive).IsEmpty,"Overlay / other display intact");
        var search=new Rectangle(70,110,300,310);
        using(var mask=FlyoutClip.Mask(main,FlyoutClip.Cut(main,drive),FlyoutClip.Cut(main,search),Rectangle.Empty,Rectangle.Empty))
            Check(mask.IsVisible(35,230)&&!mask.IsVisible(120,230)&&!mask.IsVisible(220,710)&&mask.IsVisible(100,730),"Overlay / simultaneous OneDrive and Search cutouts");
        using(var mask=FlyoutClip.Mask(main,Rectangle.Empty,FlyoutClip.Cut(main,search),new Rectangle(0,0,92,1170),new Rectangle(92,0,183,300)))
            Check(mask.IsVisible(100,40)&&!mask.IsVisible(100,140)&&!mask.IsVisible(100,450)&&mask.IsVisible(45,550),"Overlay / reading shape preserved");
        Check(FlyoutClip.Mask(main,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty,Rectangle.Empty)==null,"Overlay / closing panels restores entire surface");
        var full=new Rectangle(0,0,275,1440);
        var dock=new TrayLayoutGuide().Arrange(full,new Rectangle(0,0,92,1440),new Rectangle(92,0,183,1440),false,1114,1,1,82);
        using(var mask=FlyoutClip.Mask(full,FlyoutClip.Cut(full,drive),FlyoutClip.Cut(full,search),Rectangle.Empty,Rectangle.Empty,dock.Notch))
            Check(dock.Widget.Bottom==1440 && dock.Widget.Left==92 && !mask.IsVisible(120,1200) &&
                  mask.IsVisible(100,1200) && !mask.IsVisible(51,1200) && !mask.IsVisible(199,213),
                  "Overlay / calendar, native tray, OneDrive and search share one hit-test mask");
        Check(!DesktopEntry.HideForShell("SearchHost",true,true,false)&&!DesktopEntry.HideForShell("SearchApp",true,true,false),"Overlay / search coexistence");
        Check(DesktopEntry.HideForShell("SearchHost",false,true,false)&&DesktopEntry.HideForShell("SearchHost",true,false,false),"Overlay / unknown bounds or disabled coexistence uses legacy yield");
        Check(DesktopEntry.HideForShell("StartMenuExperienceHost",true,true,false)&&DesktopEntry.HideForShell("Game",true,false,true)&&!DesktopEntry.HideForShell("App",true,true,false),"Overlay / Start and fullscreen still yield");
        Check(ShelfForm.CaptureOverlay("Snipaste","QtWindow",bounds,bounds)&&!ShelfForm.CaptureOverlay("Other","QtWindow",bounds,bounds),"Overlay / capture exception unchanged");
        Check(ShelfForm.ShouldMinimize(false,true)&&!ShelfForm.ShouldMinimize(true,true)&&!ShelfForm.ShouldMinimize(false,false),"Actions / minimize or activate branch unchanged");
    }
    static int dockCases;
    static void DockedControls() {
        var area=new Rectangle(0,0,275,1440);
        var rail=new Rectangle(0,0,92,1440);
        var slot=new Rectangle(92,0,183,1440);
        var guide=new TrayLayoutGuide();
        var first=guide.Arrange(area,rail,slot,false,1152,1,1,82);
        Check(first.Footer==new Rectangle(92,1120,183,64)&&first.Widget==new Rectangle(92,1184,183,256),
            "Dock / 275 px shelf with a 92 px taskbar uses the 183 px side column");
        Check(!guide.Arrange(area,rail,Rectangle.Empty,false,1152,1,1,82).Docked &&
              !guide.Arrange(area,rail,new Rectangle(92,0,180,1440),false,1152,1,1,82).Docked,
              "Dock / no use of unreserved desktop space");
        Check(!guide.Arrange(new Rectangle(0,0,275,118),rail,slot,false,96,2,1,82).Docked,
              "Dock / short view retains a window row");
        var tall=guide.Arrange(area,rail,slot,false,1152,2,1,82);
        Check(first.Footer==tall.Footer && first.Widget==tall.Widget,"Dock / switching calendar and tasks preserves both anchors");
        var large=guide.Arrange(area,rail,slot,false,805,2,1,82);
        Check(large.Footer==tall.Footer&&large.Widget==tall.Widget&&large.ListBottom<=805,
              "Dock / even exceptional tray growth cannot move buttons or cover icons");
        Check(guide.Arrange(area,rail,slot,false,1152,2,1,82).ListBottom==tall.ListBottom,
              "Dock / reclaim space after a large contraction");
        foreach(float scale in new[]{1f,1.25f,1.5f,1.75f,2f})
        foreach(bool right in new[]{false,true})
        foreach(int logical in new[]{80,108,127,128,147,183,192,220,400})
        foreach(int content in new[]{0,1,2})
        foreach(bool startBusy in new[]{false,true}) {
            Func<int,int> s=x=>(int)Math.Round(scale*x);
            int width=s(logical),rw=s(92),h=s(1440),unit=s(32);
            int x0=-1910,y0=-290;
            var shelf=new Rectangle(x0,y0+s(8),rw+width,h-s(8));
            var bar=new Rectangle(right?x0+width:x0,y0,rw,h);
            var side=new Rectangle(right?x0:x0+rw,y0,width,h);
            var local=new Rectangle(right?0:rw,0,width,shelf.Height);
            var tracker=new TrayLayoutGuide();
            var baseline=new TrayLayout();
            for(int i=0;i<6;i++) {
                int top=y0+s(((i%2==0)==startBusy?1117:1155)-3);
                var a=tracker.Arrange(shelf,bar,side,right,top,content,scale,s(82));
                if(i==0)baseline=a;
                if(!a.Docked || !a.SameContent(baseline) || a.Notch.Top!=top-shelf.Top ||
                   a.Notch.Bottom!=shelf.Height || a.Notch.Width!=rw || a.Notch.IntersectsWith(local) ||
                   !local.Contains(a.Footer) || a.ListBottom>Math.Min(a.Footer.Top,a.Notch.Top))
                    throw new Exception("Position changed or taskbar covered");
                bool widget=content==1&&logical>=147||content==2&&logical>=108;
                if(widget?(a.Widget.IsEmpty||a.Widget.Bottom!=shelf.Height||a.Footer.Bottom!=a.Widget.Top||
                    !local.Contains(a.Widget)):(!a.Widget.IsEmpty||a.Footer.Bottom!=shelf.Height))
                    throw new Exception("Bottom anchor lost");
                foreach(int pages in new[]{1,2,8,100})foreach(bool searching in new[]{false,true}) {
                    var f=FooterLayout.Build(a.Footer.Left,width,a.Footer.Bottom,a.Footer.Height,unit,false,pages/2,pages,
                        "A","all",new[]{"A","B"},searching,"All","Here","Find",true);
                    var rects=f.Buttons.Select(b=>b.Bounds).Concat(new[]{f.Search,f.Clear}).ToList();
                    if(rects.Any(b=>b.Width<=0 || b.Height<=0 || !a.Footer.Contains(b) ||
                        rects.Count(r=>r.IntersectsWith(b))!=1) ||
                        (!searching&&(!f.Buttons.Any(b=>b.Action=="scope")||!f.Buttons.Any(b=>b.Action=="device:B"))) ||
                        (pages>1&&(!f.Buttons.Any(b=>b.Action=="prev")||!f.Buttons.Any(b=>b.Action=="next")||
                                   !f.Buttons.Any(b=>b.Action=="pages"||b.Action=="page:"+(pages/2)))))
                        throw new Exception("Missing or overlapping control "+logical+" "+content+" "+pages+" "+scale);
                    dockCases++;
                }
            }
        }
        Check(dockCases==25920,"Dock / repeated 38 px tray changes in both directions, both edges, 5 DPIs, 9 widths, 3 contents, search and paging");
    }
    static void Modes() {
        var pref=new Preferences();
        var cfg=new AppSettings();
        var a=cfg.ForScreen("A");var b=cfg.ForScreen("B");
        Check(a.HoverOpens(cfg,pref)&&!a.Pinned(cfg,pref),"Modes / fresh shelf still hovers");
        pref.Pinned=true;
        Check(a.Mode(cfg,pref)==3,"Modes / inherited legacy pin");
        pref.Pinned=false;cfg.Reading=true;
        Check(a.Mode(cfg,pref)==2&&a.Read(cfg),"Modes / inherited legacy reading");
        cfg.DefaultLayout=4;cfg.Normalize();
        Check(a.Mode(cfg,pref)==4&&!a.HoverOpens(cfg,pref)&&!a.Read(cfg)&&!a.Pinned(cfg,pref),"Modes / persistent compact suppresses hover and reading");
        b.Layout=2;b.Side=2;b.Space=2;
        var p=a.Toggled(cfg,pref);
        Check(p.Pinned(cfg,pref)&&p.BeforePin==4&&b.Mode(cfg,pref)==2,"Modes / pin compact rail independently");
        var q=p.Toggled(cfg,pref);
        Check(q.Mode(cfg,pref)==4&&!q.HoverOpens(cfg,pref),"Modes / unpin restores compact rail");
        int cases=0;
        foreach(int mode in PageLayout.Modes)
        foreach(int left in new[]{0,1,2,3,4})
        foreach(int right in new[]{0,1,2,3,4}) {
            cfg.DefaultLayout=mode;a.Layout=left;b.Layout=right;
            int actual=left==0?mode:left;
            string before=json.Serialize(b);
            var next=a.Toggled(cfg,pref);
            if(a.Mode(cfg,pref)!=actual||b.Mode(cfg,pref)!=(right==0?mode:right)||
                a.Pinned(cfg,pref)!=(actual==3)||a.HoverOpens(cfg,pref)!=(actual==1)||
                a.Read(cfg)!=(actual==2)||next.Pinned(cfg,pref)==a.Pinned(cfg,pref)||
                json.Serialize(b)!=before||actual!=3&&next.Toggled(cfg,pref).Mode(cfg,pref)!=actual)
                throw new Exception("mode matrix "+mode+" / "+left+" / "+right);
            cases++;
        }
        Check(cases==100,"Modes / 100 combinations of default, primary and secondary mode incl. pin round trip");
        cfg.DefaultLayout=3;a.Layout=4;b.Layout=2;
        var copy=json.Deserialize<AppSettings>(json.Serialize(cfg));copy.Normalize();
        Check(copy.ForScreen("A").Mode(copy,pref)==4&&copy.ForScreen("B").Mode(copy,pref)==2&&copy.DefaultMode(pref)==3,
            "Modes / custom compact, reading and pinned defaults round-trip");
        copy.DefaultLayout=42;copy.ForScreen("B").Layout=9;copy.Normalize();
        Check(copy.DefaultLayout==0&&copy.ForScreen("B").Layout==0,"Modes / invalid values fall back");
        Check(GroupRules.ValidApp("EXCEL.exe")&&GroupRules.ValidApp("id:Vendor!App")&&
            !GroupRules.ValidApp("../bad.exe")&&!GroupRules.ValidApp("*.exe")&&!GroupRules.ValidApp(""),"Groups page / executable and hosted identity validation");
        foreach(var id in new[]{"zh-CN","en"}) {
            L.Select(id,dir);
            Check(PageLayout.Modes.Select(n=>L.T(PageLayout.ModeKey(n))).Distinct().Count()==4&&
               PageLayout.Pages.Select(k=>L.T(k)).Distinct().Count()==7,
               "Settings / seven sections and four translated views "+id);
        }
    }
    static void Navigation() {
        var cfg=new AppSettings();
        Check(!cfg.ContinuousScroll&&cfg.WheelPages==1m,"Scrolling / default pages with one viewport per notch");
        cfg.ContinuousScroll=true;cfg.WheelPages=.5m;
        var copy=json.Deserialize<AppSettings>(json.Serialize(cfg));copy.Normalize();
        Check(copy.ContinuousScroll&&copy.WheelPages==.5m,"Scrolling / fractional amount persists");
        cfg.WheelPages=-5m;cfg.Normalize();Check(cfg.WheelPages==.1m,"Scrolling / minimum amount");
        cfg.WheelPages=20m;cfg.Normalize();Check(cfg.WheelPages==10m,"Scrolling / maximum amount");
        var v=new ListViewport();v.Measure(3200,500);
        Check(v.Wheel(-120,1m)==500&&v.Wheel(-120,.5m)==250&&v.Wheel(-120,2m)==1000,"Scrolling / full, partial and multiple pages");
        v.Offset=1000;
        Check(v.Wheel(120,1m)==500&&v.Wheel(60,.5m)==875&&v.Wheel(-30,1m)==1125,"Scrolling / bidirectional high-resolution movement");
        Check(v.Wheel(-120,10m)==2700&&v.Wheel(120,10m)==0,"Scrolling / endpoint clamp");
        Check(v.PageDelta(-30)==0&&v.PageDelta(-90)==1&&v.PageDelta(240)==-2,"Scrolling / page wheel accumulation");
        var r=new Rectangle(84,34,8,500);
        v.Offset=0;var thumb=v.Thumb(r,24);
        Check(thumb.Top==34&&thumb.Height==78&&r.Contains(thumb),"Scrolling / thumb starts at header and scales to content");
        v.Offset=v.Limit;
        Check(v.Thumb(r,24).Bottom==r.Bottom&&v.Drag(r.Bottom, r,thumb.Height,0)==v.Limit&&v.Drag(0,r,thumb.Height,0)==0,"Scrolling / pointer ends and thumb bounds");
        v.Measure(550,500);Check(v.Offset==50,"Scrolling / fewer windows clamp to last visible pixel");
        v.Measure(500,500);Check(v.Offset==0&&v.Thumb(r,24).IsEmpty,"Scrolling / exact fit clears thumb");
        var model=new ShelfModel(new Preferences());
        for(int i=0;i<20;i++)model.Windows.Add(Window(i.ToString(),"Demo.exe","A","Test "+i));
        var rows=TaskViews.Rows(model,false,true,null,null,key=>true);
        int page=1,count;
        var slice=ListViewport.Arrange(rows,7,false,ref page,out count);
        Check(count==4&&page==1&&slice[0].Header&&slice.Count==7,"Scrolling / 20-window group paged, continuation label retained");
        var all=ListViewport.Arrange(rows,7,true,ref page,out count);
        Check(count==1&&page==0&&all.Count==21&&all.Count(x=>x.Header)==1&&all.Where(x=>x.Child).Select(x=>x.Window.Id).Distinct().Count()==20,
            "Scrolling / continuous list includes all 20 rows and no repeated headers");
        v.Measure(all.Count*44,309);
        Check(v.Wheel(-120,.5m)==155&&v.Limit==615,"Scrolling / pixel offset independent of row boundaries");
        v.Offset=123;v.Reset();Check(v.Offset==0,"Scrolling / search, scope and mode reset");
        var mixed=TaskViews.Rows(model,false,true,model.Groups()[0],null,key=>false);
        Check(mixed.Count(rw=>!rw.Child||rw.Inline)==1,"Scrolling / detail previews excluded from main list height");
    }
    static void Protocol(AppSettings options) {
        int count=0;
        foreach(bool home in new[]{false,true})
        foreach(bool winx in new[]{false,true})
        foreach(bool right in new[]{false,true}) {
            options.DeckZHome=home;options.DeckZWinX=winx;
            var request=DesktopEntry.Request(options,right,true);
            if((request!=null)!=(right?winx:home))throw new Exception("Unexpected side dispatch");
            if(request!=null&&request.Arguments!=(right?"--show-winx-if-enabled":"--show-home"))throw new Exception("Unexpected protocol");
            count++;
        }
        Check(count==8,"DeckZ / both buttons across all four independent binding combinations");
        var copy=json.Deserialize<AppSettings>(json.Serialize(new AppSettings{UseDeckZ=true,DeckZHome=false,DeckZWinX=true}));
        Check(!copy.DeckEnabled(false)&&copy.DeckEnabled(true),"DeckZ / explicit split settings override legacy combined flag");
        var legacy=json.Deserialize<AppSettings>("{\"UseDeckZ\":true}");
        Check(legacy.DeckEnabled(false)&&legacy.DeckEnabled(true),"DeckZ / old opt-in maps to both keys with v2 gate");
        foreach(bool running in new[]{false,true})
        foreach(bool enabled in new[]{false,true})
        {
            int shows=0;
            string selected=running?"WinX":"None";
            Func<ProcessStartInfo,int?> receiver=delegate(ProcessStartInfo info){
                if(info.Arguments=="--show-winx-if-enabled"&&!enabled)return 3;
                selected=info.Arguments=="--show-home"?"Home":"WinX";shows++;return 0;
            };
            bool handled=DesktopEntry.Dispatch(options,true,true,receiver);
            bool winX=handled==enabled&&shows==(enabled?1:0)&&selected==(enabled||running?"WinX":"None");
            bool home=DesktopEntry.Dispatch(options,false,true,receiver);
            Check(winX&&home&&shows==(enabled?2:1)&&selected=="Home","DeckZ / injected receiver "+(running?"warm":"cold")+
                " page="+enabled+" then force home");
        }
        Check(!DesktopEntry.Dispatch(options,true,true,p=>3),"DeckZ / exit 3 sends right side back to Windows");
        Check(DesktopEntry.Dispatch(options,true,true,p=>null)&&DesktopEntry.Dispatch(options,false,true,p=>null),"DeckZ / unknown outcomes do not double-trigger");
        Check(!DesktopEntry.Dispatch(options,false,true,p=>5)&&!DesktopEntry.Dispatch(options,true,true,p=>1),"DeckZ / explicit failures fall back");
        int calls=0;
        Check(!DesktopEntry.Dispatch(options,false,false,p=>{calls++;return 0;})&&calls==0,"DeckZ / privilege gate");
        foreach(string code in new[]{"zh-CN","en"}) {
            L.Select(code,dir);
            var tips=new HashSet<string>();
            foreach(bool home in new[]{false,true})
            foreach(bool quick in new[]{false,true})tips.Add(DesktopEntry.Tooltip(new AppSettings{DeckZHome=home,DeckZWinX=quick}));
            Check(tips.Count==4,"DeckZ / both choices visible in tooltip "+code);
        }
    }
    static void Deck() {
        var folder=Path.Combine(dir,"Deck 测试");Directory.CreateDirectory(folder);
        string exe=Path.Combine(folder,"DeckZ.exe");
        var flag=Path.Combine(folder,"deckz-show-v2.flag");
        var opts=new AppSettings{DeckZPath=exe};
        Check(!opts.UseDeckZ&&DesktopEntry.Request(opts,false,true)==null,"DeckZ / default native mode");
        opts.UseDeckZ=true;
        Check(DesktopEntry.Request(opts,false,true)==null,"DeckZ / missing launcher falls back");
        File.WriteAllBytes(exe,new byte[0]);
        Check(DesktopEntry.Request(opts,false,true)==null,"DeckZ / reject older package without marker");
        File.WriteAllBytes(Path.Combine(folder,"deckz-show-v1.flag"),new byte[0]);
        Check(DesktopEntry.Request(opts,false,true)==null&&DesktopEntry.Request(opts,true,true)==null,"DeckZ / never send v2 commands to v1-only launchers");
        File.WriteAllText(flag,"v2");
        Check(DesktopEntry.Request(opts,true,true)==null,"DeckZ / non-empty marker rejected");
        File.WriteAllBytes(flag,new byte[0]);
        Check(DesktopEntry.Request(opts,false,false)==null,"DeckZ / elevation blocks dispatch");
        foreach(bool right in new[]{false,true}) {
            ProcessStartInfo observed=null;
            Check(DesktopEntry.Dispatch(opts,right,true,p=>{observed=p;return 0;})&&observed.FileName==exe&&
                observed.WorkingDirectory==folder&&!observed.UseShellExecute&&observed.Arguments==(right?"--show-winx-if-enabled":"--show-home"),
                "DeckZ / exact "+(right?"--show-winx-if-enabled":"--show-home")+" request, injected receiver only");
        }
        Check(!DesktopEntry.Dispatch(opts,true,true,p=>{throw new UnauthorizedAccessException();}),"DeckZ / native fallback on launch denial");
        Check(!DesktopEntry.Dispatch(opts,false,true,p=>1),"DeckZ / native fallback when no process returned");
        Protocol(opts);
        Check(!DesktopEntry.Accepted(1)&&!DesktopEntry.Accepted(2)&&!DesktopEntry.Accepted(5),"DeckZ / fallback on launcher error, incomplete payload or denied privilege");
        Check(DesktopEntry.Accepted(0)&&DesktopEntry.Accepted(null),"DeckZ / no duplicate native shortcut on success or inconclusive timeout");
        foreach(var bad in new[]{"deckz.exe","DeckZ.exe --show",@"\\server\share\DeckZ.exe",Path.Combine(folder,"DeckZ.Core.exe"),exe+":ads"}) {
            opts.DeckZPath=bad;
            Check(DesktopEntry.Request(opts,false,true)==null,"DeckZ / reject malformed or non-launcher path "+Path.GetFileName(bad));
        }
    }
    static int readingCases,inkCases;
    static long RenderTitle(ReadingGeometry row,int total,int height,float scale,string suffix) {
        using(var bmp=new Bitmap(total,height))
        using(var g=Graphics.FromImage(bmp))
        using(var font=new Font("Microsoft YaHei UI",16f*scale,GraphicsUnit.Pixel)){
            g.Clear(Color.White);
            ReadingGeometry.DrawTitle(g,"长标题示例 · A long title & "+new string('M',1000)+suffix,font,row.Title,Color.Black);
            long digest=0;int ink=0,cross=0;
            ReadingGeometry.Cross(g,row.Close,Color.Red,scale);
            for(int y=0;y<height;y++)for(int x=0;x<total;x++){
                var c=bmp.GetPixel(x,y);
                if(c.R==255&&c.G==255&&c.B==255)continue;
                if(c.R>c.G+90){
                    if(!row.Close.Contains(x,y))throw new Exception("painted X outside hit target");
                    cross++;
                }else{
                    if(!row.Title.Contains(x,y))throw new Exception("text outside clipped title "+row.Title+" at "+x+","+y);
                    ink++;
                }
                digest=unchecked(digest*31+c.ToArgb()+x+y*total);
            }
            if(cross==0||ink==0)throw new Exception("missing title or cross");
            inkCases++;return digest;
        }
    }
    static void ReadingLayout(){
        var legacy=json.Deserialize<AppSettings>("{\"EdgeClose\":true,\"ExpandedWidth\":350}");
        legacy.Normalize();
        Check(legacy.EdgeClose&&legacy.ReadingClosePosition==0&&legacy.CompactClosePosition==0&&legacy.ExpandedWidth==350,"Reading / legacy edge flag retained separately, new controls default between");
        legacy.CompactClosePosition=8;legacy.ReadingClosePosition=-2;legacy.Normalize();
        Check(legacy.CompactClosePosition==0&&legacy.ReadingClosePosition==0,"Reading / invalid position fallback");
        Check(ReadingGeometry.Expanded(92,280,1309)==280&&ReadingGeometry.Strip(false,92,280,504,724)==new Rectangle(92,504,188,220),
            "Reading / five-row regression, 92 pixel rail plus 188 pixel title area within 280, never 1309");
        Check(ReadingGeometry.Expanded(92,820,650)==650&&ReadingGeometry.Expanded(310,280,1309)==310&&
            ReadingGeometry.Strip(false,310,310,0,50).IsEmpty,"Reading / clamp only to rail and room like normal expansion");
        var left=ReadingGeometry.Arrange(280,92,false,true,0,0,44,32,40,0,1);
        var right=ReadingGeometry.Arrange(280,92,true,true,0,0,44,32,40,0,1);
        Check(left.Close.Left==92&&left.Title.Left==140&&right.Close.Right==188&&right.Title.Right==140,
            "Reading / 100 percent mirrored default hit targets, with padding before text");
        Check((ReadingGeometry.TitleFlags&System.Windows.Forms.TextFormatFlags.EndEllipsis)!=0&&
            (ReadingGeometry.TitleFlags&System.Windows.Forms.TextFormatFlags.SingleLine)!=0,"Reading / one-line end ellipsis");
        foreach(int percent in new[]{100,125,150,175,200}){
            float scale=percent/100f;
            Func<int,int> s=v=>(int)Math.Round(v*scale);
            foreach(bool rightSide in new[]{true,false})
            foreach(int position in new[]{0,1,2}){
                var preview=ReadingGeometry.Arrange(s(280),s(92),rightSide,true,position,0,s(44),s(32),s(40),0,scale);
                long a=RenderTitle(preview,s(280),s(44),scale,"A"),b=RenderTitle(preview,s(280),s(44),scale,"B");
                if(a!=b)throw new Exception("tail changed visible text");
                foreach(int rail in new[]{s(72),s(92),s(140)})
                foreach(int icon in new[]{s(16),s(32),s(48)})
                foreach(int step in new[]{200,220,240,275,280,400,520,800})
                foreach(int close in new[]{s(32),s(40),s(64)})
                foreach(int track in new[]{0,s(8)})
                foreach(int context in new[]{0,1,2}){
                    int height=icon+s(12);bool titled=context==1;
                    int full=context==2?rail:ReadingGeometry.Expanded(rail,s(step),s(1309));
                    int rx=rightSide?full-rail:0;
                    var railBox=new Rectangle(rx,0,rail,height);
                    var thumb=new Rectangle(rightSide?rx:rx+rail-track,0,track,height);
                    var row=ReadingGeometry.Arrange(full,rail,rightSide,titled,position,0,height,icon,close,track,scale);
                    if(!railBox.Contains(row.Icon)||row.Icon.Width<=0||row.Close.IntersectsWith(row.Icon)||row.Title.IntersectsWith(row.Close)||
                        row.Title.IntersectsWith(row.Icon)||!new Rectangle(0,0,full,height).Contains(row.Icon)||
                        (track>0&&(row.Icon.IntersectsWith(thumb)||row.Close.IntersectsWith(thumb)))||
                        row.Title.IsEmpty==titled||row.Close.IsEmpty)
                        throw new Exception("overlap, rail "+rail+" "+row.Icon+" "+row.Close+" "+row.Title);
                    if(!new Rectangle(0,0,full,height).Contains(row.Close))throw new Exception("out of bounds");
                    bool leftOfIcon=position==1||position==0&&rightSide;
                    if(leftOfIcon!=(row.Close.Right<=row.Icon.Left))throw new Exception("wrong side");
                    if(position==0&&titled&&(rightSide?row.Title.Right>row.Close.Left:row.Title.Left<row.Close.Right))
                        throw new Exception("title on wrong side of X");
                    if(position==1&&row.Close.Left!=(rightSide&&!titled?rx+track:0))throw new Exception("left");
                    if(position==2&&row.Close.Right!=(!rightSide&&!titled?rail-track:full))throw new Exception("right");
                    readingCases++;
                }
            }
        }
        Check(readingCases==38880,"Reading / both docks, titles, compact rail, shared group and window geometry and scrollbar in 38880 combinations");
        Check(inkCases==60,"Reading / actual in-memory title and cross pixels, clipping, 5 scale factors, both docks, 3 placements");
        var before=left.Close;before.Offset(-1800,500);
        var dot=new Point(before.Left+2,before.Y+2);
        var moved=before;moved.Offset(1,0);
        Check(ReadingGeometry.Release("w","w",before,before,dot)&&!ReadingGeometry.Release("w","other",before,before,dot)&&
            !ReadingGeometry.Release("w","w",before,moved,dot)&&!ReadingGeometry.Release(null,"w",before,before,dot)&&
            !ReadingGeometry.Release("w","w",before,before,new Point(before.Right,before.Top)),"Reading / screen-coordinate press release validates window, geometry and edge");
    }
    static int Main(string[] args) {
        dir=Path.GetFullPath(args[0]);
        if(Directory.Exists(dir))throw new Exception("Use a fresh test folder");
        Directory.CreateDirectory(dir);
        var assembly=typeof(AppSettings).Assembly;
        var info=FileVersionInfo.GetVersionInfo(assembly.Location);
        try {
            Check(WindowCatalog.IncludeProcess(42,41)&&!WindowCatalog.IncludeProcess(41,41)&&!WindowCatalog.IncludeProcess(0,41),"Separate settings process eligible, shelf and zero excluded");
            Check(info.ProductVersion=="1.1.4"&&info.FileVersion=="1.1.4.0"&&info.FileDescription==ShelfPolicy.Name,"Stable / file and product versions");
            foreach(var scale in new[]{1.0,1.25,1.5,1.75,2.0,2.5,3.0}){
                foreach(var available in new[]{350,400,490,500,720,768,1024,1080,1440,2160,3840}){
                    int width=PageLayout.InitialExtent(available,scale,1056,500,32);
                    int height=PageLayout.InitialExtent(available,scale,770,400,36);
                    if(width>available||height>available||width>1056*scale+0.5||height>770*scale+0.5||
                        width<Math.Min(500*scale,available)-0.5||height<Math.Min(400*scale,available)-0.5)
                        throw new Exception("window outside work area");
                }
                Check(true,"Settings / initial bounds at scale "+scale);
            }
            var shelfBounds=new Rectangle(0,0,275,1440);
            var overflowBounds=new Rectangle(92,1057,194,194);
            Check(Native.WaitForOverflow(true,true,true,shelfBounds,overflowBounds),"Overflow / second chevron click defers raise");
            Check(!Native.WaitForOverflow(true,true,false,shelfBounds,overflowBounds),"Overflow / normal popup remains above taskbar");
            Check(!Native.WaitForOverflow(false,true,true,shelfBounds,overflowBounds),"Overflow / restore on hide");
            Check(!Native.WaitForOverflow(true,false,true,shelfBounds,overflowBounds),"Overflow / unrelated process");
            Check(!Native.WaitForOverflow(true,true,true,new Rectangle(0,-1440,275,1440),overflowBounds),"Overflow / separate monitor");
            Check(!Native.WaitForOverflow(true,true,true,new Rectangle(0,0,92,1440),overflowBounds),"Overflow / adjacent rail");
            Check(Native.WaitForOverflow(true,true,true,new Rectangle(2285,0,275,1440),new Rectangle(2274,1057,194,194)),"Overflow / right edge");
            Check(assembly.GetType("WindowShelf.ShelfStartup")!=null&&assembly.GetType("WindowShelf.SideTests")==null,"Stable / sign-in settings present and interactive fixture absent");
            Check(ShelfPolicy.Data("fixture")==Path.Combine("fixture","WindowShelf")&&ShelfPolicy.Instance.EndsWith("WindowShelfPrototype"),"Stable / dedicated data and mutex");
            Groups();Search();Pages();Settings();Shell();Deck();Modes();Navigation();
            ReadingLayout();Performance();DockedControls();
            var report=new{product=info.ProductVersion,tests=passed,passed=passed.Count,footerCases=footerRuns,dockCases=dockCases,pagingCases=pageRuns,readingCases=readingCases,paintCases=inkCases,desktop=false};
            File.WriteAllText(Path.Combine(dir,"results.json"),json.Serialize(report),new UTF8Encoding(false));
            Console.WriteLine("PASS "+passed.Count+" checks; "+pageRuns+" paging, "+footerRuns+" footer scenarios");return 0;
        } catch(Exception e){Console.Error.WriteLine("After "+passed.Count+" checks: "+e);return 1;}
    }
}
