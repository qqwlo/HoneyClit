using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
class FlowTest
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryW(string path);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
    static extern IntPtr GetProcAddress(IntPtr module,string symbol);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Ansi)]
    delegate bool CompileFilter(string filter,int layer,IntPtr buf,uint size,out IntPtr error,out uint offset);
    static void CheckFilter(FlowPackage pkg,string folder,FlowOptions options)
    {
        var path=Path.Combine(folder,"test-filter.txt");
        var cmd=pkg.Command(folder,options,false);
        cmd.Arguments="--wf-save=\""+path+"\" "+cmd.Arguments;
        using(var p=Process.Start(cmd)){
            p.BeginOutputReadLine();p.BeginErrorReadLine();
            if(!p.WaitForExit(6000)){p.Kill();throw new TimeoutException();}
            if(p.ExitCode!=0)throw new Exception("filter export");
        }
        var filter=File.ReadAllText(path);
        File.Delete(path);
        if(!filter.Contains("172.25.0.1")||!filter.Contains("fdfe:1234::1"))throw new Exception("missing exclusions");
        var dll=LoadLibraryW(Path.Combine(folder,"bin","WinDivert.dll"));
        if(dll==IntPtr.Zero)throw new Exception("WinDivert load");
        try{
            var compile=(CompileFilter)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"WinDivertHelperCompileFilter"),typeof(CompileFilter));
            IntPtr error;uint offset;
            if(!compile(filter,0,IntPtr.Zero,0,out error,out offset))
                throw new Exception("WinDivert "+Marshal.PtrToStringAnsi(error)+" at "+offset);
        }finally{FreeLibrary(dll);}
    }
    static int Main()
    {
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FlowTest-"+Guid.NewGuid().ToString("N"));
        try{
            var pkg=new FlowPackage();
            Console.WriteLine("Package verified. Strategies "+pkg.Strategies.Length+", YouTube "+pkg.Youtube.Length+", payload choices "+pkg.Payloads.Length);
            if(pkg.Strategies.Length!=24||pkg.Youtube.Length!=4)throw new Exception("Unexpected package contents");
            var options=new FlowOptions();
            pkg.Extract(folder,options);
            if(Directory.GetFiles(folder,"*.bat",SearchOption.AllDirectories).Length>0)throw new Exception("Scripts extracted");
            int passed=0;
            if(pkg.Command(folder,options,false).Arguments.Contains("wf-dup-check")||
               !pkg.Command(folder,options,true).Arguments.StartsWith("--dry-run --wf-dup-check=0 "))
                throw new Exception("duplicate protection changed for the running service");
            for(int i=0;i<pkg.Strategies.Length;i++)
            {
                options.Strategy=i;
                CheckFilter(pkg,folder,options);
                var args=pkg.Arguments(options);
                if(!FlowService.SupportsTun("winws2.exe "+args)||FlowService.SupportsTun("winws2.exe "+args.Replace(FlowPackage.TunFilter,"")))
                    throw new Exception("TUN service detection");
                if(!pkg.DryRun(folder,options)){
                    using(var proc=Process.Start(pkg.Command(folder,options,true))){
                        proc.BeginOutputReadLine();Console.WriteLine(proc.StandardError.ReadToEnd());proc.WaitForExit();
                    }
                    throw new Exception("Validation failed: "+pkg.Strategies[i]);
                }
                passed++;
            }
            Console.WriteLine("Verified "+passed+" strategies via winws2 --dry-run and WinDivert compiler");
            for(int mode=0;mode<4;mode++){
                options.Youtube=mode;
                options.Game=mode;
                options.Tcp="1200,2010-2400";options.Udp="7000-8000";
                if(!pkg.DryRun(folder,options))throw new Exception("Game or YouTube mode "+mode);
            }
            foreach(string invalid in new[]{"0","1-0","80,","123 --other","1;2","80000","1-2-3","1^2","100–500","12\n"}){
                try{FlowOptions.Ports(invalid);throw new Exception("Unexpected input accepted");}catch(FormatException){}
            }
            Console.WriteLine("TCP/UDP validation, game and YouTube modes OK");
            options.Include="example.org\n*.example.org";
            options.Exclude="example.net";options.ExcludeIP="192.0.2.0/24";
            options.AutoStart=true;
            options.Validate(pkg);
            var saved=FlowService.Encode(options);
            var restored=FlowService.Decode(saved,pkg);
            if(FlowService.Fingerprint(options)!=FlowService.Fingerprint(restored)||restored.Include!="example.org")throw new Exception("IPC round trip");
            var bytes=Convert.FromBase64String(saved);bytes[bytes.Length-1]^=1;
            try{FlowService.Decode(Convert.ToBase64String(bytes),pkg);throw new Exception("damaged settings accepted");}catch(System.Security.Cryptography.CryptographicException){}
            var baseDir=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var expected=Path.Combine(baseDir,"HoneyClit-Zapret-"+Guid.NewGuid().ToString("N"));
            string service="\""+FlowPackage.Exe(expected)+"\" "+pkg.Arguments(options);
            string old=service.Replace(FlowPackage.TunFilter+" ","");
            if(FlowService.TunCommand(old)!=service||FlowService.TunCommand(service)!=null||
                FlowService.TunCommand(old.Replace("HoneyClit-Zapret-","Other-"))!=null)throw new Exception("service migration");
            string installed=old;
            bool running=true;
            if(!FlowService.UpgradeForTun(old,()=>installed,c=>installed=c,start=>running=start)||
               installed!=service||!running)throw new Exception("automatic upgrade");
            int stops=0,starts=0;
            if(!FlowService.UpgradeForTun(service,()=>installed,c=>{throw new Exception("unexpected rewrite");},start=>{
                if(start){if(++starts==1)throw new IOException();}else stops++;
                running=start;
            })||starts!=2||stops!=2||!running)throw new Exception("restart with existing filter and transient error");
            if(FlowService.UpgradeForTun("other",()=>"other",c=>{},start=>running=false)||!running)
                throw new Exception("external service must not be stopped");
            try{
                FlowService.UpgradeForTun(service,()=>old,c=>{},start=>running=false);
                throw new Exception("replaced service command accepted");
            }catch(IOException){}
            if(!running)throw new Exception("concurrent change stopped service");
            Console.WriteLine("Restart of an existing filter, retry, ownership and concurrent change OK");
            installed=old;
            if(FlowService.UpgradeForTun(old,()=>installed,c=>installed=c,start=>{
                if(start)throw new IOException();running=false;
            })||installed!=old||running)throw new Exception("migration rollback");
            Console.WriteLine("Service migration and rollback simulation OK");
            if(FlowService.OwnedFolder(service)!=expected||FlowService.OwnedFolder(service.Replace(baseDir,Path.GetTempPath()))!=null||
                FlowService.OwnedFolder(service.Replace("HoneyClit-Zapret-","Other-"))!=null)throw new Exception("service identity");
            foreach(string raw in new[]{"10.0.0.1/99","bad.example.org","--flag=1","1.2.3.4 | foo","::/0","../../file","127.1/2"}){
                try{FlowNetwork.Canonical(raw);throw new Exception("invalid list accepted");}catch(FormatException){}
            }
            if(FlowTrial.Score(new[]{100,90},new[]{200,-1})!=int.MaxValue||FlowTrial.Score(new[]{100,90},new[]{110,80})!=380)
                throw new Exception("scoring");
            if(FlowService.FailureCode(new InvalidOperationException("test",new System.ComponentModel.Win32Exception(577)))!=FlowService.Blocked||
               FlowService.FailureCode(new System.ComponentModel.Win32Exception(1053))!=FlowService.Timeout||
               FlowService.FailureCode(new FileNotFoundException())!=FlowService.Missing)throw new Exception("service errors");
            Console.WriteLine("Worker message integrity, service errors, path restrictions and trial scoring OK");
            var info=pkg.Command(folder,options,true);
            info.WorkingDirectory=Environment.SystemDirectory;
            using(var proc=Process.Start(info)){
                proc.BeginOutputReadLine();proc.BeginErrorReadLine();
                if(!proc.WaitForExit(9000)){proc.Kill();throw new TimeoutException();}
                if(proc.ExitCode!=0)throw new Exception("SCM working directory");
            }
            Console.WriteLine("Service working directory dry run OK");
            Store.Dir=Path.Combine(folder,"cache");
            string sample=FlowNetwork.Canonical("192.0.2.10\n192.0.2.10\n2001:db8:0::/48");
            if(sample!="192.0.2.10/32\n2001:db8::/48\n")throw new Exception("IP normalization");
            var token=System.Threading.CancellationToken.None;
            if(Environment.GetEnvironmentVariable("HONEY_TEST_ONLINE")=="1"){
                sample=FlowNetwork.Read("ipset",token).GetAwaiter().GetResult();
                Console.WriteLine("Validated upstream IP prefixes: "+sample.Count(c=>c=='\n'));
                var hosts=FlowNetwork.Read("hosts",token).GetAwaiter().GetResult();
                Console.WriteLine("Validated upstream hosts preview bytes: "+hosts.Length);
                var version=FlowNetwork.Read("version",token).GetAwaiter().GetResult();
                Console.WriteLine("Upstream version: "+version);
            }
            options.ListHash=FlowNetwork.Cache(sample);options.Ips=1;options.GameData=1;options.Discord=2;
            if(FlowNetwork.ReadCached(options.ListHash)!=sample)throw new Exception("cache mismatch");
            var extra=Path.Combine(folder,"custom");
            if(FlowService.Admin()){
                FlowService.SecureTree(extra);
                pkg.Extract(extra,options,true,()=>FlowService.SecureTree(Path.Combine(extra,"lists"),false));
                if(!FlowService.SafeFolder(extra)||!FlowService.SafeFolder(Path.Combine(extra,"lists")))throw new Exception("service folder permissions");
                Console.WriteLine("Protected package and private list ACLs OK");
            }else pkg.Extract(extra,options);
            if(!pkg.DryRun(extra,options))throw new Exception("custom user lists");
            File.AppendAllText(Directory.GetFiles(Store.Dir).Single(),"192.0.2.2/32\n");
            try{FlowNetwork.ReadCached(options.ListHash);throw new Exception("damaged IP cache accepted");}catch(InvalidDataException){}
            if(FlowNetwork.Cache(sample)!=options.ListHash||FlowNetwork.ReadCached(options.ListHash)!=sample)throw new Exception("IP cache repair");
            Console.WriteLine("IPSet integrity, cache repair, custom host lists and payloads OK");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{
            if(Directory.Exists(folder)&&Path.GetFileName(folder).StartsWith("FlowTest-")&&Path.GetDirectoryName(folder)==AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'))
                Directory.Delete(folder,true);
        }
    }
}
