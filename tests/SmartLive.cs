using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Authentication;
using Microsoft.Win32;

partial class Engine
{
    sealed class ListInfo{
        public LinkInfo[] connections {get;set;}
    }
    sealed class LinkInfo{
        public string[] chains {get;set;}
    }
    internal async Task<string> Outbound(){
        var url="http://127.0.0.1:"+Api+"/connections";
        var snapshot=Store.Parse<ListInfo>(await counters.GetStringAsync(url));
        var paths=(snapshot.connections??new LinkInfo[0]).SelectMany(x=>x.chains??new string[0])
            .Where(x=>x=="via"||x=="local").Distinct().ToArray();
        return paths.Length==1?paths[0]:"unknown";
    }
    internal static int TestPort(){return FreePort();}
}

// Opt-in live check: reuse only the selected outbound, never print the
// configuration or fetch a subscription. All writes go into a disposable profile.
class SmartLive
{
    static string Read(Stream s){
        var line=new StringBuilder();int ch;
        while(line.Length<8192&&(ch=s.ReadByte())>=0){if(ch==10)break;if(ch!=13)line.Append((char)ch);}
        return line.ToString();
    }
    static void Send(Stream stream,string text){
        var bytes=Encoding.ASCII.GetBytes(text);stream.Write(bytes,0,bytes.Length);
    }
    static async Task<bool> Https(Engine engine,int port,string host,string expected){
        string chain="none",status="-";
        try{
            using(var client=new TcpClient("127.0.0.1",port)){
                client.ReceiveTimeout=client.SendTimeout=10000;
                using(var stream=client.GetStream()){
                    Send(stream,"CONNECT "+host+":443 HTTP/1.1\r\nHost: "+host+":443\r\n\r\n");
                    if(!Read(stream).Contains("200"))throw new IOException();
                    for(int i=0;i<64;i++)if(Read(stream).Length==0)break;
                    using(var tls=new SslStream(stream,false)){
                        tls.ReadTimeout=tls.WriteTimeout=10000;
                        tls.AuthenticateAsClient(host,null,SslProtocols.Tls12,false);
                        // The inbound answers CONNECT before the DNS and route lookup finish.
                        chain=await engine.Outbound();
                        Send(tls,"GET "+(host=="example.com"?"/":"/robots.txt")+" HTTP/1.1\r\nHost: "+host+"\r\nUser-Agent: HoneyClit/"+App.Version+"\r\nConnection: close\r\n\r\n");
                        string line=Read(tls);
                        int code;
                        if(line.StartsWith("HTTP/")&&Int32.TryParse(line.Split(' ')[1],out code))status=code.ToString();
                    }
                }
            }
        }catch(Exception e){status=e.GetType().Name;}
        Console.WriteLine("{0}: expected={1}, actual={2}, HTTPS={3}",host,expected,chain,status);
        return chain==expected&&status.Length==3;
    }
    static string NetworkState(){
        var adapterIds=NetworkInterface.GetAllNetworkInterfaces().Select(n=>n.Id).OrderBy(x=>x);
        using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings")){
            return String.Join("|",adapterIds)+"|"+key.GetValue("ProxyServer")+"|"+key.GetValue("ProxyEnable")+"|"+key.GetValue("AutoConfigURL");
        }
    }
    static async Task<bool> Run(Node server,bool useRelay){
        string before=NetworkState();
        using(var cts=new CancellationTokenSource(65000)){
            var relay=new Engine();
            try{
                var proxy=useRelay?await relay.StartRefreshPath(cts.Token,server):null;
                var record=await SmartDatabase.Download(null,cts.Token,proxy);
                Console.WriteLine("Downloaded: {0} domains, {1} IPs, {2} networks",record.Domains,record.Addresses,record.Networks);
            }finally{relay.Stop();}
        }
        var state=new State{Mode=State.SmartMode,Policy=1,Rules="example.exe",Port=Engine.TestPort(),Timeout=8000};
        var engine=new Engine();
        bool passed=true;
        try{
            await engine.Start(state,server,()=>{});
            int id=engine.Core.Id;
            passed&=await Https(engine,state.Port,"example.com","local");
            passed&=await Https(engine,state.Port,"ya.ru","local");
            passed&=await Https(engine,state.Port,"chatgpt.com","via");
            passed&=await Https(engine,state.Port,"claude.ai","via");
            passed&=await Https(engine,state.Port,"discord.com","local");
            passed&=await Https(engine,state.Port,"www.youtube.com","local");
            SmartRules.WriteBypass(false,true);await Task.Delay(1500);
            passed&=await Https(engine,state.Port,"www.youtube.com","via");
            passed&=await Https(engine,state.Port,"discord.com","local");
            SmartRules.WriteBypass(true,false);await Task.Delay(1500);
            passed&=await Https(engine,state.Port,"discord.com","via");
            passed&=await Https(engine,state.Port,"www.youtube.com","local");
            Console.WriteLine("Same core: "+(engine.Core.Id==id));
            passed&=engine.Core.Id==id;
        }finally{engine.Stop();}
        bool restored=NetworkState()==before;
        Console.WriteLine("Original adapters and system proxy unchanged: "+restored);
        return passed&&restored;
    }
    static int Main(string[] args){
        if(!args.Contains("--selected-server"))return 2;
        var folder=Path.Combine(Path.GetTempPath(),"HoneyLive-"+Guid.NewGuid().ToString("N"));
        try{
            var profile=Store.Read<State>();profile.Normalize();
            var server=profile.Active;
            if(server==null||server.IsWarp||!profile.Listed(server)){Console.WriteLine("Select a subscription server first.");return 2;}
            Store.Dir=folder;
            return Run(server,args.Contains("--relay")).GetAwaiter().GetResult()?0:1;
        }catch(Exception e){Console.WriteLine("Live check: "+e.GetType().Name);
            if(new[]{"smartDomainsError","smartSitesError","smartAddressError","smartNetworkError"}.Contains(e.Message))Console.WriteLine(e.Message);
            return 1;}
        finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
}
