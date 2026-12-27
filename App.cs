using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("Honey Clit")]
[assembly:AssemblyProduct("Honey Clit")]
[assembly:AssemblyVersion("1.16.0.0")]
[assembly:AssemblyFileVersion("1.16.0.0")]
[assembly:AssemblyInformationalVersion("1.16-beta")]

static class App
{
    internal const string Product="Honey Clit";
    internal const string Version="1.16-beta";
    internal static string DisplayVersion {get{return Version.Replace("-beta"," (beta)");}}
    internal static readonly string Executable=Assembly.GetExecutingAssembly().Location;
    const string LockName=@"Local\HoneyClit.Instance";
    const string RevealName=@"Local\HoneyClit.Reveal";

    static void Watch(int parent)
    {
        try {using(var p=Process.GetProcessById(parent))p.WaitForExit();}
        catch(ArgumentException){}
        using(var gate=new Mutex(false,LockName))
        {
            try{if(!gate.WaitOne(3500))return;}catch(AbandonedMutexException){}
            try{FlowService.ResumeAfterTun();ProxyBackup.Restore();}catch{}
            finally{gate.ReleaseMutex();}
        }
    }
    [STAThread] public static void Main(string[] args)
    {
        if(args.Length>0&&args[0]=="--flow"){
            Environment.ExitCode=FlowService.RunWorker(args);
            return;
        }
        int pid;
        if(args.Length==2&&args[0]=="--watch"&&int.TryParse(args[1],out pid))
        {
            Watch(pid);
            return;
        }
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
