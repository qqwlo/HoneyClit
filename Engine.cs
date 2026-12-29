using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

class ProxyBackup {
 internal const string BackupFile="restore";
 public string Server,Own;
 public string Exceptions;
 public bool ClearExceptions;
 public int Enabled;
 const string InternetSettings=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
#if TEST
 internal static string PathKey=InternetSettings;
#else
 const string PathKey=InternetSettings;
#endif
 public static bool HasPac(){
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey))
   return k!=null&&!String.IsNullOrWhiteSpace(k.GetValue("AutoConfigURL") as string);
 }
 public static bool InUse(){
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey)){
   return k==null||!String.IsNullOrWhiteSpace(k.GetValue("AutoConfigURL") as string)||
      !object.Equals(k.GetValue("ProxyEnable",0),0);
  }
 }
 internal static bool OwnsExclusive(int port){
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey)){
   return k!=null&&object.Equals(k.GetValue("ProxyEnable"),1)&&
      object.Equals(k.GetValue("ProxyServer"),"127.0.0.1:"+port)&&
      String.IsNullOrWhiteSpace(k.GetValue("AutoConfigURL") as string)&&
      String.IsNullOrWhiteSpace(k.GetValue("ProxyOverride") as string);
  }
 }
 [DllImport("wininet.dll")]static extern bool InternetSetOption(IntPtr h,int option,IntPtr data,int len);
 static void Notify(){
#if TEST
  if(PathKey!=InternetSettings)return;
#endif
  foreach(int i in new[]{39,37})InternetSetOption(IntPtr.Zero,i,IntPtr.Zero,0);
 }
 public static void Apply(int port,bool exclusive=false){
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey,true)){
   if(!String.IsNullOrEmpty(k.GetValue("AutoConfigURL") as string)||exclusive&&
     (InUse()||File.Exists(Path.Combine(Store.Dir,BackupFile))))throw new InvalidOperationException();
   var b=new ProxyBackup{Server=k.GetValue("ProxyServer") as string,Enabled=(int)k.GetValue("ProxyEnable",-1),Own="127.0.0.1:"+port,
     Exceptions=exclusive?(string)k.GetValue("ProxyOverride"):null,ClearExceptions=exclusive};
   Store.Save(b,BackupFile);
   try{
    k.SetValue("ProxyServer",b.Own);
    if(exclusive)k.SetValue("ProxyOverride","");
    k.SetValue("ProxyEnable",1);Notify();
   }catch{Restore();throw;}
  }
 }
 public static void Restore(){
  string path=Path.Combine(Store.Dir,BackupFile);
  if(!File.Exists(path))return;
  var b=Store.Read<ProxyBackup>(BackupFile);
  using(var k=Registry.CurrentUser.OpenSubKey(PathKey,true)){
   if((string)k.GetValue("ProxyServer")==b.Own){
    if(b.ClearExceptions&&String.Equals(k.GetValue("ProxyOverride") as string,"",StringComparison.Ordinal)){
     if(b.Exceptions==null)k.DeleteValue("ProxyOverride",false);else k.SetValue("ProxyOverride",b.Exceptions);
    }
    if(b.Server==null)k.DeleteValue("ProxyServer",false);else k.SetValue("ProxyServer",b.Server);
    if(b.Enabled==-1)k.DeleteValue("ProxyEnable",false);else k.SetValue("ProxyEnable",b.Enabled);
    Notify();
   }
  }
  File.Delete(path);
 }
}
partial class Engine {
 public Process Core;
 public int Api;
 string secret;
 bool ownsProxy;
 public bool Live {get{return Core!=null&&!Core.HasExited&&(warp==null||warp.Live);}}
 static string Base=AppDomain.CurrentDomain.BaseDirectory;
 static void Verify(string file,string hash){
  using(var sha=SHA256.Create())using(var stream=File.OpenRead(Base+file))
   if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=hash)throw new InvalidDataException();
 }
 // Keep read-only handles open from verification through the lifetime of the child.
 sealed class CoreFiles:IDisposable {
  FileStream program,library;
  public CoreFiles(){
   try{
    program=File.OpenRead(Base+"sing-box.exe");
    library=File.OpenRead(Base+"libcronet.dll");
    Verify();
   }catch{Dispose();throw;}
  }
  public void Dispose(){if(library!=null)library.Dispose();if(program!=null)program.Dispose();}
 }
 CoreFiles files;
 static void Verify(){
  Verify("sing-box.exe","60B7336156E510111D69EBE58A82D3CEF4F96450EE1C4AA65927BD2C4BF4F663");
  Verify("libcronet.dll","605AF9EFEB8DAEAB3926F6C3F34E0F075EDF31645E2952BE2E2A5DCA13A97FC2");
 }
 internal static bool DirectIPv4Only(){
  // TUN advertises an IPv6 default route even on an IPv4-only uplink.
  // A direct socket cannot use that route to reach a public IPv6 address.
  try{
   bool ipv4=false;
   foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
    if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
    var ip=nic.GetIPProperties();
    if(ip.UnicastAddresses.Any(a=>a.Address.ToString()=="172.25.0.1"))continue;
    if(ip.UnicastAddresses.Any(a=>a.Address.AddressFamily==AddressFamily.InterNetworkV6&&
       !a.Address.IsIPv6LinkLocal&&!a.Address.IsIPv6SiteLocal&&
       ((a.Address.GetAddressBytes()[0]&0xe0)==0x20||ip.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetworkV6))))return false;
    if(ip.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork))ipv4=true;
   }
   return ipv4;
  }catch(NetworkInformationException){return false;}
 }
 public static Map Config(State s,Node n,int api,string key){
  bool tun=s.Mode==2,smart=s.Mode==State.SmartMode;
  bool selectedOnly=tun&&s.Policy==1;
  var mixed=new Map{{"type","mixed"},{"listen","127.0.0.1"},{"listen_port",s.Port}};
  var inbound=tun?new Map{{"type","tun"},{"address",new[]{"172.25.0.1/30","fdfe:1234::1/126"}},{"auto_route",true},{"strict_route",!selectedOnly},{"mtu",s.Mtu}}:mixed;
  var via=s.Mode==3?new Map{{"type","direct"}}:n.IsWarp?WarpOutbound(1,"preflight"):new Map(n.Config);via["tag"]="via";via["connect_timeout"]=s.Timeout+"ms";
  var rules=new List<Map>();
  var dnsRules=new List<Map>();
  bool domainRules=false,programRules=false,domainsOnly=false;
  if(tun){
   // In opt-in mode Windows must still be able to probe the physical
   // interface. Keep DNS reaching our adapter under the explicit rules below.
   inbound["dns_mode"]=selectedOnly?"native":"hijack";
   rules.Add(new Map{{"port",53},{"action","hijack-dns"}});
  }
  if(s.Policy!=0&&s.Mode!=3&&!smart){
   var parsed=RouteRule.Parse(s.Rules);
   domainRules=parsed.Any(x=>x.Field=="domain_suffix");
   programRules=parsed.Any(x=>x.IsProgram);
   domainsOnly=s.Policy==1&&domainRules&&parsed.All(x=>x.Field=="domain_suffix");
   // A process match is conclusive. In particular, do not hold media UDP
   // waiting for an HTTP/TLS handshake just because a domain rule exists.
   foreach(var group in parsed.GroupBy(item=>item.MatchField).OrderBy(g=>g.Key=="domain_suffix"?1:0)){
    if(group.First().IsProgram&&!tun)throw new InvalidOperationException();
    if(tun&&group.Key=="domain_suffix"){
     rules.Add(new Map{{"network","tcp"},{"action","sniff"},{"timeout","300ms"}});
     rules.Add(new Map{{"network","udp"},{"port",443},{"action","sniff"},{"timeout","300ms"}});
    }
    var values=group.Select(item=>item.MatchValue).ToArray();
    rules.Add(new Map{{group.Key,values},{"action","route"},{"outbound",s.Policy==1?"via":"local"}});
    if(tun&&group.Key!="ip_cidr")
     dnsRules.Add(new Map{{group.Key,values},{"action","route"},{"server",s.Policy==1?"secure":"outside"}});
   }
   if(tun){
    // The Windows DNS client also resolves on behalf of other processes.
    // An explicit domain/process rule above always wins. Never route app
    // traffic by a hard-coded IP or force an explicitly selected client out.
    if(selectedOnly)dnsRules.Add(new Map{{"domain_suffix",new[]{"msftconnecttest.com","msftncsi.com"}},{"action","route"},{"server","outside"}});
    bool listsDiscord=parsed.Any(x=>x.IsProgram&&
        new[]{"Discord.exe","DiscordCanary.exe","DiscordPTB.exe","DiscordDevelopment.exe"}
        .Contains(Path.GetFileName(x.Value),StringComparer.OrdinalIgnoreCase));
    if(selectedOnly!=listsDiscord){
     var domains=new[]{"discord.com","discord.gg","discordapp.com","discordapp.net","discord.media","discordcdn.com"};
     if(DirectIPv4Only()){
      var noV6=new Map{{"domain_suffix",domains},{"query_type",new[]{"AAAA"}},{"action","predefined"},{"rcode","NOERROR"}};
      // Explicit proxy rules retain precedence. An excluded EXE may send
      // its own DNS queries instead of using the Windows DNS Client.
      if(selectedOnly)dnsRules.Add(noV6);else dnsRules.Insert(0,noV6);
     }
     dnsRules.Add(new Map{{"domain_suffix",domains},{"action","route"},{"server","outside"}});
    }
   }
  }
  var cfg=new Map{{"log",new{disabled=true}},{"inbounds",new[]{inbound}},{"outbounds",new[]{via,new Map{{"type","direct"},{"tag","local"}}}},
   {"route",new Map{{"auto_detect_interface",tun},{"rules",rules},{"final",s.Policy==1?"local":"via"},{"default_domain_resolver","os"}}},
   {"dns",new{servers=new object[]{new{type="local",tag="os"}}}},
   {"experimental",new{clash_api=new{external_controller="127.0.0.1:"+api,secret=key}}}};
  if(smart)SmartRules.Configure((Map)cfg["route"],rules);
  if(tun){
   // Leave other ambiguous Windows DNS queries inside the tunnel when
   // selecting applications or IPs.
   if(programRules){
    ((Map)cfg["route"])["find_process"]=true;
    // Clients can cache the old system proxy across a mode switch.
    // Keep loopback in the same core, subject to the same process rules.
    cfg["inbounds"]=new[]{inbound,mixed};
   }
   cfg["dns"]=new{servers=new object[]{
     new{type="https",tag="secure",server="1.1.1.1",detour="via"},
     new{type="https",tag="outside",server="1.0.0.1"},
     new{type="local",tag="os"}},
     rules=dnsRules,reverse_mapping=domainRules,final=domainsOnly?"outside":"secure"};
  }
  return cfg;
 }
 static Process Launch(string command,string json){
  var info=new ProcessStartInfo(Base+"sing-box.exe",command+" -c stdin"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=Base};
  var p=Process.Start(info);
  p.BeginErrorReadLine();p.BeginOutputReadLine();
  try{var data=Encoding.UTF8.GetBytes(json);p.StandardInput.BaseStream.Write(data,0,data.Length);p.StandardInput.Close();return p;}
  catch{if(!p.HasExited)p.Kill();p.Dispose();throw;}
 }
 public static void Check(object config){
  using(var locked=new CoreFiles())
  using(var p=Launch("check",Store.Json(config))){
   if(!p.WaitForExit(15000)){p.Kill();throw new TimeoutException();}
   if(p.ExitCode!=0)throw new FormatException();
  }
 }
 public static void Validate(IEnumerable<Map> configs){
  var all=configs.Select((x,i)=>{var m=new Map(x);m["tag"]="n"+i;return m;}).ToArray();
  if(all.Length==0)throw new FormatException();
  Check(new{outbounds=all});
 }
 internal static readonly string[] ConnectivityTargets={"https://www.gstatic.com/generate_204","https://cp.cloudflare.com/generate_204"};
 // A null result means the controller cannot run this check. Do not equate
 // an unsupported, unauthenticated or malformed response to an internet outage.
 internal Task<bool?> Internet(CancellationToken token,params string[] targets){
  return TestPath("via",token,targets);
 }
 internal async Task<bool?> TestPath(string outbound,CancellationToken token,params string[] targets){
  var delay=await MeasurePath(outbound,token,targets);
  return delay.HasValue?(bool?)(delay.Value>0):null;
 }
 // The core times the outbound request. Controller round-trip, WPF dispatch
 // and time spent trying a different target are not part of this sample.
 internal async Task<int?> MeasurePath(string outbound,CancellationToken token,params string[] targets){
  if(targets.Length==0)targets=ConnectivityTargets;
  int tested=0;
  var process=Core;
  if(process==null||!Live)return null;
  using(var h=new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})
  using(var c=new HttpClient(h){Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=4096}){
   c.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",secret);
   foreach(string target in targets){
    token.ThrowIfCancellationRequested();
    try{
     if(process!=Core||!Live)return null;
     if(!target.StartsWith("https://",StringComparison.OrdinalIgnoreCase))throw new FormatException();
     var url="http://127.0.0.1:"+Api+"/proxies/"+Uri.EscapeDataString(outbound)+"/delay?timeout=4200&url="+Uri.EscapeDataString(target);
     using(var result=await c.GetAsync(url,token)){
      if(process!=Core)return null;
      if(result.IsSuccessStatusCode){
       var data=Store.Parse<Map>(await result.Content.ReadAsStringAsync());
       object value;
       if(data.TryGetValue("delay",out value)&&value is int&&(int)value>=0&&(int)value<=60000)
        return Math.Max(1,(int)value);
       return null;
      }
      if(result.StatusCode==HttpStatusCode.GatewayTimeout||result.StatusCode==HttpStatusCode.ServiceUnavailable||
        result.StatusCode==HttpStatusCode.BadGateway) tested++;
      else return null;
     }
    }catch(Exception){token.ThrowIfCancellationRequested();}
   }
   return tested==targets.Length?(int?)0:null;
  }
 }
 HttpClient counters;
 [System.Runtime.Serialization.DataContract]
 sealed class TrafficTotals {
  [System.Runtime.Serialization.DataMember(Name="downloadTotal",IsRequired=true)] public long Download{get;set;}
  [System.Runtime.Serialization.DataMember(Name="uploadTotal",IsRequired=true)] public long Upload{get;set;}
 }
 // The bundled core ends its compact /connections snapshot with the totals.
 // Anchor both fields to the final object end; per-connection metadata is unrelated.
 static readonly System.Text.RegularExpressions.Regex TotalFields=new System.Text.RegularExpressions.Regex(
  @"(?:\]|null),""downloadTotal"":([0-9]{1,19}),(?:""memory"":[0-9]{1,20},)?""uploadTotal"":([0-9]{1,19})\}[\r\n]*\z",
  System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 internal static long[] CompactTotals(Stream stream){
  if(!stream.CanSeek)return null;
  int count=(int)Math.Min(128L,stream.Length);
  if(count==0)return null;
  var tail=new byte[count];
  stream.Seek(-count,SeekOrigin.End);
  try{
   int offset=0;
   while(offset<count){
    int read=stream.Read(tail,offset,count-offset);
    if(read==0)return null;
    offset+=read;
   }
   var match=TotalFields.Match(Encoding.ASCII.GetString(tail));
   long down,up;
   if(match.Success&&long.TryParse(match.Groups[1].Value,out down)&&long.TryParse(match.Groups[2].Value,out up))
    return new[]{down,up};
   return null;
  }finally{stream.Position=0;}
 }
 public async Task<long[]> Totals(){
  var client=counters;
  if(client==null)throw new InvalidOperationException();
  // Keep the HTTP size and time limits. Read from its buffer without copying the entire body.
  using(var response=await client.GetAsync("http://127.0.0.1:"+Api+"/connections").ConfigureAwait(false)){
   response.EnsureSuccessStatusCode();
   using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false)){
    var fast=CompactTotals(stream);
    if(fast!=null)return fast;
    var serializer=new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(TrafficTotals));
    var totals=(TrafficTotals)serializer.ReadObject(stream);
    return new[]{totals.Download,totals.Upload};
   }
  }
 }
 [DllImport("kernel32.dll")]static extern IntPtr CreateJobObject(IntPtr attr,string name);
 [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr job,int type,byte[] buf,int size);
 Microsoft.Win32.SafeHandles.SafeFileHandle job;
 internal static Microsoft.Win32.SafeHandles.SafeFileHandle AttachChild(Process p){
  var handle=new Microsoft.Win32.SafeHandles.SafeFileHandle(CreateJobObject(IntPtr.Zero,null),true);
  // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION. KILL_ON_JOB_CLOSE ends only our child.
  var buf=new byte[144];BitConverter.GetBytes(0x2000).CopyTo(buf,16);
  if(handle.IsInvalid||!SetInformationJobObject(handle.DangerousGetHandle(),9,buf,buf.Length)||
     !AssignProcessToJobObject(handle.DangerousGetHandle(),p.Handle)){
   handle.Dispose();
   if(!p.HasExited)p.Kill();
   throw new IOException();
  }
  return handle;
 }
 static int FreePort(){
  var l=new TcpListener(IPAddress.Loopback,0);
  try{l.Start();return ((IPEndPoint)l.LocalEndpoint).Port;}
  finally{l.Stop();}
 }
 void Prepare(){
  if(Core!=null)throw new InvalidOperationException();
  Api=FreePort();secret=Guid.NewGuid().ToString("N");
 }
 public async Task Start(State s,Node n,Action exited,CancellationToken token=default(CancellationToken)){
  // A handshake can succeed even when the subsequent HTTPS check stalls.
  // Retry once with a fresh socket before exposing the system proxy.
  for(int attempt=0;;attempt++){
   try{await StartOnce(s,n,exited,token);return;}
   catch(IOException error){
    Stop();
    if(error.Message!="https"||attempt!=0||n==null||!n.IsWarp||!n.WarpFallback)throw;
    token.ThrowIfCancellationRequested();
   }
   catch{Stop();throw;}
  }
 }
 async Task StartOnce(State s,Node n,Action exited,CancellationToken token){
  if(s.Mode==State.SmartMode){
   await Task.Run(()=>SmartRules.WriteBypass(s.DirectYouTube,s.DirectDiscord),token);
   token.ThrowIfCancellationRequested();
  }
  Prepare();
  var config=Config(s,n,Api,secret);
  if(s.Mode!=3&&n.IsWarp){
   string pass=Guid.NewGuid().ToString("N");
   WarpReply info=null;
   foreach(string candidate in WarpOptions.Candidates(n)){
    token.ThrowIfCancellationRequested();
    warp=new WarpProcess();
    info=await warp.Run(new{Action="start",Config=candidate,Password=pass,Generated=!String.IsNullOrEmpty(n.WarpVersion)&&WarpOptions.Read(candidate,"I1","")==""},token);
    if(info.Error!="handshake"&&info.Error!="noReply"&&info.Error!="path")break;
    warp.Dispose();warp=null;
   }
   if(info==null||info.Error!=""||info.Port<1)throw new IOException(info==null?"invalid":info.Error);
   ((Map[])config["outbounds"])[0]=WarpOutbound(info.Port,pass);
   if(s.Mode==2)((Map[])config["inbounds"])[0]["route_exclude_address"]=new[]{info.IP+(info.IP.Contains(":")?"/128":"/32")};
   var child=warp;
   child.Process.Exited+=(o,e)=>{if(warp==child)exited();};
   child.Process.EnableRaisingEvents=true;
  }
  if(s.Mode==2&&!FlowService.Admin())throw new IOException("tunAdmin");
  await LaunchCore(config,exited,token);
  if(s.Mode==2){
   await WaitForTun(config,token);
   // Restart only after the new interface is present. If the user cancels
   // during SCM work, let the service return to Running before unwinding.
   await Task.Run(()=>FlowService.RestartForTun(),token);
   token.ThrowIfCancellationRequested();
   if(!Live)throw new IOException();
  }
  if(warp!=null&&!await MeasureWarp(n,token))throw new IOException("https");
 }
 // The Windows interface list used for process matching lags behind the API.
 internal async Task WaitForTun(Map config,CancellationToken token){
  if(((Map)config["route"]).ContainsKey("find_process"))await Task.Delay(4200,token);
  if(!Live)throw new IOException();
 }
 public void EnableSystemProxy(int port){
  if(!Live)throw new IOException();
  ownsProxy=true;ProxyBackup.Apply(port);
 }
 // A separate controller without inbounds validates alternatives while the
 // user's current proxy and OS routes remain untouched.
 internal Task StartCandidates(Node[] nodes,int timeout,CancellationToken token){
  Prepare();
  var cfg=Config(new State{Mode=3},null,Api,secret);
  cfg.Remove("inbounds");
  cfg["outbounds"]=nodes.Select((node,i)=>{
   var profile=new Map(node.Config);profile["tag"]="candidate"+i;profile["connect_timeout"]=timeout+"ms";return profile;
  }).ToArray();
  cfg["route"]=new{auto_detect_interface=true,final="candidate0",default_domain_resolver="os"};
  return LaunchCore(cfg,()=>{},token);
 }
 // In TUN mode UseProxy=false alone still follows the broken adapter.
 // The authenticated loopback listener lives only for the refresh request.
 // Subscription recovery uses local, a smart-list bootstrap can use a chosen server.
 internal async Task<IWebProxy> StartRefreshPath(CancellationToken token,Node via=null,bool allowSocks=false){
  if(via!=null&&via.IsWarp)throw new InvalidOperationException();
  Prepare();
  int port=FreePort();while(port==Api)port=FreePort();
  string password=Guid.NewGuid().ToString("N");
  var cfg=Config(new State{Mode=via==null?3:0},via,Api,secret);
  cfg["inbounds"]=new[]{new{type=allowSocks?"mixed":"http",listen="127.0.0.1",listen_port=port,
    users=new[]{new{username="refresh",password=password}}}};
  cfg["route"]=new{auto_detect_interface=true,final=via==null?"local":"via",default_domain_resolver="os"};
  await LaunchCore(cfg,()=>{},token);
  return new WebProxy("http://127.0.0.1:"+port){Credentials=new NetworkCredential("refresh",password)};
 }
 async Task LaunchCore(Map config,Action exited,CancellationToken token){
  var locked=await Task.Run(()=>new CoreFiles(),token);
  if(token.IsCancellationRequested){locked.Dispose();token.ThrowIfCancellationRequested();}
  files=locked;
  counters=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false}){
   Timeout=TimeSpan.FromSeconds(2),MaxResponseContentBufferSize=2000000};
  counters.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",secret);
  var p=Core=Launch("run",Store.Json(config));
  job=AttachChild(p);
  p.Exited+=(o,e)=>{if(Core==p)exited();};p.EnableRaisingEvents=true;
  var wait=Stopwatch.StartNew();
  while(wait.ElapsedMilliseconds<5500&&Live){
   await Task.Delay(80,token);
   try{await Totals();}catch{continue;}
   if(!Live)break;
   token.ThrowIfCancellationRequested();
   return;
  }
  throw new IOException();
 }
 public void Stop(){
  var p=Core;Core=null;
  try{
   if(p!=null)using(p) {
    try{if(!p.HasExited){p.Kill();p.WaitForExit(2500);}}catch(InvalidOperationException){}
   }
  }finally{
   if(counters!=null){counters.Dispose();counters=null;}
   if(files!=null){files.Dispose();files=null;}
   var helper=warp;warp=null;if(helper!=null)helper.Dispose();if(job!=null)job.Dispose();job=null;if(ownsProxy){ProxyBackup.Restore();ownsProxy=false;}}
 }
}
