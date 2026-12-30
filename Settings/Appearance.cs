using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using CommunityToolkit.WinUI.Controls;
using System.Collections.Generic;
namespace WindowShelf;
public sealed partial class Shell {
    StackPanel Appearance(){
        var stack=Stack();
        var languages=state.Languages.ToArray();
        Choice(stack,"language",new[]{T("systemLanguage")}.Concat(languages.Select(x=>x.Value)).ToArray(),
            Array.FindIndex(languages,p=>p.Key.Equals(cfg.Language,StringComparison.OrdinalIgnoreCase))+1,
            i=>cfg.Language=i==0?"system":languages[i-1].Key,null,"\uE774");
        Add(stack,Btn("languageFolder",()=>Send(new Request{Action="languages"})));
        Section(stack,"sizes","compactWidthNote");
        Input(stack,"font",cfg.FontFamily,t=>cfg.FontFamily=t);
        NumberBox height=null;
        int Minimum()=>Math.Max(cfg.FontSize+16,cfg.IconSize+12);
        void Adjust(){if(height==null)return;height.Minimum=Minimum();if(height.Value<height.Minimum)height.Value=height.Minimum;}
        Number(stack,"fontSize",cfg.FontSize,10,28,n=>{cfg.FontSize=(int)n;Adjust();});
        int[] sizes={16,32,48};
        Choice(stack,"iconSize",new[]{"16","32","48"},Array.IndexOf(sizes,cfg.IconSize),i=>{cfg.IconSize=sizes[i];Adjust();});
        Number(stack,"width",cfg.ExpandedWidth,220,800,n=>cfg.ExpandedWidth=(int)n,1,"readWidthHelp");
        height=Number(stack,"rowHeight",cfg.RowHeight,Minimum(),96,n=>cfg.RowHeight=(int)n);
        Number(stack,"headerHeight",cfg.HeaderHeight,28,64,n=>cfg.HeaderHeight=(int)n,defer:true);
        Number(stack,"topInset",cfg.TopInset,0,500,n=>cfg.TopInset=(int)n,defer:true);
        Number(stack,"childIndent",cfg.ChildIndent,0,24,n=>cfg.ChildIndent=(int)n,defer:true);
        Number(stack,"closeWidth",cfg.CloseButtonWidth,32,64,n=>cfg.CloseButtonWidth=(int)n,defer:true);
        Section(stack,"timing");
        Number(stack,"hoverExpand",cfg.HoverExpandDelayMs,0,3000,v=>cfg.HoverExpandDelayMs=(int)v,defer:true);
        Number(stack,"hoverCollapse",cfg.HoverCollapseDelayMs,100,5000,v=>cfg.HoverCollapseDelayMs=(int)v,defer:true);
        Number(stack,"refreshInterval",cfg.RefreshIntervalMs,300,5000,v=>cfg.RefreshIntervalMs=(int)v,defer:true);
        Section(stack,"moreOptions");
        Toggle(stack,"showStart",cfg.ShowStartButton,v=>cfg.ShowStartButton=v);
        Toggle(stack,"showSearch",cfg.ShowSearchButton,v=>cfg.ShowSearchButton=v);
        Toggle(stack,"centerList",cfg.CenterList,v=>cfg.CenterList=v);
        Palette(stack,cfg.Colors,3,true);
        return stack;
    }
    static Color RGB(int n)=>Color.FromArgb(255,(byte)(n>>16),(byte)(n>>8),(byte)n);
    readonly Dictionary<int,SettingsExpander> palettes=new();
    void Palette(Panel parent,ShelfPalette palette,int page,bool enabled) {
        var preview=new StackPanel{Orientation=Orientation.Horizontal,Spacing=5};
        var expander=new SettingsExpander{Header=Txt(T("palette"),16,true),
            HeaderIcon=new FontIcon{Glyph="\uE790"},Content=preview,HorizontalAlignment=HorizontalAlignment.Stretch,
            Margin=new Thickness(0,12,0,0)};
        expander.IsExpanded=palettes.TryGetValue(page,out var former)&&former.IsExpanded;
        palettes[page]=expander;
        Add(parent,expander);
        // The collapsed palette only needs five samples, not fourteen complete editor rows.
        var swatches=new Dictionary<string,Border>();
        bool invalidColor=false;
        foreach(var key in PageLayout.ColorNames){
            var value=(string)typeof(ShelfPalette).GetField(key).GetValue(palette);
            bool valid=ShelfPalette.TryInput(value,out int rgb);
            if(!valid)invalidColor=true;
            if(key is not ("Background" or "Text" or "Active" or "Accent" or "GroupCue"))continue;
            var sample=new Border{Width=19,Height=19,CornerRadius=new CornerRadius(10),
                Background=new SolidColorBrush(valid?RGB(rgb):Microsoft.UI.Colors.Transparent)};
            swatches.Add(key,sample);Add(preview,sample);
        }
        void EnsureEditors(){
            if(expander.Items.Count==0)ColorEditors(expander,swatches,palette,page,enabled);
        }
        expander.Expanded+=(_,_)=>EnsureEditors();
        if(invalidColor)expander.IsExpanded=true;
        if(expander.IsExpanded)EnsureEditors();
    }
    void ColorEditors(SettingsExpander expander,Dictionary<string,Border> swatches,ShelfPalette palette,int page,bool enabled){
        foreach(var key in PageLayout.ColorNames) {
            var field=typeof(ShelfPalette).GetField(key);
            var title="color"+key;
            string original=(string)field.GetValue(palette);
            var input=new TextBox{Text=original??"",FontSize=16,Width=142,VerticalAlignment=VerticalAlignment.Center,IsReadOnly=!enabled};
            NameOf(input,T(title));
            var sample=new Border{Width=32,Height=24,CornerRadius=new CornerRadius(4)};
            swatches.TryGetValue(key,out var swatch);
            var pick=new Button{Content=sample,IsEnabled=enabled,Padding=new Thickness(8,6,8,6)};
            NameOf(pick,T("pickColor")+" · "+T(title));
            var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
            Add(row,input);Add(row,pick);
            var panel=Stack(5);
            var error=Note(T("badColor"));error.MaxWidth=220;
            Add(panel,row);Add(panel,error);
            void Paint(bool change){
                bool ok=ShelfPalette.TryInput(input.Text,out int rgb);
                sample.Background=new SolidColorBrush(ok?RGB(rgb):Microsoft.UI.Colors.Transparent);
                if(swatch!=null)swatch.Background=sample.Background;
                error.Visibility=ShowIf(!ok);
                if(!ok)expander.IsExpanded=true;
                if(enabled)Validate(input,page,ok?null:T("badColor"));
                if(change){
                    if(ok)field.SetValue(palette,"#"+rgb.ToString("X6"));
                    Edit();
                }
            }
            Paint(false);input.TextChanged+=(_,_)=>Paint(true);
            pick.Click+=async (_,_)=>{
                if(dialog)return;dialog=true;
                try {
                    ShelfPalette.TryInput(input.Text,out int val);
                    var picker=new ColorPicker{Color=RGB(val),IsAlphaEnabled=false,IsHexInputVisible=true};
                    var box=new ContentDialog{XamlRoot=Root.XamlRoot,Title=T(title),
                        Content=new ScrollViewer{Content=picker,MaxHeight=Math.Max(112,Root.ActualHeight-235),
                            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollMode=ScrollMode.Enabled},
                        PrimaryButtonText=T("themeOK"),CloseButtonText=T("localCancel"),DefaultButton=ContentDialogButton.Primary};
                    if(await box.ShowAsync()==ContentDialogResult.Primary){
                        var c=picker.Color;input.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}";
                    }
                }finally{dialog=false;}
            };
            expander.Items.Add(Card(null,title,panel));
        }
    }
    string ThemeName(ShelfTheme item) {
        if(item==null)return T("themeOriginal");
        if(!string.IsNullOrWhiteSpace(item.Name))return item.Name;
        return item.Id switch {
            ShelfThemes.Day=>T("themeDayPreset"),ShelfThemes.Night=>T("themeNightPreset"),
            ShelfThemes.Paper=>T("themePaperPreset"),ShelfThemes.Graphite=>T("themeGraphitePreset"),
            ShelfThemes.ContrastLight=>T("themeContrastLightPreset"),ShelfThemes.ContrastDark=>T("themeContrastDarkPreset"),_=>item.Id
        };
    }
    string editedTheme;
    bool ValidTheme(){
        foreach(var p in invalid)if(p.Value.page==4){
            Message(p.Value.error);Reveal(p.Key,4);return false;
        }
        return true;
    }
    async Task<string> AskName(ShelfTheme existing,string suggested) {
        if(dialog||!ValidTheme())return null;
        dialog=true;
        try {
            var field=new TextBox{Text=suggested.Length>60?suggested[..60]:suggested,MaxLength=60,TextWrapping=TextWrapping.Wrap};
            var panel=Stack(10);Add(panel,field);
            var error=Note(T("themeNameError"));error.Visibility=Visibility.Collapsed;Add(panel,error);
            var prompt=new ContentDialog{Title=T("themeName"),Content=panel,XamlRoot=Root.XamlRoot,
                PrimaryButtonText=T("themeOK"),CloseButtonText=T("localCancel"),DefaultButton=ContentDialogButton.Primary};
            prompt.PrimaryButtonClick+=(_,args)=>{
                var text=field.Text.Trim();
                if(text==""||text.Equals(T("themeOriginal"),StringComparison.CurrentCultureIgnoreCase)||
                    cfg.Themes.Items.Any(t=>t!=existing&&ThemeName(t).Equals(text,StringComparison.CurrentCultureIgnoreCase))){
                    error.Visibility=Visibility.Visible;args.Cancel=true;
                }
            };
            return await prompt.ShowAsync()==ContentDialogResult.Primary?field.Text.Trim():null;
        }finally{dialog=false;}
    }
    TimePicker Clock(Panel stack,string key,int minute,Action<int> set) {
        var time=new TimePicker{ClockIdentifier="24HourClock",Time=TimeSpan.FromMinutes(minute)};
        time.TimeChanged+=(_,e)=>{set((int)e.NewTime.TotalMinutes);Edit();};Card(stack,key,time);return time;
    }
    StackPanel Themes(){
        var stack=Stack();var themes=cfg.Themes;
        var modes=new[]{ShelfThemes.Manual,ShelfThemes.WindowsApps,ShelfThemes.WindowsSystem,ShelfThemes.Schedule};
        var labels=new[]{T("themeManual"),T("themeWindowsApps"),T("themeWindowsSystem"),T("themeSchedule")};
        var all=new ShelfTheme[]{null}.Concat(themes.Items).ToArray();
        var names=all.Select(ThemeName).ToArray();
        string Id(int i)=>all[i]?.Id??ShelfThemes.Original;
        int Index(string id)=>Math.Max(0,Array.FindIndex(all,t=>t?.Id==id));
        var active=all[Index(editedTheme??themes.ManualId)];
        Button light=null,dark=null;TimePicker start=null,end=null;
        void Enable(){
            light.IsEnabled=dark.IsEnabled=themes.Mode!=ShelfThemes.Manual;
            start.IsEnabled=end.IsEnabled=themes.Mode==ShelfThemes.Schedule;
        }
        Choice(stack,"themeMode",labels,Array.IndexOf(modes,themes.Mode),i=>{themes.Mode=modes[i];Enable();},null,"\uE790");
        Choice(stack,"themeManualPicker",names,Index(themes.ManualId),i=>themes.ManualId=Id(i));
        light=Choice(stack,"themeLight",names,Index(themes.LightId),i=>themes.LightId=Id(i));
        dark=Choice(stack,"themeDark",names,Index(themes.DarkId),i=>themes.DarkId=Id(i));
        start=Clock(stack,"themeDarkStart",themes.DarkStartMinute,v=>themes.DarkStartMinute=v);
        end=Clock(stack,"themeLightStart",themes.LightStartMinute,v=>themes.LightStartMinute=v);
        Enable();Add(stack,Note(T("themeRuleNote")));
        Section(stack,"themeManage");
        Button edit=null;
        edit=Choice(stack,"themeEditor",names,Index(editedTheme??themes.ManualId),i=>{
            if(!ValidTheme()){((TextBlock)((Grid)edit.Content).Children[0]).Text=ThemeName(active);return;}
            editedTheme=Id(i);Replace(4);
        },track:false);
        async void Create(bool copy){
            string text=await AskName(null,copy?F("themeCopyName",ThemeName(active)):T("themeNewName"));
            if(text==null)return;
            editedTheme=themes.Add(text,copy?active?.Colors??cfg.Colors:null).Id;Edit();Replace(4);
        }
        var rename=Btn("themeRename",async ()=>{
            var name=await AskName(active,ThemeName(active));
            if(name==null)return;
            active.Name=name;editedTheme=active.Id;Edit();Replace(4);
        });
        var remove=Btn("themeDelete",async ()=>{
            if(!ValidTheme()||!await Confirm(F("themeDeleteConfirm",ThemeName(active))))return;
            themes.Remove(active);editedTheme=ShelfThemes.Original;Edit();Replace(4);
        });
        rename.IsEnabled=remove.IsEnabled=active!=null;
        Add(stack,Flow(new[]{Btn("themeNew",()=>Create(false)),Btn("themeCopy",()=>Create(true)),rename,remove},134));
        Palette(stack,active?.Colors??cfg.Colors,4,active!=null);
        return stack;
    }
}
