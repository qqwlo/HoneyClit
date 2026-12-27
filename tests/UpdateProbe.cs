using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
static class Store {
 public static string Dir;
 public static T Parse<T>(string text){return new JavaScriptSerializer().Deserialize<T>(text);}
}
static class App {
 public const string Version="1.14-beta";
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("OK "+label);}
 static void Main(string[] args){
  try{Run(args);}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 }
 static void Run(string[] args){
  string root=AppDomain.CurrentDomain.BaseDirectory;
#if PORTABLE
  const string kind="Portable";
#else
  const string kind="Client";
#endif
  Store.Dir=Path.Combine(root,"Data");
  Directory.CreateDirectory(Store.Dir);
  string profile=Path.Combine(Store.Dir,"state");
  File.WriteAllText(profile,"fixture");
  string tag="v1.15-beta";
  string name="Honey-Clit-"+tag.Substring(1)+"-"+kind+"-x64.zip";
  string path=Path.Combine(args[0],name);
  var zip=File.ReadAllBytes(path);
  var sig=File.ReadAllBytes(path+".sig");
  var assets=new[]{new Updates.Asset{name=name},new Updates.Asset{name=name+".sig"}};
  var release=new Updates.Release{tag_name=tag,prerelease=true,assets=assets};
  Check(Updates.Select(new[]{release})==tag&&Updates.Rank("v1.15")>Updates.Rank(tag)&&Updates.Rank("v1.15-beta")>Updates.Rank("v1.14-beta"),"versions");
  release.draft=true;Check(Updates.Select(new[]{release})==null,"skip draft");
  Action stage=()=>{
   var dir=Path.Combine(Store.Dir,"updates-"+kind,"pending");
   Directory.CreateDirectory(dir);
   File.WriteAllText(Path.Combine(dir,"tag"),tag);
   File.WriteAllBytes(Path.Combine(dir,"payload"),zip);
   File.WriteAllBytes(Path.Combine(dir,"signature"),sig);
   Updates.Failed=false;
  };
  zip[300]^=1;stage();Check(!Updates.Apply()&&Updates.Failed,"tampered package rejected");zip[300]^=1;
  tag="v99.99-beta";stage();Check(!Updates.Apply()&&Updates.Failed,"renamed release rejected");
  tag="v1.0-beta";stage();Check(!Updates.Apply()&&Updates.Failed,"replay rejected");tag=release.tag_name;
  var first=Path.Combine(root,"HoneyWarp.exe");
  File.WriteAllText(first,"before");
  using(var guard=File.Open(Path.Combine(root,"libcronet.dll"),FileMode.Open,FileAccess.Read,FileShare.None)){
   stage();Check(!Updates.Apply()&&Updates.Failed&&File.ReadAllText(first)=="before"&&!Directory.Exists(Path.Combine(root,".hc-previous-"+kind)),"rollback locked file");
  }
  if(args.Length>1){
   Check(Updates.Download(CancellationToken.None).GetAwaiter().GetResult()&&Updates.Ready,"signed package from GitHub");
  }else stage();
  Check(Updates.Apply(),"running executable replaced");
  Check(File.ReadAllText(profile)=="fixture"&&new FileInfo(first).Length>1000&&!Updates.Ready,"profile preserved");
 }
}
