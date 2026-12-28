using System;
using System.Diagnostics;
using System.IO;

class GuardTest
{
    const int Recovery=17;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void CheckParentExit()
    {
        var start=new ProcessStartInfo(App.Executable,"test-parent"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        using(var parent=Process.Start(start)){
            try{
                var line=parent.StandardOutput.ReadLineAsync();
                Check(line.Wait(5000),"temporary parent did not start");
                using(var child=Process.GetProcessById(int.Parse(line.Result))){
                    Check(child.Handle!=IntPtr.Zero,"missing worker handle");
                    parent.StandardInput.WriteLine();
                    Check(parent.WaitForExit(5000)&&parent.ExitCode==7,"temporary parent did not exit");
                    Check(child.WaitForExit(5000)&&child.ExitCode==Recovery,"missed parent exit");
                }
            }finally{if(!parent.HasExited)parent.Kill();}
        }
    }
    static int Main(string[] args)
    {
        // Never run desktop startup or touch registry/network settings in this fixture.
        if(args.Length==3&&args[0]=="--watch"&&args[2]=="--pipe")
            return App.WaitForParent(int.Parse(args[1]),true)?Recovery:0;
        if(args.Length==1&&args[0]=="test-parent"){
            var guard=new NetworkGuard();
            guard.Ensure(1);
            Console.WriteLine(guard.WorkerId);
            Console.ReadLine();
            Environment.Exit(7);
        }
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyGuard-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Store.Dir);
        try{
            using(var guard=new NetworkGuard()){
                guard.Ensure(0);guard.Ensure(3);
                Check(guard.WorkerId==0,"local/direct mode started a worker");
                foreach(int mode in new[]{1,2,State.SmartMode}){
                    guard.Ensure(mode);
                    using(var child=Process.GetProcessById(guard.WorkerId)){
                        Check(child.Handle!=IntPtr.Zero,"missing worker handle");
                        guard.Ensure(2);guard.ReleaseIfIdle(mode);
                        Check(guard.WorkerId==child.Id,"worker replaced while switching");
                        foreach(string name in new[]{ProxyBackup.BackupFile,FlowService.PauseFile}){
                            string file=Path.Combine(Store.Dir,name);
                            File.WriteAllText(file,"pending");
                            try{
                                guard.ReleaseIfIdle(-1);
                                Check(guard.WorkerId==child.Id&&!child.HasExited,"pending recovery abandoned");
                            }finally{File.Delete(file);}
                        }
                        guard.ReleaseIfIdle(mode==1?0:mode==2?3:-1);
                        Check(guard.WorkerId==0&&child.WaitForExit(5000)&&child.ExitCode==0,"clean release failed");
                    }
                }
            }
            CheckParentExit();
            Console.WriteLine("Guard lifecycle OK");
            return 0;
        }finally{Directory.Delete(Store.Dir);}
    }
}
