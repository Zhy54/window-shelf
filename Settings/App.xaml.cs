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
        // An initial window keeps the XAML application alive while its owner connects.
        // It remains unactivated until a valid owner supplies its first state.
        shell=new Shell();
        shell.Closed+=delegate {client?.Dispose();shell=null;};
        Receive(argv[1]);
    }
    async void Receive(string name){
        try {
            client=new Client(name);
            await client.Connect();
            var first=await client.Next();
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
        }catch{shell?.Terminate();}
    }
}
