using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

partial class Shell
{
    TorOptions torOptions;
    TorSocks torProxy;
    TorSession torSession;
    TorStatus torStatus;
    CancellationTokenSource torStop;
    Dictionary<string,TorProgram> torWindows;
    Button torPower;
    bool torOpening;
#if TEST
    internal bool TorOnlineTest {get;set;}
#endif
    bool TorDisabled{
        get{
#if TEST
            if(TorOnlineTest)return false;
#endif
            return isolated;
        }
    }

    bool TorAccess(){
        if(torOptions==null){
            try{torOptions=TorOptions.Load();}
            catch{Notify(T("torReadFail"),true);return false;}
            torStatus=new TorStatus("torOff");
            torWindows=new Dictionary<string,TorProgram>(StringComparer.OrdinalIgnoreCase);
        }
        if(torOptions.Accepted)return true;
        bool accepted=false;
        var cancel=Btn(T("cancel"),()=>Dismiss());
        var ok=Btn(T("torAccept"),()=>{
            torOptions.Accepted=true;
            if(!SaveTor()){torOptions.Accepted=false;return;}
            accepted=true;Dismiss();
        },null,"Primary");
        var buttons=H(cancel,Gap(ok,9));
        buttons.HorizontalAlignment=HorizontalAlignment.Right;
        OpenDialog(T("torBefore"),Txt(T("torNotice"),14,"Text",false,true),502,cancel,buttons,()=>{
            workspace.Effect=null;historyBlur=null;historyClosing=false;
            if(accepted&&!closing)Navigate(TorTab);
        });
        BlurWorkspace();
        return false;
    }
    bool SaveTor(){
        try{Store.Save(torOptions,TorOptions.Storage);return true;}
        catch{Notify(T("saveError"),true);return false;}
    }
    static string TorModeName(string mode){
        return mode=="direct"?T("torDirect"):mode=="auto"?T("torAuto"):
            mode=="webtunnel"?"WebTunnel":mode=="snowflake"?"Snowflake":"obfs4";
    }
    void TorHelp(){
        var close=Btn(T("close"),()=>Dismiss());
        close.HorizontalAlignment=HorizontalAlignment.Center;
        OpenDialog(T("torInfo"),V(Detail(T("torGuide")),Line(12),Detail(T("torScope")),Line(12),
            Detail(T("torNotice")),Gap(Txt("Tor Expert Bundle "+TorBundle.Version,12,"Muted",true),0,13)),514,close,close);
    }
    void ChooseTransport(){
        if(torSession!=null)return;
        var options=TorOptions.Modes;
        SelectDialog(T("torTransport"),options.Select(TorModeName).ToArray(),
            Array.IndexOf(options,torOptions.Transport),i=>{
                var old=torOptions.Transport;
                torOptions.Transport=options[i];
                if(!SaveTor())torOptions.Transport=old;
                else torStatus=new TorStatus("torOff");
                RefreshPage();
            },new[]{T("torAutoHint"),null,null,T("torNeedBridgeHint"),T("torDirectHint")});
    }
    static BitmapSource TorPicture(byte[] bytes){
        using(var stream=new MemoryStream(bytes,false)){
            var jpeg=new JpegBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand);
            var frame=jpeg.Frames.First();
            if(frame.PixelWidth<1||frame.PixelHeight<1||frame.PixelWidth>1500||frame.PixelHeight>600)throw new FormatException();
            var bitmap=new WriteableBitmap(frame);
            bitmap.Freeze();return bitmap;
        }
    }
    void EditTorBridges(bool fetch){
        if(dialogOpen||torSession!=null&&torStatus.Stage!="torOnline")return;
        int port=torSession==null?0:torProxy.Port;
        var input=new PrivateInput{MaxLength=TorBridges.MaxInput,Height=96};
        var privateField=PrivateInputField(input);
        AutomationProperties.SetName(input,T("torEditBridges"));
        if(!fetch)input.Text=torOptions.Bridges;
        var message=Txt("",13,"Warning",false,true);
        var details=V(Detail(T(!fetch?"torEditHint":port==0?"torMoatHint":"torMoatProtected")));
        if(port!=0&&!fetch)details.Children.Add(Detail(T("torNextSession")));
        var done=Btn(T(fetch?"add":"save"),()=>{
            try{
                if(fetch&&string.IsNullOrWhiteSpace(input.Text))throw new FormatException();
                string old=torOptions.Bridges;
                string[] lines=TorBridges.Parse((fetch?old+Environment.NewLine:"")+input.Text);
                torOptions.Bridges=string.Join(Environment.NewLine,lines);
                if(!SaveTor()){torOptions.Bridges=old;return;}
                if(torSession==null)torStatus=new TorStatus("torOff");
                Dismiss();RefreshPage();
            }catch(FormatException){message.Text=T("torInvalidBridgeHint");}
        },null,"Primary");
        var paste=Btn(T("paste"),()=>{
            try{if(Clipboard.ContainsText()){
                var text=Clipboard.GetText();
                if(text.Length>TorBridges.MaxInput){message.Text=T("torInvalidBridgeHint");return;}
                input.Text=text;input.Focus();
            }}catch{message.Text=T("torInvalidBridgeHint");}
        },"clip","Flat");
        var cancel=Btn(T("cancel"),()=>Dismiss());
        var buttons=Between(paste,H(cancel,Gap(done,9)),8);
        var stop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,torStop==null?CancellationToken.None:torStop.Token);
        var token=stop.Token;
        var lost=new CancellationTokenRegistration();
        bool dismissed=false;
        if(fetch){
            var request=Btn(T("torRequest"),null,"refresh");
            var challenge=Btn("CAPTCHA",null,null,"Flat");
            var verify=Btn(T("torValidate"),null,null,"Primary");
            var solution=new TextBox{Height=36,MaxLength=64,IsUndoEnabled=false,Width=170};
            AutomationProperties.SetName(solution,T("torAnswer"));
            var picture=new Image{Height=74,Stretch=Stretch.Uniform};
            var challengeBox=V(picture,Gap(Detail(T("torAnswer")),0,5,0,6),H(solution,Gap(verify,10)));
            TorBridges.Challenge task=null;
            Action<bool> busy=waiting=>{
                request.IsEnabled=challenge.IsEnabled=solution.IsEnabled=verify.IsEnabled=!waiting;
                paste.IsEnabled=input.IsEnabled=done.IsEnabled=!waiting&&task==null;
                challengeBox.Visibility=task==null?Visibility.Collapsed:Visibility.Visible;
                privateField.Visibility=task!=null?Visibility.Collapsed:Visibility.Visible;
            };
            Action reset=()=>{task=null;picture.Source=null;solution.Clear();};
            busy(false);
            if(port!=0)lost=token.Register(()=>{
                if(dismissed||closing||Dispatcher.HasShutdownStarted)return;
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(dismissed||closing)return;
                    reset();busy(false);
                    request.IsEnabled=challenge.IsEnabled=false;
                    message.Text=T("torMoatDisconnected");
                }));
            });
            request.Click+=async(o,e)=>{
                if(!request.IsEnabled)return;
                reset();busy(true);
                message.Text=T("torRequesting");
                try{
                    string response=await TorBridges.Request(torOptions.Transport,token,port);
                    if(token.IsCancellationRequested)return;
                    input.Text=response;
                    message.Text=T("torReceived",TorBridges.Parse(response).Length);
                }catch{if(!token.IsCancellationRequested)message.Text=T(port==0?"torFallback":"torMoatUnavailable");}
                finally{if(!token.IsCancellationRequested)busy(false);}
            };
            challenge.Click+=async(o,e)=>{
                if(!challenge.IsEnabled)return;
                reset();busy(true);
                message.Text=T("torRequesting");
                try{
                    var item=await TorBridges.FetchChallenge(torOptions.Transport=="webtunnel"?"webtunnel":"obfs4",token,port);
                    if(token.IsCancellationRequested)return;
                    picture.Source=TorPicture(item.Picture);
                    task=item;message.Text=TorModeName(item.Kind);
                }catch{if(!token.IsCancellationRequested)message.Text=T(port==0?"torChallengeUnavailable":"torMoatUnavailable");}
                finally{if(!token.IsCancellationRequested){busy(false);if(task!=null)solution.Focus();}}
            };
            verify.Click+=async(o,e)=>{
                if(task==null||!verify.IsEnabled||string.IsNullOrWhiteSpace(solution.Text))return;
                busy(true);message.Text=T("torRequesting");
                try{
                    string lines=await TorBridges.SubmitChallenge(task,solution.Text,token,port);
                    if(token.IsCancellationRequested)return;
                    input.Text=lines;
                    message.Text=T("torReceived",TorBridges.Parse(lines).Length);
                }catch{if(!token.IsCancellationRequested)message.Text=T("torChallengeFailed");}
                finally{if(!token.IsCancellationRequested){reset();busy(false);}}
            };
            var web=Btn(T("torWebsite"),()=>{
                try{Process.Start(new ProcessStartInfo(TorBridges.Website){UseShellExecute=true});}
                catch{message.Text=T("torWebFail");}
            },"external","Flat");
            web.FontSize=request.FontSize=challenge.FontSize=13;
            if(port!=0)web.Visibility=Visibility.Collapsed;
            request.Padding=web.Padding=challenge.Padding=Pad(10,0);
            if(torOptions.Transport=="snowflake"&&port==0)challenge.Visibility=Visibility.Collapsed;
            details.Children.Add(Gap(H(request,Gap(challenge,4),Gap(web,4)),0,10,0,9));
            if(port==0)details.Children.Add(Detail(T("torCaptcha")));
            details.Children.Add(Gap(challengeBox,0,8));
        }
        details.Children.Add(Gap(privateField,0,10));
        details.Children.Add(Gap(message,0,6));
        OpenDialog(T(fetch?"torGet":"torEditBridges"),Scroll(details),528,fetch?cancel:(FrameworkElement)input,buttons,()=>{
            dismissed=true;lost.Dispose();stop.Cancel();stop.Dispose();input.Clear();
            workspace.Effect=null;historyBlur=null;historyClosing=false;
        });
        BlurWorkspace();
    }
    void PickTorProgram(){
        var choices=TorPrograms.Installed().Except(torOptions.Programs,StringComparer.OrdinalIgnoreCase).ToList();
        if(choices.Count==0){PickTorFile();return;}
        var names=choices.Select(TorPrograms.Name).Concat(new[]{T("torPickFile")}).ToArray();
        var icons=choices.Select(p=>"app").Concat(new[]{"plus"}).ToArray();
        SelectDialog(T("torPick"),names,-1,i=>{
            if(i==choices.Count)PickTorFile();else AddTorProgram(choices[i]);
        },null,icons);
    }
    void PickTorFile(){
        var picker=new OpenFileDialog{Title=T("torPick"),CheckFileExists=true,Multiselect=false,Filter="EXE|*.exe"};
        if(picker.ShowDialog(this)!=true)return;
        AddTorProgram(picker.FileName);
    }
    void AddTorProgram(string path){
        if(torOptions.Programs.Count>=8)return;
        if(!TorPrograms.Supported(path)){Notify(T("torUnsupported"),true);return;}
        if(torOptions.Programs.Contains(path,StringComparer.OrdinalIgnoreCase))return;
        torOptions.Programs.Add(path);
        if(!SaveTor())torOptions.Programs.Remove(path);
        RefreshPage();
    }
    void RemoveTorProgram(string path){
        if(torWindows.ContainsKey(path))return;
        int idx=torOptions.Programs.IndexOf(path);
        if(idx<0)return;
        torOptions.Programs.RemoveAt(idx);
        if(!SaveTor())torOptions.Programs.Insert(idx,path);
        RefreshPage();
    }
    void ConfirmTorProgram(string path){
        if(torOpening||torWindows.ContainsKey(path)||torSession==null||torStatus.Stage!="torOnline")return;
        var ok=Btn(T("torRun"),()=>{Dismiss();LaunchTorProgram(path);},"play","Primary");
        OpenDialog(T("torGuard"),Detail(T("torGuardInfo")),490,null,Actions(ok));
    }
    async void LaunchTorProgram(string path){
        if(TorDisabled||closing||torOpening||torSession==null||torStatus.Stage!="torOnline"||torWindows.ContainsKey(path))return;
        var token=torStop.Token;
        torOpening=true;
        var child=new TorProgram(path,torProxy.Port,window=>{
            if(!closing&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
                TorProgram active;
                if(torWindows.TryGetValue(path,out active)&&active==window)torWindows.Remove(path);
                FreeTorPort();if(page==TorTab&&!closing)RefreshPage();
            }));
        });
        torWindows.Add(path,child);
        RefreshPage();
        try{await Task.Run(()=>child.Start(token));}
        catch(Exception ex){
            if(!closing&&!token.IsCancellationRequested)Notify(T(ex.Message=="torInUse"?"torInUse":ex.Message=="torUnsupported"?"torUnsupported":"torGuardFail"),true);
        }finally{
            torOpening=false;
            if(!closing&&page==TorTab)RefreshPage();
        }
    }
    void FreeTorPort(){
        if(torProxy==null||torSession!=null||torWindows.Count!=0)return;
        torProxy.Dispose();torProxy=null;
    }
    async void ToggleTor(){
        if(closing||TorDisabled||dialogOpen||torOptions==null||!torOptions.Accepted)return;
        if(torSession!=null){
            torStatus=new TorStatus("torStopping");
            torStop.Cancel();
            if(page==TorTab)RefreshPage();
            return;
        }
        string mode=torOptions.Transport,lines=torOptions.Bridges,recent=torOptions.LastBuiltIn;
        if(mode=="webtunnel"&&!lines.Split('\n').Any(line=>line.StartsWith("webtunnel ",StringComparison.Ordinal))){
            torStatus=new TorStatus("torNeedBridge");RefreshPage();return;
        }
        try{if(torProxy==null)torProxy=new TorSocks();}
        catch{torStatus=new TorStatus("torStartFailed");RefreshPage();return;}
        var stop=torStop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token=stop.Token;
        var session=torSession=new TorSession(torProxy,v=>{
            if(!Dispatcher.HasShutdownStarted&&!token.IsCancellationRequested)Dispatcher.BeginInvoke(new Action(()=>{
                if(closing||stop!=torStop||token.IsCancellationRequested)return;
                torStatus=v;
                if(v.Stage=="torOnline"&&v.BuiltIn&&torOptions.LastBuiltIn!=v.Transport){
                    torOptions.LastBuiltIn=v.Transport;
                    SaveTor();
                }
                if(page==TorTab)RefreshPage();
            }));
        });
        torStatus=new TorStatus("torStarting");RefreshPage();
        string end="torStartFailed";
        try{end=await Task.Run(()=>session.Run(mode,lines,token,recent));}
        catch(Exception){end="torStartFailed";}
        finally{
            bool cancelled=token.IsCancellationRequested;
            stop.Cancel();stop.Dispose();torSession=null;torStop=null;
            FreeTorPort();
            torStatus=new TorStatus(cancelled?"torOff":end);
            if(!closing){
                if(page==TorTab)RefreshPage();
                else if(!cancelled)Notify(T(end),true);
            }
        }
    }
    void ShutdownTor(){
        if(torStop!=null)torStop.Cancel();
        if(torSession!=null)torSession.Abort();
        if(torWindows!=null)foreach(var window in torWindows.Values.ToArray())window.Dispose();
        if(torProxy!=null){torProxy.Dispose();torProxy=null;}
    }
}
