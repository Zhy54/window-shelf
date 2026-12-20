// Render the built app's controls with synthetic window data. Never enumerate the desktop.
using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

class RenderExamples {
    const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static object Get(object obj, string key) { return obj.GetType().GetField(key, Flags).GetValue(obj); }
    static void Set(object obj, string key, object value) { obj.GetType().GetField(key, Flags).SetValue(obj, value); }
    static void Run(object obj, string name, params object[] args) {
        obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
    }
    static Bitmap Letter(string letter, string color) {
        var icon = new Bitmap(32,32);
        using (var g = Graphics.FromImage(icon))
        using (var font = new Font("Segoe UI", 19, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var fill = new SolidBrush(ColorTranslator.FromHtml(color)))
        using (var format = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center }) {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(fill,0,0,31,31);
            g.DrawString(letter,font,Brushes.White,new RectangleF(0,0,31,30),format);
        }
        return icon;
    }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var app = Assembly.LoadFile(Path.GetFullPath(args[0]));
        var folder = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(folder);
        foreach (var lang in new[]{"en","zh-CN"}) {
            bool zh = lang=="zh-CN";
            string dir = Path.Combine(Path.GetTempPath(), "ShelfExample-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var settings = Path.Combine(dir,"settings.json");
            try {
                File.WriteAllText(settings,"{\"Language\":\""+lang+"\",\"CenterList\":false,\"CustomGroups\":true}");
                using (var f = (Form)Activator.CreateInstance(app.GetType("WindowShelf.ShelfForm"),new object[]{dir,true})) {
                    var model=Get(f,"Model");
                    var pref=Get(model,"Pref");
                    Set(pref,"Pinned",true);
                    ((IList)Get(pref,"CustomExceptions")).Add("N");
                    var windows=(IList)Get(model,"Windows");
                    Action<string,string,string,string[]> group=(id,color,name,titles)=>{
                        ((IList)Get(pref,"GroupOrder")).Add(id);
                        foreach(var title in titles){
                            var w=Activator.CreateInstance(app.GetType("WindowShelf.WindowItem"));
                            Set(w,"Group",id); Set(w,"App",name); Set(w,"Id",id+windows.Count);
                            Set(w,"Handle",new IntPtr(100+windows.Count));
                            Set(w,"Title",title); Set(w,"Icon",Letter(id,color)); windows.Add(w);
                        }
                    };
                    group("M","#3F6688","Mail",new[]{zh?"收件箱":"Inbox"});
                    group("F","#9E601B",zh?"文件夹":"Folders",zh?new[]{"文档","下载","图片"}:new[]{"Documents","Downloads","Pictures"});
                    group("N","#16776E",zh?"笔记":"Notes",zh?new[]{"项目计划","会议纪要"}:new[]{"Project plan","Minutes"});
                    group("B","#655390","Browser",new[]{zh?"参考资料":"Reference"});
                    group("C","#455873","Calendar",new[]{zh?"本周日程":"This week"});
                    f.ClientSize=new Size(300,34+8*44);
                    Run(f,"BuildRows");
                    Run(f,"Snapshot",folder,"pinned-"+lang);
                    Run(f,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,44,100,0));
                    Run(f,"Snapshot",folder,"hover-"+lang);
                    foreach(var w in windows)((Bitmap)Get(w,"Icon")).Dispose();
                }
            } finally {
                File.Delete(settings);
                if(Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
            }
        }
    }
}
