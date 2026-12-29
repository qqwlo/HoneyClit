using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Local integration fixture for the installed browser, including when a normal
// Zen window is already open. Never filter or launch the original image here.
class TorZen
{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder buffer,int bytes,out int needed);
    static bool IsTestDesktop(){
        var buffer=new StringBuilder(160);int needed;
        return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,buffer,320,out needed)&&
               buffer.ToString().StartsWith("HoneyTorTest-",StringComparison.Ordinal);
    }
    static bool HasWindow(string path){
        foreach(var p in Process.GetProcessesByName("zen")){
            using(p)try{
                if(string.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)&&p.MainWindowHandle!=IntPtr.Zero)
                    return true;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        return false;
    }
    static void Check(bool value,string label){
        if(!value)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    static byte[] Read(Stream stream,int size){
        var b=new byte[size];
        for(int i=0;i<size;){int n=stream.Read(b,i,size-i);if(n==0)throw new EndOfStreamException();i+=n;}
        return b;
    }
    static void Send(Stream stream,params byte[] bytes){stream.Write(bytes,0,bytes.Length);}
    static void Serve(TcpListener server,string name,TorSocks gate,Func<bool> exited){
        var timer=System.Diagnostics.Stopwatch.StartNew();
        int other=0;
        while(timer.ElapsedMilliseconds<25000){
            if(exited())throw new IOException("Zen exited before the request");
            if(!server.Pending()){Thread.Sleep(30);continue;}
            using(var target=server.AcceptTcpClient()){
                target.ReceiveTimeout=4000;
                var stream=target.GetStream();
                Read(stream,3);Send(stream,5,0);
                var header=Read(stream,5);
                var host=Encoding.ASCII.GetString(Read(stream,header[4]));
                Read(stream,2);
                if(host!=name){other++;continue;}
                Check(header[1]==1&&header[3]==3,"Zen passes the original name through SOCKS5");
                Send(stream,5,0,0,1,127,0,0,1,0,0);
                var req=new StreamReader(stream).ReadLine();
                Check(req!=null&&req.StartsWith("GET /"),"HTTP request from the isolated profile");
                Send(stream,Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK"));
                gate.Route(0);
                Thread.Sleep(500);
                Check(!exited(),"Zen remains open after Tor goes offline");
                return;
            }
        }
        throw new TimeoutException("no HTTP request; other SOCKS requests "+other);
    }
    static int Main(string[] args){
        bool window=args.Length==1&&args[0]=="--window";
        if(window&&!IsTestDesktop())return 3;
        if(!FlowService.Admin()){Console.WriteLine("SKIP needs WFP privilege");return 2;}
        var path=TorPrograms.Installed().FirstOrDefault(p=>TorBrowserCopy.CanStage(p)&&Path.GetFileName(p)=="zen.exe");
        if(path==null){Console.WriteLine("SKIP no Zen");return 2;}
        var server=new TcpListener(IPAddress.Loopback,0);
        string dir=null;
        try{
            server.Start();
            using(var gate=new TorSocks(0))
            using(var end=new CancellationTokenSource(42000)){
                var done=new ManualResetEventSlim(false);
                var host="hc-"+Guid.NewGuid().ToString("N")+".invalid";
                gate.Route(((IPEndPoint)server.LocalEndpoint).Port);
                using(var zen=new TorProgram(path,gate.Port,b=>done.Set())){
                    zen.TestIsolate=true;
                    zen.TestHeadless=!window;
                    zen.TestUrl="http://"+host+"/";
                    zen.Start(end.Token);
                    dir=zen.TestFolder;
                    Check(zen.TestImage!=path&&zen.TestImage.StartsWith(dir),"different EXE path from the regular browser");
                    Serve(server,host,gate,()=>done.IsSet);
                    if(window)Check(SpinWait.SpinUntil(()=>HasWindow(zen.TestImage),8000),"separate Zen window visible on the test desktop");
                }
                Check(SpinWait.SpinUntil(()=>!Directory.Exists(dir),5000),"temporary copy and profile removed");
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+(e is InvalidOperationException||e is TimeoutException?e.Message:"launch/check failed"));return 1;}
        finally{server.Stop();}
    }
}
