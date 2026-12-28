using System;
using System.IO;
using System.Diagnostics;
class Crash {
 static int Main(string[] args){
  Store.Dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
  if(args.Length>0){
   var e=new Engine();
   e.Start(new State{Mode=3,Port=32867},null,()=>{}).GetAwaiter().GetResult();
   Console.WriteLine(e.Core.Id);
   Console.ReadLine();
   Environment.Exit(7);
  }
  var psi=new ProcessStartInfo(typeof(Crash).Assembly.Location,"child"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true};
  using(var child=Process.Start(psi)){
   using(var core=Process.GetProcessById(int.Parse(child.StandardOutput.ReadLine()))){
    child.StandardInput.WriteLine();
    if(!child.WaitForExit(5000)||child.ExitCode!=7||!core.WaitForExit(5000))return 1;
   }
  }
  Console.WriteLine("Orphan prevention OK");return 0;
 }
}
