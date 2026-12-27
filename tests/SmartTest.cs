using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Engine
{
    // Both exits terminate on separate loopback listeners. DNS answers are
    // deterministic and no packets are sent to the documentation addresses.
    internal async Task StartSplitFixture(State s,int directPort){
        Prepare();
        var cfg=Config(s,s.Active,Api,secret);
        ((Map[])cfg["outbounds"])[1]=new Map{{"tag","local"},{"type","http"},{"server","127.0.0.1"},{"server_port",directPort}};
        cfg["dns"]=new{servers=new[]{new{type="hosts",tag="os",predefined=new Map{
            {"shared.example.org","198.51.0.15"},{"blocked.example.org","203.0.14.20"},
            {"regular.example.org","192.0.2.100"},{"notchatgpt.com","192.0.2.101"},
            {"youtube.com","203.0.14.21"},{"cdn.discordapp.com","203.0.14.21"}
        }}}};
        Check(cfg);
        await LaunchCore(cfg,()=>{},CancellationToken.None);
    }
}

class SmartTest
{
    static void CheckProxyRestore(Engine core,int port){
        // Exercise the real Windows registry and the same encrypted recovery
        // marker, but never change Internet Settings for the interactive user.
        string previous=ProxyBackup.PathKey;
        string path=@"Software\HoneyClit-ProxyTest-"+Guid.NewGuid().ToString("N");
        try{
            ProxyBackup.PathKey=path;
            using(var key=Registry.CurrentUser.CreateSubKey(path)){
                key.SetValue("ProxyOverride","<local>");
                ProxyBackup.Apply(port);
                Check((string)key.GetValue("ProxyServer")=="127.0.0.1:"+port&&(int)key.GetValue("ProxyEnable")==1,"system proxy applied in isolated HKCU");
                ProxyBackup.Restore();
                Check(key.GetValue("ProxyServer")==null&&key.GetValue("ProxyEnable")==null,"absent registry entries restored");
                key.SetValue("ProxyEnable",0);key.SetValue("ProxyServer","example.test:3128");
                ProxyBackup.Apply(port);ProxyBackup.Restore();ProxyBackup.Restore();
                Check((int)key.GetValue("ProxyEnable")==0&&(string)key.GetValue("ProxyServer")=="example.test:3128","disabled proxy restored after watcher cleanup");
                ProxyBackup.Apply(port);key.SetValue("ProxyServer","user-change.test:8000");ProxyBackup.Restore();
                Check((string)key.GetValue("ProxyServer")=="user-change.test:8000","preserved concurrent manual change");
                key.SetValue("AutoConfigURL","https://example.test/config.pac");
                bool refused=false;
                try{ProxyBackup.Apply(port);}catch(InvalidOperationException){refused=true;}
                Check(ProxyBackup.HasPac()&&refused&&!File.Exists(Path.Combine(Store.Dir,"restore")),"PAC protected");
                key.DeleteValue("AutoConfigURL");
                core.EnableSystemProxy(port);
                core.Stop();
                Check((string)key.GetValue("ProxyServer")=="user-change.test:8000"&&(int)key.GetValue("ProxyEnable")==1&&
                    (string)key.GetValue("ProxyOverride")=="<local>"&&!File.Exists(Path.Combine(Store.Dir,"restore")),"disconnect restored enabled proxy and bypasses");
            }
        }finally{
            ProxyBackup.PathKey=previous;
            Registry.CurrentUser.DeleteSubKey(path,false);
        }
    }
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static int Port(TcpListener server){return ((IPEndPoint)server.LocalEndpoint).Port;}
    static int Available(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();try{return Port(l);}finally{l.Stop();}}
    static byte[][] Fixtures(){
        Func<IEnumerable<string>,byte[]> lines=items=>Encoding.ASCII.GetBytes(String.Join("\n",items));
        return new[]{
            lines(Enumerable.Range(0,6000).Select(i=>"site"+i+".example.net").Concat(new[]{"smart-check.example.org","notdiscord.example.org"})),
            lines(Enumerable.Range(0,200).Select(i=>"service"+i+".example.org")),
            lines(Enumerable.Range(1,1200).Select(i=>"198.51."+(i>>8)+"."+(i&255))),
            lines(Enumerable.Range(10,12).Select(i=>"203.0."+i+".0/24"))
        };
    }
    static string Read(NetworkStream stream){
        var b=new byte[4096];stream.ReadTimeout=5000;
        return Encoding.ASCII.GetString(b,0,stream.Read(b,0,b.Length));
    }
    static void Send(NetworkStream stream,string text){
        var b=Encoding.ASCII.GetBytes(text);stream.Write(b,0,b.Length);
    }
    static async Task Through(int port,TcpListener endpoint,string domain,bool proxy=true,string route=null,string resolved=null){
        var target=proxy?domain+":443":"127.0.0.1:"+Port(endpoint);
        using(var c=new TcpClient("127.0.0.1",port)){
            var input=c.GetStream();
            Send(input,"CONNECT "+target+" HTTP/1.1\r\nHost: "+target+"\r\n\r\n");
            var accept=endpoint.AcceptTcpClientAsync();
            if(await Task.WhenAny(accept,Task.Delay(5000))!=accept)throw new Exception("No connection to expected endpoint for "+domain);
            using(var peer=await accept){
                var output=peer.GetStream();
                if(proxy){
                    var request=Read(output);
                    if(!request.StartsWith("CONNECT "+target+" ")&&(resolved==null||!request.StartsWith("CONNECT "+resolved+":443 ")))throw new Exception("Wrong upstream destination: "+domain);
                    Send(output,"HTTP/1.1 200 OK\r\n\r\n");
                }
                if(!Read(input).Contains("200"))throw new Exception("no CONNECT response");
                Send(input,"smart-test");
                var text=Read(output);Send(output,text);
                Check(Read(input)=="smart-test",(route??(proxy?"via ":"direct "))+domain);
            }
        }
    }
    static async Task Run(string[] args){
        var cancel=CancellationToken.None;
        var data=Fixtures();
        SmartRecord record;
        if(args.Contains("download")){
            var timer=System.Diagnostics.Stopwatch.StartNew();
            record=await SmartDatabase.Download(null,cancel);
            Console.WriteLine("live ms="+timer.ElapsedMilliseconds+" domains="+record.Domains+" ip="+record.Addresses+" nets="+record.Networks+" bytes="+new FileInfo(SmartRules.Targets).Length);
        }else record=SmartDatabase.Install(data,null,cancel);
        Check(SmartDatabase.Read().Hash==record.Hash,"validated local SRS");
        if(!args.Contains("download")){
            var same=SmartDatabase.Install(data,record,cancel);
            Check(same.Changed==record.Changed&&same.Hash==record.Hash&&same.Checked>=record.Checked,"skip unchanged recompile");
            File.Move(SmartRules.Targets,SmartRules.Targets+".old");
            File.WriteAllText(SmartRules.Targets,"unfinished");
            Check(SmartDatabase.Read().Hash==record.Hash&&!File.Exists(SmartRules.Targets+".old"),"restore interrupted replacement");
        }
        var time=new DateTime(record.Checked,DateTimeKind.Utc);
        Check(!record.Due(time.AddHours(4.99))&&record.Due(time.AddHours(5)),"five hours");
        Check(SmartRules.Address("127.0.0.1",false)==null&&SmartRules.Address("0.0.0.0/0",true)==null&&
            SmartRules.Address("172.16.0.0/13",true)==null&&SmartRules.Address("2001:db8:0::/48",true)!=null&&
            SmartRules.Domain("com")==null&&SmartRules.Domain("*.example.org")==null&&SmartRules.Domain("a.b\",{}")==null,"reject broad or invalid entries");
        SmartRules.WriteBypass(true,true);
        var s=new State{Mode=State.SmartMode,Policy=1,Rules="example.exe",Port=Available()};
        var engine=new Engine();
        var proxy=new TcpListener(IPAddress.Loopback,0);var direct=new TcpListener(IPAddress.Loopback,0);
        proxy.Start();direct.Start();
        try{
            s.Merge(Import.Parse("http://127.0.0.1:"+Port(proxy)+"#test"),"");
            var cfg=Engine.Config(s,s.Active,Available(),"test");
            try{Engine.Check(cfg);}catch{File.WriteAllText("build/smart-check.json",Store.Json(cfg));throw;}
            Check(!Store.Json(cfg).Contains("tun")&&!Store.Json(cfg).Contains("process_name"),"no TUN or process filter");
            await engine.Start(s,s.Active,()=>{});
            await Through(s.Port,direct,"loopback",false);
            await Through(s.Port,proxy,"chatgpt.com");
            await Through(s.Port,proxy,"api.anthropic.com");
            await Through(s.Port,proxy,"gemini.google.com");
            if(args.Contains("download"))return;
            await Through(s.Port,proxy,"www.smart-check.example.org");
            await Through(s.Port,proxy,"service3.example.org");
            await Through(s.Port,proxy,"198.51.0.15");
            await Through(s.Port,proxy,"203.0.14.20");
            int id=engine.Core.Id;
            SmartRules.WriteBypass(false,false);await Task.Delay(1500);
            await Through(s.Port,proxy,"www.youtube.com");
            await Through(s.Port,proxy,"cdn.discordapp.com");
            var update=Fixtures();
            update[0]=update[0].Concat(Encoding.ASCII.GetBytes("\nupdated.example.net")).ToArray();
            var fresh=SmartDatabase.Install(update,record,cancel);
            await Task.Delay(1500);
            await Through(s.Port,proxy,"updated.example.net");
            Check(id==engine.Core.Id&&engine.Live,"hot reload without reconnect");
            update[1]=Encoding.UTF8.GetBytes("<html>bad gateway</html>");
            try{SmartDatabase.Install(update,fresh,cancel);throw new Exception("unvalidated update");}catch(IOException){}
            Check(SmartDatabase.Read().Hash==fresh.Hash,"partial update keeps last good database");
            await Through(s.Port,proxy,"updated.example.net");
            CheckProxyRestore(engine,s.Port);
            SmartRules.WriteBypass(true,true);
            await engine.StartSplitFixture(s,Port(direct));
            await Through(s.Port,direct,"regular.example.org",true,"direct ","192.0.2.100");
            await Through(s.Port,direct,"notchatgpt.com",true,"direct ","192.0.2.101");
            await Through(s.Port,direct,"shared.example.org",true,"direct shared CDN ","198.51.0.15");
            await Through(s.Port,proxy,"blocked.example.org",true,"via subnet ","203.0.14.20");
            await Through(s.Port,direct,"youtube.com",true,"direct bypass ");
            await Through(s.Port,direct,"cdn.discordapp.com",true,"direct bypass ");
        }finally{
            engine.Stop();proxy.Stop();direct.Stop();
        }
        Check(!engine.Live,"core stopped");
    }
    [STAThread] static int Main(string[] args){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneySmart-"+Guid.NewGuid().ToString("N"));
        try{
            Run(args).GetAwaiter().GetResult();
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{
            if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);
        }
    }
}
