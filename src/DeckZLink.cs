using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace WindowShelf {
enum Delivery { Start, Handled, Native, Unconfirmed }

static class DeckZLink {
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint id);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint id);

    // Match the selected installation only. Other versions keep their normal launch path.
    internal static Delivery Send(ProcessStartInfo entry,bool right) {
        bool sent=false;
        try {
            var flag=new FileInfo(Path.Combine(entry.WorkingDirectory,"deckz-shelf-v1.flag"));
            if(!flag.Exists||flag.Length!=10)return Delivery.Start;
            string version=File.ReadAllText(flag.FullName);
            bool stable=version=="Stable1024";
            if(!stable&&version!="Beta1024.3"&&version!="Beta1024.4"&&version!="Beta1024.5"&&version!="Beta1024.6")return Delivery.Start;
            string app=Path.GetFullPath(Path.Combine(entry.WorkingDirectory,"app"));
            bool marked=File.Exists(Path.Combine(app,"deckz-test-profile"));
            if(!stable&&!marked)return Delivery.Start;
            string instance;
            using(var hash=SHA256.Create())
                instance=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(app.ToUpperInvariant())),0,8).Replace("-","");
            int session;
            using(var self=Process.GetCurrentProcess())session=self.SessionId;
            string suffix="."+version+"."+instance;
            if(stable) {
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                suffix=marked?".Trial."+instance:
                    (File.Exists(Path.Combine(local,"DeckZ","profile-binding.txt"))?".Personal":"");
            }
            string name="Local.Zhy54.DeckZ.Show"+suffix+"."+session;
            using(var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)) {
                pipe.Connect(45);
                uint pid;
                if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid))return Delivery.Start;
                using(var target=Process.GetProcessById((int)pid))
                    if(target.SessionId!=session||!String.Equals(target.MainModule.FileName,Path.Combine(app,"DeckZ.exe"),StringComparison.OrdinalIgnoreCase))
                        return Delivery.Start;
                AllowSetForegroundWindow(pid);
                sent=true;
                pipe.WriteByte(right?(byte)0x42:(byte)0x41);
                var buffer=new byte[1];
                var read=pipe.ReadAsync(buffer,0,1);
                if(!read.Wait(1650)||read.Result!=1)return Delivery.Unconfirmed;
                switch(buffer[0]) {
                    case 1:return Delivery.Handled;
                    case 2:return Delivery.Start;
                    case 3:return Delivery.Native;
                    default:return Delivery.Unconfirmed;
                }
            }
        } catch {
            // On uncertain delivery never start another copy over the pending action.
            return sent?Delivery.Unconfirmed:Delivery.Start;
        }
    }
}
}
