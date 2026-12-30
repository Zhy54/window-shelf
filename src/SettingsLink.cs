using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace WindowShelf {
internal sealed class SettingsLink {
    readonly AnonymousPipeServerStream inputPipe=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
    readonly AnonymousPipeServerStream outputPipe=new AnonymousPipeServerStream(PipeDirection.Out,HandleInheritability.Inheritable);
    readonly SettingsService service;
    readonly BlockingCollection<string> outgoing=new BlockingCollection<string>();
    readonly Action<Action> dispatch;
    readonly Action<Exception> stopped;
    internal bool IsDisposed{get;private set;}
    public SettingsLink(SettingsService service,Action<Action> dispatch,Action<Exception> stopped) {
        this.dispatch=dispatch;this.stopped=stopped;this.service=service;
    }
    public void Start(string executable) {
        try {
            Post(service.Initial());
            string handles=outputPipe.GetClientHandleAsString()+","+inputPipe.GetClientHandleAsString();
            var start=new ProcessStartInfo(executable,handles){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(executable),CreateNoWindow=true};
            using(var p=Process.Start(start)){if(p==null)throw new IOException(L.T("editLost"));}
            inputPipe.DisposeLocalCopyOfClientHandle();outputPipe.DisposeLocalCopyOfClientHandle();
            Listen();
        } catch {Close();throw;}
    }
    async void Listen() {
        Exception error=null;
        try {
            await Task.Run(delegate{
                var writer=Task.Run(delegate {
                    try {
                        var output=new StreamWriter(outputPipe,new UTF8Encoding(false)){AutoFlush=true};
                        foreach(var msg in outgoing.GetConsumingEnumerable())output.WriteLine(msg);
                    }catch(IOException){inputPipe.Dispose();}catch(ObjectDisposedException){}
                });
                var input=new StreamReader(inputPipe,Encoding.UTF8);
                if(input.ReadLine()!="ShelfSettings.ready")throw new IOException(L.T("editLost"));
                while(true){
                    var text=input.ReadLine();if(text==null)break;
                    var request=service.Json.Deserialize<Request>(text);
                    if(request.Action=="readStartup"||request.Action=="saveStartup"){
                        // Task Scheduler and the consent dialog must never block the shelf UI.
                        var result=ShelfStartup.Handle(request);
                        dispatch(delegate {if(!IsDisposed)Post(result);});
                    } else dispatch(delegate {
                        if(!IsDisposed)Post(service.Receive(request));
                    });
                }
            });
        }catch(Exception ex){if(!IsDisposed)error=ex;}
        if(!IsDisposed){Close();stopped(error);}
    }
    void Post(Packet packet){if(!IsDisposed)outgoing.Add(service.Json.Serialize(packet));}
    public void Show(string key,WindowItem window,bool remove) {
        var packet=service.Groups(remove?"delete":"show");
        packet.Key=key;packet.Assign=window==null?"":window.Id;Post(packet);
    }
    public void RefreshGroups(){if(!IsDisposed)Post(service.UpdatedGroups());}
    public void PushChange(string old,string current){if(!IsDisposed)Post(service.Changed(old,current));}
    public void Close(){
        if(IsDisposed)return;
        IsDisposed=true;
        outgoing.CompleteAdding();outputPipe.Dispose();inputPipe.Dispose();
    }
}
partial class ShelfForm {
    internal static MonitorItem[] ScreenList(){
        var screens=Screen.AllScreens.OrderByDescending(s=>s.Primary).ToArray();
        var ids=screens.Select(s=>s.DeviceName).ToArray();
        return screens.Select(s=>new MonitorItem{Id=s.DeviceName,Tag=TaskViews.ScreenTag(s.DeviceName,ids),Primary=s.Primary,Label=ScreenLabel(s)}).ToArray();
    }
    void OpenEditor(string key,WindowItem assign,bool remove=false){
        if(testMode)return;
        try {
            if(settingsForm==null||settingsForm.IsDisposed){
                string folder=Path.GetDirectoryName(statePath);
                var service=new SettingsService(folder,Model.Pref,ReloadSettings,()=>Regroup(false),
                    id=>allWindows.Any(x=>x.Id==id&&IsCurrentWindow(x)),ScreenList,
                    ()=>allWindows.Select(GroupRules.Application).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s=>s).ToArray());
                service.PersistGroups=next=>LocalFile.Save(statePath,File.Exists(statePath)?File.ReadAllText(statePath):null,
                    service.Json.Serialize(next));
                service.OpenLanguages=()=>DesktopShell.OpenDocument(L.PrepareDirectory(folder));
                settingsForm=new SettingsLink(service,act=>BeginInvoke(act),err=>{
                    if(err!=null&&!IsDisposed)MessageBox.Show(L.T("openSettingsError")+err.Message,ShelfPolicy.Name,MessageBoxButtons.OK,MessageBoxIcon.Error);
                });
                settingsForm.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Settings","ShelfSettings.exe"));
            }
            settingsForm.Show(key,assign,remove);
        }catch(Exception ex){MessageBox.Show(L.T("openSettingsError")+ex.Message,ShelfPolicy.Name,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
}
