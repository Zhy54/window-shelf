using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    // Keep visited controls attached. Detaching a large page reloads each template on return.
    readonly ContentControl[] hosts=new ContentControl[PageLayout.Pages.Length];
    ContentControl Area=>selected<0?null:hosts[selected];
    readonly double[] offsets=new double[PageLayout.Pages.Length];
    readonly Dictionary<Control,(int page,string error)> invalid=new();
    bool building,dirty,busy,exiting,asked,dialog,disconnected,conflict;
    string pendingAction;
    int selected=-1;
    string T(string key)=>state.Labels.TryGetValue(key,out var label)?label:key;
    string F(string key,params object[] args){try{return string.Format(T(key),args);}catch{return T(key);}}
    static Visibility ShowIf(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    public Shell(){
        InitializeComponent();
        var icon=System.IO.Path.Combine(AppContext.BaseDirectory,"WindowShelf.ico");
        if(System.IO.File.Exists(icon))AppWindow.SetIcon(icon);
        VersionLabel.Text=typeof(Shell).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            .InformationalVersion.Replace("-beta."," Beta ");
        CompactBrand.Text="Window Shelf   "+VersionLabel.Text;
        Nav.SelectionChanged+=(_,e)=>{
            if(!building && e.SelectedItem is NavigationViewItem item)Navigate((int)item.Tag);
        };
        Nav.RegisterPropertyChangedCallback(NavigationView.IsPaneOpenProperty,(_,_)=>ShowBrand(Nav.IsPaneOpen));
        Nav.Loaded+=(_,_)=>ShowBrand(Nav.IsPaneOpen);
        Nav.DisplayModeChanged+=(_,_)=>ShowBrand(Nav.IsPaneOpen);
        CanvasArea.SizeChanged+=(_,e)=>{
            var inset=PageLayout.Inset(e.NewSize.Width);
            Body.Margin=new Thickness(inset,16,inset,32);
            bool compact=e.NewSize.Width<600;
            BottomRow.ColumnDefinitions[0].Width=compact?new GridLength(0):new GridLength(1.6,GridUnitType.Star);
            Grid.SetColumn(Status,compact?1:0);Grid.SetColumnSpan(Status,compact?2:1);
            Grid.SetRow(Apply,compact?1:0);Grid.SetRow(Reload,compact?1:0);
            UpdateStatus();
        };
        Apply.Click+=(_,_)=>{
            if(busy||dialog||disconnected)return;
            if(editor!=null){Select(1);Message(T("groupBusy"));return;}
            if(invalid.Count>0){
                var issue=invalid.First();Select(issue.Value.page);
                Reveal(issue.Key,issue.Value.page);
                Message(issue.Value.error);return;
            }
            if(conflict){Message(T("settingsConflict"));return;}
            if(dirty)Send(new Request{Action="apply",Data=cfg,Revision=state.Revision});
        };
        Reload.Click+=async (_,_)=>{
            if(!busy&&!disconnected&&(!(dirty||editor!=null)||await ConfirmDiscard("resetChoices")))
                Send(new Request{Action="reload"});
        };
        AppWindow.Closing+=async (_,e)=>{
            if(exiting||(!dirty&&editor==null&&!busy&&!dialog))return;
            e.Cancel=true;
            if(asked||busy||dialog)return;
            asked=true;
            if(await ConfirmDiscard("discard"))Terminate();
            asked=false;
        };
    }
    void ShowBrand(bool open){
        CompactBrand.Margin=Nav.DisplayMode==NavigationViewDisplayMode.Minimal
            ?new Thickness(56,14,16,8):new Thickness(16,8,16,0);
        Brand.Visibility=ShowIf(open);
        CompactBrand.Visibility=ShowIf(!open);
    }
    void UpdateStatus(){
        Status.Visibility=ShowIf(!string.IsNullOrEmpty(Status.Text));
        Status.Margin=new Thickness(0,0,0,Grid.GetRow(Apply)==1?6:0);
        Apply.IsEnabled=dirty&&!busy&&!disconnected;
        Reload.IsEnabled=!busy&&!disconnected;
        Foot.Visibility=ShowIf(selected!=1);
    }
    internal void Disconnected(){
        if(state==null||(!dirty&&editor==null)){Terminate();return;}
        // No acknowledgement. Keep the draft available for review and explicit export.
        disconnected=true;busy=false;
        Nav.IsEnabled=true;
        UpdateStatus();Message(T("editLost"));
    }
    internal void Terminate(){exiting=true;Close();}
    internal void Failure(Exception ex){Message(ex.Message);}
    void Message(string error) {
        if(string.IsNullOrEmpty(error)&&state!=null){
            if(disconnected)error=T("editLost");
            else if(conflict)error=T("settingsConflict");
        }
        ErrorBar.Severity=InfoBarSeverity.Error;
        ErrorBar.Message=error;
        ErrorBar.IsOpen=!string.IsNullOrEmpty(error);
    }
    void Send(Request request){
        if(busy)return;
        if(disconnected){Message(T("editLost"));return;}
        try {
            pendingAction=request.Action;
            request.Groups=groups.Groups;
            busy=true;
            Apply.IsEnabled=Reload.IsEnabled=Nav.IsEnabled=false;
            channel.Send(request);
        }catch{Disconnected();}
    }
    void ResetPages(){
        building=true;
        try{
            PageHost.Children.Clear();
            Array.Clear(hosts);
            Array.Clear(pages);
            invalid.Clear();modeSync.Clear();syncGroup=null;editor=null;editedTheme=null;palettes.Clear();
            string[] glyphs={"\uE8A9","\uE8F1","\uE80F","\uE771","\uE790","\uE943","\uE946"};
            Nav.MenuItems.Clear();
            for(int i=0;i<PageLayout.Pages.Length;i++){
                string title=T(PageLayout.Pages[i]);
                var link=new NavigationViewItem{Content=title,Height=44,Icon=new FontIcon{Glyph=glyphs[i]},Tag=i};
                NameOf(link,title);items[i]=link;Nav.MenuItems.Add(link);
            }
            Title=T("settingsTitle");
            Apply.Content=Txt(T("applyNow"),14);Reload.Content=Txt(T("revert"),14);
            ToolTipService.SetToolTip(Apply,T("applyNote"));
            ToolTipService.SetToolTip(Reload,T("reloadNote"));
            Status.Text="";dirty=false;UpdateStatus();Message("");
        }finally{building=false;}
    }
    void Select(int n) {
        if(!ReferenceEquals(Nav.SelectedItem,items[n]))Nav.SelectedItem=items[n];
        if(selected!=n||Area==null)Navigate(n);
    }
    void Navigate(int n){
        if(n<0||n>=pages.Length)return;
        if(selected==n&&Area!=null)return;
        if(Area!=null){
            offsets[selected]=Scroller.VerticalOffset;
            Area.Visibility=Visibility.Collapsed;
        }
        if(selected!=n&&ErrorBar.Severity!=InfoBarSeverity.Error)Message("");
        selected=n;
        Heading.Text=T(PageLayout.Pages[n]);
        UpdateStatus();
        bool before=building;building=true;
        try {
            pages[n]??=n switch {0=>Sidebar(),1=>GroupsPage(),2=>Desktop(),3=>Appearance(),4=>Themes(),5=>FilesPage(),_=>About()};
            if(Area==null){
                hosts[n]=new ContentControl{Content=pages[n],HorizontalContentAlignment=HorizontalAlignment.Stretch};
                PageHost.Children.Add(Area);
            }else Area.Visibility=Visibility.Visible;
            if(n==1&&editor!=null)Heading.Text=T(editor.Key==""?"newGroup":"editGroup");
        }finally{building=before;}
        if(Math.Abs(Scroller.VerticalOffset-offsets[n])>.1)
            DispatcherQueue.TryEnqueue(()=>{
                if(n!=selected)return;
                // A shorter page's old extent would clamp the restored offset.
                Scroller.UpdateLayout();
                Scroller.ChangeView(null,offsets[n],null,true);
            });
    }
    void Replace(int n,bool top=false) {
        if(selected==n&&!top)offsets[n]=Scroller.VerticalOffset;
        if(hosts[n]!=null){PageHost.Children.Remove(hosts[n]);hosts[n]=null;}
        if(top)offsets[n]=0;
        pages[n]=null;if(selected==n)Navigate(n);
    }
    void Edit(){
        if(building||busy)return;
        bool wasDirty=dirty;
        dirty=invalid.Count!=0||ConfigJson.Snapshot(cfg)!=savedDraft;
        if(!wasDirty&&!dirty)return;
        Status.Text=dirty?T("pending"):"";UpdateStatus();Message("");
    }
    void Validate(Control entry,int page,string error) {
        if(string.IsNullOrEmpty(error))invalid.Remove(entry);else invalid[entry]=(page,error);
    }
    void Reveal(Control entry,int page) {
        if(entry is TextBox&&palettes.TryGetValue(page,out var panel))panel.IsExpanded=true;
        DispatcherQueue.TryEnqueue(()=>{entry.Focus(FocusState.Programmatic);entry.StartBringIntoView();});
    }
    Task<bool> ConfirmDiscard(string title)=>Confirm(T(editor==null?"discardNote":"discardGroupNote"),"discardChanges","keepEditing",T(title));
    async Task<bool> Confirm(string question,string accept="themeOK",string cancel="localCancel",string title=null) {
        if(dialog||Root.XamlRoot==null)return false;
        dialog=true;
        try {
            var d=new ContentDialog{XamlRoot=Root.XamlRoot,Content=Txt(question),PrimaryButtonText=T(accept),
                CloseButtonText=T(cancel),DefaultButton=ContentDialogButton.Close};
            if(title!=null)d.Title=title;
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
        if(packet.Kind=="conflict"){conflict=true;Message(T("settingsConflict"));return;}
        if(packet.Kind is not ("show" or "delete" or "groups" or "changed")||lastList&&packet.Kind=="groups"){
            busy=false;lastList=false;
            Nav.IsEnabled=true;
            UpdateStatus();
        }
        if(packet.Kind=="error"){
            if(packet.Error==T("wrongDeck")&&pendingAction=="apply")Select(2);
            if(pendingAction=="never"&&editor==null)Replace(1);
            Message(packet.Error);return;
        }
        if(packet.Custom!=null)groups=packet;
        switch(packet.Kind){
        case "init":case "applied":
            int page=Math.Max(0,selected);
            var first=state==null;
            if(!first)offsets[page]=Scroller.VerticalOffset;
            state=packet;pref.Pinned=packet.Pinned;conflict=false;SetBaseline(cfg);
            ResetPages();Select(page);
            if(first){
                var space=DisplayArea.GetFromWindowId(AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;
                double scale=this.GetDpiForWindow()/96d;
                MinWidth=Math.Min(500,Math.Floor(space.Width/scale));
                MinHeight=Math.Min(400,Math.Floor(space.Height/scale));
                int width=PageLayout.InitialExtent(space.Width,scale,1056,500,32);
                int height=PageLayout.InitialExtent(space.Height,scale,770,400,36);
                AppWindow.MoveAndResize(new RectInt32(space.X+(space.Width-width)/2,space.Y+(space.Height-height)/2,width,height));
                Activate();ShowBrand(Nav.IsPaneOpen);
            }
            if(!first){Status.Text=T(packet.Kind=="applied"?"changeSaved":"reloaded");UpdateStatus();}
            break;
        case "changed":
            if(packet.Revision!=state.Revision+1){conflict=true;Message(T("settingsConflict"));break;}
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
            bool editing=editor!=null;editor=null;Message("");Replace(1,editing);
            if(!conflict){
                ErrorBar.Severity=InfoBarSeverity.Success;
                ErrorBar.Message=T("groupSavedNote")+(dirty?" · "+T("pending"):"");ErrorBar.IsOpen=true;
            }
            break;
        case "avatar": if(editor!=null){editor.Avatar=packet.Value;DrawAvatar();}break;
        }
    }
    bool lastList;
}
