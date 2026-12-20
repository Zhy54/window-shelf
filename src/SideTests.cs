using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
static class SideTests {
    public static void Run(string path,List<string> results) {
        string folder=Path.Combine(path,"side-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        L.Select("zh-CN",folder);
        using(var f=new ShelfForm(folder,true))f.VerifySide(path,results);
        using(var f=new ShelfForm(folder,true))f.VerifyTray(path,folder,results);
        using(var f=new ShelfForm(Path.Combine(folder,"mixed"),true))f.VerifyMixedGroups(path,results);
        ShelfSettingsForm.VerifyOptions(folder,results);
    }
    public static void VerifyDisplays(string path,List<string> results) {
        string folder=Path.Combine(path,"displays-"+Guid.NewGuid().ToString("N"));
        using(var f=new ShelfForm(folder,true))f.VerifyDisplays(results);
        using(var options=new ShelfSettingsForm(folder,delegate{}))options.VerifyPage(path,results);
    }
}
internal sealed partial class ShelfSettingsForm {
    internal void VerifyPage(string path,List<string> results) {
        Show();
        foreach(string language in new[]{"zh-CN","en"}) {
            L.Select(language,dataDirectory);
            BuildTabs();
            tabs.SelectedIndex=3;
            Application.DoEvents();
            var side=(TableLayoutPanel)tabs.SelectedTab.Controls[0];
            var viewport=(Panel)side.GetControlFromPosition(0,0);
            var stack=(FlowLayoutPanel)viewport.Controls[0];
            var displays=(TableLayoutPanel)stack.Controls[4];
            ShelfThemeTests.Check(displays.RowCount==Screen.AllScreens.Length&&
                displays.Controls.OfType<ComboBox>().Count(c=>c.SelectedIndex==1)==1,"one setting per connected screen, only primary enabled "+language,results);
            using(var bmp=new Bitmap(Width,Height)) {
                DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
                bmp.Save(Path.Combine(path,"options-"+language+".png"));
            }
            var footer=side.GetControlFromPosition(0,1);
            var original=Size;
            if(displays.RowCount<=2)ShelfThemeTests.Check(!viewport.VerticalScroll.Visible,
                "default sidebar fits two displays without scrolling "+language,results);
            foreach(var dimensions in new[]{original,MinimumSize}) {
                Size=dimensions;
                Application.DoEvents();
                foreach(var table in stack.Controls.OfType<TableLayoutPanel>()) {
                    foreach(Control c in table.Controls) {
                        if(!table.ClientRectangle.Contains(c.Bounds)||!stack.ClientRectangle.Contains(table.Bounds))
                            throw new Exception("Clipped "+language+" "+c.AccessibleName+" "+c.Bounds+" in "+table.ClientRectangle+" stack "+stack.ClientRectangle);
                        if(c is Label && c.Height<c.GetPreferredSize(new Size(c.Width,0)).Height)
                            throw new Exception("Label clipped "+c.Text);
                    }
                }
                viewport.AutoScrollPosition=new Point(0,viewport.DisplayRectangle.Height);
                Application.DoEvents();
                var last=displays.GetControlFromPosition(1,displays.RowCount-1);
                var box=new Rectangle(viewport.PointToClient(last.PointToScreen(Point.Empty)),last.Size);
                var end=stack.Controls[stack.Controls.Count-1];
                var tail=new Rectangle(viewport.PointToClient(end.PointToScreen(Point.Empty)),end.Size);
                ShelfThemeTests.Check(viewport.ClientRectangle.Contains(box)&&viewport.ClientRectangle.Contains(tail)&&
                    viewport.Bottom<=footer.Top&&!viewport.HorizontalScroll.Visible,"sidebar last display, notes and footer fit "+language+" "+dimensions,results);
                viewport.AutoScrollPosition=Point.Empty;
                Application.DoEvents();
            }
            Size=original;
            Application.DoEvents();
            var button=(Button)footer.Controls[0];
            button.PerformClick();
            Application.DoEvents();
            ShelfThemeTests.Check(footer.Controls[1].Text.Length>0&&button.Visible&&footer.Top>=viewport.Bottom,
                "visible Apply button returns without popup "+language,results);
        }
        Close();
    }
    internal static void VerifyOptions(string folder,List<string> results) {
        int reloads=0;
        using(var f=new ShelfSettingsForm(folder,()=>{reloads++;})) {
            var input=(TextBox)f.tabs.TabPages[0].Controls.Find("hexHeader",true).Single();
            input.Text="#112233";
            input.Text+="4";
            f.SaveAppearance();
            ShelfThemeTests.Check(reloads==0&&input.Text=="#1122334"&&f.ReadJson()==null,"invalid typed hex retained and rejected",results);
            input.Text="ZZZZZZ";
            f.SaveAppearance();
            ShelfThemeTests.Check(reloads==0&&input.Text=="ZZZZZZ","invalid paste rejected",results);
            input.Text="#234567";
            f.tabs.SelectedIndex=3;
            var side=(TableLayoutPanel)f.tabs.TabPages[3].Controls[0];
            var viewport=(Panel)side.GetControlFromPosition(0,0);
            var grid=(TableLayoutPanel)viewport.Controls[0].Controls[0];
            ((CheckBox)grid.GetControlFromPosition(1,0)).Checked=true;
            ((ComboBox)grid.GetControlFromPosition(1,1)).SelectedIndex=1;
            ((ComboBox)grid.GetControlFromPosition(1,2)).SelectedIndex=(int)GroupDisplay.Expanded;
            ((ComboBox)((TableLayoutPanel)viewport.Controls[0].Controls[2]).GetControlFromPosition(1,3)).SelectedIndex=2;
            var count=(CheckBox)grid.GetControlFromPosition(1,4);
            var indicator=(ComboBox)grid.GetControlFromPosition(1,5);
            ShelfThemeTests.Check(count.Checked&&indicator.SelectedIndex==0,"numbers on, optional accent off by default",results);
            count.Checked=false;
            indicator.SelectedIndex=3;
            f.settings.Displays["test"]="local";
            f.CreateControl();
            var apply=(Button)side.GetControlFromPosition(0,1).Controls[0];
            typeof(Button).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .Invoke(apply,new object[]{EventArgs.Empty});
            var loaded=AppSettings.Load(folder,false);
            ShelfThemeTests.Check(!loaded.ShowGroupCount&&loaded.GroupIndicator==3&&loaded.TrayContent==2,"count, cue and tray settings persist independently",results);
            ShelfThemeTests.Check(reloads==1&&loaded.Colors.Header=="#234567"&&loaded.Reading&&loaded.Neighbours==2&&loaded.AllMembers&&
                loaded.Displays["test"]=="local"&&loaded.FontSize==16&&
                f.tabs.SelectedTab.Controls.Find("saveStatus",true).Single().Text.Length>0,"Apply returns with inline feedback and preserves font",results);
            var editor=(ComboBox)f.tabs.TabPages[2].Controls.Find("themeEditor",true).Single();
            editor.SelectedIndex=1;
            var field=(TextBox)f.tabs.TabPages[2].Controls.Find("hexGroupLine",true).Single();
            field.Text="#12";
            editor.SelectedIndex=2;
            f.SaveAppearance();
            ShelfThemeTests.Check(field.Text=="#12"&&editor.SelectedIndex==1&&reloads==1,"theme switch does not discard invalid input",results);
            field.Text="#123abc";
            ((TextBox)f.tabs.TabPages[2].Controls.Find("hexGroupCue",true).Single()).Text="#FA467A";
            f.SaveAppearance();
            ShelfThemeTests.Check(AppSettings.Load(folder,false).Themes.Items[0].Colors.GroupCue=="#FA467A","theme indicator color persists",results);
            ShelfThemeTests.Check(reloads==2&&AppSettings.Load(folder,false).Themes.Items[0].Colors.GroupLine=="#123ABC","per-theme group color round trip",results);
            f.groupModeOption.SelectedIndex=(int)GroupDisplay.Custom;
            f.SaveAppearance();
            var mixed=AppSettings.Load(folder,false);
            ShelfThemeTests.Check(mixed.CustomGroups&&!mixed.AllMembers&&mixed.GroupMode==GroupDisplay.Custom,
                "custom group mode round trips through sidebar settings",results);
        }
    }
}
partial class ShelfForm {
    internal void VerifyMixedGroups(string path,List<string> results) {
        Width=275;Height=505;settings.CenterList=false;
        Model.Pref.GroupOrder=new List<string>{"files","chat","browser","notes"};
        using(var icon=SystemIcons.Application.ToBitmap()){
            Action<string,string,int> add=(group,name,count)=>{
                for(int i=1;i<=count;i++)Model.Windows.Add(new WindowItem{
                    Id=group+i,Group=group,App=name,Title=name+" "+i,Icon=icon,Handle=new IntPtr(Model.Windows.Count+1)});
            };
            add("files","文件资源管理器",5);add("chat","QQ",2);
            add("browser","浏览器",2);add("notes","笔记",1);
            string[] titles={"文档","下载","桌面","项目","图片","消息","群文件","标签页 1","标签页 2","笔记"};
            for(int i=0;i<titles.Length;i++)Model.Windows[i].Title=titles[i];
            Func<string,ShelfRow> header=g=>rows.Single(r=>r.Header&&r.Group==g);
            Func<string,Point> at=g=>new Point(RailX+40,header(g).Bounds.Top+rowHeight/2);
            Action<Point> move=p=>OnMouseMove(new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0));
            Action<Point> click=p=>{
                move(p);
                var e=new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0);
                OnMouseDown(e);OnMouseUp(e);
            };
            ChangeGroupMode(GroupDisplay.Expanded);
            click(at("files"));
            Assert(settings.GroupMode==GroupDisplay.Custom&&!header("files").Inline&&header("chat").Inline&&
                header("browser").Inline&&OpenRows==8,"click from all open folds just Explorer and retains both other groups",results);
            var file=at("files");move(file);
            Assert(detailGroup==null,"a click does not immediately reopen the folded preview",results);
            move(at("chat"));move(file);
            Assert(rows.Count(r=>DetailRow(r)&&RowVisible(r))==5&&OpenRows==8&&
                Hit(new Point(150,file.Y))==rows.IndexOf(header("files")),"five hovering children preserve header and main row positions",results);
            var child=rows.First(DetailRow);
            move(new Point(135,child.Bounds.Top+10));
            Assert(WindowAt(new Point(135,child.Bounds.Top+10))==child.Window&&CloseRect(child).Width>0,
                "hover panel wins hit testing over permanently visible rows",results);
            move(new Point(40,header("chat").Bounds.Bottom+8));
            Assert(detailGroup==null&&rows.All(r=>!DetailRow(r)),"moving to an inline child icon dismisses the other group's preview",results);
            click(at("browser"));
            Assert(!header("files").Inline&&header("chat").Inline&&!header("browser").Inline&&OpenRows==6,
                "second fold keeps QQ permanently expanded",results);
            Snapshot(path,"mixed");
            move(file);Snapshot(path,"mixed-hover");
            OnMouseLeave(EventArgs.Empty);
            Assert(detailGroup==null&&header("chat").Inline&&OpenRows==6,"leaving preview does not change custom selection",results);
            click(new Point(138,file.Y));
            Assert(header("files").Inline&&header("chat").Inline&&!header("browser").Inline,
                "clicking the folded group label while previewing makes the group persistent",results);
            using(var menu=MakeRowMenu(header("files"))){
                menu.Items.Cast<ToolStripItem>().Single(i=>i.Text==L.T("collapse")).PerformClick();
            }
            Assert(!header("files").Inline&&header("chat").Inline,"group context menu toggles only that group",results);
            ChangeGroupMode(GroupDisplay.Folded);
            Assert(OpenRows==4&&rows.All(r=>!r.Child),"folded preset hides every inline member",results);
            ChangeGroupMode(GroupDisplay.Expanded);
            ChangeGroupMode(GroupDisplay.Custom);
            Assert(OpenRows==6&&header("chat").Inline&&!header("files").Inline,"return to Custom restores the saved choice across both presets",results);
            ChangeGroupMode(GroupDisplay.Folded);
            click(at("chat"));
            Assert(settings.GroupMode==GroupDisplay.Custom&&header("chat").Inline&&!header("files").Inline&&
                !header("browser").Inline,"starting folded and clicking QQ leaves all other apps folded",results);
            var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
            var folder=Path.GetDirectoryName(statePath);
            File.WriteAllText(statePath,serializer.Serialize(Model.Pref));
            File.WriteAllText(Path.Combine(folder,"settings.json"),serializer.Serialize(settings));
            using(var restarted=new ShelfForm(folder,true)){
                restarted.Model.Windows=Model.Windows;
                restarted.BuildRows();
                Assert(restarted.Model.Pref.Pinned&&restarted.settings.GroupMode==GroupDisplay.Custom&&
                    restarted.OpenRows==6&&restarted.InlineGroup("chat")&&!restarted.InlineGroup("files"),
                    "fresh shelf restores custom mode and per-application choices from disk",results);
            }
            var second=Model.Windows.Single(w=>w.Id=="chat2");
            Model.Windows.Remove(second);BuildRows();
            Assert(rows.Single(r=>r.Group=="chat").Window!=null,"one remaining QQ window is an ordinary window row",results);
            Model.Windows.Add(second);BuildRows();
            Assert(OpenRows==6&&header("chat").Inline&&!header("files").Inline,"custom groups survive preference reload and window churn",results);
            ToggleWidth();ToggleWidth();
            Assert(OpenRows==6&&header("chat").Inline,"unpinning and repinning restores custom groups",results);
            settings.RightSide=true;Height=headerHeight+rowHeight*4;BuildRows();
            move(at("files"));
            Assert(previewOverflow==2*rowHeight&&previewBounds.Right==RailX&&MaxScroll()==2*rowHeight,
                "short right sidebar gives the folded preview an independent scroll range",results);
            Point end=new Point(64,Height-9);
            ScrollAt(end,999);
            Assert(scroll==0&&WindowAt(end)!=null&&WindowAt(end).Id=="files5"&&Hit(new Point(65,file.Y))==0,
                "last preview target is reachable without covering the group title or scrolling QQ",results);
            ScrollAt(at("files"),999);
            Assert(detailGroup==null&&rows.Last().Bounds.Bottom==Height,"main scroll dismisses preview and reaches final row",results);
        }
    }
    internal void VerifyTray(string path,string folder,List<string> results) {
        var left=new Rectangle(0,0,280,1152);
        var rail=new Rectangle(0,0,92,1440);
        var slot=new Rectangle(92,0,188,1440);
        var gap=Gap(left,rail,slot,false);
        Assert(gap==new Rectangle(92,1152,188,288)&&!gap.IntersectsWith(rail)&&!gap.IntersectsWith(left),"reserved strip filled outside tray and list",results);
        Assert(Gap(left,rail,Rectangle.Empty,false).IsEmpty&&Gap(rail,rail,slot,false).IsEmpty,"no fill without a real gap",results);
        Assert(Gap(new Rectangle(2280,0,280,1152),new Rectangle(2468,0,92,1440),new Rectangle(2280,0,188,1440),true)==new Rectangle(2280,1152,188,288),"right tray mirrored",results);
        var monitor=new Rectangle(0,0,2560,1440);
        var overlay=new Rectangle(0,-1440,2560,2880);
        Assert(CaptureOverlay("Snipaste","Qt624QWindowToolSaveBits",overlay,monitor)&&
            !CaptureOverlay("Snipaste","Qt624QWindowToolSaveBits",left,monitor)&&
            !CaptureOverlay("Player","Qt624QWindowToolSaveBits",overlay,monitor),"F1 trace recognizes full Snipaste overlay only",results);
        var book=new TaskBook(folder);
        using(var panel=new TraySpace())
        using(var image=new Bitmap(188,288)) {
            panel.Configure(gap,0,1,palette,book);
            panel.DrawToBitmap(image,panel.ClientRectangle);
            Assert(image.GetPixel(90,140).ToArgb()==BackColor.ToArgb(),"fill matches shelf palette",results);
            panel.Configure(gap,1,1,palette,book);
            var current=panel.month;
            panel.TestClick(183,12);
            Assert(panel.month==current.AddMonths(1),"calendar next month",results);
            panel.TestClick(3,10);panel.TestClick(3,10);
            Assert(panel.month==current.AddMonths(-1),"calendar previous month",results);
            panel.TestClick(90,12);
            Assert(panel.month==current,"calendar returns to current month",results);
            panel.DrawToBitmap(image,panel.ClientRectangle);
            Func<bool> plainTop=()=>Enumerable.Range(0,image.Width).All(x=>image.GetPixel(x,0).ToArgb()==BackColor.ToArgb());
            Assert(plainTop(),"calendar top edge blends into the shelf",results);
            image.Save(Path.Combine(path,"calendar.png"));
            book.Put(-1,"整理本周笔记",false);
            book.Put(-1,"阅读",false);
            book.Put(1,"读完第三章",false);
            book.Put(-1,"散步",false);
            panel.Configure(gap,2,1,palette,book);
            panel.TestClick(12,43);
            var saved=new TaskBook(folder);
            Assert(saved.Items.Count==3&&saved.Items[0].Done&&saved.Items[1].Text=="读完第三章","local task add, edit and completion persist on restart",results);
            panel.DrawToBitmap(image,panel.ClientRectangle);
            Assert(plainTop(),"task list top edge blends into the shelf",results);
            image.Save(Path.Combine(path,"tasks.png"));
            panel.TestClick(12,43);
            book.Put(2,null,false);
            Assert(!book.Items[0].Done&&new TaskBook(folder).Items.Count==2,"uncheck and delete persist",results);
            for(int i=0;i<8;i++)book.Put(-1,"test",false);
            panel.DrawToBitmap(image,panel.ClientRectangle);
            Assert(plainTop()&&image.GetPixel(image.Width/2,image.Height-24).ToArgb()!=BackColor.ToArgb(),
                "paged tasks retain only their footer divider",results);
            panel.TestClick(170,283);panel.TestClick(10,40);
            Assert(book.Items.FindIndex(t=>t.Done)>0,"task paging moves hit targets",results);
            bool conflict=false;
            try {saved.Put(0,"conflict",false);}catch(IOException){conflict=true;}
            Assert(conflict&&new TaskBook(folder).Items.Count==10,"stale task edits cannot overwrite newer local entries",results);
        }
        Model.Windows.Add(new WindowItem{Group="g",Id="1",Title="1",App="app"});
        Model.Windows.Add(new WindowItem{Group="g",Id="2",Title="2",App="app"});
        Model.Pref.Collapsed.Add("g");
        Width=280;
        ChangeGroupMode(GroupDisplay.Expanded);
        Assert(rows[0].Inline&&rows.Count==3&&rows.All(RowVisible),"menu expands and pins in one action despite old folds",results);
        ChangeGroupMode(GroupDisplay.Folded);
        Assert(!rows[0].Inline&&rows.Count==1,"collapse all exits full group mode",results);
        settings.ReserveSpace=true;
        settings.TrayContent=0;
        Model.Pref.Pinned=true;
        cover=true;reservedSlot=slot;taskRect=rail;Bounds=left;
        var nativeHandle=Handle;
        Bounds=left;
        UpdateSpace();
        Assert(space!=null&&space.Bounds==gap&&space.Owner==this,"owned fill surface lands in measured gap",results);
        Model.Pref.Pinned=false;
        UpdateSpace();
        Assert(!space.Visible,"unpin hides reserved surface",results);
    }
    internal void VerifyDisplays(List<string> results) {
        var created=Handle;
        settings.ReserveSpace=false;
        foreach(var screen in Screen.AllScreens)settings.Displays[screen.DeviceName]="local";
        testMode=false;
        try {
            RefreshViews();UpdatePlacement();
            Assert(mirrors.Count==Screen.AllScreens.Length-1&&Visible&&mirrors.Values.All(v=>v.Visible&&Screen.FromHandle(v.Handle).DeviceName==v.display),
                "real test windows on each connected screen",results);
            settings.Displays[display]="off";RefreshViews();UpdatePlacement();
            Assert(!Visible&&mirrors.Values.All(v=>v.Visible),"primary can be off while secondary remains enabled",results);
            TogglePause();
            Assert(!Visible&&mirrors.Values.All(v=>!v.Visible),"pause hides every shelf",results);
            TogglePause();
            Assert(!Visible&&mirrors.Values.All(v=>v.Visible),"resume respects enabled displays",results);
            settings.Displays.Clear();
            RefreshViews();UpdatePlacement();
            Assert(mirrors.Count==0&&Visible,"disable secondary removes test windows",results);
        } finally {ShutMirrors();Hide();testMode=true;}
    }
    void Snapshot(string path,string name) {
        using(var bmp=new Bitmap(Width,Height)) {
            DrawToBitmap(bmp,ClientRectangle);
            if(Region!=null)using(var g=Graphics.FromImage(bmp)){
                g.ExcludeClip(Region);
                g.FillRectangle(Brushes.White,ClientRectangle);
            }
            bmp.Save(Path.Combine(path,name+".png"));
        }
    }
    int CloseRows() {
        int count=0;
        using(var bmp=new Bitmap(Width,Height)){
            DrawToBitmap(bmp,ClientRectangle);
            foreach(var r in rows.Where(RowVisible)){
                var rect=Rectangle.Intersect(ClientRectangle,CloseRect(r));
                bool found=false;
                for(int x=rect.Left;x<rect.Right&&!found;x++)for(int y=rect.Top;y<rect.Bottom;y++)
                    if(bmp.GetPixel(x,y).ToArgb()==C(palette.CloseHover,"#A53841").ToArgb()) {found=true;break;}
                if(found)count++;
            }
        }
        return count;
    }
    void VerifyCues(string path,List<string> results) {
        Assert(settings.ShowGroupCount&&settings.GroupIndicator==0,"legacy settings keep numeric badge only",results);
        settings.EdgeClose=false;
        hover=-1;
        Width=92;Height=headerHeight+rowHeight*6;
        BuildRows();
        var first=rows[0];
        var icon=IconRect(first);
        int y=first.Bounds.Top+rowHeight/2;
        using(var preview=new Bitmap(Width*5+4*8,rowHeight*2))
        using(var g=Graphics.FromImage(preview)) {
            g.Clear(Color.White);
            foreach(bool count in new[]{true,false})foreach(int mode in new[]{0,1,2,3}) {
                settings.ShowGroupCount=count;
                settings.GroupIndicator=mode;
                using(var bmp=new Bitmap(Width,Height)) {
                    DrawToBitmap(bmp,ClientRectangle);
                    int edge=bmp.GetPixel(1,y).ToArgb(),fill=bmp.GetPixel(18,y).ToArgb();
                    bool badge=false;
                    for(int x=icon.Right;x<Width;x++)for(int j=first.Bounds.Top;j<y;j++)
                        badge|=bmp.GetPixel(x,j).ToArgb()==C(palette.GroupBadge,"#386799").ToArgb();
                    Assert(badge==count && ReadingTitle(first).Contains("(2)")==count &&
                        (GroupTip(first.Group)!=Model.GroupLabel(first.Group))==count,"badge, reading and hover counts "+count+" indicator "+mode,results);
                    Assert((edge==C(palette.GroupCue,"#008578").ToArgb())==((mode&2)!=0)&&
                        (fill!=BackColor.ToArgb())==((mode&1)!=0)&&bmp.GetPixel(1,y+rowHeight).ToArgb()==BackColor.ToArgb()&&
                        IconRect(first)==icon&&CloseRect(first).IsEmpty,"cue pixels only on group, unchanged hit areas "+count+" / "+mode,results);
                    int col=count?(mode==0?0:mode==3?4:-1):mode;
                    if(col>=0&&(count||mode>0))g.DrawImage(bmp,new Rectangle(col*(Width+8),0,Width,2*rowHeight),new Rectangle(0,headerHeight,Width,2*rowHeight),GraphicsUnit.Pixel);
                }
            }
            preview.Save(Path.Combine(path,"indicators.png"));
        }
        settings.RightSide=true;
        Width=280;
        BuildRows();
        using(var bmp=new Bitmap(Width,Height)) {
            DrawToBitmap(bmp,ClientRectangle);
            Assert(bmp.GetPixel(Width-2,y).ToArgb()==C(palette.GroupCue,"#008578").ToArgb()&&bmp.GetPixel(1,y).ToArgb()==BackColor.ToArgb(),"wide right edge mirrors without coloring text",results);
        }
        settings.RightSide=false;settings.ShowGroupCount=true;settings.GroupIndicator=0;settings.EdgeClose=true;
    }
    internal void VerifySide(string path,List<string> results) {
        Assert(!settings.Reading&&!settings.EdgeClose&&!settings.RightSide&&!settings.AllMembers&&!settings.ReserveSpace&&
            settings.FontSize==16&&settings.ExpandedWidth==280,"1.1.1 defaults including font, hover, width and close targets",results);
        var created=Handle;
        var b=new Rectangle(0,0,1920,1080);
        Assert(Overlay(b,new Rectangle(0,0,92,1080),false)&&!Overlay(b,new Rectangle(0,1040,1920,40),false)&&
            Overlay(b,new Rectangle(1828,0,92,1080),true),"vertical taskbar occupies one rail on either edge",results);
        Assert(Scope(settings,"A",true)=="all"&&Scope(settings,"B",false)=="off","only primary enabled by default",results);
        settings.ReserveSpace=true;
        Assert(Reserve(settings,false,92,280,true)==0&&Reserve(settings,true,92,280,true)==188,"existing 92px taskbar counted exactly once",results);
        Assert(Reserve(settings,false,92,280,false)==92&&Reserve(settings,true,92,280,false)==280,"independent reserved widths",results);
        var calls=new List<uint>();
        using(var area=new WorkArea(delegate(uint code,ref WorkArea.Bar data){calls.Add(code);return new UIntPtr(1);})) {
            for(int j=0;j<12;j++) {
                hoverExpanded=j%2==0;
                area.Place(Handle,b,false,Reserve(settings,Model.Pref.Pinned,92,280,true));
            }
            Assert(calls.Count==0,"no second appbar for vertical taskbar during twelve transitions",results);
            for(int j=0;j<12;j++){
                hoverExpanded=j%2==0;
                area.Place(Handle,b,false,Reserve(settings,Model.Pref.Pinned,92,280,false));
            }
            Assert(calls.SequenceEqual(new uint[]{0,2,3}),"single registration and one width submission for twelve standalone transitions",results);
            area.Place(Handle,b,false,Reserve(settings,true,92,280,false));
            area.Place(Handle,b,false,Reserve(settings,false,92,280,false));
            Assert(calls.SequenceEqual(new uint[]{0,2,3,2,3,2,3}),"pin and unpin change width without registration churn",results);
        }
        Assert(calls.Last()==1&&calls.Count==8,"release once on exit",results);
        string[] titles={"收件箱","项目计划","第三行 · 长标题完整显示 — 会议纪要与后续安排","第四行 · 正在阅读","第五行 · 今日任务","文档归档"};
        using(var icon=SystemIcons.Application.ToBitmap()) {
            for(int i=0;i<6;i++) {
                string key="app"+i;
                Model.Pref.GroupOrder.Add(key);
                Model.Windows.Add(new WindowItem{Group=key,App=key,Id="w"+i,Handle=new IntPtr(50+i),Title=titles[i],Icon=icon,Display="ABC"[i%3].ToString()});
            }
            Assert(Filter(Model.Windows,"local","C").Count==2&&Filter(Model.Windows,"all","A").Count==6&&Filter(Model.Windows,"off","B").Count==0,"three-screen membership by device",results);
            settings.Reading=true;
            settings.CenterList=false;
            settings.EdgeClose=true;
            foreach(bool right in new[]{false,true}) {
                settings.RightSide=right;
                Bounds=new Rectangle(600,100,92,headerHeight+6*rowHeight);
                BuildRows();
                var before=rows.Select(r=>Left+IconRect(r).X).ToArray();
                var ys=rows.Select(r=>IconRect(r).Y).ToArray();
                var pin=Left+HeaderSlot(HeaderButton.Pin).X;
                foreach(int extra in new[]{0,2,4,6}) {
                    settings.Neighbours=extra;
                    OnMouseMove(new MouseEventArgs(MouseButtons.None,0,RailX+42,rows[3].Bounds.Top+12,0));
                    var labels=rows.Where(InStrip).Select(ReadingTitle).ToArray();
                    Assert(labels.SequenceEqual(titles.Where((t,i)=>Math.Abs(i-3)<=extra/2)),"hover row 4, adjacent "+extra+" right="+right,results);
                    Assert(before.SequenceEqual(rows.Select(r=>Left+IconRect(r).X))&&ys.SequenceEqual(rows.Select(r=>IconRect(r).Y))&&
                        pin==Left+HeaderSlot(HeaderButton.Pin).X&&Narrow&&!hoverExpanded,"original rail, header and icon positions stay fixed "+before[0]+" -> "+(Left+IconRect(rows[0]).X)+" pin "+pin+" -> "+(Left+HeaderSlot(HeaderButton.Pin).X),results);
                    Assert(Hit(new Point(strip.Left+3,rows[3].Bounds.Top+5))==3 && Region.IsVisible(strip.Left+2,rows[3].Bounds.Top+5),"title maps to original window",results);
                    if(extra==2) {
                        Assert(!Region.IsVisible(strip.Left+2,rows[1].Bounds.Top+5)&&Hit(new Point(strip.Left+2,rows[1].Bounds.Top+5))==-1,"hidden title rows cannot intercept clicks",results);
                        Snapshot(path,right?"reading-right":"reading");
                        Assert(CloseRows()==1,"only the hovered title has a close button",results);
                        var initial=strip;
                        foreach(bool edgeOption in new[]{false,true}) {
                            settings.EdgeClose=edgeOption;
                            int end=right?0:Width-1;
                            var neighbour=new Point(end,rows[2].Bounds.Top+12);
                            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,end,neighbour.Y,0));
                            Assert(strip==initial&&hover==2&&CloseRect(rows[2]).Contains(neighbour)&&
                                !ReadingLabel(rows[2]).IntersectsWith(CloseRect(rows[2]))&&CloseRows()==1,
                                "adjacent preview keeps its geometry and end close target, edge setting "+edgeOption,results);
                        }
                    }
                }
                OnMouseMove(new MouseEventArgs(MouseButtons.None,0,right?Width-1:0,rows[0].Bounds.Top+12,0));
                var cr=CloseRect(rows[0]);
                Assert((right?cr.Right==Width:cr.Left==0)&&!cr.IntersectsWith(IconRect(rows[0])),"narrow close at screen edge clear of icon",results);
                Assert(KeepCompact(new Point(right?Width-1:0,rows[0].Bounds.Top+12)),"close target stays narrow during hover",results);
                OnMouseLeave(EventArgs.Empty);
                Assert(Width==92&&Region==null&&CloseRows()==0,"leave restores rail and hides all close buttons",results);
                settings.Reading=false;
                OnMouseMove(new MouseEventArgs(MouseButtons.None,0,42,rows[2].Bounds.Top+12,0));
                var near=CloseRect(rows[2]);
                Assert(CloseRows()==1&&near.Contains(right?91:0,rows[2].Bounds.Top+12),"compact hover shows only the near close button",results);
                if(!right)Snapshot(path,"compact-hover");
                Width=280;hoverExpanded=true;BuildRows();
                Assert(CloseRows()==1&&CloseRect(rows[2]).Contains(right?Width-1:0,rows[2].Bounds.Top+12),"near close position survives temporary expansion",results);
                if(!right)Snapshot(path,"temporary-hover");
                OnMouseLeave(EventArgs.Empty);
                Width=92;hoverExpanded=false;settings.Reading=true;BuildRows();
            }
            settings.RightSide=false;
            settings.Reading=false;
            for(int i=0;i<3;i++) {
                var w=Model.Windows[2*i];
                w.App=new[]{"资料","笔记","浏览器"}[i];
                Model.Windows.Add(new WindowItem{Group=w.Group,App=w.App,Id="other"+i,Handle=new IntPtr(80+i),Title="第二个窗口 "+(i+1),Icon=icon});
                Model.Pref.Collapsed.Add(w.Group);
            }
            VerifyCues(path,results);
            Width=280;Height=620;
            BuildRows();
            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,155,rows[0].Bounds.Top+12,0));
            Assert(rows.Count(r=>r.Child&&RowVisible(r))==2,"group text hover reveals both members",results);
            OnMouseLeave(EventArgs.Empty);
            Assert(rows.Count==6&&Model.Pref.Collapsed.Count==3,"temporary hover preserves previous fold state",results);
            detailGroup=null;
            settings.AllMembers=true;Model.Pref.Pinned=true;BuildRows();
            Assert(rows.Count==12&&rows.All(RowVisible)&&rows.Count(r=>r.Child)==6&&Model.Pref.Collapsed.Count==3,"all three previously folded groups show all six children without erasing history",results);
            Assert(rows.Select((r,i)=>r.Bounds.Y==headerHeight+i*rowHeight&&Hit(new Point(132,r.Bounds.Y+4))==i).All(v=>v),"inline list has no overlap or hit mismatch",results);
            Assert(rows.Where(r=>r.Header).All(r=>CloseRect(r).IsEmpty)&&rows.Where(r=>!r.Header).All(r=>CloseRect(r).Right==Width),"edge close targets individual windows only",results);
            hover=-1;
            Snapshot(path,"groups");
            Assert(CloseRows()==0,"pinned idle list has no persistent close marks",results);
            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,45,rows[1].Bounds.Top+10,0));
            Assert(CloseRows()==1,"pinned list close mark follows one child",results);
            Snapshot(path,"groups-hover");
            OnMouseLeave(EventArgs.Empty);
            settings.RightSide=true;BuildRows();
            Assert(rows.Where(r=>!r.Header).All(r=>CloseRect(r).Left==0&&LabelX(r)>=CloseRect(r).Right),"right side mirrors expanded close and label",results);
            Snapshot(path,"groups-right");
            Height=200;BuildRows();
            ScrollAt(new Point(20,100),2000);
            Assert(rows.Last().Bounds.Bottom==Height,"all members reachable by scrolling",results);
            Model.Pref.Pinned=false;settings.AllMembers=false;BuildRows();
            Assert(rows.Count==6,"original fold state returns",results);
            settings.RightSide=false;
            Model.Pref.Collapsed.Clear();scroll=0;BuildRows();
            var p=new MouseEventArgs(MouseButtons.None,0,40,headerHeight+5,0);
            OnMouseMove(p);
            OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,40,headerHeight+5,0));
            OnMouseMove(p);
            Assert(detailGroup==null&&rows.Count(r=>r.Child&&RowVisible(r))==0,"slight pointer motion after explicit fold keeps it folded",results);
            Model.Windows.Clear();
            using(var first=new Form())
            using(var second=new Form()) {
                int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
                Model.Windows.Add(new WindowItem{Id="first",Group="first",App="first",Title="first",Pid=pid,Handle=first.Handle,Icon=icon});
                Model.Windows.Add(new WindowItem{Id="second",Group="second",App="second",Title="second",Pid=pid,Handle=second.Handle,Icon=icon});
                Width=92;
                settings.Reading=true;
                BuildRows();
                var edge=new MouseEventArgs(MouseButtons.Left,1,0,headerHeight+5,0);
                var other=new MouseEventArgs(MouseButtons.Left,1,0,headerHeight+rowHeight+5,0);
                testMode=false;
                try {
                    OnMouseMove(new MouseEventArgs(MouseButtons.None,0,0,headerHeight+5,0));
                    OnMouseDown(edge);OnMouseUp(other);Application.DoEvents();
                    Assert(!first.IsDisposed&&!second.IsDisposed,"no close when press and release target different windows",results);
                    OnMouseDown(edge);OnMouseUp(edge);Application.DoEvents();
                    Assert(first.IsDisposed&&!second.IsDisposed,"edge click closes only the selected disposable test window",results);
                    settings.EdgeClose=false;
                    OnMouseMove(new MouseEventArgs(MouseButtons.None,0,40,headerHeight+rowHeight+5,0));
                    var popupEnd=new MouseEventArgs(MouseButtons.Left,1,Width-1,headerHeight+rowHeight+5,0);
                    OnMouseMove(new MouseEventArgs(MouseButtons.None,0,popupEnd.X,popupEnd.Y,0));
                    OnMouseDown(popupEnd);OnMouseUp(popupEnd);Application.DoEvents();
                    Assert(second.IsDisposed,"reading end close works with compact edge option off",results);
                } finally {testMode=true;}
            }
        }
    }
}
}
