using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class Shell
{
    readonly DispatcherTimer smartTimer=new DispatcherTimer();
    SmartRecord smartRecord;
    Task<SmartRecord> smartRead;
    Task<bool> smartUpdate;
    CancellationTokenSource smartRelay;
    bool smartLoaded,smartWriting,smartBusy;
    DateTime smartRetry;
    string smartError;
    void ShowSmartState(){if(!closing&&page==Smart)RefreshPage();}

    async Task ReadSmart(){
        if(smartLoaded)return;
        if(smartRead==null)smartRead=Task.Run(()=>SmartDatabase.Read());
        var record=await smartRead;
        if(closing||smartLoaded)return;
        smartRecord=record;smartLoaded=true;
        ShowSmartState();
    }
    DateTime SmartNext{
        get{
            if(smartRetry!=DateTime.MinValue)return smartRetry;
            return smartRecord==null||!smartRecord.Dated(DateTime.UtcNow)?DateTime.UtcNow:
                new DateTime(smartRecord.Checked,DateTimeKind.Utc).Add(SmartDatabase.Interval);
        }
    }
    void ArmSmartTimer(){
        smartTimer.Stop();
        if(closing||isolated||s.Mode!=State.SmartMode||smartBusy)return;
        var delay=SmartNext-DateTime.UtcNow;
        smartTimer.Interval=delay<TimeSpan.FromSeconds(1)?TimeSpan.FromSeconds(1):
            delay>SmartDatabase.Interval?SmartDatabase.Interval:delay;
        smartTimer.Start();
    }
    async void ScheduleSmart(){
        smartTimer.Stop();
        if(closing||isolated||s.Mode!=State.SmartMode)return;
        await ReadSmart();
        if(closing||s.Mode!=State.SmartMode)return;
        if(SmartNext<=DateTime.UtcNow)await UpdateSmart(false);
        else ArmSmartTimer();
    }
    async Task<bool> UpdateSmart(bool manual){
        await ReadSmart();
        if(closing)return false;
        if(smartUpdate==null||smartUpdate.IsCompleted)smartUpdate=RefreshSmartData();
        bool result=await smartUpdate;
        if(manual&&!closing)Notify(T(result?"smartUpdated":smartError??"smartUnavailable"),!result);
        return result;
    }
    static bool FeedFailure(string key){
        return key=="smartDomainsError"||key=="smartSitesError"||key=="smartAddressError"||key=="smartNetworkError";
    }
    async Task<SmartRecord> DownloadSmart(SmartRecord previous,Node fallback,CancellationToken token){
        string failedFeed=null;
        if(fallback==null){
            try{return await Task.Run(()=>SmartDatabase.Download(previous,token),token);}
            catch(IOException error){
                // A source can be unavailable on the physical link for days.
                // Only retry with the server of a still-active Smart session.
                if(!FeedFailure(error.Message)||closing||Busy||isolated||!Online||
                   running.Mode!=State.SmartMode||current==null||current.IsWarp||!engine.Live)throw;
                fallback=current;failedFeed=error.Message;
            }
        }
        using(var linked=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token)){
            smartRelay=linked;
            var relay=new Engine();
            try{
                System.Net.IWebProxy proxy;
                try{proxy=await relay.StartRefreshPath(linked.Token,fallback);}
                catch(OperationCanceledException){throw;}
                catch(Exception){throw new IOException(failedFeed??"smartUnavailable");}
                return await Task.Run(()=>SmartDatabase.Download(previous,linked.Token,proxy),linked.Token);
            }finally{smartRelay=null;relay.Stop();}
        }
    }
    async Task<bool> RefreshSmartData(Node fallback=null,CancellationToken request=default(CancellationToken)){
        smartTimer.Stop();
        smartBusy=true;smartError=null;ShowSmartState();
        var previous=smartRecord;
        try{
            var token=fallback==null?lifetime.Token:request;
            var entry=await DownloadSmart(previous,fallback,token);
            smartRecord=entry;smartRetry=DateTime.MinValue;
            return true;
        }catch(OperationCanceledException){if(!closing)smartError="smartUnavailable";}
        catch(Exception error){
            switch(error.Message){
                case "smartDomainsError":case "smartSitesError":case "smartAddressError":case "smartNetworkError":
                case "smartBuildError":case "smartTruncated":smartError=error.Message;break;
                default:smartError=fallback!=null?"smartUnavailable":"smartWriteError";break;
            }
        }finally{
            smartBusy=false;
            if(smartError!=null)smartRetry=DateTime.UtcNow.AddMinutes(15);
            ArmSmartTimer();ShowSmartState();
        }
        return false;
    }

    async Task PrepareSmart(State desired,Node server,CancellationToken cancel){
        if(!isolated&&ProxyBackup.HasPac())throw new IOException("smartProxyConflict");
        await ReadSmart();
        cancel.ThrowIfCancellationRequested();
        if(smartRecord==null){
            phase="smartGetting";RefreshPage();
            // A manual refresh and a connection can share one download. Cancel
            // this wait independently so the other caller keeps its result.
            var update=UpdateSmart(false);
            var stop=new TaskCompletionSource<bool>();
            using(cancel.Register(()=>stop.TrySetResult(false))){
                await Task.WhenAny(update,stop.Task);
                cancel.ThrowIfCancellationRequested();
            }
            bool ready=await update;
            if(!ready&&!isolated&&server!=null&&!server.IsWarp&&FeedFailure(smartError)){
                // Only an explicit connection attempt may open a temporary
                // outbound. A timer never starts a VPN for a disconnected user.
                smartUpdate=RefreshSmartData(server,cancel);
                ready=await smartUpdate;
                cancel.ThrowIfCancellationRequested();
            }
            if(!ready||smartRecord==null)throw new IOException("smartUnavailable");
        }else if(!isolated&&DateTime.UtcNow>=SmartNext)ScheduleSmart();
        cancel.ThrowIfCancellationRequested();
        phase="connecting";RefreshPage();
        // Preflight before switching away from a working connection.
        if(!await Task.Run(()=>SmartDatabase.Read()!=null,cancel)) {
            smartLoaded=false;smartRead=null;smartRecord=null;
            throw new IOException("smartUnavailable");
        }
        try{await Task.Run(()=>SmartRules.WriteBypass(desired.DirectYouTube,desired.DirectDiscord),cancel);}
        catch(IOException){throw new IOException("smartWriteError");}
        catch(UnauthorizedAccessException){throw new IOException("smartWriteError");}
    }
    async void SetSmartMode(bool enable){
        if(Busy||closing||smartWriting){ShowSmartState();return;}
        if(!enable&&s.Mode==State.SmartMode&&Online)await Toggle();
        if(closing||Busy)return;
        var next=Snapshot();
        next.Mode=enable?State.SmartMode:s.BeforeSmartMode;
        await ChangeAsync(next,s.Active,false);
        ShowSmartState();
    }
    async void SmartPower(){
        if(closing||smartWriting)return;
        if(s.Mode!=State.SmartMode){
            if(Busy)return;
            var next=Snapshot();next.Mode=State.SmartMode;
            bool switching=Online;
            await ChangeAsync(next,s.Active,false);
            if(switching||s.Mode!=State.SmartMode||closing)return;
        }
        await Toggle();
    }
    async void SetSmartBypass(bool youtube,bool discord){
        if(Busy||closing||smartWriting){ShowSmartState();return;}
        smartWriting=true;ShowSmartState();
        try{
            await Task.Run(()=>SmartRules.WriteBypass(youtube,discord),lifetime.Token);
            s.DirectYouTube=youtube;s.DirectDiscord=discord;
            if(running!=null){running.DirectYouTube=youtube;running.DirectDiscord=discord;}
            Save();
        }catch(OperationCanceledException){}
        catch(Exception){if(!closing)Notify(T("smartWriteError"),true);}
        finally{smartWriting=false;ShowSmartState();}
    }
}
