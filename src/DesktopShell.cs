using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace WindowShelf {
// Use the interactive desktop's Shell, never a Shell instance in the elevated
// shelf, to start ordinary applications. The DeckZ relay checks its own token
// before it can read a path or launch a process.
internal static class DesktopShell {
    const int SWC_DESKTOP=8, SWFO_NEEDDISPATCH=1;
    static object Desktop() {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
        dynamic windows=shell.Windows();
        object location=0,unused=null;
        int hwnd;
        dynamic desktop=windows.FindWindowSW(ref location,ref unused,SWC_DESKTOP,out hwnd,SWFO_NEEDDISPATCH);
        if(desktop==null||hwnd==0)throw new InvalidOperationException();
        return desktop.Document.Application;
    }
    internal static void Open(string path,string args,string folder) {
        dynamic desktop=Desktop();
        desktop.ShellExecute(path,args,folder,"open",1);
    }
    internal static bool StartDeck(bool right) {
        // Called from a worker. Shell automation requires an STA.
        bool started=false;
        var thread=new Thread(new ThreadStart(delegate {
            try {
                Open(Application.ExecutablePath,right?"--deck-winx":"--deck-home",Application.StartupPath);
                started=true;
            } catch { /* No direct elevated launch on failure. */ }
        }));
        thread.IsBackground=true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return !thread.Join(5000)||started;
    }
    internal static void OpenDocument(string path) {
        if(ShelfPolicy.Standard()) {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
        } else Open(path,"",Path.GetDirectoryName(path));
    }
}
}
