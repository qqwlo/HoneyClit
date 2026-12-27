using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Text;
using Map=System.Collections.Generic.Dictionary<string,object>;
partial class Engine {
 public void LimitedTun(Map config){
  Prepare();
  config["experimental"]=new{clash_api=new{external_controller="127.0.0.1:"+Api,secret=secret}};
  LaunchCore(config,()=>{},CancellationToken.None).GetAwaiter().GetResult();
 }
}
class TunLive {
 static bool sideBySide;
 static int TestPort(){
  var l=new TcpListener(IPAddress.Loopback,0);
  l.Start();try{return ((IPEndPoint)l.LocalEndpoint).Port;}finally{l.Stop();}
 }
 static int Main(string[] args){
  if(args.Length==1&&args[0]=="--media-dns"){
   try{MediaDns();return 0;}catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
  }
  if(args.Length==1&&args[0]=="--media"){
   try{DirectMedia();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
  }
  if(args.Length==1&&(args[0]=="--split-live"||args[0]=="--split-service")){
   try{return SplitLive(args[0]=="--split-service");}catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
  }
  if(args.Length==1&&args[0]=="--side-by-side"){
   sideBySide=true;args=new string[0];
  }
  if(args.Length==1&&(args[0]=="--full"||args[0]=="--global"))return Full(args[0]=="--global");
  if(args.Length==1&&args[0]=="--active-node")try{
   var profile=Store.Read<State>();
   if(profile.Active==null||profile.Active.IsWarp)return 2;
   External(0,profile.Active);return 0;
  }catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
  if(args.Length==2&&args[0]=="--local-http")try{External(int.Parse(args[1]));return 0;}catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.StackTrace);return 1;}
  if(args.Length==1)try{Provider(args[0]);return 0;}catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
  try{for(int policy=0;policy<3;policy++)Test(policy);Test(1,true);Test(2,true);DirectMedia();return 0;}
  catch(Exception e){Console.WriteLine(e);return 1;}
 }
 static int Full(bool global){
  var engine=new Engine();
  using(var guard=new Timer(_=>Environment.Exit(8),null,26000,Timeout.Infinite))
  try{
   var s=Store.Read<State>();
   if(s.Active==null||s.Active.IsWarp||System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(x=>x.GetIPProperties().UnicastAddresses.Any(y=>y.Address.ToString()=="172.25.0.1")))return 2;
   s.Mode=2;s.Policy=global?0:1;s.Rules=typeof(TunLive).Assembly.Location;s.Port=TestPort();
   var cfg=Engine.Config(s,s.Active,38080,"test");
   IPAddress address;
   Console.WriteLine("Numeric endpoint "+IPAddress.TryParse(((Map[])cfg["outbounds"])[0]["server"].ToString(),out address));
   engine.Start(s,s.Active,()=>{},CancellationToken.None).GetAwaiter().GetResult();
   Console.WriteLine("TUN started");
   var probes=new Action[]{
    ()=>{Console.WriteLine("Outbound "+engine.Internet(CancellationToken.None).GetAwaiter().GetResult());},
    ()=>{Console.WriteLine("OS DNS "+Dns.GetHostAddresses("www.iana.org").Length);},
    ()=>DnsCheck(),
    ()=>Http("https://example.org/"),
    ()=>Http("https://1.1.1.1/"),
    ()=>Http("https://www.gstatic.com/generate_204"),
    ()=>Family(AddressFamily.InterNetwork),
    ()=>Family(AddressFamily.InterNetworkV6)
   };
   var tasks=probes.Select((probe,i)=>System.Threading.Tasks.Task.Run(()=>{try{probe();return true;}catch(Exception e){Console.WriteLine("Failed "+i+" "+(e is WebException?((WebException)e).Status.ToString():e.GetType().Name));return false;}})).ToArray();
   return System.Threading.Tasks.Task.WaitAll(tasks,12500)&&tasks.All(t=>t.Result)?0:1;
  }catch(Exception e){Console.WriteLine(e.GetType().Name);return 3;}
  finally{engine.Stop();}
 }
 static void Family(AddressFamily family){
  var a=Dns.GetHostAddresses("example.org").FirstOrDefault(ip=>ip.AddressFamily==family);
  if(a==null){Console.WriteLine("No address "+family);return;}
  using(var c=new TcpClient(family){SendTimeout=5000,ReceiveTimeout=5000}){
   if(!c.ConnectAsync(a,443).Wait(4500))throw new TimeoutException();
   Console.WriteLine("TCP "+family);
   using(var tls=new System.Net.Security.SslStream(c.GetStream())){
    tls.AuthenticateAsClient("example.org");
    Console.WriteLine("TLS "+family);
   }
  }
 }
 static void Http(string url){
  var req=(HttpWebRequest)WebRequest.Create(url);req.Proxy=null;req.Timeout=8500;req.AllowAutoRedirect=false;
  using(var res=(HttpWebResponse)req.GetResponse())Console.WriteLine(url+" "+(int)res.StatusCode);
 }
 static void External(int port,Node selected=null){
  var engine=new Engine();
  try{
   var state=new State{Mode=2,Port=TestPort(),Policy=1,Rules=typeof(TunLive).Assembly.Location.ToUpperInvariant()};
   var node=selected??new Node{Config=new Map{{"type","http"},{"server","127.0.0.1"},{"server_port",port}}};
   var cfg=Engine.Config(state,node,38080,"test");
   var tun=((Map[])cfg["inbounds"])[0];
   tun["address"]=new[]{"198.18.237.1/30","fd8a:8751:abcd::1/126"};
   tun["interface_name"]="HoneyTest102";tun["route_address"]=new[]{"192.0.2.0/24"};
   tun["strict_route"]=false;tun["dns_mode"]="disabled";
   var rules=(System.Collections.Generic.List<Map>)((Map)cfg["route"])["rules"];
   rules.Last()["override_address"]="example.org";
   rules.Add(new Map{{"action","reject"}});
   Engine.Check(cfg);engine.LimitedTun(cfg);engine.WaitForTun(cfg,CancellationToken.None).GetAwaiter().GetResult();
   using(var c=new TcpClient{ReceiveTimeout=10000,SendTimeout=10000}){
    if(!c.ConnectAsync("192.0.2.10",443).Wait(6000))throw new TimeoutException();
    using(var tls=new System.Net.Security.SslStream(c.GetStream())){
     tls.AuthenticateAsClient("example.org");
     var req=Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: example.org\r\nConnection: close\r\n\r\n");
     tls.Write(req,0,req.Length);
     if(!new StreamReader(tls).ReadLine().Contains(" 200 "))throw new IOException();
     Console.WriteLine("Selected EXE HTTPS 200 via TUN OK");
    }
   }
   var request=(HttpWebRequest)WebRequest.Create("https://example.org/");
   request.Proxy=new WebProxy("127.0.0.1",state.Port);
   request.Timeout=12000;
   using(var response=(HttpWebResponse)request.GetResponse()){
    if(response.StatusCode!=HttpStatusCode.OK)throw new IOException();
    Console.WriteLine("Selected EXE HTTPS 200 via cached proxy OK");
   }
   DnsCheck();
  }finally{engine.Stop();}
 }
 static void Provider(string host){
  var profile=Store.Read<State>();
  var feed=profile.Feeds.First(f=>Store.IsSubscription(f.Url)&&new Uri(f.Url).Host==host);
  var nodes=profile.Nodes.Where(n=>n.InGroup(feed.Name)&&!n.IsWarp&&profile.Eligible(n)).Take(4).ToArray();
  Node node=null;
  var candidates=new Engine();
  try{
   candidates.StartCandidates(nodes,6000,CancellationToken.None).GetAwaiter().GetResult();
   for(int i=0;i<nodes.Length;i++)if(candidates.TestPath("candidate"+i,CancellationToken.None).GetAwaiter().GetResult()==true){node=nodes[i];break;}
  }finally{candidates.Stop();}
  if(node==null)throw new IOException();
  foreach(int policy in new[]{0,1,2}){
   var engine=new Engine();
   try{
    var cfg=Engine.Config(new State{Mode=2,Port=TestPort(),Policy=policy,Rules=policy==2?"ExcludedFixture.exe":"TunLive.exe"},node,38080,"test");
    var tun=((Map[])cfg["inbounds"])[0];
    tun["interface_name"]="HoneyTest102";
    tun["route_address"]=new[]{"192.0.2.53/32"};
    tun["strict_route"]=false;tun["dns_mode"]="disabled";
    Engine.Check(cfg);engine.LimitedTun(cfg);engine.WaitForTun(cfg,CancellationToken.None).GetAwaiter().GetResult();Thread.Sleep(400);
    if(engine.TestPath("via",CancellationToken.None).GetAwaiter().GetResult()!=true)throw new IOException();
    Console.WriteLine("Provider HTTPS policy "+policy+" OK");
    DnsCheck();
   }finally{engine.Stop();}
  }
 }
 static void Test(int policy,bool differentFolder=false){
  var via=new TcpListener(IPAddress.Loopback,0);
  var local=new TcpListener(IPAddress.Loopback,0);
  var engine=new Engine();
  via.Start();local.Start();
  try{
   string path=typeof(TunLive).Assembly.Location;
   string rule=differentFolder?Path.Combine(Path.GetDirectoryName(path),"other (x64)","TunLive.exe"):
      policy==1?path.ToUpperInvariant():"TUNLIVE.EXE";
   var state=new State{Mode=2,Port=TestPort(),Policy=policy,Rules=rule};
   var node=new Node{Config=new Map{{"type","http"},{"server","127.0.0.1"},{"server_port",((IPEndPoint)via.LocalEndpoint).Port}}};
   var cfg=Engine.Config(state,node,38080,"test");

   var tun=((Map[])cfg["inbounds"])[0];
   // Restrict the live adapter to documentation addresses. Leave system DNS and default routes intact.
   // The installed client may already be using the production adapter addresses.
   tun["address"]=new[]{"198.18.237.1/30","fd8a:8751:abcd::1/126"};
   // With another strict TUN, Windows may reserve UDP 53 for its interface.
   // Exercise the same DNS action on the test-only subnet without changing Windows DNS.
   if(sideBySide){
    var rules=(System.Collections.Generic.List<Map>)((Map)cfg["route"])["rules"];
    rules.Insert(0,new Map{{"port",1053},{"action","hijack-dns"}});
   }
   tun["interface_name"]="HoneyTest102";
   tun["route_address"]=new[]{"192.0.2.0/24","2001:db8::/64"};
   tun["strict_route"]=false;tun["dns_mode"]="disabled";
   ((Map[])cfg["outbounds"])[1]=new Map{{"type","http"},{"tag","local"},{"server","127.0.0.1"},{"server_port",((IPEndPoint)local.LocalEndpoint).Port}};
   cfg["dns"]=new{servers=new object[]{new{type="local",tag="os"}},final="os"};
   Engine.Check(cfg);engine.LimitedTun(cfg);engine.WaitForTun(cfg,CancellationToken.None).GetAwaiter().GetResult();Thread.Sleep(250);
   if(policy!=0)using(var client=new TcpClient("127.0.0.1",state.Port)){
    var request=Encoding.ASCII.GetBytes("CONNECT example.org:443 HTTP/1.1\r\nHost: example.org:443\r\n\r\n");
    client.GetStream().Write(request,0,request.Length);
    var accept=((policy==2)^differentFolder?local:via).AcceptTcpClientAsync();
    if(!accept.Wait(5000))throw new Exception("cached proxy route "+policy);
    using(var peer=accept.Result)Console.WriteLine("Cached proxy route "+policy+" OK");
   }
   foreach(string ip in new[]{"192.0.2.10","2001:db8::10"}){
    var addr=IPAddress.Parse(ip);
    using(var client=new TcpClient(addr.AddressFamily)){
     var connected=client.ConnectAsync(addr,8443);if(!connected.Wait(4000))throw new TimeoutException(ip);client.GetStream().WriteByte(55);
     client.ReceiveTimeout=4000;

     var wait=((policy==2)^differentFolder?local:via).AcceptTcpClientAsync();
     if(!wait.Wait(4000))throw new Exception("route "+policy+" "+ip);
     using(var peer=wait.Result){
      peer.ReceiveTimeout=4000;var stream=peer.GetStream();var buf=new byte[4096];
      if(!Encoding.ASCII.GetString(buf,0,stream.Read(buf,0,buf.Length)).StartsWith("CONNECT "))throw new Exception("CONNECT");
      var ok=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n");stream.Write(ok,0,ok.Length);
      if(!connected.Wait(4000))throw new TimeoutException(ip);

      if(stream.ReadByte()!=55)throw new Exception("request");
      stream.WriteByte(56);if(client.GetStream().ReadByte()!=56)throw new Exception("response");
     }
     Console.WriteLine("TCP "+ip+" policy "+policy+(differentFolder?" different folder":"")+" OK");
    }
   }
   DnsCheck();
  }finally{engine.Stop();via.Stop();local.Stop();}
 }
 // An unlisted executable must be able to exchange TCP and media-sized UDP
 // with the direct destination even if the selected proxy is unreachable.
 static void DirectMedia(){
  using(var video=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
  using(var peer=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
  using(var caller=new UdpClient(0)){
   var engine=new Engine();
   var listener=new TcpListener(IPAddress.Loopback,0);
   listener.Start();
   try{
    var state=new State{Mode=2,Port=TestPort(),Policy=1,Rules="Other.exe\nexample.net"};
    var cfg=Engine.Config(state,new Node{Config=new Map{{"type","http"},{"server","127.0.0.1"},{"server_port",TestPort()}}},38080,"test");
    var tun=((Map[])cfg["inbounds"])[0];
    if((bool)tun["strict_route"]||(string)tun["dns_mode"]!="native")throw new Exception("selective interface DNS");
    tun["address"]=new[]{"198.18.237.1/30","fd8a:8751:abcd::1/126"};
    tun["interface_name"]="HoneyTest102";tun["route_address"]=new[]{"192.0.2.0/24"};
    tun["dns_mode"]="disabled";
    var route=(Map)cfg["route"];
    var rules=(System.Collections.Generic.List<Map>)route["rules"];
    rules.Add(new Map{{"action","route"},{"outbound",route["final"]},{"override_address","127.0.0.1"}});
    Engine.Check(cfg);engine.LimitedTun(cfg);engine.WaitForTun(cfg,CancellationToken.None).GetAwaiter().GetResult();
    Thread.Sleep(250);
    caller.Client.ReceiveTimeout=peer.Client.ReceiveTimeout=2500;
    video.Client.ReceiveTimeout=2500;
    var buffer=new byte[1350];
    for(int i=0;i<2000;i++){
     var target=i%2==0?peer:video;
     string host=i%2==0?"192.0.2.20":"192.0.2.21";
     int port=((IPEndPoint)target.Client.LocalEndPoint).Port;
     BitConverter.GetBytes(i).CopyTo(buffer,0);
     caller.Send(buffer,buffer.Length,host,port);
     IPEndPoint remote=null;
     var request=target.Receive(ref remote);
     target.Send(request,request.Length,remote);
     if(!caller.Receive(ref remote).SequenceEqual(buffer)||remote.Port!=port||remote.Address.ToString()!=host)throw new IOException("UDP echo "+i);
    }
    using(var tcp=new TcpClient{ReceiveTimeout=3000}){
     if(!tcp.ConnectAsync("192.0.2.20",((IPEndPoint)listener.LocalEndpoint).Port).Wait(3000))throw new IOException("TCP media");
     tcp.GetStream().WriteByte(42);
     var wait=listener.AcceptTcpClientAsync();
     if(!wait.Wait(3000))throw new IOException("TCP direct");
     using(var remote=wait.Result){
      remote.ReceiveTimeout=3000;
      remote.GetStream().WriteByte((byte)remote.GetStream().ReadByte());
      if(tcp.GetStream().ReadByte()!=42)throw new IOException("TCP echo");
     }
    }
    Console.WriteLine("Unselected EXE direct TCP and 2000 x 1350-byte UDP echo to two destinations OK");
   }finally{engine.Stop();listener.Stop();}
  }
 }
 // This opt-in check only routes documentation addresses. Test the public
 // connectivity endpoints without sending account credentials or cookies.
 static int SplitLive(bool restart){
  var engine=new Engine();
  var state=new State{Mode=2,Port=TestPort(),Policy=1,Rules="Other.exe"};
  var cfg=Engine.Config(state,new Node{Config=new Map{{"type","http"},{"server","127.0.0.1"},{"server_port",TestPort()}}},38080,"test");
  var tun=((Map[])cfg["inbounds"])[0];
  // Use the application's own adapter addresses for the coexistence test.
  if(System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(x=>
    x.GetIPProperties().UnicastAddresses.Any(y=>y.Address.ToString()=="172.25.0.1"||y.Address.ToString()=="fdfe:1234::1")))return 2;
  tun["interface_name"]="HoneyTest102";tun["route_address"]=new[]{"192.0.2.0/24"};
  tun["dns_mode"]="disabled";
  var route=(Map)cfg["route"];
  var rules=(System.Collections.Generic.List<Map>)route["rules"];
  string[] hosts={"www.msftconnecttest.com","discord.com"};
  for(int i=0;i<hosts.Length;i++)
   rules.Add(new Map{{"ip_cidr",new[]{"192.0.2."+(30+i)+"/32"}},{"action","route"},{"outbound",route["final"]},{"override_address",hosts[i]}});
  bool ok=true;
  try{
   Engine.Check(cfg);engine.LimitedTun(cfg);engine.WaitForTun(cfg,CancellationToken.None).GetAwaiter().GetResult();
   if(restart){
    var before=FlowService.Image;
    if(!FlowService.SupportsTun(before)||!FlowService.SafeFolder(FlowService.OwnedFolder(before))||
       FlowService.Status()!=System.ServiceProcess.ServiceControllerStatus.Running)return 3;
    using(var previous=System.Diagnostics.Process.GetProcessesByName("winws2").Single()){
     FlowService.RestartForTun();
     if(!previous.WaitForExit(3000)||FlowService.Image!=before||FlowService.Status()!=System.ServiceProcess.ServiceControllerStatus.Running)return 4;
     Console.WriteLine("Owned Zapret service restarted after TUN, configuration unchanged");
    }
   }
   foreach(string host in hosts)try{DnsCheck(host);}catch(Exception e){ok=false;Console.WriteLine("DNS "+host+" "+e.GetType().Name);}
   string stage="start";
   for(int i=0;i<hosts.Length;i++)try{
    stage="TCP";
    using(var client=new TcpClient{ReceiveTimeout=7000,SendTimeout=5000}){
     if(!client.ConnectAsync("192.0.2."+(30+i),i==0?80:443).Wait(6000))throw new TimeoutException();
     Stream stream=client.GetStream();
     if(i==1){
      stage="TLS";
      var tls=new System.Net.Security.SslStream(stream);
      tls.AuthenticateAsClient(hosts[i]);stream=tls;
     }
     using(stream){
      stage="HTTPS GET";
      var req=Encoding.ASCII.GetBytes("GET "+(i==0?"/connecttest.txt":"/api/v10/gateway")+" HTTP/1.1\r\nHost: "+hosts[i]+"\r\nUser-Agent: HoneyClit-Connectivity-Test/1\r\nConnection: close\r\n\r\n");
      stream.Write(req,0,req.Length);
      using(var reader=new StreamReader(stream)){
       var line=reader.ReadLine();
       stage="status "+(line==null?"EOF":System.Text.RegularExpressions.Regex.Match(line,@"^HTTP/[\d.]+ \d{3}").Value);
       if(line==null||!line.Contains(" 200 "))throw new IOException();
       if(i==0){
        while(!String.IsNullOrEmpty(reader.ReadLine())){}
        if(!reader.ReadToEnd().Contains("Microsoft Connect Test"))throw new IOException();
       }
       Console.WriteLine("Unselected EXE direct HTTP 200 "+hosts[i]);
      }
     }
    }
   }catch(Exception e){ok=false;Console.WriteLine("HTTP "+hosts[i]+" "+stage+" "+e.GetType().Name+" "+e.GetBaseException().GetType().Name);}
   return ok?0:1;
  }finally{engine.Stop();}
 }
 static void MediaDns(){
  Console.WriteLine("IPv4-only uplink: "+Engine.DirectIPv4Only());
  foreach(var policy in new[]{1,2,0}){
   var engine=new Engine();
   try{
    var state=new State{Mode=2,Port=TestPort(),Policy=policy==0?1:policy,Rules=policy==1?"Other.exe":"Discord.exe"};
    var cfg=Engine.Config(state,new Node{Config=new Map{{"type","direct"}}},38080,"test");
    var port=TestPort();
    cfg["inbounds"]=new[]{new Map{{"type","direct"},{"network","udp"},{"listen","127.0.0.1"},{"listen_port",port}}};
    var rules=(System.Collections.Generic.List<Map>)((Map)cfg["route"])["rules"];
    rules.Insert(0,new Map{{"action","hijack-dns"}});
    Engine.Check(cfg);engine.LimitedTun(cfg);
    bool filter=policy!=0&&Engine.DirectIPv4Only();
    string host=Environment.GetEnvironmentVariable("HONEY_MEDIA_TEST_HOST");
    bool live=!String.IsNullOrEmpty(host);
    if(!live)host="discord.com";
    if(!System.Text.RegularExpressions.Regex.IsMatch(host,@"\A([a-z0-9-]+\.discord\.media|discord\.com)\z"))throw new FormatException();
    if(live||filter)DnsCheck(host,port,28,filter);
    DnsCheck(host,port);
    DnsCheck("example.org",port,28);
    Console.WriteLine("DNS policy "+policy+" OK");
   }finally{engine.Stop();}
  }
 }
 static void DnsCheck(string host="example.org",int testPort=0,byte type=1,bool empty=false){
   using(var udp=new UdpClient()){
    udp.Client.ReceiveTimeout=6000;
    var q=new byte[]{1,2,1,0,0,1,0,0,0,0,0,0}.Concat(host.Split('.').SelectMany(
     part=>new[]{(byte)part.Length}.Concat(Encoding.ASCII.GetBytes(part)))).Concat(new byte[]{0,0,1,0,1}).ToArray();
    q[q.Length-3]=type;
    int port=testPort!=0?testPort:sideBySide?1053:53;
    udp.Send(q,q.Length,testPort!=0?"127.0.0.1":"192.0.2.53",port);IPEndPoint remote=null;
    var reply=udp.Receive(ref remote);
    if(reply.Length<12||reply[0]!=1||reply[1]!=2||(reply[3]&15)!=0||(reply[7]==0)!=empty)throw new Exception("DNS");
    Console.WriteLine("UDP DNS type "+type+" answers "+reply[7]+" OK");
   }
 }
}
