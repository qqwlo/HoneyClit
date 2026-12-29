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
    TorSystem torSystem;
    string torPending;
    TorStatus torStatus;
    CancellationTokenSource torStop;
    Dictionary<string,TorProgram> torWindows;
    Button torPower;
    bool torOpening,torFetching,torUseVpn;
#if TEST
    internal bool TorOnlineTest {get;set;}
    internal Action<TorProgram> TorLaunchTest {get;set;}
    internal Node TorLiveProvider {get;set;}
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
    static string ScopeName(int scope){
        return T(scope==TorSystem.Proxy?"torScopeProxy":scope==TorSystem.Tunnel?"torScopeTun":"torScopeBrowser");
    }
    bool CanChangeTorScope(){
        return torSession==null&&torSystem==null&&torPending==null&&!torOpening&&torWindows.Count==0;
    }
    void ChooseTorScope(){
        if(!CanChangeTorScope())return;
        SelectDialog(T("torRoute"),new[]{ScopeName(0),ScopeName(1),ScopeName(2)},torOptions.Scope,i=>{
            if(!CanChangeTorScope()||torOptions.Scope==i)return;
            int old=torOptions.Scope;
            torOptions.Scope=i;
            if(!SaveTor())torOptions.Scope=old;
            if(torOptions.Scope==TorSystem.Tunnel)torUseVpn=false;
            torStatus=new TorStatus("torOff");
            RefreshPage();
        },new[]{T("torAppsHint"),T("torScopeProxyHint"),T("torScopeTunHint")},new[]{"app","routes","monitor"});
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
    Node TorEntryServer(){
#if TEST
        if(TorOnlineTest&&TorLiveProvider!=null)return TorLiveProvider;
#endif
        return Online&&!Busy&&current!=null&&!current.IsWarp?current:null;
    }
    void EditTorBridges(bool fetch,bool connect=false){
        if(dialogOpen||torSession!=null&&torStatus.Stage!="torOnline")return;
        int port=torSession==null?0:torProxy.Port;
        var input=new PrivateInput{MaxLength=TorBridges.MaxInput,Height=96};
        var privateField=PrivateInputField(input);
        AutomationProperties.SetName(input,T("torEditBridges"));
        if(!fetch)input.Text=torOptions.Bridges;
        var message=Txt("",13,"Warning",false,true);
        var explanation=Txt(T(!fetch?"torEditHint":port==0?"torMoatHint":"torMoatProtected"),13,"Muted",false,true);
        var details=V(explanation);
        if(port!=0&&!fetch)details.Children.Add(Detail(T("torNextSession")));
        bool saved=false;
        var done=Btn(T(connect?"torAddConnect":fetch?"add":"save"),()=>{
            try{
                if(fetch&&string.IsNullOrWhiteSpace(input.Text))throw new FormatException();
                if(connect&&!TorBridges.Parse(input.Text).Any(l=>l.StartsWith("webtunnel ",StringComparison.Ordinal))){
                    message.Text=T("torNeedBridge");return;
                }
                string old=torOptions.Bridges;
                string[] lines=TorBridges.Parse((fetch?old+Environment.NewLine:"")+input.Text);
                torOptions.Bridges=string.Join(Environment.NewLine,lines);
                if(!SaveTor()){torOptions.Bridges=old;return;}
                if(torSession==null)torStatus=new TorStatus("torOff");
                saved=true;Dismiss();RefreshPage();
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
            var vpn=port==0?TorEntryServer():null;
            bool viaVpn=vpn!=null;
            var vpnSwitch=Switch(viaVpn,T("torMoatViaVpn"),value=>{
                viaVpn=value;
            });
            if(vpn!=null)details.Children.Add(Gap(Between(Detail(T("torMoatViaVpn")),vpnSwitch,10),0,9));
            var region=Switch(torOptions.Russia,T("torRegion"),value=>{
                torOptions.Russia=value;
                SaveTor();
            });
            details.Children.Add(Gap(Between(Detail(T("torRegion")),region,10),0,9));
            var request=Btn(T("torRequest"),null,"refresh");
            var challenge=Btn("CAPTCHA",null,null,"Flat");
            var verify=Btn(T("torValidate"),null,null,"Primary");
            var solution=new TextBox{Height=36,MaxLength=64,IsUndoEnabled=false,Width=170};
            AutomationProperties.SetName(solution,T("torAnswer"));
            var picture=new Image{Height=74,Stretch=Stretch.Uniform};
            var challengeBox=V(picture,Gap(Detail(T("torAnswer")),0,5,0,6),H(solution,Gap(verify,10)));
            TorBridges.Challenge task=null;
            Action<bool> busy=waiting=>{
                vpnSwitch.IsEnabled=region.IsEnabled=request.IsEnabled=solution.IsEnabled=verify.IsEnabled=!waiting;
                challenge.IsEnabled=!waiting&&!viaVpn;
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
                if(!request.IsEnabled||torFetching)return;
                bool temporary=port==0;
                torFetching=temporary;
                reset();busy(true);
                message.Text=T("torRequesting");
                try{
                    if(viaVpn&&(vpn==null||vpn!=TorEntryServer()))throw new InvalidOperationException();
                    string response=viaVpn?await TorBridges.ViaVpn(torOptions.Transport,vpn,token,torOptions.Russia):
                        await TorBridges.Acquire(torOptions.Transport,token,port,torOptions.Russia,()=>{
                        if(!token.IsCancellationRequested&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
                            if(!token.IsCancellationRequested)message.Text=T("torRequestSnowflake");
                        }));
                    });
                    if(token.IsCancellationRequested)return;
                    input.Text=response;
                    message.Text=T("torReceived",TorBridges.Parse(response).Length);
                }catch{if(!token.IsCancellationRequested)message.Text=T(viaVpn?"torVpnRequestError":port==0?"torFallback":"torMoatUnavailable");}
                finally{
                    if(temporary){torFetching=false;if(!closing&&page==TorTab)RefreshPage();}
                    if(!token.IsCancellationRequested)busy(false);
                }
            };
            challenge.Click+=async(o,e)=>{
                if(!challenge.IsEnabled||viaVpn)return;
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
            if(port!=0||viaVpn)web.Visibility=Visibility.Collapsed;
            var captchaNote=Detail(T("torCaptcha"));
            if(viaVpn){
                explanation.Text=T("torVpnRequestHint");
                captchaNote.Visibility=Visibility.Collapsed;
                challenge.Visibility=Visibility.Collapsed;
            }
            vpnSwitch.Click+=(o,e)=>{
                reset();busy(false);message.Text="";
                explanation.Text=T(viaVpn?"torVpnRequestHint":"torMoatHint");
                challenge.Visibility=viaVpn||torOptions.Transport=="snowflake"?Visibility.Collapsed:Visibility.Visible;
                captchaNote.Visibility=viaVpn?Visibility.Collapsed:Visibility.Visible;
                web.Visibility=viaVpn?Visibility.Collapsed:Visibility.Visible;
            };
            request.Padding=web.Padding=challenge.Padding=Pad(10,0);
            if(torOptions.Transport=="snowflake"&&port==0)challenge.Visibility=Visibility.Collapsed;
            details.Children.Add(Gap(H(request,Gap(challenge,4),Gap(web,4)),0,10,0,9));
            if(port==0)details.Children.Add(captchaNote);
            details.Children.Add(Gap(challengeBox,0,8));
        }
        details.Children.Add(Gap(privateField,0,10));
        details.Children.Add(Gap(message,0,6));
        OpenDialog(T(fetch?"torGet":"torEditBridges"),Scroll(details),528,fetch?cancel:(FrameworkElement)input,buttons,()=>{
            dismissed=true;lost.Dispose();stop.Cancel();stop.Dispose();input.Clear();
            workspace.Effect=null;historyBlur=null;historyClosing=false;
            if(connect){
                if(saved&&!closing&&torSession==null&&page==TorTab)ToggleTor();
                else {torPending=null;if(!closing&&page==TorTab)RefreshPage();}
            }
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
        if(torWindows.ContainsKey(path)||path==torPending)return;
        int idx=torOptions.Programs.IndexOf(path);
        if(idx<0)return;
        torOptions.Programs.RemoveAt(idx);
        if(!SaveTor())torOptions.Programs.Insert(idx,path);
        RefreshPage();
    }
    void ConfirmTorProgram(string path){
        if(torOpening||torWindows.ContainsKey(path)||torPending!=null||torOptions.Scope!=TorSystem.Browser||
           torStatus.Stage=="torStopping"||dialogOpen)return;
        var ok=Btn(T(torSession==null?"torConnectRun":"torRun"),()=>{
            Dismiss();
            if(closing||torOptions.Scope!=TorSystem.Browser||!torOptions.Programs.Contains(path))return;
            if(!TorPrograms.Supported(path)){Notify(T("torMissingBrowser"),true);return;}
            if(torSession!=null&&torStatus.Stage=="torOnline"){LaunchTorProgram(path);return;}
            if(torStatus.Stage=="torStopping"||TorDisabled)return;
            torPending=path;
            if(torSession==null)ToggleTor();
            else RefreshPage();
        },"play","Primary");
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
                if(window.StartupFailed&&!closing&&!token.IsCancellationRequested)Notify(T("torWindowFailed"),true);
                FreeTorPort();if(page==TorTab&&!closing)RefreshPage();
            }));
        });
        torWindows.Add(path,child);
