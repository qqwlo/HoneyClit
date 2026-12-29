using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

// Exercise the real TUN route and DNS rules with loopback inbounds. Never
// create an adapter, change the machine proxy, or dial an external host.
partial class Engine {
    internal async Task<int[]> TestTorPath(int gate,CancellationToken cancel){
        Prepare();
        int http=FreePort(),dns=FreePort(),udp=FreePort();
        var cfg=TorConfig(TorSystem.Tunnel,gate,http,Api,secret);
        cfg["inbounds"]=new object[]{
            new{type="http",listen="127.0.0.1",listen_port=http},
            new{type="direct",network="udp",listen="127.0.0.1",listen_port=dns,override_address="1.1.1.1",override_port=53},
            new{type="direct",network="udp",listen="127.0.0.1",listen_port=udp,override_address="1.1.1.1",override_port=443}
        };
        await LaunchCore(cfg,()=>{},cancel);
        return new[]{http,dns,udp};
    }
}

class TorSystemTest {
    static void Check(bool success,string what){
        if(!success)throw new InvalidOperationException(what);
        Console.WriteLine("OK "+what);
    }
    static void Configurations(){
        foreach(var mode in new[]{TorSystem.Proxy,TorSystem.Tunnel}){
            var cfg=Engine.TorConfig(mode,21375,21376,21377,"fixture");
            try{Engine.Check(cfg);}
            catch(FormatException){File.WriteAllText("build/tor-check-"+mode+".json",Store.Json(cfg),new System.Text.UTF8Encoding(false));throw;}
            var routes=(Map)cfg["route"];
            var paths=(List<Map>)cfg["outbounds"];
            var rules=(List<Map>)routes["rules"];
            Check((string)routes["final"]=="onion"&&paths.Count(x=>(string)x["type"]=="socks")==1,"sing-box validates mode "+mode+" with only Tor as default route");
            if(mode==TorSystem.Proxy){
                Check(paths.Count==1&&rules.Count==0&&((Map[])cfg["inbounds"])[0]["listen"].Equals("127.0.0.1"),"HTTP CONNECT is loopback-only and has no direct route");
            }else{
                Check((string)rules[0]["action"]=="hijack-dns"&&(string)rules.Last()["action"]=="reject"&&
                    ((string[])rules.Last()["network"]).Contains("udp"),"TUN intercepts DNS and blocks general UDP");
                Check(((string[])rules[1]["process_path"]).All(x=>x.StartsWith(Path.Combine(Store.Dir,"Tor",TorBundle.Version)+"\\"))&&
                    rules.Count(r=>r.ContainsKey("outbound"))==1,"only the bundled Tor processes have an entry route");
            }
        }
        Check(TorSystem.IsFake(IPAddress.Parse("198.19.0.1"))&&TorSystem.IsFake(IPAddress.Parse("2001:2::1"))&&
            !TorSystem.IsFake(IPAddress.Loopback)&&!TorSystem.IsFake(IPAddress.Parse("2001:2:1::1")),"DNS verification requires fake IP addresses");
    }
    static void Backup(){
        string key=@"Software\HoneyTorTest-"+Guid.NewGuid().ToString("N");
        string old=ProxyBackup.PathKey;
        ProxyBackup.PathKey=key;
        try{
            using(var k=Registry.CurrentUser.CreateSubKey(key)){
                k.SetValue("ProxyServer","example.invalid:1234");k.SetValue("ProxyOverride","<local>");
                Check(!ProxyBackup.InUse(),"unused system settings");
                ProxyBackup.Apply(21376,true);
                Check(ProxyBackup.InUse()&&ProxyBackup.OwnsExclusive(21376)&&(string)k.GetValue("ProxyOverride")=="","test proxy enabled with bypasses cleared");
                ProxyBackup.Restore();
                Check(k.GetValue("ProxyEnable")==null&&(string)k.GetValue("ProxyServer")=="example.invalid:1234"&&
                    (string)k.GetValue("ProxyOverride")=="<local>","restore previous settings including absent values");
                k.SetValue("ProxyEnable",1);
                try{ProxyBackup.Apply(21376,true);throw new Exception("busy proxy overwritten");}catch(InvalidOperationException){}
                k.SetValue("ProxyEnable",0);k.SetValue("AutoConfigURL","https://example.invalid/");
                Check(ProxyBackup.InUse(),"honour existing PAC");
                k.DeleteValue("AutoConfigURL");
                ProxyBackup.Apply(21376,true);
                k.SetValue("ProxyServer","other.invalid:8080");k.SetValue("ProxyOverride","changed");
                Check(!ProxyBackup.OwnsExclusive(21376),"detect a Windows proxy change before reporting connected");
                ProxyBackup.Restore();
                Check((string)k.GetValue("ProxyServer")=="other.invalid:8080"&&(string)k.GetValue("ProxyOverride")=="changed","preserve external changes");
            }
        }finally{ProxyBackup.PathKey=old;Registry.CurrentUser.DeleteSubKeyTree(key,false);}
    }
    static async Task<byte[]> Read(Stream stream,int length){
        var data=new byte[length];
        for(int pos=0;pos<length;){
            int n=await stream.ReadAsync(data,pos,length-pos);
            if(n<=0)throw new EndOfStreamException();
            pos+=n;
        }
        return data;
    }
    static async Task<string> Origin(TcpListener remote,CancellationToken token){
        using(var tcp=await remote.AcceptTcpClientAsync())
        using(token.Register(tcp.Close)){
            var stream=tcp.GetStream();
            var hello=await Read(stream,3);
            if(!hello.SequenceEqual(new byte[]{5,1,0}))throw new InvalidDataException("hello");
            stream.Write(new byte[]{5,0},0,2);
            var cmd=await Read(stream,4);
            if(cmd[1]!=1)throw new InvalidDataException("only TCP allowed");
            string host=cmd[3]==3?Encoding.ASCII.GetString(await Read(stream,(await Read(stream,1))[0])):
                new IPAddress(await Read(stream,cmd[3]==1?4:16)).ToString();
            var port=await Read(stream,2);
            if(port[0]!=1||port[1]!=187)throw new InvalidDataException("wrong target port");
            stream.Write(new byte[]{5,0,0,1,127,0,0,1,0,0},0,10);
            if((await Read(stream,1))[0]!=42)throw new InvalidDataException("lost payload");
            stream.WriteByte(47);
            return host;
        }
    }
    static async Task<IPAddress> Query(int port,string name,bool ipv6,CancellationToken token){
        var data=new List<byte>{12,34,1,0,0,1,0,0,0,0,0,0};
        foreach(var part in name.Split('.')){
            data.Add((byte)part.Length);data.AddRange(Encoding.ASCII.GetBytes(part));
        }
        data.AddRange(new byte[]{0,0,(byte)(ipv6?28:1),0,1});
        using(var udp=new UdpClient(AddressFamily.InterNetwork))
        using(token.Register(udp.Close)){
            udp.Connect(IPAddress.Loopback,port);
            udp.Send(data.ToArray(),data.Count);
            var reply=(await udp.ReceiveAsync()).Buffer;
            if(reply.Length<=data.Count||reply[7]!=1)throw new InvalidDataException("no address record");
            return new IPAddress(reply.Skip(reply.Length-(ipv6?16:4)).ToArray());
        }
    }
    static async Task Loopback(bool tunnel){
        var remote=new TcpListener(IPAddress.Loopback,0);
        var core=new Engine();
        remote.Start();
        try{
            using(var gate=new TorSocks(0,tunnel))
            using(var end=new CancellationTokenSource(14000))
            using(end.Token.Register(remote.Stop)){
                var token=end.Token;
                gate.Route(((IPEndPoint)remote.LocalEndpoint).Port);
                int[] ports=tunnel?await core.TestTorPath(gate.Port,token):
                    new[]{await core.StartTor(TorSystem.Proxy,gate.Port,()=>{},token)};
                foreach(string host in tunnel?new[]{"tor-route.invalid","alt-route.invalid","9.9.9.9"}:new[]{"remote-name.invalid"}){
                    string target=host;
                    if(tunnel&&host.EndsWith(".invalid")){
                        var ip=await Query(ports[1],host,host.StartsWith("alt"),token);
                        Check(TorSystem.IsFake(ip),"TUN DNS provides virtual "+ip.AddressFamily);
                        target=ip.AddressFamily==AddressFamily.InterNetwork?ip.ToString():"["+ip+"]";
                    }
                    var received=Origin(remote,token);
                    using(var tcp=await TorSystem.ConnectProxy(ports[0],target,token))
                    using(token.Register(tcp.Close)){
                        var stream=tcp.GetStream();
                        stream.WriteByte(42);
                        Check((await Read(stream,1))[0]==47&&await received==host,"TCP reaches SOCKS with expected destination "+host);
                    }
                }
                if(tunnel){
                    using(var udp=new UdpClient(AddressFamily.InterNetwork)){
                        udp.Connect(IPAddress.Loopback,ports[2]);udp.Send(new byte[]{42},1);
                        await Task.Delay(150);
                        Check(!remote.Pending(),"UDP not relayed");
                    }
                }
                gate.Route(0);
                bool blocked=false;
                try{
                    using(var tcp=await TorSystem.ConnectProxy(ports[0],"test.invalid",token))
                    using(token.Register(tcp.Close)){
                        tcp.GetStream().WriteByte(42);
                        blocked=await tcp.GetStream().ReadAsync(new byte[1],0,1)==0;
                    }
                }catch(IOException){blocked=true;}catch(SocketException){blocked=true;}
                Check(blocked&&!remote.Pending()&&core.Live&&!token.IsCancellationRequested,"relay remains in place and refuses on loss");
            }
        }finally{core.Stop();remote.Stop();}
    }
    static async Task Live(Node via){
        if(via==null||via.IsWarp||!TorSystem.HasAdapter())throw new InvalidOperationException("No active test route");
        string key=@"Software\HoneyTorTest-"+Guid.NewGuid().ToString("N");
        string old=ProxyBackup.PathKey;
        ProxyBackup.PathKey=key;
        try{
            using(var settings=Registry.CurrentUser.CreateSubKey(key))
            using(var end=new CancellationTokenSource(220000))
            using(var gate=new TorSocks(0)){
                settings.SetValue("ProxyServer","example.invalid:6111");
                settings.SetValue("ProxyOverride","<local>");
                var token=end.Token;
                string lines=await TorBridges.ViaVpn("webtunnel",via,token,true);
                var online=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                using(var proxy=new TorSystem(TorSystem.Proxy,gate,()=>end.Cancel())){
                    var tor=new TorSession(gate,v=>{
                        if(v.Stage=="torApplying")Console.WriteLine("checking HTTP CONNECT");
                        if(v.Stage=="torOnline")online.TrySetResult(true);
                    });
                    tor.Activate=proxy.Activate;
                    var run=tor.Run("webtunnel",lines,token);
                    try{
                        if(await Task.WhenAny(run,online.Task)!=online.Task)throw new InvalidOperationException("failed "+await run);
                        Check(proxy.Live&&proxy.Applied&&ProxyBackup.InUse()&&(string)settings.GetValue("ProxyOverride")=="",
                            "real Tor Project check via Windows proxy relay before enabling isolated registry settings");
                        var core=new Engine();
                        try{
                            var ports=await core.TestTorPath(gate.Port,token);
                            bool valid=await TorSocks.VerifyThrough(async(host,ct)=>{
                                var addr=await Query(ports[1],host,false,ct);
                                if(!TorSystem.IsFake(addr))throw new IOException();
                                return await TorSystem.ConnectProxy(ports[0],addr.ToString(),ct);
                            },token);
                            Check(valid,"real HTTPS and DNS with TUN rules, loopback inbounds, verified Tor exit");
                        }finally{core.Stop();}
                        tor.CloseTestJob();
                        Check(await run=="torLost"&&!gate.Connected&&proxy.Live&&ProxyBackup.InUse(),"lost Tor keeps the proxy in place");
                        Check(!await proxy.Verify(token),"no direct fallback after killing only the test Tor process");
                    }finally{end.Cancel();}
                }
                Check(!ProxyBackup.InUse()&&(string)settings.GetValue("ProxyServer")=="example.invalid:6111"&&
                    (string)settings.GetValue("ProxyOverride")=="<local>","explicit disconnect restores the test registry");
            }
        }finally{ProxyBackup.PathKey=old;Registry.CurrentUser.DeleteSubKeyTree(key,false);}
    }
    static int Main(string[] args){
        Node via=null;
        if(args.Length==1&&args[0]=="--live")via=Store.Read<State>().Active;
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTorTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Store.Dir);
        try{
            Configurations();Backup();
            Loopback(false).GetAwaiter().GetResult();
            Loopback(true).GetAwaiter().GetResult();
            if(args.Length!=0)Live(via).GetAwaiter().GetResult();
            return 0;
        }
        catch(Exception e){Console.WriteLine(e.GetType().Name+" "+(via==null||e is InvalidOperationException?e.Message:"live check failed"));return 1;}
        finally{
            SpinWait.SpinUntil(()=>{
                try{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);return true;}
                catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            },4000);
        }
    }
}
