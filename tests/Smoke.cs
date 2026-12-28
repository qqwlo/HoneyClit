using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
partial class Engine {
 internal async Task CheckCounterShape(){
  using(var response=await counters.GetAsync("http://127.0.0.1:"+Api+"/connections"))
  using(var body=await response.Content.ReadAsStreamAsync()){
   var totals=CompactTotals(body);
   if(totals==null)throw new Exception("Core did not use compact counters");
   var expected=(TrafficTotals)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(TrafficTotals)).ReadObject(body);
   if(totals[0]!=expected.Download||totals[1]!=expected.Upload)throw new Exception("Counter mismatch");
  }
  Console.WriteLine("Compact counters match core snapshot");
 }
}
class Smoke {
 static void Main(){
  try{Test().GetAwaiter().GetResult();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 }
 static async Task CheckOutbound(Engine engine,TcpListener server,bool accept,string outbound="via"){
  string host=accept?"www.gstatic.com":"check.invalid";
  using(var timer=new System.Threading.CancellationTokenSource(9000)){
   var receiver=Task.Run(async()=>{
    using(var peer=await server.AcceptTcpClientAsync()){
     var stream=peer.GetStream();var b=new byte[4096];
     int read=await stream.ReadAsync(b,0,b.Length,timer.Token);
     if(!Encoding.ASCII.GetString(b,0,read).StartsWith("CONNECT "+host+":443 "))throw new Exception("URL test skipped outbound");
     if(!accept){
      var fail=Encoding.ASCII.GetBytes("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\n\r\n");
      await stream.WriteAsync(fail,0,fail.Length);return;
     }
     // Optional online test: relay ciphertext to one predetermined public
     // connectivity check. No local root installation or TLS validation changes.
     using(var dest=new TcpClient()){
      await dest.ConnectAsync("www.gstatic.com",443);
      var ok=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n");
      await stream.WriteAsync(ok,0,ok.Length);
      var outer=dest.GetStream();
      await Task.WhenAny(outer.CopyToAsync(stream,8192,timer.Token),stream.CopyToAsync(outer,8192,timer.Token));
     }
    }
   });
   var status=await engine.TestPath(outbound,timer.Token,"https://"+host+"/generate_204");
   if(await Task.WhenAny(receiver,Task.Delay(1000))!=receiver)throw new Exception("Outbound verification timeout");
   await receiver;
   if(status!=accept)throw new Exception("Delay check expected "+accept+" got "+(status.HasValue?status.ToString():"unknown"));
   Console.WriteLine("Outbound "+outbound+" /delay "+accept+" OK");
  }
 }
 static async Task Test(){
  Store.Dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
  var s=new State{Port=32867};var engine=new Engine();
  var server=new TcpListener(IPAddress.Loopback,0);server.Start();
  try{
   int port=((IPEndPoint)server.LocalEndpoint).Port;
   var m=Import.Parse("http://127.0.0.1:"+port+"#test");
   Engine.Validate(m);s.Merge(m,"");s.Merge(m,"");Store.Save(s);s=Store.Read<State>();
   if(s.Nodes.Count!=1||s.Active.Name!="test")throw new Exception();
   string statePath=Path.Combine(Store.Dir,"state");
   bool locked=false;
   using(var held=new FileStream(statePath,FileMode.Open,FileAccess.Read,FileShare.Read)){
    try{Store.Save(new State());}catch(IOException){locked=true;}catch(UnauthorizedAccessException){locked=true;}
   }
   if(!locked||Store.Read<State>().Active.Name!="test"||Directory.GetFiles(Store.Dir,"*.new").Length!=0)
    throw new Exception("incomplete profile replacement");
   Console.WriteLine("Locked profile kept and temporary file removed");
   for(int i=0;i<4;i++){s.Mode=i;s.Policy=1;s.Rules="example.org\n192.0.2.0/24"+(i==2?"\nfoo.exe":"");var cfg=Engine.Config(s,s.Active,38125,"test");
    Engine.Check(cfg);}
   Console.WriteLine("Modes check OK");
   s.Mode=0;s.Policy=0;
   await engine.Start(s,s.Active,()=>{});
   await engine.CheckCounterShape();
   var reply=Task.Run(async ()=>{
    using(var peer=await server.AcceptTcpClientAsync()){
     var stream=peer.GetStream();var b=new byte[4096];int read=await stream.ReadAsync(b,0,b.Length);
     if(!Encoding.ASCII.GetString(b,0,read).StartsWith("CONNECT"))throw new Exception();
     var msg=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n");await stream.WriteAsync(msg,0,msg.Length);
     read=await stream.ReadAsync(b,0,b.Length);await stream.WriteAsync(b,0,read);
    }
   });
   using(var c=new TcpClient("127.0.0.1",s.Port)){
    c.ReceiveTimeout=4000;
    var stream=c.GetStream();var b=new byte[4096];
    var req=Encoding.ASCII.GetBytes("CONNECT 192.0.2.1:443 HTTP/1.1\r\nHost: 192.0.2.1:443\r\n\r\n");
    stream.Write(req,0,req.Length);
    if(!Encoding.ASCII.GetString(b,0,stream.Read(b,0,b.Length)).Contains("200"))throw new Exception("CONNECT");
    await engine.CheckCounterShape();
    stream.WriteByte(42);if(stream.ReadByte()!=42)throw new Exception("echo");
   }
   await reply;await Task.Delay(1100);
   var a=await engine.Totals();Console.WriteLine("echo OK, totals "+a[0]+" "+a[1]+" core WS "+engine.Core.WorkingSet64);
   if(a[0]<1||a[1]<1)throw new Exception("counters");
   if(Environment.GetEnvironmentVariable("HONEY_TEST_ONLINE")=="1")await CheckOutbound(engine,server,true);
   await CheckOutbound(engine,server,false);
   var standby=new Engine();
   try{
    await standby.StartCandidates(new[]{s.Active},s.Timeout,System.Threading.CancellationToken.None);
    if(Environment.GetEnvironmentVariable("HONEY_TEST_ONLINE")=="1")await CheckOutbound(standby,server,true,"candidate0");
    await CheckOutbound(standby,server,false,"candidate0");
    if(!engine.Live)throw new Exception("old connection not retained");
   }finally{standby.Stop();}
   engine.Stop();
   s.Policy=2;s.Rules="127.0.0.1/32";
   for(int mode=0;mode<=3;mode+=3){
    s.Mode=mode;await engine.Start(s,s.Active,()=>{});
    using(var c=new TcpClient("127.0.0.1",s.Port)){
     c.ReceiveTimeout=4000;
     var stream=c.GetStream();var b=new byte[4096];
     var req=Encoding.ASCII.GetBytes("CONNECT 127.0.0.1:"+port+" HTTP/1.1\r\nHost: 127.0.0.1:"+port+"\r\n\r\n");
     stream.Write(req,0,req.Length);
     if(!Encoding.ASCII.GetString(b,0,stream.Read(b,0,b.Length)).Contains("200"))throw new Exception("bypass");
     stream.WriteByte(73);
     using(var peer=server.AcceptTcpClient()){
      peer.ReceiveTimeout=3000;
      if(peer.GetStream().ReadByte()!=73)throw new Exception("not direct");
     }
    }
    engine.Stop();Console.WriteLine("Direct path OK mode="+mode);
   }
  }finally{engine.Stop();server.Stop();if(Directory.Exists(Store.Dir)){File.Delete(Path.Combine(Store.Dir,"state"));Directory.Delete(Store.Dir);}}
 }
}
