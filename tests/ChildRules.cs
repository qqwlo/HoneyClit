using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
partial class Shell {
 public static void CheckChild(){
  const string root=@"C:\Program Files\WindowsApps\Example_1.0.0.0_x64__publisher";
  if(PackageRoot(root+@"\app\client.exe")!=root||PackageRoot(root+@"\app\resources\helper.exe")!=root||
     PackageRoot(@"C:\other\helper.exe")!=null||PackageRoot(root+"2"+@"\helper.exe")==root)throw new Exception("package boundary");
  var apps=RunningApps();
  var workers=apps.Where(a=>a.Path!=null&&a.Name.Equals("codex.exe",StringComparison.OrdinalIgnoreCase)&&PackageRoot(a.Path)!=null);
  foreach(var worker in workers){
   var host=apps.FirstOrDefault(a=>a.Path!=null&&a.Name.Equals("ChatGPT.exe",StringComparison.OrdinalIgnoreCase)&&PackageRoot(a.Path)==PackageRoot(worker.Path));
   if(host==null)continue;
   if(!worker.Children.Contains(host.Path))throw new Exception("missing package host");
   Console.WriteLine("Running Codex package host included OK");
  }
  var path=Path.Combine(Environment.SystemDirectory,"findstr.exe");
  using(var p=Process.Start(new ProcessStartInfo(path,"sample"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true})){
   try{
    var self=RunningApps().Single(a=>a.Path==typeof(ChildRules).Assembly.Location);
    if(!self.Children.Contains(path))throw new Exception("child missing");
    var s=new State{Rules=self.Path+"\n"+path,Policy=1,Mode=2};
    var restored=Store.Parse<State>(Store.Json(s));restored.Normalize();
    if(RouteRule.Parse(restored.Rules).Count!=2||restored.Policy!=1)throw new Exception("persistence");
    Console.WriteLine("Child EXE and rule persistence OK");
   }finally{p.StandardInput.Close();p.WaitForExit(3000);}
  }
 }
}
class ChildRules { [STAThread] static void Main(){Shell.CheckChild();} }
