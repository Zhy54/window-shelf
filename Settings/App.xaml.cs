using System;
using System.IO;
using System.Security.Principal;
using Microsoft.UI.Xaml;
namespace WindowShelf;
public partial class App:Application {
    Shell shell;
    Client client;
    public App(){InitializeComponent();}
    protected override void OnLaunched(LaunchActivatedEventArgs args) {
        var argv=Environment.GetCommandLineArgs();
        using var user=WindowsIdentity.GetCurrent();
        if(argv.Length!=2||user.IsSystem||new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)){Exit();return;}
        // Decode the initial pipe state while WinUI constructs the hidden shell.
        try{client=new Client(argv[1]);}catch{Exit();return;}
        var loading=System.Threading.Tasks.Task.Run(async ()=>{
            await client.Connect();
            return await client.Next();
        });
        // An initial window keeps the XAML application alive while its owner connects.
        // It remains unactivated until a valid owner supplies its first state.
        shell=new Shell();
        shell.Closed+=delegate {client?.Dispose();shell=null;};
        Receive(loading);
    }
    async void Receive(System.Threading.Tasks.Task<Packet> loading){
        try {
            var first=await loading;
            if(first.Kind!="init")throw new InvalidDataException();
            shell.Update(client,first);
            client.Ready();
            while(shell!=null){
                var packet=await client.Next();
                if(shell!=null){
                    try {shell.Update(client,packet);}
                    catch(Exception ex){shell.Failure(ex);}
                }
            }
        }catch{shell?.Disconnected();}
    }
}
