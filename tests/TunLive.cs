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
  try{for(int policy=0;policy<3;policy++)Test(policy);Test(1,true);Test(2,true);return 0;}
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
   Console.WriteLine("TUN started, paused service "+engine.FlowPaused);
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
 static void DnsCheck(){
   using(var udp=new UdpClient()){
    udp.Client.ReceiveTimeout=6000;
    var q=new byte[]{1,2,1,0,0,1,0,0,0,0,0,0,7,101,120,97,109,112,108,101,3,111,114,103,0,0,1,0,1};
    int port=sideBySide?1053:53;
    udp.Send(q,q.Length,"192.0.2.53",port);IPEndPoint remote=null;
    var reply=udp.Receive(ref remote);
    if(reply.Length<12||reply[0]!=1||reply[1]!=2||reply[7]==0)throw new Exception("DNS");
    Console.WriteLine("UDP DNS OK port "+port);
   }
 }
}
