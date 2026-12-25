using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace WindowShelf;
public sealed partial class Shell {
    readonly Dictionary<string,Action> modeSync=new();
    Action syncGroup;
    AppSettings baseline;
    static AppSettings Clone(AppSettings value)=>System.Text.Json.JsonSerializer.Deserialize<AppSettings>(
        System.Text.Json.JsonSerializer.Serialize(value,Client.Json),Client.Json);
    void SyncSide(Packet next){
        bool prev=building;building=true;
        try {
            var old=baseline??cfg;
            if(old.GroupMode!=next.Data.GroupMode)cfg.GroupMode=next.Data.GroupMode;
            foreach(var d in next.Data.ScreenOptions){
                var oldOptions=old.ForScreen(d.Key);
                if(oldOptions.Layout==d.Value.Layout&&oldOptions.BeforePin==d.Value.BeforePin)continue;
                var options=cfg.ForScreen(d.Key);
                options.Layout=d.Value.Layout;options.BeforePin=d.Value.BeforePin;
            }
            state.Revision=next.Revision;pref.Pinned=next.Pinned;baseline=next.Data;
            foreach(var sync in modeSync.Values)sync();
            syncGroup?.Invoke();
        }finally{building=prev;}
    }
    static UIElement Preview(TextBlock label,int n){
        var image=new Canvas{Width=72,Height=38,HorizontalAlignment=HorizontalAlignment.Center};
        void Shape(double x,double y,double width,double height,double opacity){
            var rect=new Microsoft.UI.Xaml.Shapes.Rectangle{Width=width,Height=height,Opacity=opacity,RadiusX=2,RadiusY=2};
            rect.SetBinding(Microsoft.UI.Xaml.Shapes.Shape.FillProperty,new Microsoft.UI.Xaml.Data.Binding{
                Source=label,Path=new PropertyPath("Foreground"),Mode=Microsoft.UI.Xaml.Data.BindingMode.OneWay});
            Canvas.SetLeft(rect,x);Canvas.SetTop(rect,y);Add(image,rect);
        }
        Shape(0,0,72,38,.09);Shape(3,3,n==3?34:12,32,.24);
        if(n==1)Shape(15,3,24,32,.15);
        if(n==2)Shape(15,14,39,10,.23);
        for(int i=0;i<3;i++){
            Shape(7,7+i*10,5,5,.94);
            if(n==1||n==3||n==2&&i==1)Shape(18,8+i*10,n==2?31:15,3,n==1?.6:.94);
        }
        return image;
    }
    Action Modes(Panel stack,Func<int> get,Action<int> set) {
        var buttons=new Dictionary<int,ToggleButton>();
        void Highlight(){foreach(var b in buttons)b.Value.IsChecked=get()==b.Key;}
        foreach(int n in PageLayout.Modes){
            string key=PageLayout.ModeKey(n);
            var content=Stack(6);
            var name=Txt(T(key),16,true);name.TextAlignment=TextAlignment.Center;
            var help=Txt(T(key+"Help"),14);help.TextAlignment=TextAlignment.Center;
            var button=new ToggleButton{Content=content,Padding=new Thickness(8,15,8,15),
                VerticalAlignment=VerticalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            // The preview and both labels share the same ink in every checked state.
            var selected=Resource<Style>("ModeSelectedText");
            void Ink(){
                var style=button.IsChecked==true?selected:null;
                name.Style=style;help.Style=style;
            }
            button.Checked+=(_,_)=>Ink();
            button.Unchecked+=(_,_)=>Ink();
            Add(content,Preview(name,n));Add(content,name);Add(content,help);
            NameOf(button,T(key)+" · "+T(key+"Help"));
            button.Click+=(_,_)=>{set(n);Highlight();Edit();};
            buttons.Add(n,button);
        }
        Add(stack,Flow(buttons.Values,142,true));Highlight();return Highlight;
    }
    StackPanel Sidebar(){
        var stack=Stack();
        Section(stack,"defaultMode");
        var summary=Note("");
        string Scope(MonitorItem d)=>cfg.Displays.TryGetValue(d.Id,out var m)?m:d.Primary?"all":"off";
        void Summarize(){
            summary.Text=state.Monitors.All(d=>Scope(d)=="off")?T("displayNone"):string.Join("   ·   ",state.Monitors.Select(d=>
                d.Tag+"  "+T(Scope(d)=="off"?"displayOff":PageLayout.ModeKey(cfg.ForScreen(d.Id).Mode(cfg,pref)))));
        }
        Modes(stack,()=>cfg.DefaultMode(pref),n=>{
            cfg.DefaultLayout=n;cfg.Reading=n==2;
            foreach(var draw in modeSync.Values)draw();
            Summarize();
        });
        Summarize();summary.Margin=new Thickness(0,4,0,8);Add(stack,summary);
        Toggle(stack,"reserveSpace",cfg.ReserveSpace,v=>cfg.ReserveSpace=v,"spaceHelp","\uE7F4");
        Toggle(stack,"rightSide",cfg.RightSide,v=>cfg.RightSide=v);
        Number(stack,"railWidth",cfg.RailWidth,72,140,v=>cfg.RailWidth=(int)v);
        Choice(stack,"neighbours",new[]{"0","2","4","6"},cfg.Neighbours/2,i=>cfg.Neighbours=i*2);
        Choice(stack,"trayContent",new[]{T("traySolid"),T("trayMonth"),T("trayTasks")},cfg.TrayContent,i=>cfg.TrayContent=i);
        Section(stack,"browse");
        NumberBox amount=null;
        Choice(stack,"listMode",new[]{T("pages"),T("scroll")},cfg.ContinuousScroll?1:0,
            i=>amount.IsEnabled=cfg.ContinuousScroll=i==1);
        amount=Number(stack,"wheelPages",(double)cfg.WheelPages,0.1,10,v=>cfg.WheelPages=(decimal)v,0.1,"browseHelp");
        amount.IsEnabled=cfg.ContinuousScroll;
        Section(stack,"monitorOptions","screenHelp");
        foreach(var d in state.Monitors){
            var opt=cfg.ForScreen(d.Id);
            var heading=Txt(d.Label,17,true);heading.Margin=new Thickness(0,10,0,6);
            Add(stack,heading);
            string[] scope={"off","all","local"};
            Choice(stack,"scope",new[]{T("displayOff"),T("displayAll"),T("displayLocal")},Array.IndexOf(scope,Scope(d)),i=>{
                cfg.Displays[d.Id]=scope[i];Summarize();
            },null,"\uE7F4");
            Choice(stack,"position",new[]{T("useDefault"),T("left"),T("right")},opt.Side,i=>opt.Side=i);
            Choice(stack,"spaceMode",new[]{T("useDefault"),T("reserve"),T("overlay")},opt.Space,i=>opt.Space=i);
            bool updating=false;
            void Set(int n){
                if(updating)return;
                if(n==3&&opt.Layout!=3)opt.BeforePin=opt.Mode(cfg,pref);
                if(n!=3)opt.BeforePin=n;
                opt.Layout=n;modeSync[d.Id]();Edit();
            }
            var follow=Toggle(stack,"followMode",opt.Layout==0,v=>Set(v?0:cfg.DefaultMode(pref)),track:false);
            var paint=Modes(stack,()=>opt.Mode(cfg,pref),Set);
            modeSync[d.Id]=()=>{
                updating=true;follow.IsOn=opt.Layout==0;updating=false;
                paint();Summarize();
            };
        }
        Section(stack,"closePlacement","closeHelp");
        string[] positions={T("closeMiddle"),T("closeFarLeft"),T("closeFarRight")};
        Choice(stack,"readClose",positions,cfg.ReadingClosePosition,i=>cfg.ReadingClosePosition=i,"readWidthHelp");
        Choice(stack,"compactClose",positions,cfg.CompactClosePosition,i=>cfg.CompactClosePosition=i);
        Section(stack,"styleSection");
        string[] labels={T("collapseAll"),T("expandWhilePinned"),T("customGroups")};
        var choice=Choice(stack,"groupDisplay",labels,(int)cfg.GroupMode,i=>cfg.GroupMode=(GroupDisplay)i,"sideHelp");
        syncGroup=()=>((TextBlock)((Grid)choice.Content).Children[0]).Text=labels[(int)cfg.GroupMode];
        Toggle(stack,"edgeClose",cfg.EdgeClose,v=>cfg.EdgeClose=v);
        Toggle(stack,"showGroupCount",cfg.ShowGroupCount,v=>cfg.ShowGroupCount=v);
        Choice(stack,"groupIndicator",new[]{T("indicatorNone"),T("indicatorTint"),T("indicatorEdge"),T("indicatorBoth")},cfg.GroupIndicator,i=>cfg.GroupIndicator=i);
        return stack;
    }
    StackPanel Desktop(){
        var stack=Stack();
        Section(stack,"startMode","deckHelp");
        Choice(stack,"startLeft",new[]{T("systemStart"),T("homePage")},cfg.DeckEnabled(false)?1:0,i=>cfg.DeckZHome=i==1,null,"\uE8A9");
        Choice(stack,"startRight",new[]{"Windows · Win+X","DeckZ · Win+X"},cfg.DeckEnabled(true)?1:0,i=>cfg.DeckZWinX=i==1,null,"\uE8A9");
        var panel=Stack(10);
        Add(panel,Txt("DeckZ.exe",16,true));
        var input=new TextBox{Text=cfg.DeckZPath??"",TextWrapping=TextWrapping.Wrap,FontSize=16};
        NameOf(input,"DeckZ.exe");input.TextChanged+=(_,_)=>{cfg.DeckZPath=input.Text.Trim();Edit();};
        Add(panel,input);Add(panel,Btn("chooseDeck",async ()=>{
            try{
                var path=await Pick(".exe");
                if(path!=null){input.Text=path;Send(new Request{Action="deck",Path=path});}
            }catch(Exception e){Failure(e);}
        }));
        Add(stack,Surface(panel));
        Section(stack,"moreOptions");
        Toggle(stack,"coexist",cfg.SearchCoexist,v=>cfg.SearchCoexist=v,"searchHelp","\uE721");
        Add(stack,Note(T("startupNotice")));
        return stack;
    }
    StackPanel About(){
        var stack=Stack();
        var about=Stack(8);
        Add(about,Txt("Window Shelf",24,true));Add(about,Txt("1.1.3  ·  "+T("shelfVersion")));
        Add(about,Note(T("aboutCredit")));Add(about,Note(T("startupNotice")));
        Add(about,new HyperlinkButton{NavigateUri=new Uri("https://github.com/Zhy54/window-shelf"),Content=Txt(T("projectLink"))});
        Add(stack,Surface(about));Section(stack,"license");
        using var reader=new System.IO.StreamReader(typeof(Shell).Assembly.GetManifestResourceStream("WindowShelf.LICENSE"));
        var license=Txt(reader.ReadToEnd(),15);license.IsTextSelectionEnabled=true;
        Add(stack,Surface(license));return stack;
    }
}
