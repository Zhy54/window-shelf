// Run only on a staged trial on an isolated desktop. This never starts a fallback process.
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using WindowShelf;

internal class Probe {
    static int Main(string[] args) {
        var output=new List<object>();
        var file=Path.GetFullPath(args[0]);
        var folder=Path.GetDirectoryName(file);
        if(!File.Exists(Path.Combine(folder,"isolated-test.flag")))return 5;
        var cfg=new AppSettings{DeckZHome=true,DeckZWinX=true,DeckZPath=file};
        foreach(char ch in args[1]){
            bool right=ch=='X';
            var watch=Stopwatch.StartNew();
            int starts=0;
            var state=Delivery.Start;
            var result=DesktopEntry.Dispatch(cfg,right,true,info=>{starts++;return 1;},
                (entry,r)=>{state=DeckZLink.Send(entry,r);return state;});
            watch.Stop();
            output.Add(new{right=right,accepted=result,status=state.ToString(),fallback=starts,ms=Math.Round(watch.Elapsed.TotalMilliseconds,2)});
            Thread.Sleep(140);
        }
        File.WriteAllText(args[2],new JavaScriptSerializer().Serialize(output));
        return 0;
    }
}