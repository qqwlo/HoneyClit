using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

static class TorPrograms
{
    static readonly string[] Firefox={"firefox.exe","zen.exe","librewolf.exe"};
    static readonly string[] Chrome={"chrome.exe","msedge.exe","brave.exe","vivaldi.exe","chromium.exe"};
    internal static bool Mozilla(string path){
        return Firefox.Contains(Path.GetFileName(path).ToLowerInvariant());
    }
    internal static bool Supported(string path,bool checkFile=true){
        try{
            if(string.IsNullOrEmpty(path)||path.Length>1024||path.IndexOf('"')>=0||path.Any(char.IsControl)||
               !Path.IsPathRooted(path)||path.StartsWith("\\")||path.IndexOf(':')!=1||path.LastIndexOf(':')!=1||
               path!=Path.GetFullPath(path))return false;
            string exe=Path.GetFileName(path).ToLowerInvariant();
            if(!Firefox.Contains(exe)&&!Chrome.Contains(exe))return false;
            if(!checkFile)return true;
            // WFP matches the image's actual path. Refuse aliases that can
            // resolve to a different executable after the filter is installed.
            if(new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network||!File.Exists(path))return false;
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
            for(var parent=Directory.GetParent(path);parent!=null;parent=parent.Parent)
                if((parent.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch(ArgumentException){}catch(NotSupportedException){}catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
    internal static bool Busy(string path){
        var matches=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try{
            foreach(var p in matches)try{
                if(string.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))return true;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){return true;}
            return false;
        }finally{foreach(var p in matches)p.Dispose();}
    }
    // Firefox-family launchers may own no window themselves. An existing
    // personal window at another path must not count as a successful launch.
    internal static bool WindowReady(string path){
        var matches=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try{
            foreach(var p in matches)try{
                if(p.MainWindowHandle!=IntPtr.Zero&&string.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))return true;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            return false;
        }finally{foreach(var p in matches)p.Dispose();}
    }
    internal static List<string> Installed(){
        var found=new List<string>();
        var roots=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData};
        foreach(var root in roots){
            var dir=Environment.GetFolderPath(root);
            if(string.IsNullOrEmpty(dir))continue;
            foreach(var file in new[]{@"Mozilla Firefox\firefox.exe",@"Zen Browser\zen.exe",@"Zen\zen.exe",@"LibreWolf\librewolf.exe",
                @"Google\Chrome\Application\chrome.exe",@"Microsoft\Edge\Application\msedge.exe",@"BraveSoftware\Brave-Browser\Application\brave.exe",
                @"Vivaldi\Application\vivaldi.exe",@"Chromium\Application\chromium.exe"}){
                string path=Path.Combine(dir,file);
                if(Supported(path)&&!found.Contains(path,StringComparer.OrdinalIgnoreCase))found.Add(path);
            }
        }
        return found;
    }
    internal static string Name(string path){
        switch(Path.GetFileName(path).ToLowerInvariant()){
            case "msedge.exe":return "Microsoft Edge";
            case "chrome.exe":return "Google Chrome";
            case "firefox.exe":return "Firefox";
            case "zen.exe":return "Zen Browser";
            case "brave.exe":return "Brave";
            case "vivaldi.exe":return "Vivaldi";
            case "librewolf.exe":return "LibreWolf";
            default:return "Chromium";
        }
    }
    internal static string Arguments(string path,string profile,int port){
        if(port<1||port>65535||profile.Contains("\""))throw new ArgumentException();
        if(Mozilla(path)){
            var prefs=new Dictionary<string,object>{
                {"network.proxy.type",1},{"network.proxy.socks","127.0.0.1"},{"network.proxy.socks_port",port},
                {"network.proxy.socks_version",5},{"network.proxy.socks_remote_dns",true},{"network.proxy.socks5_remote_dns",true},
                {"network.proxy.no_proxies_on",""},{"network.proxy.failover_direct",false},{"network.proxy.allow_hijacking_localhost",true},
                {"network.dns.disablePrefetch",true},{"network.dns.disablePrefetchFromHTTPS",true},{"network.dns.blockDotOnion",false},
                {"network.trr.mode",5},{"network.http.http3.enable",false},{"network.http.speculative-parallel-limit",0},
                {"media.peerconnection.enabled",false},{"network.prefetch-next",false},{"network.captive-portal-service.enabled",false},
                {"network.connectivity-service.enabled",false},{"browser.shell.checkDefaultBrowser",false},
                {"browser.privatebrowsing.autostart",true},{"browser.startup.homepage","about:blank"},{"browser.startup.page",0},
                {"datareporting.healthreport.uploadEnabled",false},{"app.normandy.enabled",false},
                {"browser.aboutwelcome.enabled",false},{"startup.homepage_welcome_url",""},
                {"browser.startup.homepage_override.mstone","ignore"},{"browser.newtabpage.enabled",false}
            };
            var lines=prefs.Select(x=>"user_pref(\""+x.Key+"\", "+Store.Json(x.Value)+");");
            File.WriteAllLines(Path.Combine(profile,"user.js"),lines,new UTF8Encoding(false));
            return "-wait-for-browser -no-remote -new-instance -profile \""+profile+"\" -private-window about:blank";
        }
        return "--user-data-dir=\""+profile+"\" --incognito --no-first-run --no-default-browser-check "+
            "--disable-background-networking --disable-quic --disable-sync --force-webrtc-ip-handling-policy=disable_non_proxied_udp "+
            "--proxy-server=socks5://127.0.0.1:"+port+" --proxy-bypass-list=\"<-loopback>\" "+
            "--host-resolver-rules=\"MAP * ~NOTFOUND, EXCLUDE 127.0.0.1\" about:blank";
    }
}

// Only the temporary WFP session requires elevation. Browsers are started by
// the desktop process with a dedicated profile, never by the elevated helper.
sealed class TorProgram:IDisposable
{
    internal readonly string PathName;
    readonly object sync=new object();
    readonly int port;
    readonly Action<TorProgram> stopped;
    Process helper,child;
    EventWaitHandle release;
    SafeFileHandle job;
    TorFirewall firewall;
    string folder,launchPath;
    bool closed;
    readonly Stopwatch startup=new Stopwatch();
    internal bool Starting {get;private set;}
    internal bool StartupFailed {get;private set;}
#if TEST
    internal string TestUrl { get; set; }
    internal string TestFolder { get {return folder;} }
    internal string TestImage { get {return launchPath;} }
    internal bool TestIsolate {get;set;}
    internal bool TestHeadless {get;set;}
    internal Task<bool> TestExitCheck { get;private set; }
    static async Task<bool> ReadVerdict(StreamReader input){
        var buffer=new char[12288];int count=0;
        try{
            for(int n;count<buffer.Length;count+=n){
                n=await input.ReadAsync(buffer,count,buffer.Length-count).ConfigureAwait(false);
                if(n==0)break;
            }
            return System.Text.RegularExpressions.Regex.IsMatch(new string(buffer,0,count),"\"IsTor\"\\s*:\\s*true");
        }catch(IOException){return false;}catch(ObjectDisposedException){return false;}
    }
#endif
    const string EventName=@"Local\HoneyClit.Tor.";
    internal TorProgram(string path,int proxyPort,Action<TorProgram> done){
        PathName=path;port=proxyPort;stopped=done;Starting=true;
    }
    static bool Administrator(){
        using(var user=WindowsIdentity.GetCurrent())return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static int GuardWorker(string[] args){
        int pid,gatePort;Guid id;
        if(args.Length!=5||!int.TryParse(args[1],out pid)||!int.TryParse(args[2],out gatePort)||
            gatePort<1024||gatePort>65535||!Guid.TryParseExact(args[3],"N",out id))return 1;
        try{
            if(!Administrator()||!TorPrograms.Supported(args[4]))return 1;
            var name=EventName+id.ToString("N");
            using(var owner=Process.GetProcessById(pid))
            using(var quit=EventWaitHandle.OpenExisting(name+".quit"))
            using(var ready=EventWaitHandle.OpenExisting(name+".ready"))
            using(var exited=new ManualResetEvent(false)){
                if(!string.Equals(owner.MainModule.FileName,App.Executable,StringComparison.OrdinalIgnoreCase)||
                   TorPrograms.Busy(args[4]))return 1;
                exited.SafeWaitHandle=new SafeWaitHandle(owner.Handle,false);
                using(var guard=new TorFirewall(args[4],gatePort)){
                    ready.Set();
                    WaitHandle.WaitAny(new WaitHandle[]{quit,exited});
                }
            }
            return 0;
        }catch{return 1;}
    }
    void Protect(CancellationToken cancel){
        if(Administrator()){
            lock(sync){
                if(closed)throw new OperationCanceledException();
                firewall=new TorFirewall(launchPath,port);
            }
            return;
        }
        string id=Guid.NewGuid().ToString("N"),name=EventName+id;
        lock(sync){
            if(closed)throw new OperationCanceledException();
            release=new EventWaitHandle(false,EventResetMode.ManualReset,name+".quit");
        }
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name+".ready"))
        using(var parent=Process.GetCurrentProcess())
        using(var exited=new ManualResetEvent(false)){
            var worker=Process.Start(new ProcessStartInfo(App.Executable,"--tor-guard "+parent.Id+" "+port+" "+id+" \""+launchPath+"\""){
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
            });
            lock(sync){
                if(closed){if(worker!=null)worker.Dispose();throw new OperationCanceledException();}
                helper=worker;
                exited.SafeWaitHandle=new SafeWaitHandle(helper.Handle,false);
            }
            if(WaitHandle.WaitAny(new WaitHandle[]{ready,exited,cancel.WaitHandle},12000)!=0)throw new IOException();
            lock(sync){
                if(closed)throw new OperationCanceledException();
                helper.Exited+=OnExit;
                helper.EnableRaisingEvents=true;
                if(helper.HasExited)throw new IOException();
            }
        }
    }
    internal void Start(CancellationToken cancel){
        try{
            if(!TorPrograms.Supported(PathName))throw new InvalidOperationException("torUnsupported");
            bool separate=TorPrograms.Busy(PathName);
#if TEST
            separate|=TestIsolate;
#endif
            if(separate&&!TorBrowserCopy.CanStage(PathName))throw new InvalidOperationException("torInUse");
            cancel.ThrowIfCancellationRequested();
            lock(sync){
                if(closed)throw new OperationCanceledException();
                folder=Path.Combine(Path.GetTempPath(),"Honey-Tor-"+Guid.NewGuid().ToString("N"));
                TorBundle.PrivateDirectory(folder);
            }
            launchPath=separate?TorBrowserCopy.Stage(PathName,folder,cancel):PathName;
            cancel.ThrowIfCancellationRequested();
            string profile=Path.Combine(folder,"profile");
            TorBundle.PrivateDirectory(profile);
            cancel.ThrowIfCancellationRequested();
            Protect(cancel);
            lock(sync){
                cancel.ThrowIfCancellationRequested();
                if(closed||helper!=null&&helper.HasExited)throw new IOException();
                if(TorPrograms.Busy(launchPath))throw new InvalidOperationException("torInUse");
                var info=new ProcessStartInfo(launchPath,TorPrograms.Arguments(launchPath,profile,port)){
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(launchPath)
                };
#if TEST
                if(TestUrl!=null)info.Arguments=info.Arguments.Replace("about:blank",(TorPrograms.Mozilla(launchPath)?"":"--disable-gpu ")+TestUrl);
                if(TestHeadless)info.Arguments="-headless "+info.Arguments;
                if(TestUrl!=null&&TestUrl.StartsWith("--dump-dom "))info.RedirectStandardOutput=true;
#endif
                startup.Start();
                child=Process.Start(info);
                job=Engine.AttachChild(child);
#if TEST
                if(info.RedirectStandardOutput)TestExitCheck=ReadVerdict(child.StandardOutput);
#endif
                child.Exited+=OnExit;
                child.EnableRaisingEvents=true;
            }
#if TEST
            if(!TestHeadless&&(TestUrl==null||!TestUrl.StartsWith("--dump-dom ",StringComparison.Ordinal)))
#endif
            {
                while(!TorPrograms.WindowReady(launchPath)){
                    lock(sync){if(closed)return;}
                    if(startup.ElapsedMilliseconds>25000)throw new InvalidOperationException("torWindowFailed");
                    if(cancel.WaitHandle.WaitOne(230))cancel.ThrowIfCancellationRequested();
                }
            }
            Starting=false;
        }catch{
            Dispose();
            if(folder!=null)Cleanup();
            throw;
        }
    }
    void OnExit(object sender,EventArgs args){
        // A Process callback can run while that object owns its internal lock.
        // Never wait on it or another process from inside the callback.
        ThreadPool.QueueUserWorkItem(o=>{
            lock(sync){
                if(closed)return;
                StartupFailed=sender==helper||Starting&&startup.IsRunning;
            }
            Dispose();
        });
    }
    public void Dispose(){
        lock(sync){
            if(closed)return;
            closed=true;
        }
        if(job!=null)job.Dispose();
        if(child!=null){
            child.Exited-=OnExit;
            try{child.WaitForExit(450);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            child.Dispose();
        }
        if(firewall!=null)firewall.Dispose();
        if(release!=null){release.Set();release.Dispose();}
        if(helper!=null){helper.Exited-=OnExit;helper.Dispose();}
        stopped(this);
        if(folder!=null&&!Cleanup())Task.Run(async()=>{
            for(int i=0;i<5;i++){
                await Task.Delay(350).ConfigureAwait(false);
                if(Cleanup())return;
            }
        });
    }
    bool Cleanup(){
        try{
            if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return true;
            Directory.Delete(folder,true);return true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
}
