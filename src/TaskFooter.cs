using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    int page,pageCount=1;
    int ListBottom {get{return trayLayout.Docked?trayLayout.ListBottom:FooterBounds.Top;}}
    Rectangle FooterBounds {
        get {
            if(trayLayout.Docked) {
                var f=trayLayout.Footer;
                // Very narrow columns have a page row only when it is needed.
                if(pageCount<=1 && f.Height==S(32)*3){f.Y+=S(32);f.Height-=S(32);}
                return f;
            }
            int h=FooterLayout.Height(Height,headerHeight,rowHeight,S(32));
            return new Rectangle(Narrow?RailX:0,Height-h,Narrow?IconRailWidth():Width,h);
        }
    }
    string selectedScope,configuredScope,targetScreen;
    string[] connected=new string[0];
    TextBox searchBox;
    string Query {get{return searchBox==null?"":searchBox.Text;}}
    bool Searching {get{return !String.IsNullOrWhiteSpace(Query);}}
    bool SearchActive {get{return Searching||(searchBox!=null&&searchBox.Visible&&searchBox.Focused);}}
    DateTime lastDragPage;
    ShelfRow dragOrigin;
    void SelectTasks() {
        if(testMode)return;
        var screens=Screen.AllScreens.OrderByDescending(s=>s.Primary).ToArray();
        connected=screens.Select(s=>s.DeviceName).ToArray();
        var configured=Scope(settings,display,Screen.PrimaryScreen.DeviceName==display);
        if(configured!=configuredScope||(selectedScope!=null&&selectedScope!="all"&&selectedScope!="local"&&!connected.Contains(selectedScope))) {
            selectedScope=null;ResetList();configuredScope=configured;
        }
        targetScreen=TaskViews.Target(selectedScope,configured,display,connected);
        Model.Windows=TaskViews.Select(Host.allWindows,targetScreen,Query,Model.Pref);
    }
    void Refilter() {
        ResetList();ClearGroupHover();ClearStrip();SelectTasks();BuildRows();Invalidate();
    }
    FooterLayout LayoutFooter() {
        var area=FooterBounds;
        return FooterLayout.Build(area.Left,area.Width,area.Bottom,area.Height,S(32),
            Narrow,page,pageCount,display,targetScreen,connected,Searching,L.T("allShort"),L.T("hereShort"),L.T("taskShort"),trayLayout.Docked);
    }
    void PlaceSearch() {
        if(searchBox==null)return;
        var area=LayoutFooter().Search;
        if(area.IsEmpty) {searchBox.Visible=false;return;}
        searchBox.Font=small;
        searchBox.ForeColor=C(palette.Text,"#303844");searchBox.BackColor=BackColor;
        int h=searchBox.PreferredHeight;
        searchBox.SetBounds(area.Left,area.Top+(area.Height-h)/2,area.Width,h);
        if(Searching)searchBox.Visible=true;
    }
    void StartSearch() {
        if(testMode)return;
        ClearStrip();hoverExpanded=true;UpdatePlacement();
        if(searchBox==null) {
            searchBox=new TextBox{BorderStyle=BorderStyle.FixedSingle,Visible=false,AccessibleName=L.T("taskHint")};
            Controls.Add(searchBox);
            searchBox.TextChanged+=delegate{Refilter();};
            searchBox.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;EndSearch();}
                else if(e.KeyCode==Keys.Enter){
                    e.SuppressKeyPress=true;
                    var first=rows.FirstOrDefault(r=>!r.Header&&r.Bounds.Bottom>headerHeight&&r.Bounds.Top<ListBottom);
                    if(Searching&&first!=null&&IsCurrentWindow(first.Window))BringWindowForward(first.Window);
                }
            };
            searchBox.LostFocus+=delegate{if(!Searching){searchBox.Visible=false;Invalidate();}};
        }
        PlaceSearch();
        if(LayoutFooter().Search.IsEmpty)return;
        searchBox.Visible=true;
        Activate();searchBox.Focus();searchBox.SelectAll();
    }
    void EndSearch() {
        if(searchBox==null)return;
        searchBox.Text="";searchBox.Visible=false;Invalidate();
    }
    void SetPage(int index) {
        if(editor!=null)FinishRename(true);
        var next=Math.Max(0,Math.Min(index,pageCount-1));
        if(page==next)return;
        page=next;ClearGroupHover();ClearStrip();BuildRows();Invalidate();
    }
    void ShowPages(Point at) {
        var m=MakeMenu();
        for(int i=0;i<pageCount;i++) {
            int n=i;
            m.Items.Add(new ToolStripMenuItem((i+1).ToString(),null,delegate{SetPage(n);}){Checked=n==page});
        }
        ShowShelfMenu(m,at);
    }
    void ShowScopes(Point at) {
        var m=MakeMenu();
        foreach(var id in new[]{"local","all"}.Concat(connected.Where(s=>s!=display))) {
            string key=id;
            m.Items.Add(new ToolStripMenuItem(id=="all"?L.T("displayAll"):id=="local"?L.T("displayLocal"):
                TaskViews.ScreenTag(id,connected)+"  "+id.Replace(@"\\.\",""),null,
                delegate{selectedScope=key;Refilter();}){Checked=(key=="local"?display:key)==targetScreen});
        }
        ShowShelfMenu(m,at);
    }
    void FooterClick(MouseEventArgs e) {
        var f=LayoutFooter();
        var b=f.Buttons.FirstOrDefault(v=>v.Bounds.Contains(e.Location));
        if(b!=null&&!b.Disabled) {
            var a=b.Action;
            if(a=="screens"||(e.Button==MouseButtons.Right&&(a=="scope"||a.StartsWith("device:"))))ShowScopes(PointToScreen(e.Location));
            else if(a=="query")StartSearch();
            else if(a=="scope"||a.StartsWith("device:")){
                selectedScope=a=="scope"?(targetScreen==display?"all":"local"):a.Substring(7);
                Refilter();
            } else if(a=="pages"||e.Button==MouseButtons.Right)ShowPages(PointToScreen(e.Location));
            else if(a=="prev"||a=="next")SetPage(page+(a=="prev"?-1:1));
            else if(a.StartsWith("page:"))SetPage(Int32.Parse(a.Substring(5)));
        } else if(f.Clear.Contains(e.Location)&&SearchActive)EndSearch();
        else if(f.Clear.Contains(e.Location)||f.Search.Contains(e.Location))StartSearch();
    }
    string FooterHint(Point p) {
        var b=LayoutFooter().Buttons.FirstOrDefault(v=>v.Bounds.Contains(p));
        if(b==null||b.Action=="query"||b.Disabled&&Searching)return L.T("taskHint");
        if(b.Action.StartsWith("device:"))return b.Text+" · "+b.Action.Substring(7);
        if(b.Action=="screens"||b.Action=="scope")return L.T("scopeHint");
        return L.F("pageHint",page+1,pageCount);
    }
    void SearchGlyph(Graphics g,Rectangle area,Color ink) {
        int d=Math.Max(4,Math.Min(S(11),area.Width-S(6)));
        int x=area.Left+(area.Width-d-S(3))/2,y=area.Top+(area.Height-d-S(3))/2;
        using(var pen=new Pen(ink,Math.Max(1,scale*1.5f))) {
            g.DrawEllipse(pen,x,y,d,d);
            g.DrawLine(pen,x+d*.85f,y+d*.85f,x+d+S(3),y+d+S(3));
        }
    }
    void DrawFooter(Graphics g) {
        var f=LayoutFooter();
        var area=FooterBounds;
        if(area.Height<=0)return;
        var text=C(palette.Text,"#303844");
        var accent=C(palette.Accent,"#56759A");
        using(var fill=new SolidBrush(C(palette.Header,"#E9ECF0")))g.FillRectangle(fill,area);
        var align=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
        using(var highlight=new SolidBrush(accent)) {
            foreach(var b in f.Buttons) {
                var rect=b.Bounds;
                if(b.Selected)g.FillRectangle(highlight,Rectangle.Inflate(rect,-S(2),-S(3)));
                var ink=b.Selected?(accent.GetBrightness()>.58?Color.Black:Color.White):b.Disabled?C(palette.Close,"#66717E"):text;
                if(b.Action=="query")SearchGlyph(g,rect,ink);
                else TextRenderer.DrawText(g,b.Text,small,rect,ink,align);
            }
        }
        if(!f.Search.IsEmpty) {
            using(var fill=new SolidBrush(BackColor))g.FillRectangle(fill,f.Search);
            if(searchBox==null||!searchBox.Visible)
                TextAt(g,L.T("taskHint"),small,Rectangle.Inflate(f.Search,-S(5),0),text);
            if(SearchActive)TextRenderer.DrawText(g,"×",regular,f.Clear,text,align);
            else SearchGlyph(g,f.Clear,text);
        }
    }
}
}
