using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text;

partial class TorTest
{
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    static void Verify(TorBundle files,TorRoute route){
        using(var p=Process.Start(files.StartInfo(true))){
            var output=p.StandardOutput.ReadToEndAsync();
            var errors=p.StandardError.ReadToEndAsync();
            p.StandardInput.Write(TorBundle.Config(route,19152));
            p.StandardInput.Close();
            if(!p.WaitForExit(5500)){p.Kill();throw new TimeoutException();}
            Task.WaitAll(output,errors);
            Check(p.ExitCode==0&&output.Result.Contains("Configuration was valid"),route.Transport+" tor --verify-config");
        }
    }
    const string Tunnel="webtunnel [2001:db8::1]:443 0123456789abcdef0123456789abcdef01234567 url=https://example.invalid/path ver=0.0.1";
    static void ResponseTests(){
        const string prefix="HTTP/1.0 200 OK\r\n";
        const string payload="{\"IsTor\":true}";
        var headers=prefix+"Content-Type: application/json\r\nContent-Length: "+payload.Length+"\r\n\r\n";
        Func<string,string> read=text=>TorMoat.ReadBody(new MemoryStream(Encoding.ASCII.GetBytes(text)),1024).GetAwaiter().GetResult();
        Check(read(headers+payload)==payload&&read(prefix+"\r\n"+payload)==payload,"bounded complete HTTP responses");
        foreach(var input in new[]{headers+"{}",headers+payload+"x",prefix+"Content-Encoding: gzip\r\n\r\n"+payload,
            prefix+"Transfer-Encoding: chunked\r\n\r\n"+payload,prefix+"Content-Length: 75000000\r\n\r\n{}",
            "HTTP/1.1 302 Found\r\nLocation: https://example.invalid\r\n\r\n{}",prefix+"\r\n"+new string('a',1025)}){
            try{read(input);throw new Exception("accepted bad HTTP body");}catch(IOException){}
        }
        Check(true,"reject redirects, truncation and oversized or encoded bodies");
        var challenge=Store.Json(new{data=new[]{new{type="moat-challenge",transport=new[]{"obfs4"},image="/9j/2Q==",challenge="fixture"}}});
        var image=TorBridges.ReadChallenge(challenge,new[]{"obfs4"});
        Check(image.Kind=="obfs4"&&image.Picture.Length==4,"Moat challenge envelope");
        var response=Store.Json(new{data=new[]{new{type="moat-bridges",bridges=new[]{Tunnel}}}});
        Check(TorBridges.ReadSolution(response,"webtunnel")==Tunnel,"manual answer result validates bridge");
        try{TorBridges.ReadSolution(response,"obfs4");throw new Exception("bridge type mismatch");}catch(FormatException){}
        try{TorBridges.ReadChallenge(challenge,new[]{"webtunnel"});throw new Exception("unexpected challenge");}catch(FormatException){}
        Check(TorSession.Bootstrap("Bootstrapped 100% (done): Done")==100&&
              TorSession.Bootstrap("failed 100%")<0&&TorSession.Bootstrap("Bootstrapped 109%")<0,"bootstrap progress parsing");
        Check(!TorPrograms.Supported(@"C:\broken.exe:chrome.exe",false)&&!TorPrograms.Supported(@"\\server\firefox.exe",false)&&
            !TorPrograms.Supported(@"C:\unsafe.exe",false),"reject network, alternate stream and unsupported app paths");
    }
    static async Task OfflineTests(){
        using(var gate=new TorSocks(0)){
            int calls=0;
            var session=new TorSession(gate,v=>calls++);
            session.NetworkAvailable=()=>false;
            Check(await session.Run("auto","",CancellationToken.None)=="torOffline"&&calls==0,"offline fixture never starts Tor or shows connected");
            session.NetworkAvailable=()=>true;
            Check(await session.Run("webtunnel","",CancellationToken.None)=="torNeedBridge"&&calls==0,"absent WebTunnel bridge stops before launching Tor");
            Check(await session.Run("direct","",new CancellationToken(true))=="torOff","cancelled boot has no side effects");
        }
    }
    static void BundleTests(){
        string path;
        using(var files=new TorBundle(CancellationToken.None)){
            path=Path.Combine(files.Folder,"tor.exe");
            var auto=TorBridges.Routes("auto",Tunnel,files.Defaults);
            Check(auto.Count==3&&auto[0].Transport=="webtunnel"&&auto[1].Bridges.Length==2&&auto[2].Bridges.Length==7,"three bridge types");
            var preferred=TorBridges.Routes("auto",Tunnel,files.Defaults,"obfs4");
            Check(preferred[0].Transport=="webtunnel"&&preferred[1].Transport=="obfs4"&&preferred[2].Transport=="snowflake","last working built-in follows private bridges");
            foreach(var route in auto)Verify(files,route);
            Verify(files,TorBridges.Routes("direct","",files.Defaults).Single());
            Check(TorBridges.Routes("webtunnel","",files.Defaults).Count==0,"missing WebTunnel has no fallback");
            foreach(string invalid in new[]{Tunnel+"\nControlPort 1234",Tunnel+"\\",Tunnel.Replace("https://","http://"),"Bridge snowflake 127.0.0.1:7777","obfs4 192.0.2.1:5555"}){
                try{TorBridges.Parse(invalid);throw new Exception("accepted invalid bridge");}catch(FormatException){}
            }
            var json=Store.Json(new{settings=new[]{new{bridges=new{type="webtunnel",bridge_strings=new[]{Tunnel,"ControlPort 9051"}}}}});
            Check(TorBridges.ReadMoat(json)==Tunnel,"Moat validates transport and bridge");
            try{TorBridges.SelectBridges(json,new[]{"obfs4"});throw new Exception("accepted wrong transport");}catch(FormatException){}
            Check(TorBridges.SelectBridges(json,new[]{"webtunnel"})==Tunnel,"fixed transport cannot import a different kind");
            var proxy=new System.Net.WebProxy("http://127.0.0.1:32104"){
                Credentials=new System.Net.NetworkCredential("refresh",Guid.NewGuid().ToString("N"))};
            Check(TorBundle.Config(auto[0],31445,false,proxy).Contains("Socks5Proxy 127.0.0.1:32104")&&
                TorBundle.Config(auto[0],31445).Contains("SafeSocks 1")&&TorBundle.Config(auto[0],31445,true).Contains("SafeSocks 0"),
                "authenticated local entry and numeric addresses only for TUN");
            proxy.Address=new Uri("http://example.invalid:32104");
            try{TorBundle.Config(auto[0],31445,false,proxy);throw new Exception("accepted public upstream listener");}catch(FormatException){}
            try{File.WriteAllText(path,"bad");throw new Exception("missing lock");}catch(IOException){}
            var o=new TorOptions{Bridges=Tunnel,Accepted=true,Scope=TorSystem.Tunnel,Russia=true};
            Store.Save(o,TorOptions.Storage);
            Check(TorOptions.Load().Accepted&&TorOptions.Load().Bridges==Tunnel&&!File.ReadAllText(Path.Combine(Store.Dir,TorOptions.Storage)).Contains("example.invalid"),"encrypted profile");
            Check(TorOptions.Load().Scope==TorSystem.Tunnel&&TorOptions.Load().Russia,"mode and bridge region persist");
            o.Scope=7;Store.Save(o,TorOptions.Storage);
            Check(TorOptions.Load().Scope==TorSystem.Browser,"unknown scope cannot change Windows settings");
        }
        File.WriteAllText(path,"broken");
        using(var files=new TorBundle(CancellationToken.None))Check(new FileInfo(path).Length>10000000,"repair damaged runtime");
    }
    static int Main(){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTor-"+Guid.NewGuid().ToString("N"));
        try{
            BundleTests();
            ResponseTests();
            OfflineTests().GetAwaiter().GetResult();
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);return 1;}
        finally{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);}
    }
}
