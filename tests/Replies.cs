// Only an isolated scratch responder and its caller. Never runs either real app.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using WindowShelf;

static class Replies {
    static int Main(string[] args) {
        try{return Check(args);}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);return 3;}
    }
    static int Check(string[] args) {
        if(args[0]=="host"){
            using(var server=new NamedPipeServerStream(args[1],PipeDirection.InOut,1)){
                // The peer renames this marker as soon as it appears.
                File.WriteAllText("ready.tmp","1");
                File.Move("ready.tmp","ready");
                server.WaitForConnection();
                int request=server.ReadByte();
                if(args[2]=="wrong")return request<0?0:1;
                if(request!=0x42)return 2;
                if(args[2]=="delay")Thread.Sleep(2050);
                else if(args[2]!="drop")server.WriteByte(Byte.Parse(args[2]));
            }
            return 0;
        }
        string dir=Path.GetFullPath(args[0]);
        string child=Path.Combine(dir,"app");
        if(Directory.Exists(dir))return 7;
        Directory.CreateDirectory(child);
        File.WriteAllText(Path.Combine(child,"deckz-test-profile"),"");
        File.WriteAllText(Path.Combine(dir,"deckz-show-v2.flag"),"");
        File.WriteAllText(Path.Combine(dir,"deckz-shelf-v1.flag"),"Beta1024.6");
        string outer=Path.Combine(dir,"DeckZ.exe");
        File.WriteAllText(outer,"");
        var profile=new AppSettings{DeckZHome=true,DeckZWinX=true,DeckZPath=outer};
        var me=Assembly.GetExecutingAssembly().Location;
        var product=typeof(DesktopEntry).Assembly.Location;
        File.Copy(product,Path.Combine(child,Path.GetFileName(product)));
        var test=Path.Combine(child,"DeckZ.exe");
        File.Copy(me,test);
        File.Copy(me,Path.Combine(child,"unexpected.exe"));
        string signal;
        using(var sha=SHA256.Create())using(var self=Process.GetCurrentProcess())
            signal="Local.Zhy54.DeckZ.Show.Beta1024.6."+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(child.ToUpperInvariant())),0,8).Replace("-","")+"."+self.SessionId;
        foreach(var state in new[]{"1","2","3","127","drop","delay","wrong"}) {
            var ready=Path.Combine(child,"ready");
            var info=new ProcessStartInfo(state=="wrong"?Path.Combine(child,"unexpected.exe"):test,"host "+signal+" "+state){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=child};
            using(var proc=Process.Start(info)) {
                try{
                    for(int i=0;i<300&&!File.Exists(ready);i++)Thread.Sleep(10);
                    if(!File.Exists(ready))throw new Exception("server not ready");
                    File.Move(ready,ready+state);
                    int starts=0;
                    var observed=Delivery.Start;
                    var watch=Stopwatch.StartNew();
                    var result=DesktopEntry.Dispatch(profile,true,true,start=>{starts++;return 0;},
                        (entry,right)=>{observed=DeckZLink.Send(entry,right);return observed;});
                    watch.Stop();
                    var expected=state=="1"?Delivery.Handled:state=="2"||state=="wrong"?Delivery.Start:
                        state=="3"?Delivery.Native:Delivery.Unconfirmed;
                    if(observed!=expected||starts!=(expected==Delivery.Start?1:0)||result!=(expected!=Delivery.Native))
                        throw new Exception("Unexpected "+state+" "+observed+" "+starts+" "+result);
                    if(!proc.WaitForExit(4500)||proc.ExitCode!=0)throw new Exception("responder error");
                    Console.WriteLine("PASS "+state+" -> "+observed+" starts="+starts+" ms="+watch.ElapsedMilliseconds);
                }finally{if(!proc.HasExited)proc.Kill();}
            }
        }
        return 0;
    }
}
