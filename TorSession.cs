using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

sealed class TorStatus
{
    internal readonly string Stage,Transport;
    internal readonly int Percent,Count,Attempt,Total;
    internal readonly bool BuiltIn;
    internal TorStatus(string key,TorRoute route=null,int percent=0,int attempt=0,int total=0){
        Stage=key;Percent=percent;Attempt=attempt;Total=total;
        if(route!=null){Transport=route.Transport;Count=route.Bridges.Length;BuiltIn=route.BuiltIn;}
    }
}

sealed class TorSession
{
    readonly TorSocks socks;
    readonly Action<TorStatus> report;
    internal Func<bool> NetworkAvailable=NetworkInterface.GetIsNetworkAvailable;
    internal Func<CancellationToken,Task<bool>> Activate;
    internal Node ViaVpn;
    IWebProxy entry;
    readonly object sync=new object();
    SafeFileHandle job;
    bool aborted;
#if TEST
    internal Action<string> Diagnostic {get;set;}
    internal void CloseTestJob(){
        lock(sync){if(job!=null)job.Dispose();}
    }
    static string Category(string line){
        if(line==null||line.IndexOf("[warn]",StringComparison.OrdinalIgnoreCase)<0)return null;
        foreach(string value in new[]{"clock skew","time is too","TLS_ERROR","TLS handshake","TLS error","Connection refused","Connection reset","No route","timeout","timed out","general SOCKS","Proxy Client","Transport proxy","Failed to launch","failed to parse","unreachable","handshaking","failed to download","connection died","No running bridges","bind","permission denied","Configuration was invalid"})
            if(line.IndexOf(value,StringComparison.OrdinalIgnoreCase)>=0)return value;
        return "other Tor warning";
    }
#endif
    static readonly Regex Progress=new Regex(@"Bootstrapped (\d{1,3})%",RegexOptions.CultureInvariant);
    internal TorSession(TorSocks gate,Action<TorStatus> status){socks=gate;report=status;}
    static int AvailablePort(){
        var listener=new TcpListener(IPAddress.Loopback,0){ExclusiveAddressUse=true};
        try{listener.Start();return ((IPEndPoint)listener.LocalEndpoint).Port;}
        finally{listener.Stop();}
    }
    void StopChild(){
        lock(sync){
            socks.Route(0);
            if(job!=null){job.Dispose();job=null;}
        }
    }
    internal void Abort(){
        lock(sync){aborted=true;StopChild();}
    }
    internal static int Bootstrap(string line){
        if(line==null||line.Length>4096)return -1;
        var match=Progress.Match(line);
        int value;
        return match.Success&&int.TryParse(match.Groups[1].Value,out value)&&value<=100?value:-1;
    }
    static string Step(int percent){
        return percent>=90?"torCircuit":percent>=30?"torDirectory":percent>=10?"torHandshake":"torStarting";
    }
    internal async Task<string> Run(string mode,string lines,CancellationToken cancel,string lastBuiltIn=null){
        if(cancel.IsCancellationRequested)return "torOff";
        if(!NetworkAvailable())return "torOffline";
        using(var stop=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
            Engine helper=null;
            NetworkAvailabilityChangedEventHandler offline=(o,e)=>{if(!e.IsAvailable)try{stop.Cancel();}catch(ObjectDisposedException){}};
            NetworkChange.NetworkAvailabilityChanged+=offline;
            try{
                using(stop.Token.Register(Abort))
                using(var files=new TorBundle(stop.Token)){
                    var preferred=ViaVpn!=null&&string.IsNullOrEmpty(lastBuiltIn)?"obfs4":lastBuiltIn;
                    var routes=TorBridges.Routes(mode,lines,files.Defaults,preferred);
                    if(routes.Count==0)return "torNeedBridge";
                    if(ViaVpn!=null){
                        helper=new Engine();
                        entry=await helper.StartRefreshPath(stop.Token,ViaVpn,true).ConfigureAwait(false);
                    }
                    string error="torNoBridge";
                    for(int i=0;i<routes.Count;i++){
                        stop.Token.ThrowIfCancellationRequested();
                        if(!NetworkAvailable())return "torOffline";
                        error=await Attempt(files,routes[i],i+1,routes.Count,stop.Token).ConfigureAwait(false);
                        if(error=="torLost"||error=="torOffline"||error=="torSystemFailed")break;
                    }
                    return error;
                }
            }catch(OperationCanceledException){return cancel.IsCancellationRequested?"torOff":"torOffline";}
            catch(FormatException){return "torInvalidBridge";}
            catch(Exception){return stop.IsCancellationRequested?cancel.IsCancellationRequested?"torOff":"torOffline":"torStartFailed";}
            finally{
                NetworkChange.NetworkAvailabilityChanged-=offline;
                StopChild();
                if(helper!=null)helper.Stop();
                entry=null;
            }
        }
    }
    async Task<string> Attempt(TorBundle files,TorRoute route,int attempt,int total,CancellationToken token){
        int port=AvailablePort(),last=0;
        var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var exited=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        report(new TorStatus("torStarting",route,0,attempt,total));
        using(var p=new Process{StartInfo=files.StartInfo(),EnableRaisingEvents=true}){
            SafeFileHandle ownJob=null;
            p.Exited+=(o,e)=>exited.TrySetResult(true);
            p.OutputDataReceived+=(o,e)=>{
#if TEST
                if(Diagnostic!=null){
                    var message=Category(e.Data);
                    if(message!=null)Diagnostic(message);
                }
#endif
                int percent=Bootstrap(e.Data);
                if(percent<1)return;
                lock(sync){
                    if(aborted||job==null||job!=ownJob||percent<=last)return;
                    last=percent;
                    if(percent==100)ready.TrySetResult(true);
                    else report(new TorStatus(Step(percent),route,percent,attempt,total));
                }
            };
            bool started=false;
            try{
                lock(sync){
                    token.ThrowIfCancellationRequested();
                    if(aborted)throw new OperationCanceledException();
                    started=p.Start();
                    if(!started)throw new IOException();
                    ownJob=job=Engine.AttachChild(p);
                }
                p.BeginOutputReadLine();p.BeginErrorReadLine();
                var config=TorBundle.Config(route,port,socks.Numeric,entry);
                await p.StandardInput.WriteAsync(config).ConfigureAwait(false);
                p.StandardInput.Close();
                int seconds=total>1?route.Transport=="snowflake"?68:route.Transport=="obfs4"&&entry!=null?95:48:100;
                using(var bootstrap=CancellationTokenSource.CreateLinkedTokenSource(token)){
                    var done=await Task.WhenAny(ready.Task,exited.Task,Task.Delay(seconds*1000,bootstrap.Token)).ConfigureAwait(false);
                    if(done!=ready.Task&&done!=exited.Task&&Volatile.Read(ref last)>=30)
                        done=await Task.WhenAny(ready.Task,exited.Task,Task.Delay(45000,bootstrap.Token)).ConfigureAwait(false);
                    bootstrap.Cancel();
                    token.ThrowIfCancellationRequested();
                    if(done==exited.Task)return "torStartFailed";
                    if(done!=ready.Task)return route.Transport=="direct"?"torNoNetwork":"torNoBridge";
                }
                report(new TorStatus("torVerify",route,99,attempt,total));
                int checkTimeout=route.Transport=="obfs4"?35000:20000;
                if(!await TorSocks.Verify(port,token,checkTimeout).ConfigureAwait(false)){
                    token.ThrowIfCancellationRequested();
                    if(p.HasExited||!await TorSocks.Verify(port,token,checkTimeout).ConfigureAwait(false))return "torCheckFailed";
                }
                lock(sync){
                    token.ThrowIfCancellationRequested();
                    if(aborted||job==null||p.HasExited)return "torLost";
                    socks.Route(port);
                }
                if(Activate!=null){
                    report(new TorStatus("torApplying",route,99,attempt,total));
                    try{if(!await Activate(token).ConfigureAwait(false))return "torSystemFailed";}
                    catch(Exception){token.ThrowIfCancellationRequested();return "torSystemFailed";}
                }else if(!await TorSocks.Verify(socks.Port,token,checkTimeout).ConfigureAwait(false)){
                    token.ThrowIfCancellationRequested();
                    if(p.HasExited||!await TorSocks.Verify(socks.Port,token,checkTimeout).ConfigureAwait(false))return "torCheckFailed";
                }
                lock(sync){
                    token.ThrowIfCancellationRequested();
                    if(aborted||job==null||p.HasExited)return "torLost";
                    report(new TorStatus("torOnline",route,100,attempt,total));
                }
                while(!token.IsCancellationRequested){
                    var next=await Task.WhenAny(exited.Task,Task.Delay(60000,token)).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    if(next==exited.Task||p.HasExited)return "torLost";
                    if(!NetworkAvailable())return "torOffline";
                    if(!await (Activate==null?TorSocks.Verify(socks.Port,token):Activate(token)).ConfigureAwait(false)){
                        socks.Route(0);
                        report(new TorStatus("torRecheck",route,99,attempt,total));
                        if(!await TorSocks.Verify(port,token).ConfigureAwait(false)||p.HasExited)return "torLost";
                        lock(sync){
                            token.ThrowIfCancellationRequested();
                            if(aborted||job==null)return "torLost";
                            socks.Route(port);
                        }
                        if(Activate!=null&&!await Activate(token).ConfigureAwait(false))return "torSystemFailed";
                        token.ThrowIfCancellationRequested();
                        report(new TorStatus("torOnline",route,100,attempt,total));
                    }
                }
                return "torOff";
            }finally{
                StopChild();
                if(started)try{p.WaitForExit(2200);}catch(InvalidOperationException){}
            }
        }
    }
}
