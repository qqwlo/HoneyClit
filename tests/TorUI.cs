using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Shell
{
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
    [STAThread] static void Main(){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTorUI-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=1,Theme=1,AnimationMode=1,WindowWidth=1150,WindowHeight=700};
        state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        bool started=false;
        shell.ContentRendered+=async(o,e)=>{
            if(started)return;
            started=true;
            try{await shell.CheckTorPage();}
            catch(Exception err){Console.WriteLine(err);Environment.ExitCode=1;}
            finally{shell.Close();}
        };
        app.Run(shell);
        if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);
    }
}
