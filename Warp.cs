using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Engine
{
    WarpProcess warp;
    static Map WarpOutbound(int port,string pass){
        return new Map{{"type","socks"},{"tag","via"},{"server","127.0.0.1"},{"server_port",port},
            {"version","5"},{"username","honey"},{"password",pass},{"udp_over_tcp",true}};
    }
    public async Task<bool> MeasureWarp(Node n,CancellationToken cancel){
        var watch=Stopwatch.StartNew();
        bool ok=await Internet(cancel)==true;
        cancel.ThrowIfCancellationRequested();
        n.RecordDelay(ok?Math.Max(1,(int)watch.ElapsedMilliseconds):0);
        return ok;
    }
    public sealed class WarpReply {
        public string Error{get;set;} public string Config{get;set;} public string Host{get;set;}
        public bool IPv6{get;set;} public string IP{get;set;} public int Port{get;set;}
    }
    public sealed class WarpProcess:IDisposable {
        public Process Process;
        Microsoft.Win32.SafeHandles.SafeFileHandle job;
        public bool Live{get{return Process!=null&&!Process.HasExited;}}
        public async Task<WarpReply> Run(object request,CancellationToken cancel){
            var file=Base+"HoneyWarp.exe";
            using(var guard=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                await Task.Run(()=>Verify("HoneyWarp.exe","EA45DAF59DF5A64B573E48F3F17A1DB2BBAEF039715DEBD76DF991858AE1B320"));
                cancel.ThrowIfCancellationRequested();
                Process=System.Diagnostics.Process.Start(new ProcessStartInfo(file){
                    WorkingDirectory=Base,CreateNoWindow=true,UseShellExecute=false,
                    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true});
                job=AttachChild(Process);
            }
            Process.BeginErrorReadLine();
            var bytes=Encoding.UTF8.GetBytes(Store.Json(request)+"\n");
            await Process.StandardInput.BaseStream.WriteAsync(bytes,0,bytes.Length,cancel);
            Process.StandardInput.Close();
            var read=Process.StandardOutput.ReadLineAsync();
            if(await Task.WhenAny(read,Task.Delay(26000,cancel))!=read){cancel.ThrowIfCancellationRequested();throw new TimeoutException();}
            var line=await read;
            if(string.IsNullOrEmpty(line))throw new IOException();
            return Store.Parse<WarpReply>(line);
        }
        public void Dispose(){
            if(job!=null)job.Dispose();
            if(Process!=null)Process.Dispose();
        }
    }
}
