using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Media;
using WinUIEx;
using Windows.Graphics;
using Windows.Storage.Pickers;

namespace WindowShelf;
public sealed partial class Shell : WindowEx {
    Client channel;
    Packet state,groups;
    AppSettings cfg=>state.Data;
    Preferences pref=new();
    readonly NavigationViewItem[] items=new NavigationViewItem[PageLayout.Pages.Length];
    readonly FrameworkElement[] pages=new FrameworkElement[PageLayout.Pages.Length];
    readonly double[] offsets=new double[PageLayout.Pages.Length];
    readonly Dictionary<Control,(int page,string error)> invalid=new();
    bool building,dirty,busy,exiting,asked,dialog;
    int selected=-1;
    string T(string key)=>state.Labels.TryGetValue(key,out var label)?label:key;
    string F(string key,params object[] args){try{return string.Format(T(key),args);}catch{return T(key);}}
    static Visibility ShowIf(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    public Shell(){
        InitializeComponent();
        Nav.SelectionChanged+=(_,e)=>{
            if(!building && e.SelectedItem is NavigationViewItem item)Navigate((int)item.Tag);
        };
        Nav.PaneOpening+=(_,_)=>Brand.Visibility=Visibility.Visible;
        Nav.PaneClosed+=(_,_)=>Brand.Visibility=Visibility.Collapsed;
        Nav.DisplayModeChanged+=(_,_)=>Brand.Visibility=ShowIf(Nav.IsPaneOpen);
        CanvasArea.SizeChanged+=(_,e)=>{
            var inset=PageLayout.Inset(e.NewSize.Width);
            Body.Margin=new Thickness(inset,16,inset,32);
            Status.Visibility=ShowIf(e.NewSize.Width>=600);
            BottomRow.ColumnDefinitions[0].Width=e.NewSize.Width<600?new GridLength(0):new GridLength(1.6,GridUnitType.Star);
        };
        Apply.Click+=(_,_)=>{
            if(busy)return;
            if(editor!=null){Select(1);Message(T("groupBusy"));return;}
            if(invalid.Count>0){
                var issue=invalid.First();Select(issue.Value.page);
                Reveal(issue.Key,issue.Value.page);
                Message(issue.Value.error);return;
            }
            Send(new Request{Action="apply",Data=cfg,Revision=state.Revision});
        };
        Reload.Click+=async (_,_)=>{
            if(!busy&&(!(dirty||editor!=null)||await Confirm(T("discard"))))Send(new Request{Action="reload"});
        };
        AppWindow.Closing+=async (_,e)=>{
            if(exiting||(!dirty&&editor==null&&!busy))return;
            e.Cancel=true;
            if(asked||busy||dialog)return;
            asked=true;
            if(await Confirm(T("discard")))Terminate();
            asked=false;
        };
    }
    internal void Terminate(){exiting=true;Close();}
    internal void Failure(Exception ex){Message(ex.Message);}
    void Message(string error) {
        ErrorBar.Severity=InfoBarSeverity.Error;
        ErrorBar.Message=error;
        ErrorBar.IsOpen=!string.IsNullOrEmpty(error);
    }
    void Send(Request request){
        if(busy)return;
        try {
            request.Groups=groups.Groups;
            busy=true;
            Apply.IsEnabled=Reload.IsEnabled=Area.IsEnabled=Nav.IsEnabled=false;
            channel.Send(request);
        }catch{Terminate();}
    }
    void ResetPages(){
        building=true;
        try{
            Area.Content=null;
            Array.Clear(pages);
            invalid.Clear();modeSync.Clear();syncGroup=null;editor=null;editedTheme=null;palettes.Clear();
            string[] glyphs={"\uE8A9","\uE8F1","\uE80F","\uE771","\uE790","\uE943","\uE946"};
            Nav.MenuItems.Clear();
            for(int i=0;i<PageLayout.Pages.Length;i++){
                string title=T(PageLayout.Pages[i]);
                var link=new NavigationViewItem{Content=title,Height=44,Icon=new FontIcon{Glyph=glyphs[i]},Tag=i};
                NameOf(link,title);items[i]=link;Nav.MenuItems.Add(link);
            }
            Title=T("settingsTitle")+" · 1.1.3";
            Apply.Content=Txt(T("applyNow"));Reload.Content=Txt(T("revert"));
            ToolTipService.SetToolTip(Apply,T("applyNote"));
            Status.Text="";dirty=false;Message("");
        }finally{building=false;}
    }
    void Select(int n) {
        if(!ReferenceEquals(Nav.SelectedItem,items[n]))Nav.SelectedItem=items[n];
        if(selected!=n||Area.Content==null)Navigate(n);
    }
    void Navigate(int n){
        if(n<0||n>=pages.Length)return;
        if(selected==n&&Area.Content!=null&&ReferenceEquals(Area.Content,pages[n]))return;
        if(selected>=0&&Area.Content!=null)offsets[selected]=Scroller.VerticalOffset;
        selected=n;
        Heading.Text=T(PageLayout.Pages[n]);
        Foot.Visibility=ShowIf(n!=1&&n!=6);
        bool before=building;building=true;
        try {
            pages[n]??=n switch {0=>Sidebar(),1=>GroupsPage(),2=>Desktop(),3=>Appearance(),4=>Themes(),5=>FilesPage(),_=>About()};
            Area.Content=pages[n];
            if(n==1&&editor!=null)Heading.Text=T(editor.Key==""?"newGroup":"editGroup");
        }finally{building=before;}
        DispatcherQueue.TryEnqueue(()=>{if(n==selected)Scroller.ChangeView(null,offsets[n],null,true);});
    }
    void Replace(int n,bool top=false) {
        if(selected==n){if(!top)offsets[n]=Scroller.VerticalOffset;Area.Content=null;}
        if(top)offsets[n]=0;
        pages[n]=null;if(selected==n)Navigate(n);
    }
    void Edit(){
        if(building||busy)return;
        dirty=true;Status.Text=T("pending");Message("");
    }
    void Validate(Control entry,int page,string error) {
        if(string.IsNullOrEmpty(error))invalid.Remove(entry);else invalid[entry]=(page,error);
    }
    void Reveal(Control entry,int page) {
        if(entry is TextBox&&palettes.TryGetValue(page,out var panel))panel.IsExpanded=true;
        DispatcherQueue.TryEnqueue(()=>{entry.Focus(FocusState.Programmatic);entry.StartBringIntoView();});
    }
    async Task<bool> Confirm(string question) {
        if(dialog||Root.XamlRoot==null)return false;
        dialog=true;
        try {
            var d=new ContentDialog{XamlRoot=Root.XamlRoot,Content=Txt(question),PrimaryButtonText=T("themeOK"),
                CloseButtonText=T("localCancel"),DefaultButton=ContentDialogButton.Close};
            return (await d.ShowAsync())==ContentDialogResult.Primary;
        }finally{dialog=false;}
    }
    async Task<string> Pick(params string[] ext) {
        var picker=new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
        foreach(string e in ext)picker.FileTypeFilter.Add(e);
        return (await picker.PickSingleFileAsync())?.Path;
    }
    internal void Update(Client owner,Packet packet) {
        channel=owner;
        if(packet.Kind is not ("show" or "delete" or "groups" or "changed")||lastList&&packet.Kind=="groups"){
            busy=false;lastList=false;
            Apply.IsEnabled=Reload.IsEnabled=Area.IsEnabled=Nav.IsEnabled=true;
        }
        if(packet.Kind=="error"){Message(packet.Error);return;}
        if(packet.Custom!=null)groups=packet;
        switch(packet.Kind){
        case "init":case "applied":
            int page=Math.Max(0,selected);
            var first=state==null;
            if(!first)offsets[page]=Scroller.VerticalOffset;
            state=packet;pref.Pinned=packet.Pinned;baseline=Clone(cfg);
            ResetPages();Select(page);
            if(first){
                var space=DisplayArea.GetFromWindowId(AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;
                double scale=this.GetDpiForWindow()/96d;
                this.CenterOnScreen(Math.Min(1056,space.Width/scale-32),Math.Min(770,space.Height/scale-36));
                Activate();Brand.Visibility=ShowIf(Nav.IsPaneOpen);
            }
            if(packet.Kind=="applied"){
                Status.Text=T("changeSaved");
                if(Status.Visibility==Visibility.Collapsed){
                    ErrorBar.Severity=InfoBarSeverity.Success;
                    ErrorBar.Message=Status.Text;ErrorBar.IsOpen=true;
                }
            }
            break;
        case "changed":
            if(packet.Revision!=state.Revision+1){Message(T("settingsConflict"));break;}
            SyncSide(packet);break;
        case "show":case "delete":
            if(AppWindow.Presenter is OverlappedPresenter p && p.State==OverlappedPresenterState.Minimized)this.Restore();
            Activate();BringToFront();
            if(editor==null)Replace(1);
            if(packet.Key!=null)OpenGroup(packet.Key,packet.Assign,packet.Kind=="delete");
            break;
        case "groups":
            if(editor==null)Replace(1);
            else if(lastGroupVersion!=groups.Groups)Message(T("editConflict"));
            break;
        case "groupSaved":
            bool editing=editor!=null;editor=null;Message("");Replace(1,editing);break;
        case "avatar": if(editor!=null){editor.Avatar=packet.Value;DrawAvatar();}break;
        }
    }
    bool lastList;
}
