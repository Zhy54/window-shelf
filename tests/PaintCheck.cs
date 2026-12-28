// Exercise actual product code in a never-shown test form with generated windows.
// Also compiles against Beta 9. Render digests use client pixels only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using WindowShelf;

internal sealed class PaintCheck : ShelfForm {
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
    readonly List<object> scenarios=new List<object>();
    readonly List<object> timings=new List<object>();
    readonly List<object> hoverDamage=new List<object>();
    readonly List<object> titleDamage=new List<object>();
    readonly Bitmap[] icons=new Bitmap[3];
    readonly AppSettings options;
    readonly string dir;
    T Read<T>(string name){return (T)typeof(ShelfForm).GetField(name,Hidden).GetValue(this);}
    void Set(string name,object value){typeof(ShelfForm).GetField(name,Hidden).SetValue(this,value);}
    void InvokeHidden(string name,params object[] args){typeof(ShelfForm).GetMethod(name,Hidden).Invoke(this,args);}

    PaintCheck(string path):base(path,true){
        dir=path;
        options=Read<AppSettings>("settings");
        options.GroupIndicator=3;
        options.DefaultLayout=3;
        options.CenterList=false;
        options.ContinuousScroll=true;
        options.AllMembers=true;
        options.ShowGroupCount=true;
        Set("display","A");Set("targetScreen","all");Set("connected",new[]{"A","B"});
        Set("taskRect",new Rectangle(0,0,92,900));Set("hover",5);
        ClientSize=new Size(280,900);
        for(int i=0;i<icons.Length;i++){
            var icon=icons[i]=new Bitmap(32,32);
            using(var g=Graphics.FromImage(icon))g.Clear(new[]{Color.Red,Color.RoyalBlue,Color.SeaGreen}[i]);
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing)foreach(var icon in icons)if(icon!=null)icon.Dispose();
        base.Dispose(disposing);
    }
    void Populate(int count,int groupSize){
        Model=new ShelfModel(new Preferences());
        for(int i=0;i<count;i++){
            int group=i/groupSize;
            string key="g"+group;
            var w=new WindowItem{Id="w"+i,Handle=new IntPtr(i+1),App="App "+group,
                Title="任务窗口 "+i+" · Document",Group=key,Path=@"C:\Test\App.exe",
                Secondary=i%3==0,Display=i%3==0?"B":"A",Icon=icons[i%3]};
            Model.Windows.Add(w);
            if(i%groupSize==0){
                Model.Pref.GroupOrder.Add(key);
                Model.Pref.WindowOrder[key]=new List<string>();
            }
            Model.Pref.WindowOrder[key].Insert(0,w.Id);
        }
        Set("active",new IntPtr(5));
        BuildRows();
    }
    void Measure(string label,int n,Action run){
        for(int i=0;i<8;i++)run();
        var watch=new Stopwatch();
        long before=GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        for(int i=0;i<n;i++)run();
        watch.Stop();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        timings.Add(new {label,iterations=n,ms=watch.Elapsed.TotalMilliseconds,allocated=bytes});
    }
    void Timed(int count,int group){
        Populate(count,group);
        var scenario=count+"x"+group+"/";
        Measure(scenario+"layout",600,BuildRows);
        WriteStatus();
        Measure(scenario+"status",500,WriteStatus);
        var hoverClip=MovePointer();
        using(var canvas=new Bitmap(Width,Height))
        using(var g=Graphics.FromImage(canvas)){
            var row=Read<List<ShelfRow>>("rows").First(r=>r.Window!=null&&r.Bounds.Top>=270);
            foreach(string kind in new[]{"full","oneRow","hover"}){
                var clip=kind=="oneRow"?row.Bounds:kind=="hover"?hoverClip:ClientRectangle;
                g.SetClip(clip);
                using(var args=new PaintEventArgs(g,clip)){
                    Measure(scenario+kind,45,()=>base.OnPaint(args));
                }
            }
        }
    }
    Rectangle MovePointer(){
        // Only call the hidden form handler. No mouse input, screen capture or real windows.
        var handle=Handle;
        var rows=Read<List<ShelfRow>>("rows");
        Set("hover",5);
        var dirty=Rectangle.Empty;
        InvalidateEventHandler record=(sender,e)=>dirty=dirty.IsEmpty?e.InvalidRect:Rectangle.Union(dirty,e.InvalidRect);
        using(var previous=Render(ClientRectangle)){
            Invalidated+=record;
            try {base.OnMouseMove(new MouseEventArgs(MouseButtons.None,0,40,rows[6].Bounds.Top+15,0));}
            finally {Invalidated-=record;}
            var expected=Rectangle.Union(rows[5].Bounds,rows[6].Bounds);
            if(Read<int>("hover")!=6||!dirty.Contains(expected)||Visible)throw new Exception("Hover invalidation "+dirty);
            using(var current=Render(ClientRectangle))
            using(var part=Render(dirty)){
                if(Pixels(part,dirty)!=Pixels(current,dirty)||Pixels(previous,dirty)==Pixels(current,dirty))
                    throw new Exception("Hover pixels "+dirty);
                if(dirty.Top>0){
                    var top=new Rectangle(0,0,Width,dirty.Top);
                    if(Pixels(previous,top)!=Pixels(current,top))throw new Exception("Hover changed pixels above damage");
                }
                if(dirty.Bottom<Height){
                    var bottom=new Rectangle(0,dirty.Bottom,Width,Height-dirty.Bottom);
                    if(Pixels(previous,bottom)!=Pixels(current,bottom))throw new Exception("Hover changed pixels below damage");
                }
                hoverDamage.Add(new{dirty.X,dirty.Y,dirty.Width,dirty.Height,hash=Pixels(current,ClientRectangle)});
            }
        }
        Set("hover",5);
        return dirty;
    }
    static string Pixels(Bitmap image,Rectangle rect){
        var data=image.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            var bytes=new byte[rect.Width*rect.Height*4];
            for(int y=0;y<rect.Height;y++)
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),bytes,y*rect.Width*4,rect.Width*4);
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        } finally {image.UnlockBits(data);}
    }
    Bitmap Render(Rectangle dirty){
        var canvas=new Bitmap(Width,Height);
        using(var g=Graphics.FromImage(canvas)){
            g.Clear(BackColor);
            g.SetClip(dirty);
            using(var args=new PaintEventArgs(g,dirty))base.OnPaint(args);
        }
        return canvas;
    }
    void Snapshot(string label){
        if(Visible)throw new InvalidOperationException("Visible form");
        var rows=Read<List<ShelfRow>>("rows");
        var bounds=rows.Select(r=>new{r.Group,id=r.Header?"":r.Window.Id,r.Header,r.Inline,r.Child,r.Bounds.X,r.Bounds.Y,r.Bounds.Width,r.Bounds.Height}).ToArray();
        var partials=new List<string>();
        using(var canvas=Render(ClientRectangle)){
            foreach(var dirty in new[]{new Rectangle(0,0,Width,34),new Rectangle(0,34+44*3,Width,44),
                                      new Rectangle(15,34+44*2-1,48,3),new Rectangle(0,Height-75,Width,75)}){
                using(var small=Render(dirty)){
                    var actual=Pixels(small,dirty);
                    if(actual!=Pixels(canvas,dirty))throw new Exception("Partial render differs at "+label+" "+dirty);
                    partials.Add(actual);
                }
            }
            WriteStatus();
            var status=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(dir,"status.json")));
            status.Remove("utc");
            scenarios.Add(new{label,bounds,status,hash=Pixels(canvas,ClientRectangle),partials});
        }
    }
    void CheckPictures(){
        Populate(24,3);Snapshot("inline");
        var rows=Read<List<ShelfRow>>("rows");
        foreach(var row in new[]{rows[6],rows.Last()}){
            var dirty=Rectangle.Empty;
            InvalidateEventHandler record=(sender,e)=>dirty=dirty.IsEmpty?e.InvalidRect:Rectangle.Union(dirty,e.InvalidRect);
            Invalidated+=record;
            try { InvokeHidden("InvalidateTitles",new HashSet<string>{row.Window.Id}); }
            finally { Invalidated-=record; }
            bool visible=ClientRectangle.IntersectsWith(row.Bounds);
            if(visible&&dirty!=row.Bounds)throw new Exception("Visible title invalidation");
            titleDamage.Add(new{visible,dirty.X,dirty.Y,dirty.Width,dirty.Height});
        }
        Model.Windows[0].Secondary=false;Model.Windows[1].Title="Changed title";
        Model.Pref.GroupAliases["g0"]="Group alias";
        Snapshot("live changes without layout");
        Model.MoveWindow("g0","w0","w2",false);BuildRows();Snapshot("reorder");
        options.RightSide=true;BuildRows();Snapshot("right edge");
        options.ContinuousScroll=false;Set("page",1);BuildRows();Snapshot("continuation");
        options.AllMembers=false;Set("detailGroup","g2");BuildRows();Snapshot("preview");
        Set("detailGroup",null);options.DefaultLayout=4;ClientSize=new Size(92,900);BuildRows();Snapshot("compact");
        options.DefaultLayout=2;options.Neighbours=4;ClientSize=new Size(280,900);
        Set("readingGroup","g3");BuildRows();Snapshot("reading");
        Set("readingGroup",null);Set("strip",Rectangle.Empty);
        options.DefaultLayout=3;options.AllMembers=true;options.RightSide=false;
        options.ContinuousScroll=true;
        Populate(24,1);Snapshot("singletons");
        Populate(25,3);Model.Pref.Rules.Custom.Add(new UserGroup{Key="g8",Name="Last"});
        Model.Pref.GroupOrder=new List<string>{"g8","removed","g4","g4","g1"};
        Model.Pref.WindowOrder["g4"]=new List<string>{"w13","removed","w13"};
        BuildRows();Snapshot("custom and missing order keys");
        Read<ListViewport>("viewport").Offset=205;BuildRows();Snapshot("scroll");
        Populate(0,1);Snapshot("empty");
    }
    [STAThread] static int Main(string[] args){
        try{
            string path=Path.GetFullPath(args[0]);
            if(Directory.Exists(path))return 1;
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path,"settings.json"),"{\"Language\":\"zh-CN\"}");
            Application.EnableVisualStyles();
            using(var form=new PaintCheck(path)){
                form.Timed(24,3);form.Timed(96,3);
                if(args.Length==1)form.CheckPictures();
                var result=new{product=typeof(ShelfForm).Assembly.GetName().Version.ToString(),form.scenarios,form.timings,form.hoverDamage,form.titleDamage};
                File.WriteAllText(Path.Combine(path,"paint.json"),new JavaScriptSerializer().Serialize(result));
                Console.WriteLine("PASS "+form.scenarios.Count+" render scenarios and "+form.timings.Count+" measurements");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 2;}
    }
}
