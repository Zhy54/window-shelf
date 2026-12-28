// A never-shown ShelfForm in test mode. No hooks, taskbar, tray, desktop scans or real state.
using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;
using WindowShelf;

internal class IdleCheck {
    [STAThread] static int Main(string[] args) {
        var dir=Path.GetFullPath(args[0]);
        if(Directory.Exists(dir))return 1;
        Directory.CreateDirectory(dir);
        var json=new JavaScriptSerializer();
        using(var form=new ShelfForm(dir,true)){
            var items=new List<WindowItem>();
            for(int i=0;i<24;i++)items.Add(new WindowItem{Id=i.ToString(),Handle=new IntPtr(i+1),Display="Test",Title="Task "+i,Group="group"+(i/3),App="App "+(i/3)});
            form.Model.Windows=items;
            form.ClientSize=new System.Drawing.Size(280,900);
            var changes=new CatalogChanges();
            changes.Compare(items,"Test");
            for(int i=0;i<20;i++){form.BuildRows();changes.Compare(items,"Test");}
            var elapsed=new List<object>();
            for(int i=0;i<4;i++){
                bool delta=i==1||i==2;
                int count=0;
                var clock=Stopwatch.StartNew();
                for(int tick=0;tick<1000;tick++)
                    if(!delta || changes.Compare(items,"Test").Layout){form.BuildRows();count++;}
                clock.Stop();
                elapsed.Add(new {compare=delta,rebuilds=count,ms=clock.Elapsed.TotalMilliseconds});
            }
            var file=Path.Combine(dir,"status.json");
            string last="";
            var writes=new List<int>();
            var watch=Stopwatch.StartNew();
            for(int i=0;i<19;i++){
                while(watch.ElapsedMilliseconds<i*1876)Thread.Sleep((int)Math.Max(1,i*1876-watch.ElapsedMilliseconds));
                form.WriteStatus();
                var now=File.ReadAllText(file);
                if(now!=last)writes.Add(i);
                last=now;
            }
            int duration=(int)watch.ElapsedMilliseconds;
            items[0].Alias="fixture";
            form.BuildRows();
            form.ClientSize=new System.Drawing.Size(281,901);
            form.WriteStatus();
            bool changed=File.ReadAllText(file)!=last;
            var result=new{samples=19,elapsedMs=duration,writes=writes,immediateResize=changed,windows=items.Count,layout=elapsed};
            Console.WriteLine(json.Serialize(result));
            File.WriteAllText(Path.Combine(dir,"idle.json"),json.Serialize(result));
            return writes.Count==2&&writes[0]==0&&changed?0:2;
        }
    }
}