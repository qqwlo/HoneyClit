using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Security.Cryptography;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;

static class Updates {
#if PORTABLE
 const string Edition="Portable";
#else
 const string Edition="Client";
#endif
 const string Repo="qqwlo/HoneyClit";
 const int Limit=128*1024*1024;
 static readonly string[] Files={"HoneyWarp.exe","sing-box.exe","libcronet.dll","Readme.txt","LICENSE","GPL-3.0.txt","LICENSE-Warp.txt","LICENSE-Flowseal.txt","Honey Clit.exe"};
 static string Cache {get{return Path.Combine(Store.Dir,"updates-"+Edition);}}
 static string Pending {get{return Path.Combine(Cache,"pending");}}
 public static bool Ready {get{return Directory.Exists(Pending);}}
 internal static string VerifiedTag {get;private set;}
 internal static string ReleaseUrl(string tag){
  if(Rank(tag)==null)throw new InvalidDataException();
  return "https://github.com/"+Repo+"/releases/tag/"+tag;
 }
 public static bool Failed;
 public class Release {public string tag_name{get;set;} public bool draft{get;set;} public bool prerelease{get;set;} public Asset[] assets{get;set;}}
 public class Asset {public string name{get;set;}}
 internal static Version Rank(string tag){
  var m=Regex.Match(tag??"",@"\Av([0-9]{1,5})\.([0-9]{1,5})(?:\.([0-9]{1,5}))?(?:-beta(?:\.([1-9][0-9]{0,4}))?)?\z");
  if(!m.Success)return null;
  return new Version(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value),m.Groups[3].Success?int.Parse(m.Groups[3].Value):0,m.Groups[4].Success?int.Parse(m.Groups[4].Value):tag.Contains("-beta")?0:100000);
 }
 static string Name(string tag){return "Honey-Clit-"+tag.Substring(1)+"-"+Edition+"-x64.zip";}
 internal static string Select(Release[] releases){
  var current=Rank("v"+App.Version);
  return releases.Where(r=>r!=null&&!r.draft&&Rank(r.tag_name)!=null&&Rank(r.tag_name)>current&&
   (App.Version.Contains("-beta")||(!r.prerelease&&!r.tag_name.Contains("-beta")))&&
   r.assets!=null&&new[]{Name(r.tag_name),Name(r.tag_name)+".sig"}.All(n=>r.assets.Any(a=>a.name==n)))
   .OrderByDescending(r=>Rank(r.tag_name)).Select(r=>r.tag_name).FirstOrDefault();
 }
 static async Task<byte[]> Get(string url,int max,CancellationToken cancel){
  using(var h=new HttpClientHandler{AllowAutoRedirect=false,SslProtocols=System.Security.Authentication.SslProtocols.Tls12})
  using(var client=new HttpClient(h){MaxResponseContentBufferSize=max,Timeout=TimeSpan.FromMinutes(4)}){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("HoneyClit/"+App.Version);
   var u=new Uri(url);
   for(int i=0;i<4;i++){
    if(u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||
      !(u.Host=="api.github.com"||u.Host=="github.com"||u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"))throw new InvalidDataException();
    using(var res=await client.GetAsync(u,cancel)){
     if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){u=new Uri(u,res.Headers.Location);continue;}
     res.EnsureSuccessStatusCode();return await res.Content.ReadAsByteArrayAsync();
    }
   }
   throw new IOException();
  }
 }
 static void Verify(string tag,byte[] zip,byte[] signature){
  if(Rank(tag)==null||Rank(tag)<=Rank("v"+App.Version)||(!App.Version.Contains("-beta")&&tag.Contains("-beta"))||zip.Length>Limit||signature.Length!=384)throw new InvalidDataException();
  using(var reader=new StreamReader(typeof(Updates).Assembly.GetManifestResourceStream("UpdateKey")))
  using(var rsa=new RSACng())
  using(var sha=SHA256.Create()){
   rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(reader.ReadToEnd()),Exponent=new byte[]{1,0,1}});
   var msg=Encoding.ASCII.GetBytes(Name(tag)+"\n"+Convert.ToBase64String(sha.ComputeHash(zip)));
   if(!rsa.VerifyData(msg,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new CryptographicException();
  }
 }
 static void Safe(string path){
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
 }
 static void Clear(string dir,string[] names){
  if(!Directory.Exists(dir))return;
  Safe(dir);
  foreach(var n in names)File.Delete(Path.Combine(dir,n));
  Directory.Delete(dir);
 }
 static readonly string[] Parts={"tag","payload","signature"};
 public static void Discard(){if(Ready){Safe(Cache);Clear(Pending,Parts);}VerifiedTag=null;}
 internal static async Task<string> Feed(CancellationToken token){
  var bytes=await Get("https://github.com/"+Repo+"/releases.atom",2*1024*1024,token);
  const string prefix="https://github.com/"+Repo+"/releases/tag/";
  string best="v"+App.Version;
  using(var xml=XmlReader.Create(new MemoryStream(bytes),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null})){
   while(xml.Read()){
    if(xml.NodeType!=XmlNodeType.Element||xml.LocalName!="link"||xml.NamespaceURI!="http://www.w3.org/2005/Atom"||xml.GetAttribute("rel")!="alternate")continue;
    var href=xml.GetAttribute("href")??"";
    if(!href.StartsWith(prefix,StringComparison.Ordinal))continue;
    var tag=href.Substring(prefix.Length);
    if(Rank(tag)!=null&&Rank(tag)>Rank(best))best=tag;
   }
  }
  return best=="v"+App.Version?null:best;
 }
 public static async Task<bool> Download(CancellationToken token){
  if(Ready)return true;
  string tag=null;
  bool fallback=false;
  try{
   var json=await Get("https://api.github.com/repos/"+Repo+"/releases?per_page=30",2*1024*1024,token);
   tag=Select(Store.Parse<Release[]>(Encoding.UTF8.GetString(json)));
  }catch(HttpRequestException){
   if(!App.Version.Contains("-beta"))throw;
   fallback=true;
  }
  if(fallback)tag=await Feed(token);
  if(tag==null)return false;
  string url="https://github.com/"+Repo+"/releases/download/"+tag+"/"+Name(tag);
  var sig=await Get(url+".sig",4096,token);
  var zip=await Get(url,Limit,token);
  Verify(tag,zip,sig);
  Directory.CreateDirectory(Cache);Safe(Cache);
  string dir=Path.Combine(Cache,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   File.WriteAllBytes(Path.Combine(dir,"payload"),zip);File.WriteAllBytes(Path.Combine(dir,"signature"),sig);
   File.WriteAllText(Path.Combine(dir,"tag"),tag);
   token.ThrowIfCancellationRequested();
   Directory.Move(dir,Pending);
   VerifiedTag=tag;
  }finally{Clear(dir,Parts);}
  return true;
 }
 internal static void Replace(string root,byte[] zip){
  Safe(root);
  var stage=Path.Combine(root,".hc-"+Guid.NewGuid().ToString("N"));
  var backup=Path.Combine(root,".hc-previous-"+Edition);
  if(Directory.Exists(backup))throw new IOException();
  Directory.CreateDirectory(stage);
  try{
   using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)){
    if(archive.Entries.Count!=Files.Length||archive.Entries.Sum(x=>x.Length)>256L*1024*1024)throw new InvalidDataException();
    foreach(var n in Files){
     var entry=archive.GetEntry(n);
     if(entry==null||entry.Length==0)throw new InvalidDataException();
     using(var src=entry.Open())using(var dst=new FileStream(Path.Combine(stage,n),FileMode.CreateNew,FileAccess.Write))src.CopyTo(dst);
     Safe(Path.Combine(root,n));
    }
   }
   Directory.CreateDirectory(backup);
   try{
    foreach(var n in Files){
     var dest=Path.Combine(root,n);
     if(n=="Honey Clit.exe"){
      // Windows allows renaming a running image but prevents overwriting it.
      File.Move(dest,Path.Combine(backup,n));
      File.Move(Path.Combine(stage,n),dest);
     }else File.Replace(Path.Combine(stage,n),dest,Path.Combine(backup,n));
    }
    File.WriteAllText(Path.Combine(backup,"complete"),App.Version);
   }catch{
    bool restored=true;
    foreach(var n in Files.Reverse()){
     var old=Path.Combine(backup,n);
     try{
      if(File.Exists(old)){var dest=Path.Combine(root,n);File.Delete(dest);File.Move(old,dest);}
     }catch{restored=false;}
    }
    if(restored)Directory.Delete(backup);
    throw;
   }
  }finally{try{Clear(stage,Files);}catch{}}
 }
 public static bool Apply(){
  var root=AppDomain.CurrentDomain.BaseDirectory;
  try{
   var backup=Path.Combine(root,".hc-previous-"+Edition);
   if(Directory.Exists(backup)){
    Safe(backup);
    if(!File.Exists(Path.Combine(backup,"complete")))throw new IOException();
    Clear(backup,Files.Concat(new[]{"complete"}).ToArray());
   }
   if(!Ready)return false;
   Safe(Cache);Safe(Pending);
   foreach(var n in Parts){
    var file=Path.Combine(Pending,n);Safe(file);
    if(new FileInfo(file).Length>(n=="payload"?Limit:4096))throw new InvalidDataException();
   }
   var tag=File.ReadAllText(Path.Combine(Pending,"tag"));
   var zip=File.ReadAllBytes(Path.Combine(Pending,"payload"));
   Verify(tag,zip,File.ReadAllBytes(Path.Combine(Pending,"signature")));
   Discard();
   Replace(root,zip);
   return true;
  }catch{Failed=true;try{Discard();}catch{}return false;}
 }
}

