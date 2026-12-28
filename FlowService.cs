using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Only the explicitly elevated entry point uses SCM write permissions. A separate
// strategy directory keeps the previous service command valid until restart succeeds.
static class FlowService
{
    const string Key=@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\zapret";
    const string FolderPrefix="HoneyClit-Zapret-";
    internal const int Conflict=10, Invalid=11, Failed=12, Restored=13, NeedAdmin=14, Canceled=15, NoMatch=16,
        Active=17, ProviderMissing=18, Timeout=19, FilesInUse=20, Incomplete=21, Missing=22, Blocked=23, Disabled=24, PendingDelete=25, BestBase=100;
    static readonly byte[] Scope=Encoding.ASCII.GetBytes("HoneyClit Flowseal control 1");
    static string Base {get{return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);}}
    internal static string Image {get{return Registry.GetValue(Key,"ImagePath",null) as string;}}
    static int StartType {get{return Convert.ToInt32(Registry.GetValue(Key,"Start",3));}}
    internal static bool Admin()
    {
        using(var account=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(account).IsInRole(WindowsBuiltInRole.Administrator);
    }
    // Keep the existing record format so upgrades can also repair a service
    // interrupted between Stop and Start by an older client.
    internal const string PauseFile="tun-flow-pause";
    const string ServiceMutex=@"Global\HoneyClit.Zapret.Install";
    static readonly object PauseLock=new object();
    internal sealed class PauseRecord { public string Command; }
    internal static bool SupportsTun(string command)
    {
        return command!=null&&command.Contains(" --chdir "+FlowPackage.TunFilter+" ");
    }
    // Only migrate a command that the installed service already owns. Never
    // use profile text or a recovery file as an SCM command.
    internal static string TunCommand(string command)
    {
        string folder=OwnedFolder(command);
        if(folder==null||SupportsTun(command)||command.Contains("--wf-raw")||
           command.Contains("--wf-iface")||command.Length>16000)return null;
        string prefix="\""+FlowPackage.Exe(folder)+"\" --chdir ";
        if(!command.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return null;
        return command.Insert(prefix.Length,FlowPackage.TunFilter+" ");
    }
    internal static bool UpgradeForTun(string command,Func<string> read,Action<string> configure,Action<bool> run)
    {
        if(OwnedFolder(command)==null)return false;
        string next=SupportsTun(command)?command:TunCommand(command);
        if(next==null)return false;
        if(read()!=command)throw new IOException("tunConflict");
        run(false);
        try{
            if(read()!=command)throw new IOException();
            if(next!=command)configure(next);
            if(read()!=next)throw new IOException();
            try{run(true);}
            catch{
                // SCM can announce Stopped before the old driver handle closes.
                if(read()!=next)throw new IOException("tunConflict");
                run(false);
                System.Threading.Thread.Sleep(450);
                if(read()!=next)throw new IOException("tunConflict");
                run(true);
            }
            return true;
        }catch{
            if(next!=command&&read()==next){
                run(false);
                if(read()!=next)throw new IOException("tunConflict");
                configure(command);
            }
            if(read()!=command)throw new IOException("tunConflict");
            return false;
        }
    }
    internal static void RestartForTun()
    {
        if(!Admin())throw new IOException("tunAdmin");
        lock(PauseLock)using(var gate=new System.Threading.Mutex(false,ServiceMutex)){
            try{if(!gate.WaitOne(3000))throw new IOException("tunConflict");}catch(System.Threading.AbandonedMutexException){}
            try{
                var command=Image;
                if(Status()!=ServiceControllerStatus.Running||!SafeFolder(OwnedFolder(command)))return;
                if(!SupportsTun(command)&&TunCommand(command)==null)throw new IOException("tunConflict");
                Store.Save(new PauseRecord{Command=command},PauseFile);
                try{
                    if(!UpgradeForTun(command,()=>Image,c=>Configure(c,-1,false),Switch))
                        throw new IOException("tunConflict");
                    File.Delete(Path.Combine(Store.Dir,PauseFile));
                }catch{
                    if(!ResumeAfterTun())throw new IOException("flowResume");
                    throw new IOException("tunConflict");
                }
            }finally{gate.ReleaseMutex();}
        }
    }
    internal static bool ResumeAfterTun()
    {
        lock(PauseLock)try{
            var file=Path.Combine(Store.Dir,PauseFile);
            if(!File.Exists(file))return true;
            string command=Store.Read<PauseRecord>(PauseFile).Command;
            var actual=Image;
            if((command==actual||TunCommand(command)==actual)&&SafeFolder(OwnedFolder(actual))){
                using(var sc=new ServiceController("zapret")){
                    if(sc.Status==ServiceControllerStatus.StopPending)
                        sc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(8));
                    if(sc.Status==ServiceControllerStatus.Stopped)sc.Start();
                    if(sc.Status!=ServiceControllerStatus.Running)
                        sc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(8));
                }
            }
            File.Delete(file);return true;
        }catch{return false;}
    }
    internal static string Encode(FlowOptions options)
    {
        string payload=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Store.Json(options)),Scope,DataProtectionScope.CurrentUser));
        if(payload.Length>22000)throw new FormatException();
        return payload;
    }
    internal static FlowOptions Decode(string text,FlowPackage catalog)
    {
        if(text.Length>22000)throw new FormatException();
        var data=ProtectedData.Unprotect(Convert.FromBase64String(text),Scope,DataProtectionScope.CurrentUser);
        var opts=Store.Parse<FlowOptions>(Encoding.UTF8.GetString(data));
        opts.Validate(catalog);
        return opts;
    }
    static string NewFolder(){return Path.Combine(Base,FolderPrefix+Guid.NewGuid().ToString("N"));}
    internal static string OwnedFolder(string command)
    {
        if(string.IsNullOrEmpty(command)||string.IsNullOrEmpty(Base))return null;
        var match=Regex.Match(command,"^\"("+Regex.Escape(Path.Combine(Base,FolderPrefix))+"[a-f0-9]{32})"+
            Regex.Escape(@"\bin\winws2.exe")+"\" --chdir ",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return match.Success?match.Groups[1].Value:null;
    }
    internal static bool SafeFolder(string path)
    {
        if(path==null||!Directory.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
        var acl=Directory.GetAccessControl(path);
        var owner=acl.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        if(owner==null||!(owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)||owner.IsWellKnown(WellKnownSidType.LocalSystemSid)
            ||(Admin()&&IsCurrent(owner))))return false;
        foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
            if(rule.AccessControlType!=AccessControlType.Allow)continue;
            var id=(SecurityIdentifier)rule.IdentityReference;
            if(id.IsWellKnown(WellKnownSidType.LocalSystemSid)||id.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid))continue;
            if((rule.FileSystemRights&(FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|
                FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership))!=0)return false;
        }
        return true;
    }
    static bool IsCurrent(SecurityIdentifier sid){using(var w=WindowsIdentity.GetCurrent())return sid.Equals(w.User);}
    internal static void SecureTree(string path,bool shared=true)
    {
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
        foreach(var sid in new[]{WellKnownSidType.BuiltinAdministratorsSid,WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinUsersSid})
            if(shared||sid!=WellKnownSidType.BuiltinUsersSid)acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid,null),
                sid==WellKnownSidType.BuiltinUsersSid?FileSystemRights.ReadAndExecute:FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.CreateDirectory(path,acl);
        if(!SafeFolder(path))throw new UnauthorizedAccessException();
    }

    // Only delete regular files under the recognized version directory. Never
    // recursively traverse arbitrary names, junctions or externally installed trees.
    static bool Clean(string path)
    {
        if(path==null||!Directory.Exists(path))return true;
        try{
            if(!Path.GetDirectoryName(path).Equals(Base,StringComparison.OrdinalIgnoreCase)||
               !Regex.IsMatch(Path.GetFileName(path),"^"+FolderPrefix+"[0-9a-f]{32}$")||!SafeFolder(path))return false;
            foreach(string name in new[]{"bin","lua","lists"}){
                string sub=Path.Combine(path,name);
                if(!Directory.Exists(sub))continue;
                if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)return false;
                foreach(string file in Directory.GetFiles(sub)){
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
                    File.Delete(file);
                }
                Directory.Delete(sub,false);
            }
            File.Delete(Path.Combine(path,"LICENSE.txt"));
            File.Delete(Path.Combine(path,"install.txt"));
            Directory.Delete(path,false);
            return true;
        }catch{return false;}
    }
    internal static string Fingerprint(FlowOptions o)
    {
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(FlowPackage.Digest+Store.Json(o))));
    }
    public static bool Current(FlowOptions o)
    {
        try{
            var command=Image;
            if(!SupportsTun(command))return false;
            string folder=OwnedFolder(command);
            if(!SafeFolder(folder))return false;
            var lines=File.ReadAllLines(Path.Combine(folder,"install.txt"));
            return lines.Length>=2&&lines[1]==Fingerprint(o)&&StartType==(o.AutoStart?2:3);
        }catch{return false;}
    }
    public static string InstalledName()
    {
        try{
            string folder=OwnedFolder(Image);
            if(!SafeFolder(folder))return null;
            return File.ReadLines(Path.Combine(folder,"install.txt")).FirstOrDefault();
        }catch{return null;}
    }
    internal static ServiceControllerStatus? Status(string name="zapret")
    {
        try{using(var sc=new ServiceController(name))return sc.Status;}catch{return null;}
    }
    internal static bool AnotherEngine()
    {
        bool running=false;
        foreach(string name in new[]{"winws","winws2"})
            foreach(var p in System.Diagnostics.Process.GetProcessesByName(name))using(p){running=true;}
        return running;
    }
    static void Switch(bool start)
    {
        var desired=start?ServiceControllerStatus.Running:ServiceControllerStatus.Stopped;
        using(var sc=new ServiceController("zapret")){
            if(sc.Status==ServiceControllerStatus.StopPending)
                sc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(8));
            if(sc.Status==ServiceControllerStatus.StartPending)
                sc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(8));
            if(sc.Status==desired)return;
            if(start)sc.Start();else sc.Stop();
            sc.WaitForStatus(desired,TimeSpan.FromSeconds(12));
            if(start){
                System.Threading.Thread.Sleep(900);
                sc.Refresh();
                if(sc.Status!=ServiceControllerStatus.Running)throw new InvalidOperationException();
            }
        }
    }

    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr OpenSCManager(string host,string db,uint rights);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr OpenService(IntPtr scm,string name,uint rights);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateService(IntPtr scm,string name,string display,uint rights,uint type,uint start,uint error,
        string path,string group,IntPtr tag,string depends,string account,string password);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool ChangeServiceConfig(IntPtr service,uint type,uint start,uint error,string path,string group,
        IntPtr tag,string depends,string account,string password,string display);
    [DllImport("advapi32.dll",SetLastError=true)]static extern bool DeleteService(IntPtr svc);
    [DllImport("advapi32.dll")]static extern bool CloseServiceHandle(IntPtr handle);

    static void Configure(string command,int startup,bool create)
    {
        // SERVICE_WIN32_OWN_PROCESS, SERVICE_DEMAND_START unless explicitly enabled.
        var scm=OpenSCManager(null,null,create?3u:1u);
        if(scm==IntPtr.Zero)throw new Win32Exception();
        var handle=IntPtr.Zero;
        try{
            handle=create?CreateService(scm,"zapret","Honey Clit · Zapret",2,16,(uint)startup,1,command,null,IntPtr.Zero,null,null,null):
                OpenService(scm,"zapret",command==null?0x10000u:2u);
            if(handle==IntPtr.Zero)throw new Win32Exception();
            if(create)return;
            if(command==null){if(!DeleteService(handle))throw new Win32Exception();}
            else if(!ChangeServiceConfig(handle,uint.MaxValue,(uint)startup,uint.MaxValue,command,null,IntPtr.Zero,null,null,null,null))
                throw new Win32Exception();
        }finally{
            if(handle!=IntPtr.Zero)CloseServiceHandle(handle);
            CloseServiceHandle(scm);
        }
    }

    static int Execute(string action,FlowPackage pkg,FlowOptions opt,int lang,int theme)
    {
        string previous=Image;
        string oldFolder=OwnedFolder(previous);
        bool exists=!string.IsNullOrEmpty(previous);
        var status=Status();
        if(exists&&(!SafeFolder(oldFolder)||status==null))return Conflict;
        if(!exists&&status.HasValue)return Conflict;
        if(action=="remove"){
            if(!exists)return 0;
            Switch(false);
            Configure(null,3,false);
            return Clean(oldFolder)?0:FilesInUse;
        }
        if(action=="stop"){if(exists)Switch(false);return 0;}
        if(action!="apply"&&action!="test")return Invalid;
        if(Status("BFE")!=ServiceControllerStatus.Running)return ProviderMissing;
        bool started=status==ServiceControllerStatus.Running;
        if(started&&action=="test")return Active;
        if(!started&&AnotherEngine())return Active;
        int previousStart=exists?StartType:3;
        string path=NewFolder();
        bool keep=false;
        try{
            SecureTree(path);
            pkg.Extract(path,opt,true,()=>SecureTree(Path.Combine(path,"lists"),false));
            if(!pkg.DryRun(path,opt))return Invalid;
            if(action=="test")return FlowTrial.Run(pkg,path,opt,lang,theme);
            File.WriteAllLines(Path.Combine(path,"install.txt"),new[]{pkg.Strategies[opt.Strategy],Fingerprint(opt)});
            string command="\""+FlowPackage.Exe(path)+"\" "+pkg.Arguments(opt);
            bool registered=false;
            try{
                if(started)Switch(false);
                if(AnotherEngine())throw new InvalidOperationException();
                Configure(command,opt.AutoStart?2:3,!exists);registered=true;
                Switch(true);keep=true;
            }catch(Exception error){
                try{
                    if(registered){
                        Switch(false);Configure(previous,previousStart,false);
                    }
                    if(started)Switch(true);
                }catch{keep=OwnedFolder(Image)==path;return Incomplete;}
                return started?Restored:FailureCode(error);
            }
            if(oldFolder!=null&&!Clean(oldFolder))return FilesInUse;
            return 0;
        }finally{if(!keep)Clean(path);}
    }

    internal static int FailureCode(Exception error)
    {
        for(var e=error;e!=null;e=e.InnerException){
            if(e is System.ServiceProcess.TimeoutException||e is System.TimeoutException)return Timeout;
            if(e is UnauthorizedAccessException)return NeedAdmin;
            if(e is FileNotFoundException||e is DirectoryNotFoundException)return Missing;
            if(e is FormatException||e is CryptographicException||e is InvalidDataException)return Invalid;
            var system=e as Win32Exception;
            if(system==null)continue;
            switch(system.NativeErrorCode){
                case 2:case 3:return Missing;
                case 5:case 1314:return NeedAdmin;
                case 225:case 226:case 577:case 1260:case 1275:return Blocked;
                case 1053:return Timeout;
                case 1058:return Disabled;
                case 1072:return PendingDelete;
                case 1223:return Canceled;
            }
        }
        return Failed;
    }
    [STAThread] internal static int RunWorker(string[] args)
    {
        try{
            if(args.Length!=5||args[0]!="--flow"||!Admin())return NeedAdmin;
            int language=int.Parse(args[3]),theme=int.Parse(args[4]);
            if(language<0||language>2||theme<0||theme>2)return Invalid;
            var pkg=new FlowPackage();
            var options=Decode(args[2],pkg);
            using(var gate=new System.Threading.Mutex(false,ServiceMutex)){
                try{if(!gate.WaitOne(0))return Active;}catch(System.Threading.AbandonedMutexException){}
                try{return Execute(args[1],pkg,options,language,theme);}
                finally{gate.ReleaseMutex();}
            }
        }catch(Exception error){return FailureCode(error);}
    }
}
