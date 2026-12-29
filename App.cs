using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Honey Clit")]
[assembly:AssemblyProduct("Honey Clit")]
[assembly:AssemblyVersion("1.23.0.0")]
[assembly:AssemblyFileVersion("1.23.0.0")]
[assembly:AssemblyInformationalVersion("1.23-beta")]

static class App
{
    internal const string Product="Honey Clit";
    internal const string Version="1.23-beta";
    internal static string DisplayVersion {get{return Version.Replace("-beta"," (beta)");}}
    internal static readonly string Executable=Assembly.GetExecutingAssembly().Location;
    const string LockName=@"Local\HoneyClit.Instance";
    const string RevealName=@"Local\HoneyClit.Reveal";

    internal static bool WaitForParent(int parent,bool withControlPipe)
    {
        // Only a clean release sends a byte. A broken pipe still requires recovery.
        if(withControlPipe){
            try{
                using(var input=Console.OpenStandardInput()){
                    int command;
                    while((command=input.ReadByte())>=0)
                        if(command==NetworkGuard.Release)return false;
                }
            }
            catch(IOException){}
        }
        try {using(var p=Process.GetProcessById(parent))p.WaitForExit();}
        catch(ArgumentException){}
        return true;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void RestoreAfterExit()
    {
        using(var gate=new Mutex(false,LockName))
        {
            try{if(!gate.WaitOne(3500))return;}catch(AbandonedMutexException){}
            try{FlowService.ResumeAfterTun();ProxyBackup.Restore();}catch{}
            finally{gate.ReleaseMutex();}
        }
    }
    [STAThread] public static void Main(string[] args)
    {
        if(args.Length>0&&args[0]=="--tor-guard"){
            Environment.ExitCode=TorProgram.GuardWorker(args);
            return;
        }
        if(args.Length>0&&args[0]=="--flow"){
            Environment.ExitCode=FlowService.RunWorker(args);
            return;
        }
        int pid;
        if((args.Length==2||(args.Length==3&&args[2]=="--pipe"))&&args[0]=="--watch"&&int.TryParse(args[1],out pid))
        {
            if(WaitForParent(pid,args.Length==3))RestoreAfterExit();
            return;
        }
        RunDesktop();
    }
    // Keep the worker path independent of WPF until the desktop actually starts.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void RunDesktop()
    {
        using(var gate=new Mutex(false,LockName))
        using(var reveal=new EventWaitHandle(false,EventResetMode.AutoReset,RevealName))
        {
            try{if(!gate.WaitOne(0)){
#if PORTABLE
                MessageBox.Show("Honey Clit уже работает. Перед запуском Portable выйдите из приложения через трей.",Product);
#else
                reveal.Set();
#endif
                return;
            }}catch(AbandonedMutexException){}
            RegisteredWaitHandle wait=null;
            bool restart=false;
            Shell window=null;
            try
            {
#if PORTABLE
                Store.CheckPortable();
#endif
                FlowService.ResumeAfterTun();
                ProxyBackup.Restore();
                if(Updates.Apply()){restart=true;return;}
                var profile=Store.Read<State>();
                profile.Normalize();
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                Words.Language(profile.Lang);
                Design.Start();
                Design.Apply(profile);
                window=new Shell(profile);
                wait=ThreadPool.RegisterWaitForSingleObject(reveal,(o,t)=>{
                    var dispatcher=app.Dispatcher;
                    if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(window.Reveal));
                },null,Timeout.Infinite,false);
                app.MainWindow=window;
                app.Run(window);
                restart=window.RestartForUpdate;
            }
            catch(Exception e)
            {
                GC.KeepAlive(e);
#if TEST
                Console.Error.WriteLine(e.ToString());
#else
                if(window!=null)window.EmergencyCleanup();
                MessageBox.Show(Words.Get("startupError"),Product,MessageBoxButton.OK,MessageBoxImage.Error);
#endif
            }
            finally
            {
                if(wait!=null)wait.Unregister(null);
                gate.ReleaseMutex();
                if(restart)Process.Start(new ProcessStartInfo(Executable){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Executable)});
            }
        }
    }
}

sealed class NetworkGuard:IDisposable
{
    internal const byte Release=1;
    Process worker;
#if TEST
    internal int WorkerId {get{return worker==null?0:worker.Id;}}
#endif
    static bool NeedsRecovery(int mode){return mode==1||mode==2||mode==State.SmartMode;}
    internal void Ensure(int mode)
    {
        if(!NeedsRecovery(mode))return;
        if(worker!=null){
            if(!worker.HasExited)return;
            Dispose();
        }
        using(var parent=Process.GetCurrentProcess())
            worker=Process.Start(new ProcessStartInfo(App.Executable,"--watch "+parent.Id+" --pipe"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
            });
    }
    internal void ReleaseIfIdle(int mode)
    {
        if(worker==null||NeedsRecovery(mode)||File.Exists(Path.Combine(Store.Dir,ProxyBackup.BackupFile))||
           File.Exists(Path.Combine(Store.Dir,FlowService.PauseFile)))return;
        if(!worker.HasExited){
            try{
                var pipe=worker.StandardInput.BaseStream;
                pipe.WriteByte(Release);
                pipe.Flush();
            }catch(IOException){return;}
        }
        Dispose();
    }
    public void Dispose()
    {
        if(worker==null)return;
        try{worker.StandardInput.Dispose();}catch(IOException){}
        finally{worker.Dispose();worker=null;}
    }
}
