using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

class TorLive
{
    static async Task<bool> Onion(int port,string name,CancellationToken cancel){
        using(var stop=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
        stop.CancelAfter(85000);
        using(var client=await TorSocks.Open(port,name,80,stop.Token))
        using(stop.Token.Register(client.Close)){
            Console.WriteLine("Onion SOCKS connection established");
            var data=System.Text.Encoding.ASCII.GetBytes("GET / HTTP/1.0\r\nHost: "+name+"\r\nConnection: close\r\n\r\n");
            var network=client.GetStream();
            await network.WriteAsync(data,0,data.Length);
            using(var text=new StreamReader(network)){
                var header=await text.ReadLineAsync();
                return header!=null&&System.Text.RegularExpressions.Regex.IsMatch(header,@"^HTTP/1\.[01] [23]\d\d ");
            }
        }
        }
    }
    static async Task<bool> Exercise(string mode){
        using(var timeout=new CancellationTokenSource(300000))
        using(var gate=new TorSocks(0)){
            var timer=Stopwatch.StartNew();
            var online=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var app=new TorSession(gate,v=>{
                Console.WriteLine("{0,3}s {1} {2} {3}%",timer.ElapsedMilliseconds/1000,v.Transport,v.Stage,v.Percent);
                if(v.Stage=="torOnline")online.TrySetResult(true);
            });
            var seen=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>();
            app.Diagnostic=category=>{if(seen.TryAdd(category,true))Console.WriteLine("Warning category: "+category);};
            string lines="";
            if(mode=="webtunnel"){
                try{lines=await TorBridges.Request(mode,timeout.Token);}
                catch(Exception e){Console.WriteLine("Moat "+e.GetType().Name);}
            }
            var run=app.Run(mode,lines,timeout.Token);
            bool valid=false;
            try{
                if(await Task.WhenAny(run,online.Task)!=online.Task){
                    Console.WriteLine("Connection result "+await run);
                }else{
                    valid=await TorSocks.Verify(gate.Port,timeout.Token);
                    Console.WriteLine("Tor Project HTTPS through public SOCKS5 "+valid);
                    bool onion=false;
                    foreach(var name in new[]{
                        "2gzyxa5ihm7nsggfxnu52rck2vv4rvmdlkiu3zzui5du4xyclen53wid.onion",
                        "rzuwtpc4wb3xdzrj3yeajsvm3fkq4vbeubm2tdxaqruzzzgs5dwemlad.onion"}){
                        try{onion=await Onion(gate.Port,name,timeout.Token);}
                        catch(Exception e){Console.WriteLine("Onion probe "+e.GetType().Name);}
                        if(onion||timeout.IsCancellationRequested||run.IsCompleted)break;
                    }
                    Console.WriteLine("Tor Project onion through public SOCKS5 "+onion);
                    valid&=onion;
                }
            }catch(Exception e){
                valid=false;
                Console.WriteLine("Online check "+e.GetType().Name);
            }finally{timeout.Cancel();}
            {
                var result=await run;
                Console.WriteLine("Session ended "+result);
                bool rejected=false;
                try{using(await TorSocks.Open(gate.Port,"example.com",443,CancellationToken.None)){}}
                catch(IOException){rejected=true;}catch(SocketException){rejected=true;}
                Console.WriteLine("Disconnected SOCKS5 rejected new traffic "+rejected);
                if(!rejected)throw new Exception("socket remained open");
            }
            return valid;
        }
    }
    static int Main(string[] args){
        if(args.Length!=1||Array.IndexOf(TorOptions.Modes,args[0])<0)return 2;
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTorLive-"+Guid.NewGuid().ToString("N"));
        try{return Exercise(args[0]).GetAwaiter().GetResult()?0:1;}
        catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
        finally{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);}
    }
}