#if TEST
        if(TorLaunchTest!=null)TorLaunchTest(child);
#endif
        RefreshPage();
        try{await Task.Run(()=>child.Start(token));}
        catch(Exception ex){
            if(!closing&&!token.IsCancellationRequested)Notify(T(ex.Message=="torInUse"||ex.Message=="torUnsupported"||
                ex.Message=="torCopyFailed"||ex.Message=="torWindowFailed"?ex.Message:"torGuardFail"),true);
        }finally{
            torOpening=false;
            if(!closing&&page==TorTab)RefreshPage();
        }
    }
    void FreeTorPort(){
        if(torProxy==null||torSession!=null||torSystem!=null||torWindows.Count!=0)return;
        torProxy.Dispose();torProxy=null;
    }
    void ReleaseTorSystem(){
        var system=torSystem;
        torSystem=null;
        if(system!=null){
            try{system.Dispose();}catch{if(!closing)Notify(T("restoreError"),true);}
            if(!closing&&!Busy)guard.ReleaseIfIdle(Online?running.Mode:-1);
        }
        FreeTorPort();
    }
    void ResetTorRoute(){
        if(torSession!=null||torSystem==null)return;
        ReleaseTorSystem();
        torStatus=new TorStatus("torOff");
        if(page==TorTab)RefreshPage();
    }
    string TorScopeError(int scope){
        if(scope==TorSystem.Browser||torSystem!=null)return null;
        if(Busy||updating||Testing||serviceBusy||flowTesting||smartWriting)return "torConflict";
        if(scope==TorSystem.Tunnel&&(Online||engine.Live||TorSystem.HasAdapter()))return "torConflict";
        if(scope==TorSystem.Tunnel&&!FlowService.Admin())return "torAdmin";
        if(ProxyBackup.InUse())return "torProxyBusy";
        return null;
    }
    async void ToggleTor(){
        if(closing||TorDisabled||dialogOpen||torOptions==null||!torOptions.Accepted||torFetching)return;
        if(torSession!=null){
            torPending=null;
            torStatus=new TorStatus("torStopping");
            torStop.Cancel();
            if(page==TorTab)RefreshPage();
            return;
        }
        string mode=torOptions.Transport,lines=torOptions.Bridges,recent=torOptions.LastBuiltIn;
        Node entry=null;
        if(torUseVpn){
            entry=TorEntryServer();
            if(torOptions.Scope==TorSystem.Tunnel||entry==null){
                torPending=null;torStatus=new TorStatus("torNoEntry");RefreshPage();return;
            }
        }
        if(mode=="webtunnel"&&!lines.Split('\n').Any(line=>line.StartsWith("webtunnel ",StringComparison.Ordinal))){
            torStatus=new TorStatus("torNeedBridge");RefreshPage();EditTorBridges(true,true);return;
        }
        int scope=torOptions.Scope;
        try{
            string error=TorScopeError(scope);
            if(error!=null){torPending=null;torStatus=new TorStatus(error);RefreshPage();return;}
            if(torSystem!=null&&!torSystem.Live){ResetTorRoute();return;}
            if(torProxy==null)torProxy=scope==TorSystem.Browser?new TorSocks():new TorSocks(0,scope==TorSystem.Tunnel);
            if(scope!=TorSystem.Browser&&torSystem==null){
                if(isolated)throw new InvalidOperationException();
                guard.Ensure(scope);
                TorSystem system=null;
                system=new TorSystem(scope,torProxy,()=>{
                    if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
                        if(closing||system!=torSystem)return;
                        if(torStop!=null)torStop.Cancel();
                        torStatus=new TorStatus("torSystemFailed");
                        if(page==TorTab)RefreshPage();else Notify(T("torSystemFailed"),true);
                    }));
                });
                torSystem=system;
            }
        }
        catch{torPending=null;FreeTorPort();torStatus=new TorStatus("torStartFailed");RefreshPage();return;}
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
                if(v.Stage=="torOnline"&&torPending!=null){
                    string path=torPending;torPending=null;
                    if(torOptions.Scope==TorSystem.Browser&&torProxy.Connected)LaunchTorProgram(path);
                }
                if(page==TorTab)RefreshPage();
            }));
        });
        if(torSystem!=null)session.Activate=torSystem.Activate;
        session.ViaVpn=entry;
        torStatus=new TorStatus("torStarting");RefreshPage();
        string end="torStartFailed";
        try{end=await Task.Run(()=>session.Run(mode,lines,token,recent));}
        catch(Exception){end="torStartFailed";}
        finally{
            bool cancelled=token.IsCancellationRequested;
            bool systemFailed=torSystem!=null&&torSystem.Applied&&!torSystem.Live;
            stop.Cancel();stop.Dispose();torSession=null;torStop=null;torPending=null;
            // Hold the listener/adapter on unexpected loss. Reconnecting reuses
            // the blocked gate. Only a deliberate stop releases the route.
            if(torSystem!=null&&(!torSystem.Applied||cancelled&&!systemFailed))ReleaseTorSystem();
            FreeTorPort();
            torStatus=new TorStatus(systemFailed?"torSystemFailed":cancelled?"torOff":end);
            if(!closing){
                if(page==TorTab)RefreshPage();
                else if(!cancelled)Notify(T(end),true);
            }
        }
    }
    void ShutdownTor(){
        torPending=null;
        if(torStop!=null)torStop.Cancel();
        if(torSession!=null)torSession.Abort();
        if(torWindows!=null)foreach(var window in torWindows.Values.ToArray())window.Dispose();
        ReleaseTorSystem();
        if(torProxy!=null){torProxy.Dispose();torProxy=null;}
    }
}
