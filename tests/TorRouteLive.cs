using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
class TorRouteLive {
 static readonly string Root=Path.Combine(Path.GetTempPath(),"HoneyRouteTest-"+Guid.NewGuid().ToString("N"));
 static async Task<string[]> Get(int port,string region,CancellationToken cancel){
    try{
       string[] types={"webtunnel","obfs4"};
       var body=new Dictionary<string,object>{{"transports",types}};
       if(region!="")body["country"]=region;
       string json=await TorMoat.Post("circumvention/settings",body,cancel,port);
       Console.WriteLine("Moat "+(port==0?"outside":"via Tor")+" region="+(region==""?"auto":"explicit")+" settings="+json.Contains("\"settings\"")+" errors="+json.Contains("\"errors\"")+" webtunnel="+json.Contains("webtunnel")+" obfs4="+json.Contains("obfs4")+" bridge_strings="+json.Contains("bridge_strings"));
       var lines=TorBridges.Parse(TorBridges.ReadMoat(json));
       foreach(string kind in types)Console.WriteLine("Valid "+kind+" "+lines.Count(l=>l.StartsWith(kind+" ")));
       return lines;
    }catch(Exception e){Console.WriteLine("Moat result "+e.GetType().Name);return new string[0];}
 }
 static async Task<bool> Run(string kind,string lines,CancellationToken token,Action<string[]> save,Node via=null){
    using(var gate=new TorSocks(0))
    using(var end=CancellationTokenSource.CreateLinkedTokenSource(token)){
       var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
       string last="";
       var session=new TorSession(gate,v=>{if(last!=v.Stage){last=v.Stage;Console.WriteLine(kind+" "+v.Stage+" "+v.Percent);}if(v.Stage=="torOnline")ready.TrySetResult(true);});
       var seen=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>();
       session.ViaVpn=via;
       session.Diagnostic=v=>{if(seen.TryAdd(v,true))Console.WriteLine("warning "+v);};
       Store.Dir=Path.Combine(Root,Guid.NewGuid().ToString("N"));
       var run=session.Run(kind,lines,end.Token);
       bool ok=false;
       try{
         if(await Task.WhenAny(run,ready.Task)==ready.Task){
            ok=await TorSocks.Verify(gate.Port,token,35000);
            Console.WriteLine("Verified "+kind+" "+ok);
            if(save!=null){
               await Get(gate.Port,"",token);
               save(await Get(gate.Port,"ru",token));
            }
         }
       }finally{end.Cancel();}
       Console.WriteLine(kind+" ended "+await run);
       return ok;
    }
 }
 static async Task Test(){
   using(var stop=new CancellationTokenSource(320000)){
     var token=stop.Token;
     TorMoat.Diagnostic=s=>Console.WriteLine("Moat "+s);
     var outside=Get(0,"ru",token);
     var built=Run("obfs4","",token,null);
     string[] lines=new string[0];
     await Run("snowflake","",token,x=>lines=x);
     var extra=await outside;
     await built;
     var tasks=new List<Task<bool>>();
     foreach(string kind in new[]{"webtunnel","obfs4"}){
        string bridges=string.Join("\n",lines.Concat(extra).Where(l=>l.StartsWith(kind+" ")).Distinct().Take(8));
        if(bridges.Length!=0){Console.WriteLine("Testing supplied "+kind);tasks.Add(Run(kind,bridges,token,null));}
     }
     await Task.WhenAll(tasks);
   }
 }
 static async Task<bool> Vpn(Node node,bool protect){
   using(var stop=new CancellationTokenSource(310000)){
     var token=stop.Token;
     Console.WriteLine("Requesting official settings via isolated local VPN proxy");
     var lines=TorBridges.Parse(await TorBridges.ViaVpn("auto",node,token,true));
     bool ok=false;
     foreach(string kind in protect?new[]{"obfs4","webtunnel"}:new[]{"webtunnel","obfs4"}){
       var subset=lines.Where(x=>x.StartsWith(kind+" ")).ToArray();
       Console.WriteLine("Valid "+kind+" "+subset.Length);
       if(subset.Length>0)ok=await Run(kind,string.Join("\n",subset),token,null,protect?node:null)||ok;
     }
     return ok;
   }
 }
 static int Main(string[] args){
   bool builtins=args.Length==1&&args[0]=="--bundled-entry";
   bool protect=builtins||args.Length==1&&args[0]=="--vpn-entry";
   bool useVpn=protect||args.Length==1&&args[0]=="--current-vpn";
   Node node=null;
   if(useVpn){
     try{node=Store.Read<State>().Active;}catch{Console.WriteLine("No selected VPN");return 2;}
     if(node==null||node.IsWarp||!TorSystem.HasAdapter()){Console.WriteLine("No active test route");return 2;}
   }
   Store.Dir=Root;
   try{
       if(builtins){
         using(var end=new CancellationTokenSource(330000))
            return Run("obfs4","",end.Token,null,node).GetAwaiter().GetResult()?0:1;
       }
       if(useVpn)return Vpn(node,protect).GetAwaiter().GetResult()?0:1;
       Test().GetAwaiter().GetResult();return 0;
   }
   catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
   finally{SpinWait.SpinUntil(()=>{try{if(Directory.Exists(Root))Directory.Delete(Root,true);return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}},3000);}
 }
}
