using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Shell
{
    internal bool VisibleZen;
    static Button TorAction(DependencyObject scope,string name){
        var b=scope as Button;
        if(b!=null&&AutomationProperties.GetName(b)==name)return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(scope);i++){
            var hit=TorAction(VisualTreeHelper.GetChild(scope,i),name);
            if(hit!=null)return hit;
        }
        return null;
    }
    void CaptureTor(string file){
        UpdateLayout();
        var img=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        img.Render(root);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(img));
        using(var stream=File.Create("build/tor-"+file+".png"))encoder.Save(stream);
    }
    static void TorCheck(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    async Task ExerciseTorButton(){
        TorOnlineTest=true;
        torOptions.Transport="snowflake";
        torPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        TorCheck(torSession!=null&&torProxy!=null,"onion button starts an independent session");
        string previous="";
        for(int i=0;i<850&&torSession!=null&&torStatus.Stage!="torOnline";i++){
            if(previous!=torStatus.Stage){
                previous=torStatus.Stage;
                Console.WriteLine("Stage "+previous+" "+torStatus.Percent);
            }
            await Task.Delay(200);
        }
        try{
            TorCheck(torStatus.Stage=="torOnline"&&torStatus.Percent==100&&running==null,"verified Tor on screen without a VPN session");
            TorCheck(TorOptions.Load().LastBuiltIn=="snowflake","remember successful transport");
            await Task.Delay(550);CaptureTor("connected");
            Navigate(Home,false);await Task.Delay(340);Navigate(TorTab,false);
            TorCheck(torStatus.Stage=="torOnline"&&torSession!=null,"connection preserved across navigation");
            using(var limit=new System.Threading.CancellationTokenSource(27000)){
                try{
                    var captcha=await TorBridges.FetchChallenge("obfs4",limit.Token,torProxy.Port);
                    var image=TorPicture(captcha.Picture);
                    Console.WriteLine("Moat returned a user challenge "+(image.PixelWidth>0));
                }catch(Exception e){Console.WriteLine("Moat challenge unavailable: "+e.GetType().Name);}
            }
        }finally{
            if(torSession!=null)torPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            TorOnlineTest=false;
        }
        for(int i=0;i<100&&torSession!=null;i++)await Task.Delay(60);
        TorCheck(torSession==null&&torProxy==null&&torStatus.Stage=="torOff","button stops session and releases port");
    }
    async Task ScopeButtons(){
        await Task.Delay(360);UpdateLayout();
        foreach(int next in new[]{TorSystem.Proxy,TorSystem.Tunnel,TorSystem.Browser}){
            var menu=TorAction(root,T("torRoute")+" "+ScopeName(torOptions.Scope));
            TorCheck(menu!=null&&menu.IsEnabled,"scope button available");
            menu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(280);
            if(next==TorSystem.Proxy)CaptureTor("modes");
            var item=TorAction(dialog,ScopeName(next));
            TorCheck(item!=null,"scope listed "+next);
            item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(280);
            TorCheck(!dialogOpen&&TorOptions.Load().Scope==next&&torSession==null&&torSystem==null,"mode saved without network changes "+next);
            CaptureTor("scope"+next);
        }
        string zen=TorPrograms.Installed().FirstOrDefault(p=>TorBrowserCopy.CanStage(p)&&Path.GetFileName(p)=="zen.exe");
        if(zen==null)zen=@"C:\fixture\zen.exe";
        torOptions.Programs.Add(zen);RefreshPage();await Task.Delay(130);
        var launch=TorAction(root,T("torRun"));
        TorCheck(launch!=null&&launch.IsEnabled,"Launch enabled while Tor is off");
        launch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(280);
        TorCheck(dialogOpen&&TorAction(dialog,T("torConnectRun"))!=null,"Connect and open confirmation");
        Dismiss();await Task.Delay(230);
        TorCheck(torPending==null&&torSession==null,"cancel does not open a window or network session");
        if(TorLiveProvider!=null)await BrowserButtonLive(zen);
        torOptions.Programs.Clear();RefreshPage();
    }
    async Task BrowserButtonLive(string path){
        if(!FlowService.Admin()||!TorBrowserCopy.CanStage(path))throw new InvalidOperationException("No isolated Zen");
        using(var stop=new CancellationTokenSource(170000)){
            torOptions.Transport="webtunnel";
            torOptions.Bridges="";torOptions.Russia=true;
            TorOnlineTest=true;
            RefreshPage();
            var seen=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            TorLaunchTest=program=>{
                program.TestHeadless=!VisibleZen;program.TestIsolate=true;
                program.TestUrl="https://check.torproject.org/";
                torProxy.TestTarget=host=>{if(host=="check.torproject.org")seen.TrySetResult(true);};
            };
            TorAction(root,T("torRun")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(290);
            TorAction(dialog,T("torConnectRun")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(420);
            TorCheck(dialogOpen&&torPending==path&&torSession==null&&torWindows.Count==0,"missing WebTunnel opens the bridge request without dropping the pending launch");
            TorAction(dialog,T("torRequest")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            while(torFetching&&!stop.IsCancellationRequested)await Task.Delay(150);
            TorAction(dialog,T("torAddConnect")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(450);
            TorCheck(torOptions.Bridges.Contains("webtunnel ")&&!dialogOpen,"official WebTunnel bridges received and confirmed through the UI");
            TorCheck(torPending==path&&torSession!=null&&torWindows.Count==0,"Zen queued with no early browser window");
            while(torSession!=null&&!stop.IsCancellationRequested&&(!seen.Task.IsCompleted||torOpening))await Task.Delay(200);
            TorCheck(seen.Task.IsCompleted&&torStatus.Stage=="torOnline"&&torWindows.ContainsKey(path)&&torWindows[path].TestImage!=path,
                "isolated Zen requested Tor Project through the verified WebTunnel gate");
            if(VisibleZen)TorCheck(TorPrograms.WindowReady(torWindows[path].TestImage),"visible Zen window on isolated desktop after real Tor connection");
            TorCheck(await TorSocks.Verify(torProxy.Port,stop.Token),"HTTPS Tor exit confirmed for the browser gate");
            await Task.Delay(450);CaptureTor("zen-live");
            torPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int i=0;i<100&&torSession!=null;i++)await Task.Delay(60);
            TorCheck(torWindows.ContainsKey(path)&&torSession==null&&torProxy!=null&&!torProxy.Connected,"gate retained on disconnect with Zen running");
            torWindows[path].Dispose();
            for(int i=0;i<100&&torWindows.Count!=0;i++)await Task.Delay(60);
            TorCheck(torProxy==null&&torWindows.Count==0,"close isolated browser and release port");
            TorLaunchTest=null;TorOnlineTest=false;
            torOptions.Bridges="";torOptions.Transport="auto";SaveTor();
        }
    }
    internal async Task CheckTorPage(){
        await Task.Delay(280);
        Navigate(TorTab);
        await Task.Delay(360);
        TorCheck(dialogOpen&&historyBlur!=null&&page==Home&&torSession==null&&torProxy==null,"first visit shows consent only");
        CaptureTor("notice");
        Dismiss();await Task.Delay(340);
        TorCheck(page==Home&&!dialogOpen&&!torOptions.Accepted,"cancel leaves VPN page unchanged");
        Navigate(TorTab);await Task.Delay(300);
        var ok=TorAction(dialog,T("torAccept"));
        TorCheck(ok!=null,"consent button");
        ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(580);
        TorCheck(page==TorTab&&!dialogOpen&&TorOptions.Load().Accepted&&torPower!=null&&torSession==null,"consent persisted, no autostart");
        CaptureTor("dark");
        EditTorBridges(true);await Task.Delay(360);
        TorCheck(dialogOpen&&TorAction(dialog,T("torRequest"))!=null,"manual bridge and request UI");
        CaptureTor("bridges");
        Dismiss();await Task.Delay(240);
        Navigate(Home,false);torOptions=null;Navigate(TorTab,false);
        TorCheck(!dialogOpen&&page==TorTab,"second visit skips notice");
        await ScopeButtons();
        if(Environment.GetEnvironmentVariable("HONEY_TOR_LIVE")=="1")await ExerciseTorButton();
        foreach(var theme in new[]{1,2}){
            Width=1150;Height=700;Words.Language(theme);Theme(theme);
            await Task.Delay(440);CaptureTor("theme"+theme);
            Width=800;Height=550;torStatus=new TorStatus("torNoBridge");
            RefreshPage();await Task.Delay(360);CaptureTor("small"+theme);
            TorCheck(torPower.IsVisible&&nav[TorTab].IsVisible&&torProxy==null&&running==null,"small layout "+theme);
            torStatus=new TorStatus("torOff");
        }
        TorCheck(!Online&&torSession==null&&torWindows.Count==0,"no network side effects");
    }
}
class TorUI
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr handle,int index,System.Text.StringBuilder buffer,int bytes,out int needed);
    [STAThread] static void Main(string[] args){
        Node provider=null;
        bool visible=args.Length==1&&args[0]=="--zen-live-window";
        if(visible){
            var name=new System.Text.StringBuilder(160);int needed;
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,320,out needed)||
               !name.ToString().StartsWith("HoneyTorTest-",StringComparison.Ordinal)){Environment.ExitCode=3;return;}
        }
        if(visible||args.Length==1&&args[0]=="--zen-live"){
            if(!TorSystem.HasAdapter()||(provider=Store.Read<State>().Active)==null)throw new InvalidOperationException("No active test route");
        }
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTorUI-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=1,Theme=1,AnimationMode=1,WindowWidth=1150,WindowHeight=700};
        state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        shell.TorLiveProvider=provider;shell.VisibleZen=visible;
        bool started=false;
        shell.ContentRendered+=async(o,e)=>{
            if(started)return;
            started=true;
            try{await shell.CheckTorPage();}
            catch(Exception err){Console.WriteLine(err.GetType().Name+" "+(provider==null?err.ToString():err is InvalidOperationException?err.Message:"live check failed"));Environment.ExitCode=1;}
            finally{shell.Close();}
        };
        app.Run(shell);
        SpinWait.SpinUntil(()=>{
            try{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);return true;}
            catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        },4000);
    }
}
