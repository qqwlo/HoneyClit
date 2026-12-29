using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Optional integration test. Supply an isolated copy of the Chromium Headless
// Shell named chromium.exe. Never use an installed or open browser for this test.
class TorBrowser
{
    static byte[] Receive(Stream stream,int size){
        var bytes=new byte[size];int at=0;
        while(at<size){int n=stream.Read(bytes,at,size-at);if(n==0)throw new EndOfStreamException();at+=n;}
        return bytes;
    }
    static void Check(bool value,string label){
        if(!value)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    static void Write(Stream stream,params byte[] bytes){stream.Write(bytes,0,bytes.Length);}
    static void Serve(TcpListener fake,TcpListener direct,TorSocks gate,string host){
        DateTime until=DateTime.UtcNow.AddSeconds(15);
        while(DateTime.UtcNow<until){
            if(!fake.Pending()){Thread.Sleep(30);continue;}
            using(var target=fake.AcceptTcpClient()){
                target.ReceiveTimeout=4000;
                var stream=target.GetStream();
                Receive(stream,3);Write(stream,5,0);
                var header=Receive(stream,5);
                var name=Encoding.ASCII.GetString(Receive(stream,header[4]));
                Receive(stream,2);
                if(name!=host)continue;
                Check(header[1]==1&&header[3]==3,"Chromium sends original name over SOCKS5");
                Write(stream,5,0,0,1,127,0,0,1,0,0);
                using(var request=new StreamReader(stream)){
                    var line=request.ReadLine();
                    Check(line!=null&&line.StartsWith("GET /"),"HTTP request reached fixture");
                    string trap="http://127.0.0.1:"+((IPEndPoint)direct.LocalEndpoint).Port+"/bypass";
                    string html="<html><body>ok<script>setTimeout(()=>location.href='"+trap+"',850)</script></body></html>";
                    Write(stream,Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: "+html.Length+"\r\nConnection: close\r\n\r\n"+html));
                }
            }
            Thread.Sleep(260);
            gate.Route(0);
            Thread.Sleep(1800);
            Check(!direct.Pending(),"no direct fallback after disconnect");
            return;
        }
        throw new TimeoutException("no HTTP request");
    }
    static async Task Loss(string exe,TorSession tor,Task<string> run,TorSocks gate,CancellationToken cancel){
        Check(SpinWait.SpinUntil(()=>!TorPrograms.Busy(exe),4500),"first test browser closed");
        using(var browser=new TorProgram(exe,gate.Port,t=>{}))
        using(var active=await TorSocks.Open(gate.Port,"check.torproject.org",443,cancel)){
            var input=active.GetStream();
            browser.TestUrl="about:blank";browser.Start(cancel);
            await Task.Delay(750);
            Check(TorPrograms.Busy(exe),"test browser open at time of interruption");
            tor.CloseTestJob();
            Check(await Task.WhenAny(run,Task.Delay(9000))==run&&await run=="torLost","unexpected core exit was reported");
            bool closed=false;
            try{
                var read=input.ReadAsync(new byte[1],0,1);
                closed=await Task.WhenAny(read,Task.Delay(1500))==read&&await read==0;
            }catch(IOException){closed=true;}catch(ObjectDisposedException){closed=true;}
            Check(closed,"existing tunnel stream stopped");
            bool refused=false;
            try{using(await TorSocks.Open(gate.Port,"example.invalid",80,cancel)){}}
            catch(IOException){refused=true;}catch(SocketException){refused=true;}
            Check(refused&&TorPrograms.Busy(exe),"SOCKS stayed closed with the filtered browser still open");
        }
    }
    static async Task Live(string exe){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTorBrowser-"+Guid.NewGuid().ToString("N"));
        try{
            using(var gate=new TorSocks(0))
            using(var end=new CancellationTokenSource(205000)){
                var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var tor=new TorSession(gate,v=>{if(v.Stage=="torOnline")ready.TrySetResult(true);});
                var run=tor.Run("snowflake","",end.Token);
                bool result=false;
                try{
                    if(await Task.WhenAny(run,ready.Task)==ready.Task){
                        Console.WriteLine("Snowflake connected");
                        using(var browser=new TorProgram(exe,gate.Port,t=>{})){
                            browser.TestUrl="--dump-dom https://check.torproject.org/api/ip";
                            browser.Start(end.Token);
                            Console.WriteLine("Browser started");
                            var check=browser.TestExitCheck;
                            result=await Task.WhenAny(check,run,Task.Delay(50000))==check&&await check;
                            Console.WriteLine("Tor check "+result);
                        }
                        Console.WriteLine("Browser released");
                        if(result)await Loss(exe,tor,run,gate,end.Token);
                    }
                }finally{end.Cancel();}
                Console.WriteLine("Session ended "+await run);
                Check(result,"Chromium reached Tor Project through Tor with the Windows filter enabled");
            }
        }finally{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);}
    }
    static int Main(string[] args){
        using(var user=WindowsIdentity.GetCurrent())
            if(!new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator))return 2;
        if(args.Length<1||Path.GetFileName(args[0])!="chromium.exe"||!Path.GetFullPath(args[0]).StartsWith(Path.GetFullPath("build/TorBrowserFixture/"),StringComparison.OrdinalIgnoreCase))return 2;
        var fake=new TcpListener(IPAddress.Loopback,0);
        var direct=new TcpListener(IPAddress.Loopback,0);
        try{
            if(args.Length==2&&args[1]=="--live"){Live(args[0]).GetAwaiter().GetResult();return 0;}
            fake.Start();direct.Start();
            using(var gate=new TorSocks(0)){
                bool closed=false;
                string dir=null;
                using(var browser=new TorProgram(args[0],gate.Port,t=>closed=true)){
                    gate.Route(((IPEndPoint)fake.LocalEndpoint).Port);
                    string name="tor-"+Guid.NewGuid().ToString("N")+".invalid";
                    browser.TestUrl="http://"+name+"/";
                    browser.Start(CancellationToken.None);
                    dir=browser.TestFolder;
                    Check(Directory.Exists(dir),"temporary browser profile created");
                    Serve(fake,direct,gate,name);
                    Check(!closed&&TorPrograms.Busy(args[0]),"isolated test browser still open with blocked route");
                }
                Check(closed&&SpinWait.SpinUntil(()=>!Directory.Exists(dir)&&!TorPrograms.Busy(args[0]),3500),"temporary profile and processes removed");
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);return 1;}
        finally{fake.Stop();direct.Stop();}
    }
}
