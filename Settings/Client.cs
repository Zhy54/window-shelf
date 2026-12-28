using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
namespace WindowShelf;

internal sealed class Client : IDisposable {
    internal static readonly JsonSerializerOptions Json=new(){IncludeFields=true};
    readonly AnonymousPipeClientStream input,output;
    StreamReader reader;
    StreamWriter writer;
    public Client(string name) {
        var pair=name.Split(',');
        if(pair.Length!=2||!long.TryParse(pair[0],out long first)||!long.TryParse(pair[1],out long second)||
            first<=0||second<=0||first==second)throw new InvalidDataException();
        input=new AnonymousPipeClientStream(PipeDirection.In,pair[0]);
        output=new AnonymousPipeClientStream(PipeDirection.Out,pair[1]);
        NoInheritance(input);NoInheritance(output);
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetHandleInformation(Microsoft.Win32.SafeHandles.SafePipeHandle handle,uint mask,uint value);
    static void NoInheritance(PipeStream pipe){
        if(!SetHandleInformation(pipe.SafePipeHandle,1,0))throw new IOException();
    }
    public Task Connect(){
        reader=new StreamReader(input,Encoding.UTF8);
        writer=new StreamWriter(output,new UTF8Encoding(false)){AutoFlush=true};
        return Task.CompletedTask;
    }
    public async Task<Packet> Next(){
        string line=await reader.ReadLineAsync();
        if(line==null)throw new EndOfStreamException();
        return JsonSerializer.Deserialize<Packet>(line,Json)??throw new InvalidDataException();
    }
    public void Send(Request r){writer.WriteLine(JsonSerializer.Serialize(r,Json));}
    public void Ready(){writer.WriteLine("ShelfSettingsBeta114_10.ready");}
    public void Dispose(){input.Dispose();output.Dispose();}
}
