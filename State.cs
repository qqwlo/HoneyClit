using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
public class SourceLabel {public string Group,Tag;}
// Reuse scratch space within one merge or selection, never across profile changes.
sealed class EndpointKeys {
 readonly JavaScriptSerializer serializer=new JavaScriptSerializer{MaxJsonLength=16777216};
 readonly Map ordered=new Map();
 string[] keys=new string[8];
 internal string Get(Map config){
  if(keys.Length<config.Count)keys=new string[config.Count];
  int count=0;
  foreach(var pair in config)if(pair.Key!="tag")keys[count++]=pair.Key;
  Array.Sort(keys,0,count,StringComparer.Ordinal);
  for(int i=0;i<count;i++)ordered.Add(keys[i],config[keys[i]]);
  try{return serializer.Serialize(ordered);}
  finally{ordered.Clear();}
 }
}
public class Node {
 public Map Config;
 internal string CachedTag,CachedCountry;
 public string WarpConfig;
 public bool WarpIPv6,WarpFallback;
 public string WarpVersion="";
 [ScriptIgnore] public bool IsWarp {get{return !string.IsNullOrEmpty(WarpConfig);}}
 public string Alias="", Group="";
 public bool Star;
 static readonly System.Text.RegularExpressions.Regex LteMark=new System.Text.RegularExpressions.Regex(
    @"(?<![A-Z])LTE(?![A-Z])",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 public List<SourceLabel> Labels=new List<SourceLabel>();
 public bool MarkedLte(State state){
  var tag=Convert.ToString(Config["tag"]);
  if((!String.IsNullOrEmpty(Alias)&&LteMark.IsMatch(Alias))||LteMark.IsMatch(tag))return true;
  foreach(var label in Labels)
   if(label.Tag!=tag&&state.GroupVisible(label.Group)&&LteMark.IsMatch(label.Tag))return true;
  return false;
 }
 public void SetTag(string group,string tag){
  foreach(var label in Labels)if(label.Group==group){label.Tag=tag;return;}
  Labels.Add(new SourceLabel{Group=group,Tag=tag});
 }
 public void ShowLabel(Func<string,bool> visible){
  SourceLabel first=null;
  foreach(var label in Labels){
   if(!visible(label.Group))continue;
   if(label.Group==Group){Config["tag"]=label.Tag;return;}
   if(first==null)first=label;
  }
  if(first!=null)Config["tag"]=first.Tag;
 }
 // Old profiles have just Group. A repeated endpoint belongs to each of its sources.
 public List<string> OtherGroups=new List<string>();
 public bool InGroup(string name){return Group==name||OtherGroups.Contains(name);}
 public void Associate(string name){if(!InGroup(name))OtherGroups.Add(name);}
 public bool Detach(string name){
  Labels.RemoveAll(l=>l.Group==name);
  if(Group!=name){OtherGroups.Remove(name);return false;}
  if(OtherGroups.Count==0)return true;
  Group=OtherGroups[0];OtherGroups.RemoveAt(0);return false;
 }
 public DateTime TestedUtc;
 public int Good,Bad,Last,Mean,Jitter;
 [ScriptIgnore] public string Name { get {return Alias.Length>0?Alias:(string)Config["tag"];} }
 [ScriptIgnore] public string Key {get {return new EndpointKeys().Get(Config);}}
 [ScriptIgnore] public int Score {get {return Last<=0?int.MaxValue:Mean+Jitter+1000*Bad/Math.Max(1,Good+Bad)-(Star?30:0);}}
 static void Observe(Task t){
  t.ContinueWith(f=>{var ignored=f.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
 }
 public async Task Probe(int timeout,CancellationToken cancel=default(CancellationToken)) {
  cancel.ThrowIfCancellationRequested();
  if(IsWarp)return;
  int ms=0;
  try {
   using(var c=new TcpClient(((string)Config["server"]).Contains(":")?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork)){
    var sw=Stopwatch.StartNew();
    var t=c.ConnectAsync((string)Config["server"],Convert.ToInt32(Config["server_port"]));
    using(var timer=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
     var delay=Task.Delay(timeout,timer.Token);
     if(await Task.WhenAny(t,delay)==t){timer.Cancel();await t;ms=Math.Max(1,(int)sw.ElapsedMilliseconds);}
     else Observe(t);
    }
   }
  } catch{}
  cancel.ThrowIfCancellationRequested();
  RecordDelay(ms);
 }
 public void RecordDelay(int ms){
  TestedUtc=DateTime.UtcNow;
  if(Good+Bad>=32){Good/=2;Bad/=2;}
  Last=ms;
  if(ms==0)Bad++;
  else {if(Good++==0)Mean=ms;Jitter=(2*Jitter+Math.Abs(ms-Mean))/3;Mean=(2*Mean+ms)/3;}
 }
}
public class Feed {
 public string Name,Url,Info="";
 public string DeviceOrigin="";
 public DateTime Updated;
 public int Skipped,Profile;
 public bool Hidden,Named;
 public string Title="";
 public DateTime Attempt;
 public string Failure="";
 public long Limit,Used,Expires;
 public bool HasDownload,HasUpload;
 public bool HasUsage(){return HasDownload||HasUpload;}
 public long Remaining(){return Math.Max(0,Limit-Used);}
 public void ReadTraffic(IEnumerable<string> headers){
  var fields=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
  foreach(var value in headers)foreach(var part in value.Split(';')){
   var kv=part.Split('=');long v;
   if(kv.Length==2&&long.TryParse(kv[1].Trim(),System.Globalization.NumberStyles.None,
     System.Globalization.CultureInfo.InvariantCulture,out v)&&v>=0)fields[kv[0].Trim()]=v;
  }
  long download,upload;
  HasDownload=fields.TryGetValue("download",out download);
  HasUpload=fields.TryGetValue("upload",out upload);
  Used=(long)Math.Min((decimal)long.MaxValue,(decimal)upload+download);
  fields.TryGetValue("total",out Limit);
  if(!fields.TryGetValue("expire",out Expires)||Expires>=253402214400L)Expires=0;
 }
}
public class FeedEvent {public string Name,Error;public DateTime At;}
public class HistoryEntry {
 public DateTime StartUtc;
 public int Mode;
 public long Seconds,Down,Up;
}
// Keep appearance fields at the top level so older profiles and backups still load.
// Saved styles are plain AppearanceSettings objects. Never serialize a State as a preset.
public class AppearanceSettings {
 public string LookName="",Accent="",CustomAccent="",AmbientColor="",ChartDown="",ChartUp="";
 public int Theme,Palette,FlagStyle,AnimationMode=1,Backdrop,Glass=68,Glow=74,Curve=24,ButtonCurve=20,Tempo=100;
 public bool CompactMenu,HideIntro,ReduceMotion,FocusChosen;
 public static bool IsHex(string text){
  return text!=null&&text.Length==7&&text[0]=='#'&&text.Skip(1).All(Uri.IsHexDigit);
 }
 public void NormalizeLook(){
  if(Theme<0||Theme>2)Theme=0;
  if(AnimationMode<0||AnimationMode>2)AnimationMode=1;
  if(Palette<0||Palette>4)Palette=0;
  if(FlagStyle<0||FlagStyle>2)FlagStyle=0;
  if(ReduceMotion)AnimationMode=2;
  if(Backdrop<0||Backdrop>2)Backdrop=0;
  Glass=Math.Max(0,Math.Min(100,Glass));
  Glow=Math.Max(0,Math.Min(100,Glow));
  Curve=Math.Max(6,Math.Min(32,Curve));
  ButtonCurve=Math.Max(5,Math.Min(20,ButtonCurve));
  Tempo=Math.Max(60,Math.Min(150,Tempo));
  if(!IsHex(Accent)||(!FocusChosen&&(Accent=="#F6B942"||Accent=="#3268E1")))Accent="";
  if(!IsHex(CustomAccent))CustomAccent="";
  if(!IsHex(AmbientColor))AmbientColor="";
  if(!IsHex(ChartDown))ChartDown="";
  if(!IsHex(ChartUp))ChartUp="";
 }
 public void ApplyLook(AppearanceSettings a){
  Theme=a.Theme;Palette=a.Palette;FlagStyle=a.FlagStyle;CompactMenu=a.CompactMenu;HideIntro=a.HideIntro;
  AnimationMode=a.AnimationMode;ReduceMotion=a.ReduceMotion;Tempo=a.Tempo;
  Glass=a.Glass;Glow=a.Glow;Curve=a.Curve;ButtonCurve=a.ButtonCurve;Backdrop=a.Backdrop;
  Accent=a.Accent;FocusChosen=a.FocusChosen;CustomAccent=a.CustomAccent;AmbientColor=a.AmbientColor;
  ChartDown=a.ChartDown;ChartUp=a.ChartUp;
 }
 public AppearanceSettings CaptureLook(string name){
  var a=new AppearanceSettings{LookName=name};a.ApplyLook(this);return a;
 }
}
public class State : AppearanceSettings {
 public const int SmartMode=4;
 public bool DirectYouTube=true,DirectDiscord=true;
 public int BeforeSmartMode=1;
 public List<AppearanceSettings> Looks=new List<AppearanceSettings>();
 public List<string> RecentColors=new List<string>();
 public bool AppUpdates=true;
 public List<Node> Nodes=new List<Node>();
 public List<Feed> Feeds=new List<Feed>();
 public List<HistoryEntry> History=new List<HistoryEntry>();
 public bool CloseHint,ExcludeLte=true,Recover=true;
 public int GraphPeriod=60;
 public bool Cumulative;
 public string FlowSettings="";
 public bool FlowUpdates;
 public int PreferredHours=24,SelectionPolicy;
 public List<FeedEvent> FeedEvents=new List<FeedEvent>();
 public int Sort,LastProxyMode;
 public double WindowWidth,WindowHeight;
 public bool Maximized;
 public int Selected,Mode,Lang,Policy,Port=2080,Mtu=1500,Timeout=4000,Hours=24,Parallel=4,Check=60;
 public bool Auto,Min,Tray=true,Connect,Retry=true;
 public string Rules="";
 public long Down,Up;
 [ScriptIgnore] public Node Active {get{return Nodes.ElementAtOrDefault(Selected);}}
 public bool GroupVisible(string g){
  if(!String.IsNullOrEmpty(g))foreach(var f in Feeds)if(f.Hidden&&f.Name==g)return false;
  return true;
 }
 public string VisibleSource(Node n){
  if(n==null)return null;
  if(GroupVisible(n.Group))return n.Group??"";
  foreach(var group in n.OtherGroups)if(GroupVisible(group))return group??"";
  return null;
 }
 public bool Visible(Node n){return VisibleSource(n)!=null;}
 public bool FilteredLte(Node n){return ExcludeLte&&!n.IsWarp&&n.MarkedLte(this);}
 public bool Listed(Node n){return Visible(n)&&!FilteredLte(n);}
 public bool Eligible(Node n){return Listed(n)&&!n.IsWarp;}
 public void EnsureVisible(){
  Func<string,bool> visible=GroupVisible;
  foreach(var n in Nodes)n.ShowLabel(visible);
  if(!Listed(Active))Selected=Nodes.FindIndex(Listed);
 }
 public void Normalize(){
  NormalizeLook();
  Looks=(Looks??new List<AppearanceSettings>()).Where(a=>a!=null&&!string.IsNullOrWhiteSpace(a.LookName)&&a.LookName.Length<=36).Take(12).ToList();
  foreach(var item in Looks)item.NormalizeLook();
  RecentColors=(RecentColors??new List<string>()).Where(IsHex).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
  if(GraphPeriod!=30&&GraphPeriod!=60&&GraphPeriod!=300)GraphPeriod=60;
  if(Nodes==null||Feeds==null||Nodes.Any(n=>n==null||n.Config==null||!n.Config.ContainsKey("tag")||!n.Config.ContainsKey("server")||!n.Config.ContainsKey("type")))throw new InvalidDataException();
  if(FeedEvents==null)FeedEvents=new List<FeedEvent>();
  if(SelectionPolicy<0||SelectionPolicy>2)SelectionPolicy=0;
  if(Hours>0)PreferredHours=Hours;
  if(History==null)History=new List<HistoryEntry>();
  foreach(var node in Nodes){
   if(node.IsWarp&&string.IsNullOrEmpty(node.WarpVersion)){
    var legacy=System.Text.RegularExpressions.Regex.Match(Convert.ToString(node.Config["tag"]),@"^WARP · AWG (2\.0|3\.0|3\.1) · ");
    if(legacy.Success){node.WarpVersion=legacy.Groups[1].Value;node.WarpFallback=true;}
   }
   if(node.OtherGroups==null)node.OtherGroups=new List<string>();
   if(node.Alias==null)node.Alias="";
   if(node.Group==null)node.Group="";
   if(node.Labels==null)node.Labels=new List<SourceLabel>();
   node.Labels.RemoveAll(x=>x==null||x.Tag==null||!node.InGroup(x.Group));
   if(!node.Labels.Any(x=>x.Group==node.Group))node.SetTag(node.Group,Convert.ToString(node.Config["tag"]));
  }
  if(Selected<0||Selected>=Nodes.Count)Selected=0;
  if(Mode<0||Mode>SmartMode)Mode=0;
  if(BeforeSmartMode<0||BeforeSmartMode>3)BeforeSmartMode=1;
  if(LastProxyMode<0||LastProxyMode==3||LastProxyMode>SmartMode)LastProxyMode=0;
  if(Policy<0||Policy>2)Policy=0;
  if(Lang<0||Lang>2)Lang=0;
  if(Sort<0||Sort>2)Sort=0;
  if(Parallel<1||Parallel>16)Parallel=4;
  if(Port<1024||Port>65535)Port=2080;
  if(Mtu<1280||Mtu>9000)Mtu=1500;
  if(Timeout<500||Timeout>60000)Timeout=4000;
  if(Hours<0||Hours>720)Hours=24;
  if(Check<15||Check>3600)Check=60;
  Rules=Rules??"";EnsureVisible();
 }
 public int Merge(List<Map> configs,string group){
  if(configs==null||configs.Count==0)throw new FormatException();
  var old=Active;
  var keys=new EndpointKeys();
  var previous=new Dictionary<string,Node>(Math.Max(Nodes.Count,configs.Count),StringComparer.Ordinal);
  foreach(var n in Nodes){
   string key=keys.Get(n.Config);
   if(!previous.ContainsKey(key))previous.Add(key,n);
  }
  int added=0;
  var keep=new HashSet<Node>();
  foreach(var config in configs){
   string key=keys.Get(config);
   Node existing;
   if(previous.TryGetValue(key,out existing)){
    if(existing.Group==group)existing.Config=config;
    existing.Associate(group);
   }else{
    existing=new Node{Config=config,Group=group};
    previous.Add(key,existing);Nodes.Add(existing);added++;
   }
   existing.SetTag(group,Convert.ToString(config["tag"]));keep.Add(existing);
  }
  if(group!="")Nodes.RemoveAll(n=>!keep.Contains(n)&&n.InGroup(group)&&n.Detach(group));
  Selected=Math.Max(0,Nodes.IndexOf(old));EnsureVisible();
  return added;
 }
}
class FeedException:Exception {
 internal readonly string Origin;
 public FeedException(string code,string origin=null):base(code){Origin=origin;}
}
// One import owns this result. It never becomes part of the stored subscription.
sealed class FeedPayload {
 internal List<Map> Entries;
 internal int Skipped;
 internal void Parse(string body,bool partial){
  Entries=Import.Parse(body,partial,out Skipped);
 }
}
static class Store {
#if PORTABLE
 public static string Dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
 public static void CheckPortable(){
  try{
   Directory.CreateDirectory(Dir);
   if((File.GetAttributes(Dir)&FileAttributes.ReparsePoint)!=0)throw new IOException();
   using(var probe=new FileStream(Path.Combine(Dir,Guid.NewGuid().ToString("N")),FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){}
  }catch(Exception){
   System.Windows.MessageBox.Show("Распакуйте Portable в личную папку с правом записи. Папка Data не должна быть ссылкой.",App.Product);
   throw;
  }
 }
#else
 public static string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HoneyClit");
#endif
 public static string Json(object o){return new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(o);}
 public static T Parse<T>(string s){return new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<T>(s);}
 public static void Save(object o,string name="state"){
  Directory.CreateDirectory(Dir);
  string f=Path.Combine(Dir,name);
  byte[] clear=Encoding.UTF8.GetBytes(Json(o)),encrypted;
  try{encrypted=ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser);}
  finally{Array.Clear(clear,0,clear.Length);}
  string temporary=f+"."+Guid.NewGuid().ToString("N")+".new";
  bool created=false;
  try{
   using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    output.Write(encrypted,0,encrypted.Length);
   }
   if(File.Exists(f))File.Replace(temporary,f,null);else File.Move(temporary,f);
   created=false;
  }finally{
   if(created)try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 public static T Read<T>(string name="state") where T:new(){
  string f=Path.Combine(Dir,name);
  if(!File.Exists(f))return new T();
  var clear=ProtectedData.Unprotect(File.ReadAllBytes(f),null,DataProtectionScope.CurrentUser);
  try{return Parse<T>(Encoding.UTF8.GetString(clear));}
  finally{Array.Clear(clear,0,clear.Length);}
 }
 public static bool IsSubscription(string raw){
  Uri u;
  return raw!=null&&raw.IndexOfAny(new[]{'\r','\n'})<0&&Uri.TryCreate(raw.Trim(),UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo==""&&(u.AbsolutePath!="/"||u.Query!="");
 }
 internal static string ProviderTitle(string raw){
  if(string.IsNullOrWhiteSpace(raw)||raw.Length>512)return "";
  string title=raw.Trim();
  var utf8=new UTF8Encoding(false,true);
  try{
   if(title.StartsWith("base64:",StringComparison.OrdinalIgnoreCase)){
    string data=title.Substring(7).Trim().Replace('-','+').Replace('_','/');
    title=utf8.GetString(Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'=')));
   }else if(title.Any(c=>c>=128)&&title.All(c=>c<=255)){
    try{title=utf8.GetString(Encoding.GetEncoding(28591).GetBytes(title));}catch(DecoderFallbackException){}
   }
  }catch(FormatException){return "";}catch(DecoderFallbackException){return "";}
  if(title.Length>80||title.Any(char.IsControl)||title.Contains("://")||title.Contains("@")||title.Contains("?")||
     title.Contains("/")||title.Contains("\\")||title.Contains("\uFFFD"))return "";
  return title.Trim();
 }
 static bool ClientDenied(string body){
  string text=body.Substring(0,Math.Min(4096,body.Length)).TrimStart().ToLowerInvariant();
  if(text.Contains("://")&&!text.StartsWith("<")&&!text.StartsWith("{"))return false;
  return new[]{"unsupported client","unsupported_client","unsupported app","client is not supported","client not supported","application is not supported","app is not supported","клиент не поддерживается","приложение не поддерживается","неподдерживаемый клиент","неподдерживаемое приложение","только для happ","only for happ"}.Any(text.Contains);
 }
 static string ExpandBody(string body){
  body=body.TrimStart('\ufeff',' ','\t','\n','\r');
  if(body.Length==0||body[0]=='<'||body[0]=='['||body[0]=='{'||body.Contains("://")||body.Contains("proxies:"))return body;
  int offset=0;
  while(offset<body.Length&&body[offset]=='#'){
   int newline=body.IndexOf('\n',offset);
   if(newline<0)return body;
   offset=newline+1;
  }
  try{
   var text=System.Text.RegularExpressions.Regex.Replace(body.Substring(offset),@"\s+","").Replace('-','+').Replace('_','/');
   var bytes=Convert.FromBase64String(text.PadRight((text.Length+3)/4*4,'='));
   try{return body.Substring(0,offset)+new UTF8Encoding(false,true).GetString(bytes).TrimStart('\ufeff');}
   finally{Array.Clear(bytes,0,bytes.Length);}
  }catch(FormatException){return body;}catch(DecoderFallbackException){return body;}
 }
 public static Task<string> Download(Feed f,CancellationToken token=default(CancellationToken)){return Fetch(f,token,false);}
 public static async Task<string> Fetch(Feed f,CancellationToken token,bool direct,IWebProxy proxy=null,FeedPayload parsed=null){
  using(var handler=new HttpClientHandler{UseProxy=proxy!=null||!direct,Proxy=proxy,UseCookies=false,SslProtocols=System.Security.Authentication.SslProtocols.Tls12,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})
   return await FetchResponse(f,token,handler,parsed).ConfigureAwait(false);
 }
 internal static async Task<string> FetchResponse(Feed f,CancellationToken token,HttpMessageHandler handler,FeedPayload parsed=null){
  if(parsed==null)parsed=new FeedPayload();
  parsed.Entries=null;parsed.Skipped=0;
  var uri=new Uri(f.Url);
  if(uri.Scheme!="https"||uri.UserInfo!="")throw new FormatException();
  using(var c=new HttpClient(handler,false){Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=1500000}){
   c.DefaultRequestHeaders.UserAgent.ParseAdd("HoneyClit/"+App.Version);
   string[] formats={"text/plain, application/json, application/yaml, */*;q=0.1","text/plain","application/json","application/yaml, text/yaml"};
   using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
    deadline.CancelAfter(TimeSpan.FromSeconds(25));
    int hops=0;
    string deviceId=null;
    foreach(int profile in f.Profile>0&&f.Profile<formats.Length?new[]{f.Profile}:new[]{0,1,2,3}){
     c.DefaultRequestHeaders.Accept.Clear();c.DefaultRequestHeaders.Accept.ParseAdd(formats[profile]);
     while(true){
      var origin=SubscriptionDevice.Origin(uri);
      bool sendDevice=origin==f.DeviceOrigin;
      using(var request=new HttpRequestMessage(HttpMethod.Get,uri)){
       if(sendDevice){
        if(deviceId==null)deviceId=await Task.Run(()=>SubscriptionDevice.Identifier(origin),deadline.Token).ConfigureAwait(false);
        request.Headers.Add("x-hwid",deviceId);
        request.Headers.Add("x-device-os","Windows");
       }
      using(var response=await c.SendAsync(request,deadline.Token).ConfigureAwait(false)){
       int status=(int)response.StatusCode;
       if(status==301||status==302||status==303||status==307||status==308){
        Uri next;
        if(++hops>4||response.Headers.Location==null||!Uri.TryCreate(uri,response.Headers.Location,out next)||
           next.Scheme!="https"||next.UserInfo!=""||next.IsLoopback&&!uri.IsLoopback)throw new FeedException("redirect");
        uri=next;continue;
       }
       SubscriptionDevice.Check(response,origin,sendDevice);
       if((status==406||status==415)&&f.Profile==0&&profile<3)break;
       if(!response.IsSuccessStatusCode&&status!=403&&status!=401)throw new FeedException("HTTP "+status);
       string body;
       try{body=response.Content==null?"":await response.Content.ReadAsStringAsync().ConfigureAwait(false);}
       catch(InvalidOperationException){throw new FeedException("charset");}
       body=ExpandBody(body);
       bool html=body.StartsWith("<",StringComparison.Ordinal);
       bool denied=ClientDenied(body);
       // Text in a server label or provider notice is not itself a rejection.
       if(denied&&response.IsSuccessStatusCode&&!html){
        try{parsed.Parse(body,true);denied=false;}catch(FormatException){}
       }
       if((denied||body.Length==0)&&!sendDevice&&SubscriptionDevice.Active(response))
        throw new FeedException("deviceRequired",origin);
       if(denied)throw new FeedException("denied");
       if(status==403||status==401)throw new FeedException("HTTP "+status);
       if(html){
        if(f.Profile==0&&profile<3)break;
        throw new FeedException("html");
       }
       if(profile<3&&f.Profile==0&&parsed.Entries==null){
        try{parsed.Parse(body,true);}
        catch(FormatException){break;}
       }
       if(body.Length==0)throw new FormatException();
       IEnumerable<string> values;
       if(response.Headers.TryGetValues("profile-title",out values)||response.Content.Headers.TryGetValues("profile-title",out values))
        f.Title=ProviderTitle(values.FirstOrDefault());
       if(response.Headers.TryGetValues("subscription-userinfo",out values)||response.Content.Headers.TryGetValues("subscription-userinfo",out values))
        f.ReadTraffic(values);
       using(var lines=new StringReader(body))for(int line=0;line<16;line++){
        string header=lines.ReadLine();
        if(header==null)break;
        header=header.Trim();
        if(header.StartsWith("#profile-title:",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty(f.Title))f.Title=ProviderTitle(header.Substring(15));
        if(header.StartsWith("#subscription-userinfo:",StringComparison.OrdinalIgnoreCase)&&!f.HasUsage()&&f.Limit==0&&f.Expires==0)f.ReadTraffic(new[]{header.Substring(23)});
       }
       return body;
      }
      }
     }
    }
    throw new FormatException();
   }
  }
 }
}
