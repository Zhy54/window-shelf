// Only hidden windows created in this process receive WM_CLOSE. No desktop hooks.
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

static class GroupCloseCheck {
    sealed class Probe:Form {
        public int requests;
        public WindowItem Item(string name,string group) {
            return new WindowItem {Handle=Handle,Pid=Native.Pid(Handle),Id=name,Group=group,
                App=group,Title=name,Display="fixture"};
        }
        protected override void WndProc(ref Message msg) {
            // Simulate an application that declines the close request.
            if(msg.Msg==0x10){requests++;return;}
            base.WndProc(ref msg);
        }
    }
    const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static ShelfForm view;
    static List<string> checks=new List<string>();
    static T Get<T>(string name){return (T)typeof(ShelfForm).GetField(name,flags).GetValue(view);}
    static void Set(string name,object value){typeof(ShelfForm).GetField(name,flags).SetValue(view,value);}
    static object Call(string name,params object[] args){return typeof(ShelfForm).GetMethod(name,flags).Invoke(view,args);}
    static List<ShelfRow> Rows {get{return Get<List<ShelfRow>>("rows");}}
    static Rectangle Close(ShelfRow row){return (Rectangle)Call("CloseRect",row);}
    static Point Center(Rectangle box){return new Point(box.Left+box.Width/2,box.Top+box.Height/2);}
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks.Add(name);}
    static void Mouse(string verb,Point p){
        Call("OnMouse"+verb,new MouseEventArgs(verb=="Move"?MouseButtons.None:MouseButtons.Left,1,p.X,p.Y,0));
    }
    static void Up(Point p){
        // Allow the real close path for this release only. The host has no scanner or tray.
        Set("testMode",false);
        try{Mouse("Up",p);}finally{Set("testMode",true);}
        Application.DoEvents();
    }
    static void Run(string dir,int mode,bool right,bool expanded,string scenario) {
        string name=scenario+"-"+mode+(right?"-right":"-left")+(expanded?"-expanded":"-folded");
        using(view=new ShelfForm(dir,true))
        using(var a=new Probe())using(var b=new Probe())using(var other=new Probe())using(var newcomer=new Probe()){
            var handle=view.Handle;
            var settings=Get<AppSettings>("settings");
            settings.CenterList=false;settings.DefaultLayout=mode;settings.RightSide=right;
            settings.GroupMode=expanded?GroupDisplay.Expanded:GroupDisplay.Folded;
            settings.EdgeClose=scenario=="edge";
            var x=a.Item("First","Alpha");var y=b.Item("Second","Alpha");var z=other.Item("Third","Other");
            view.Model.Windows=new List<WindowItem>{x,y,z};
            if(scenario=="custom"||scenario=="manual"){
                settings.GroupMode=GroupDisplay.Custom;
                var g=new UserGroup{Name="Custom"};
                view.Model.Pref.Rules.Put(g);
                view.Model.Pref.CustomDefaultOpen=!expanded;
                view.Model.Pref.CustomExceptions.Add(g.Key);
                x.Group=g.Key;
                if(scenario=="custom"){y.Group=g.Key;y.App="Another application";}
                else view.Model.Windows.Remove(y);
            }
            var extra=new List<Probe>();
            try {
                if(scenario=="page"){
                    for(int i=0;i<12;i++){var probe=new Probe();extra.Add(probe);view.Model.Windows.Add(probe.Item("More"+i,"Alpha"));}
                    Set("page",1);
                }
                view.ClientSize=new Size(mode==4||mode==2?92:280,400);
                view.BuildRows();
                var header=Rows.First(r=>r.Header);
                Mouse("Move",Center((Rectangle)Call("IconRect",header)));
                header=Rows.First(r=>r.Header);
                var button=Close(header);
                var p=Center(button);
                Mouse("Move",p);
                Check(!button.IsEmpty&&Get<int>("hover")>=0&&Rows[Get<int>("hover")].Header&&
                    Rows[(int)Call("Hit",p)].Header&&header.Inline==expanded,name+" / accessible group X");
                using(var image=new Bitmap(view.Width,view.Height)){
                    view.DrawToBitmap(image,view.ClientRectangle);
                    var ink=ShelfPalette.Parse(Get<ShelfPalette>("palette").CloseHover,"#A53841");
                    Check(image.GetPixel(p.X,p.Y).ToArgb()==ink.ToArgb(),name+" / painted close cross");
                    if(scenario=="all")image.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);
                }
                if(scenario=="child"){
                    var child=Rows.First(r=>r.Child);
                    p=Center(Close(child));Mouse("Move",p);
                }
                if(scenario=="body"){
                    var body=Center((Rectangle)Call("IconRect",header));
                    Mouse("Down",body);Mouse("Up",body);
                    Check(Rows.First(r=>r.Header).Inline!=expanded&&a.requests+b.requests==0,name+" / toggle preserved");
                    return;
                }
                if(scenario=="menu"){
                    using(var menu=(ContextMenuStrip)Call("MakeRowMenu",header)){
                        Set("testMode",false);
                        try{menu.Items[menu.Items.Count-1].PerformClick();}finally{Set("testMode",true);}
                    }
                    Application.DoEvents();
                }else{
                    Mouse("Down",p);
                    if(scenario=="cancel")p=Center((Rectangle)Call("IconRect",header));
                    if(scenario=="moved")view.Left+=5;
                    if(scenario=="othergroup"){x.Group=y.Group="Beta";view.BuildRows();}
                    if(scenario=="single"){view.Model.Windows.Remove(y);view.BuildRows();}
                    if(scenario=="changed"){
                        y.Group="Other";view.Model.Windows.Add(newcomer.Item("New","Alpha"));view.BuildRows();
                    }
                    if(scenario=="pid")y.Pid=-1;
                    Up(p);
                }
                bool cancel=new[]{"cancel","moved","othergroup","single"}.Contains(scenario);
                Check(a.requests==(cancel?0:1)&&b.requests==(cancel||scenario=="changed"||scenario=="child"||scenario=="pid"||scenario=="manual"?0:1)
                    &&other.requests==0&&newcomer.requests==0&&extra.All(v=>v.requests==1),name+" / exact WM_CLOSE recipients");
                if(scenario=="cancel")Check(Rows.First(r=>r.Header).Inline==expanded,name+" / no toggle");
            }finally{foreach(var v in extra)v.Dispose();}
        }
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();Directory.CreateDirectory(args[0]);
        try{
            foreach(bool right in new[]{false,true}){
                foreach(bool expanded in new[]{false,true}){
                    foreach(string op in new[]{"all","cancel","moved","changed","single","othergroup","pid","body","menu","custom","manual"})
                        Run(args[0],3,right,expanded,op);
                }
                Run(args[0],3,right,true,"child");Run(args[0],3,right,true,"page");
                foreach(int mode in new[]{1,2,4})Run(args[0],mode,right,false,"all");
                Run(args[0],1,right,false,"edge");
            }
            File.WriteAllText(Path.Combine(args[0],"group-close.json"),new JavaScriptSerializer().Serialize(new {passed=checks.Count,tests=checks}));
            Console.WriteLine("PASS "+checks.Count+" group-close checks");return 0;
        }catch(Exception ex){Console.Error.WriteLine("After "+checks.Count+": "+ex);return 1;}
    }
}
