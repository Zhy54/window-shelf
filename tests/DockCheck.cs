// Exercise the shipped WinForms controls without showing a desktop window,
// running a shell hook, capturing the screen or opening audio devices.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using WindowShelf;

internal static class DockCheck {
    static readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static ShelfForm host;
    static string output;
    static readonly List<string> passed=new List<string>();
    static readonly List<object> samples=new List<object>();
    static T Read<T>(string name){return (T)typeof(ShelfForm).GetField(name,flags).GetValue(host);}
    static void Set(string name,object value){typeof(ShelfForm).GetField(name,flags).SetValue(host,value);}
    static object Run(string method,params object[] args) {
        return typeof(ShelfForm).GetMethod(method,flags).Invoke(host,args);
    }
    static void Check(bool ok,string name) {
        if(!ok)throw new InvalidOperationException(name);
        passed.Add(name);
    }
    static FooterLayout Footer(){return (FooterLayout)Run("LayoutFooter");}
    static void Place(int trayY) {
        Set("trayRect",new Rectangle(0,trayY,92,1440-trayY));
        Run("PlaceBody",275);
    }
    static void Click(string action) {
        var r=Footer().Buttons.Single(b=>b.Action==action).Bounds;
        Run("OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,r.Left+r.Width/2,r.Top+r.Height/2,0));
    }
    static string Box(Rectangle b){return String.Join(",",b.X,b.Y,b.Width,b.Height);}
    static void Windows(int count) {
        host.Model.Windows=Enumerable.Range(1,count).Select(i=>new WindowItem{
            Handle=new IntPtr(i),App="Task "+i,Title="Task "+i,Group="app"+i,Id=i.ToString(),Display=@"\\.\DISPLAY2"
        }).ToList();
        host.BuildRows();
    }
    static Bitmap PaintSide(int mode) {
        using(var full=new Bitmap(275,1440)) {
            host.DrawToBitmap(full,host.ClientRectangle);
            // A never-shown parent hides its children. Paint the actual child
            // into its assigned rectangle, as the desktop compositor would.
            if(mode!=0) {
                var widget=Read<TraySpace>("space");
                widget.DrawToBitmap(full,widget.Bounds);
            }
            return full.Clone(new Rectangle(92,1050,183,390),PixelFormat.Format32bppArgb);
        }
    }
    static int Diff(Bitmap a,Bitmap b) {
        int count=0;
        for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)if(a.GetPixel(x,y)!=b.GetPixel(x,y))count++;
        return count;
    }
    static void Verify(int mode,string label) {
        var config=Read<AppSettings>("settings");
        config.TrayContent=mode;
        Place(1155);
        var original=Read<TrayLayout>("trayLayout");
        var rail=host.CoverArea();
        Check(rail==new Rectangle(0,0,92,1152),label+" / cover ends above tray");
        Run("PrepareRail",rail);
        var temporary=Read<Form>("railCover");
        using(var full=new Bitmap(host.Width,host.Height)){
            host.DrawToBitmap(full,host.ClientRectangle);
            using(var expected=full.Clone(rail,full.PixelFormat))
                Check(temporary.Bounds==rail && Diff(expected,(Bitmap)temporary.BackgroundImage)==0,label+" / matching rail pixels");
        }
        Run("RestoreOrder");
        Check(temporary.IsDisposed && Read<Form>("railCover")==null,label+" / release after restore");
        var rows=Read<List<ShelfRow>>("rows");
        var positions=rows.Select(r=>r.Bounds).ToArray();
        var first=Footer();
        var widget=Read<TraySpace>("space");
        Check(original.Docked && host.ClientSize==new Size(275,1440) && !first.Search.IsEmpty &&
            first.Search.Left>=92 && first.Clear.Right==275 && !host.Region.IsVisible(3,1153) &&
            host.Region.IsVisible(3,1130) && host.Region.IsVisible(109,1302),label+" / initial geometry");
        if(mode!=0)Check(widget.Bounds==original.Widget && widget.Bottom==1440 &&
            widget.Parent==host && first.Clear.Bottom==widget.Top,label+" / actual child anchored");
        else Check(first.Clear.Bottom==1440 && original.Widget.IsEmpty,label+" / search at the bottom");
        int moved=0,sized=0;
        EventHandler move=delegate{moved++;},size=delegate{sized++;};
        host.LocationChanged+=move;host.SizeChanged+=size;
        if(widget!=null){widget.LocationChanged+=move;widget.SizeChanged+=size;}
        int differences;
        using(var before=PaintSide(mode)) {
            before.Save(Path.Combine(output,label+".png"),ImageFormat.Png);
            Place(1117);
            using(var after=PaintSide(mode)) {
                differences=Diff(before,after);
                after.Save(Path.Combine(output,label+"-busy.png"),ImageFormat.Png);
            }
            Check(differences==0 && !host.Region.IsVisible(3,1130) && host.Region.IsVisible(109,1302),
                label+" / unchanged side pixels and newly exposed native icons");
        }
        for(int i=0;i<100;i++) {
            Place(i%2==0?1155:1117);
            if(!ReferenceEquals(rows,Read<List<ShelfRow>>("rows")) ||
                !positions.SequenceEqual(rows.Select(r=>r.Bounds)) ||
                !original.SameContent(Read<TrayLayout>("trayLayout")) ||
                Footer().Search!=first.Search || host.Region.IsVisible(47,1130)!=(i%2==0))
                throw new Exception(label+" / layout moved at step "+i+" rows same="+ReferenceEquals(rows,Read<List<ShelfRow>>("rows"))+
                    " positions="+positions.SequenceEqual(rows.Select(r=>r.Bounds))+" layout="+original.SameContent(Read<TrayLayout>("trayLayout"))+
                    " search="+(Footer().Search==first.Search)+" mask="+host.Region.IsVisible(47,1130)+" rect="+host.Bounds+" moves="+moved+" sizes="+sized);
        }
        host.LocationChanged-=move;host.SizeChanged-=size;
        if(widget!=null){widget.LocationChanged-=move;widget.SizeChanged-=size;}
        Check(moved==0 && sized==0,label+" / 100 changes without moving, resizing or rebuilding the list");
        samples.Add(new{mode=label,footer=Box(original.Footer),search=Box(first.Search),widget=Box(original.Widget),
            listY=positions[0].Top,trayTop=new[]{1155,1117},moves=moved,resizes=sized,changes=100,sidePixelDifferences=differences});
        Place(1155);
    }
    [STAThread] static int Main(string[] args) {
        output=Path.GetFullPath(args[0]);
        if(Directory.Exists(output))return 1;
        Directory.CreateDirectory(output);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        File.WriteAllText(Path.Combine(output,"settings.json"),
            "{\"Language\":\"zh-CN\",\"DefaultLayout\":3,\"ReserveSpace\":true,\"TrayContent\":1,"+
            "\"ExpandedWidth\":275,\"RowHeight\":48,\"HeaderHeight\":34,\"Colors\":{\"Header\":\"#EDE3CC\","+
            "\"Background\":\"#F5EFDF\",\"Text\":\"#000000\",\"Accent\":\"#794217\"}}");
        try {
            using(host=new ShelfForm(output,true)) {
                // Production first runs placement from Shown, after handle creation.
                // Create the hidden handle before collecting resize/move events.
                var handle=host.Handle;
                Set("cover",true);Set("anchor",0);Set("display",@"\\.\DISPLAY2");Set("targetScreen","all");
                Set("connected",new[]{@"\\.\DISPLAY2",@"\\.\DISPLAY1"});
                Set("taskRect",new Rectangle(0,0,92,1440));Set("reservedSlot",new Rectangle(92,0,183,1440));
                Windows(7);
                Verify(1,"calendar");
                var widget=Read<TraySpace>("space");
                var initial=widget.month;
                widget.TestClick(174,12);Place(1117);
                Check(widget.month==initial.AddMonths(1),"Calendar / month navigation survives tray update");
                widget.TestClick(7,12);Check(widget.month==initial,"Calendar / back");
                var wheel=new HandledMouseEventArgs(MouseButtons.None,0,90,120,-120);
                typeof(Control).GetMethod("OnMouseWheel",flags).Invoke(widget,new object[]{wheel});
                Check(wheel.Handled && widget.month==initial.AddMonths(1),"Calendar / wheel does not also turn window pages");
                widget.TestClick(7,12);
                var calendarArea=Footer().Search;
                Verify(2,"tasks");
                Check(Footer().Search==calendarArea,"Search / switching widgets leaves search in place");
                var items=Read<TaskBook>("tasks");
                items.Put(-1,"Example task",false);
                widget.TestClick(12,48);Place(1155);
                Check(items.Items[0].Done,"Tasks / checkbox survives tray update");
                for(int n=0;n<10;n++)items.Put(-1,"Example "+n,false);
                widget.TestClick(164,244);
                int offset=(int)typeof(TraySpace).GetField("scroll",flags).GetValue(widget);
                Place(1117);Place(1155);
                Check(offset>0 && (int)typeof(TraySpace).GetField("scroll",flags).GetValue(widget)==offset,
                    "Tasks / pagination retained");
                Verify(0,"plain");
                Windows(55);
                Click("next");Place(1117);
                Check(Read<int>("page")==1,"Navigation / next at drawn coordinates");
                Click("prev");Place(1155);
                Check(Read<int>("page")==0,"Navigation / previous at drawn coordinates");
                Click("scope");Check(Read<string>("selectedScope")=="local","Navigation / local selection");
                Set("targetScreen",@"\\.\DISPLAY2");Click("scope");Check(Read<string>("selectedScope")=="all","Navigation / all selection");
                Click(@"device:\\.\DISPLAY1");Check(Read<string>("selectedScope")==@"\\.\DISPLAY1","Navigation / other screen");
                Set("targetScreen","all");Read<AppSettings>("settings").TrayContent=1;Place(1155);
                using(var nav=PaintSide(1)) {
                    nav.Save(Path.Combine(output,"pages.png"),ImageFormat.Png);
                    Place(1117);
                    using(var after=PaintSide(1))
                        Check(Diff(nav,after)==0,"Paging / stable side pixels with visible arrows and page number");
                    Place(1155);
                }
                var editor=new TextBox{Text="Task",BorderStyle=BorderStyle.FixedSingle};
                host.Controls.Add(editor);Set("searchBox",editor);Run("PlaceSearch");
                var b=editor.Bounds;
                editor.Select(1,2);Place(1117);Place(1155);
                Check(editor.Bounds==b && editor.SelectionStart==1 && editor.SelectionLength==2 && editor.Text=="Task" &&
                    Footer().Search.Contains(b),"Search / input, selection and coordinates stay fixed");
                Run("EndSearch");Check(editor.Text=="","Search / clear");
                Set("flyoutBounds",new Rectangle(104,610,450,800));Run("ApplyShelfClip");
                Check(!host.Region.IsVisible(154,1240)&&host.Region.IsVisible(96,1240),"OneDrive / masks child");
                Set("flyoutBounds",Rectangle.Empty);Run("ApplyShelfClip");
                Check(host.Region.IsVisible(154,1240)&&!host.Region.IsVisible(75,1240),"OneDrive / return without covering tray");
                Read<AppSettings>("settings").RightSide=true;
                Set("anchor",2560);Set("taskRect",new Rectangle(2468,0,92,1440));
                Set("reservedSlot",new Rectangle(2285,0,183,1440));Place(1155);
                var rightFooter=Footer().Search;
                Check(host.CoverArea()==new Rectangle(2468,0,92,1152),"Right edge / only taskbar column");
                Place(1117);
                Check(rightFooter==Footer().Search && rightFooter.Left==8 && widget.Left==0 && widget.Bottom==1440 &&
                    !host.Region.IsVisible(193,1200)&&host.Region.IsVisible(159,1240),"Right edge / mirrored actual controls and tray mask");
                Read<AppSettings>("settings").ReserveSpace=false;Place(1155);
                Check(host.Region==null && host.Height==1152 && Footer().Clear.Bottom==1152,"Unreserved / full-width fallback");
                Check(!host.Visible,"No desktop window shown");
            }
            var report=new{samples=samples,passed=passed.Count,checks=passed};
            File.WriteAllText(Path.Combine(output,"dock.json"),new JavaScriptSerializer().Serialize(report));
            Console.WriteLine("PASS "+passed.Count+" control checks");
            return 0;
        } catch(Exception e){Console.Error.WriteLine("After "+passed.Count+" checks: "+e);return 2;}
    }
}
