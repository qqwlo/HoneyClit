using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

// Keep end-to-end delay separate from TCP-to-endpoint rankings. A timeout is
// a failed HTTP sample, not a measured percentage of lost network packets.
sealed class LinkQuality
{
    const int Window=5;
    internal const int SlowMs=900;
    readonly Queue<int> recent=new Queue<int>();
    internal int Median,Variation,Misses,Slow;
    internal int Count {get{return recent.Count;}}
    internal void Reset(){recent.Clear();Median=Variation=Misses=Slow=0;}
    internal void Record(int value){
        if(recent.Count==Window)recent.Dequeue();
        recent.Enqueue(value);
        Slow=value>=SlowMs?Slow+1:0;
        var good=recent.Where(x=>x>0).ToArray();
        Misses=Count-good.Length;
        int delta=0;
        for(int i=1;i<good.Length;i++)delta+=Math.Abs(good[i]-good[i-1]);
        Variation=delta/Math.Max(1,good.Length-1);
        Array.Sort(good);
        Median=good.Length==0?0:(good[(good.Length-1)/2]+good[good.Length/2])/2;
    }
}

partial class Shell
{
    readonly LinkQuality quality=new LinkQuality();
    readonly DispatcherTimer retryTimer=new DispatcherTimer();
    Node retryNode;
    int retryCount,unstableSwitches;
    const int MaxRetries=2;
    bool linkFailed,interrupted,unmeasured;
    bool RetryPending {get{return retryTimer.IsEnabled;}}
    // An isolated window never sends external probes. Tests can supply a
    // controlled implementation that also checks which outbound was selected.
#if TEST
    Func<Engine,string,CancellationToken,Task<bool?>> pathOverride=null;
    Func<Engine,string,CancellationToken,Task<int?>> delayOverride=null;
#endif
    async Task<int?> MeasurePath(Engine target,string tag,CancellationToken token)
    {
#if TEST
        if(delayOverride!=null)return await delayOverride(target,tag,token);
        if(pathOverride!=null){
            var value=await pathOverride(target,tag,token);
            return value.HasValue?(value.Value?1:0):(int?)null;
        }
#endif
        if(isolated)return null;
        return await target.MeasurePath(tag,token);
    }
    void CancelRetry()
    {
        retryTimer.Stop();retryNode=null;
    }
    void QueueRetry(Node failed,int seconds)
    {
        if(closing||Online||(!s.Retry&&!s.Recover)||s.Mode!=3&&!(failed!=null&&failed.IsWarp)&&!s.Nodes.Any(s.Eligible))return;
        if(retryCount>=MaxRetries){
            CancelRetry();interrupted=true;RefreshPage();Notify(T("retryLimit"),true);return;
        }
        retryTimer.Stop();retryNode=failed;
        retryTimer.Interval=TimeSpan.FromSeconds(seconds);retryTimer.Start();
        RefreshPage();
    }
    async Task ResumeConnection()
    {
        var node=retryNode;
        CancelRetry();
        if(closing||Online||(!s.Retry&&!s.Recover))return;
        if(Busy||Testing||updating||flowTesting||serviceBusy){QueueRetry(node,5);return;}
        retryCount++;
        await StartSession(Snapshot(),node??s.Active,true,s.Recover&&s.Mode!=3,true);
    }
    IEnumerable<Node> Ranked(bool includeUnconfirmed=false)
    {
        return s.Nodes.Where(n=>(includeUnconfirmed||n.Last>0)&&s.Eligible(n))
            .OrderBy(n=>n.Last>0?0:1)
            .ThenBy(n=>s.SelectionPolicy==2&&!n.Star?1:0)
            .ThenBy(n=>s.SelectionPolicy==1?n.Last+n.Jitter/3:n.Score);
    }
    async Task RefreshForRecovery(Node old,CancellationToken token)
    {
        var sources=s.Feeds.Where(f=>!f.Hidden).OrderByDescending(f=>old!=null&&old.InGroup(f.Name)).ToArray();
        if(sources.Length==0)return;
        Engine relay=null;
        IWebProxy direct=null;
        phase="updating";RefreshPage();
        try{
            if(!isolated&&Online&&running.Mode==2){
                relay=new Engine();
                try{direct=await relay.StartRefreshPath(token);}
                catch(OperationCanceledException){throw;}
                catch{token.ThrowIfCancellationRequested();}
            }
            foreach(var feed in sources){
                token.ThrowIfCancellationRequested();
                if(!s.Recover)throw new OperationCanceledException();
                if(feed.Hidden||!s.Feeds.Contains(feed))continue;
                using(var request=CancellationTokenSource.CreateLinkedTokenSource(token)){
                    request.CancelAfter(7500);
                    await ImportOne(null,feed,false,request.Token,direct);
                }
            }
        }finally{if(relay!=null)relay.Stop();}
    }

    const int CandidateLimit=18;
    async Task<Node> Replacement(Node failed,CancellationToken token,bool fresh=false)
    {
        phase="updating";RefreshPage();
        using(var feeds=CancellationTokenSource.CreateLinkedTokenSource(token)){
            feeds.CancelAfter(11000);
            try{await RefreshForRecovery(failed,feeds.Token);}
            catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
        }
        token.ThrowIfCancellationRequested();
        if(!s.Recover)throw new OperationCanceledException();
        phase="autoChecking";
        var responsive=await StartupCandidates(token);
        string previous=failed==null?null:failed.Key;
        // A broken TUN may swallow TCP probes. Keep unconfirmed candidates
        // behind responsive ones and verify each through its own outbound.
        var list=responsive.Concat(Ranked(true)).Where(n=>n.Key!=previous&&(fresh||!rejected.ContainsKey(n.Key)))
            .GroupBy(n=>n.Key).Select(g=>g.First()).Take(CandidateLimit).ToList();
        if(!Online&&previous!=null){
            var original=Ranked(true).FirstOrDefault(n=>n.Key==previous&&(fresh||!rejected.ContainsKey(n.Key)));
            if(original!=null&&list.Count<CandidateLimit)list.Add(original);
        }
        if(list.Count==0)return null;
        return await VerifyCandidates(list.ToArray(),token,true);
    }
    async Task<Node> VerifyCandidates(Node[] candidates,CancellationToken token,bool recovery)
    {
        if(candidates.Length==0)return null;
        phase="verifyBackup";RefreshPage();
        var controller=new Engine();
        using(var window=CancellationTokenSource.CreateLinkedTokenSource(token)){
            window.CancelAfter(14500);
            try{
                await controller.StartCandidates(candidates,s.Timeout,window.Token);
                int batch=Math.Max(1,Math.Min(4,s.Parallel));
                for(int offset=0;offset<candidates.Length;offset+=batch){
                    window.Token.ThrowIfCancellationRequested();
                if(recovery&&!s.Recover)throw new OperationCanceledException();
                    using(var batchStop=CancellationTokenSource.CreateLinkedTokenSource(window.Token)){
                        var pending=Enumerable.Range(offset,Math.Min(batch,candidates.Length-offset))
                            .Select(i=>new {Node=candidates[i],Probe=MeasurePath(controller,"candidate"+i,batchStop.Token)}).ToList();
                        while(pending.Count>0){
                            var first=await Task.WhenAny(pending.Select(x=>x.Probe));
                            var step=pending.First(x=>x.Probe==first);
                            pending.Remove(step);
                            var result=await first;
                            window.Token.ThrowIfCancellationRequested();
                            if(result>0&&s.Eligible(step.Node)){
                                if(recovery&&quality.Slow>=3&&result>=quality.Median*0.85)continue;
                                batchStop.Cancel();
                                try{await Task.WhenAll(pending.Select(x=>x.Probe));}
                                catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
                                return step.Node;
                            }
                            if(result==0)rejected[step.Node.Key]=DateTime.UtcNow.AddSeconds(90);
                        }
                    }
                }
            }catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
            finally{controller.Stop();}
        }
        return null;
    }
    void Lost()
    {
        if(closing||!Online||Busy||engine.Live)return;
        var node=current;
        StopSession();interrupted=node!=null;RefreshPage();Notify(T("coreLost"),true);
        QueueRetry(node,3);
    }
    TimeSpan CheckInterval {get{return TimeSpan.FromSeconds(s.Recover?Math.Min(30,s.Check):s.Check);}}
    void RecordPath(int? delay)
    {
        unmeasured=!delay.HasValue;
        if(unmeasured){
            // A controller error does not prove a network outage.
            failures=quality.Slow=0;
            if(!closing)RefreshPage();
            return;
        }
        quality.Record(delay.Value);
        linkFailed=!(delay>0);
        failures=linkFailed?failures+1:0;
        if(!linkFailed&&quality.Count>=3&&quality.Misses==0&&quality.Slow==0)retryCount=unstableSwitches=0;
        if(!closing)RefreshPage();
    }
    async Task Health()
    {
        if(!Online||Busy||checking||Testing||closing||current==null||serviceBusy||flowTesting)return;
        checking=true;
        var node=current;var run=running;
        try{
            if(node.IsWarp){
                bool connected=await engine.MeasureWarp(node,lifetime.Token);
                if(run!=running||Busy||closing)return;
                linkFailed=!connected;RefreshPage();
                if(connected){failures=0;retryCount=0;}
                else if(++failures>=2&&(s.Retry||s.Recover)){
                    failures=0;await StartSession(Snapshot(),node,false,false,true);
                }
                return;
            }
            var value=await MeasurePath(engine,"via",lifetime.Token);
            if(run!=running||Busy||closing)return;
            RecordPath(value);
            if(unmeasured)return;
            if(!linkFailed&&quality.Slow<3)return;
            if(updating||Testing)return;
            if(linkFailed&&failures==1&&(s.Recover||s.Auto&&s.Retry)){
                await Task.Delay(2500,lifetime.Token);
                if(run!=running||Busy||closing||updating||Testing)return;
                var second=await MeasurePath(engine,"via",lifetime.Token);
                if(run!=running||Busy||closing||updating||Testing)return;
                RecordPath(second);
                if(unmeasured||!linkFailed)return;
            }
            bool failed=linkFailed&&failures>=2;
            bool slow=quality.Slow>=3&&DateTime.UtcNow>=nextRecovery;
            if(!(s.Recover&&(failed||slow)||failed&&s.Auto&&s.Retry))return;
            // A server that passes the initial handshake and fails the next
            // checks should not keep the client switching forever.
            if(nextRecovery<=DateTime.UtcNow)unstableSwitches=0;
            if(unstableSwitches++>MaxRetries){
                StopSession();interrupted=true;RefreshPage();Notify(T("retryLimit"),true);return;
            }
            await StartSession(Snapshot(),node,true,s.Recover,true);
        }catch(OperationCanceledException){}
        catch{if(!closing)Notify(T("noConnectivity"),true);}
        finally{
            checking=false;
            if(Online&&!closing)health.Interval=quality.Slow>0&&quality.Slow<3?
                TimeSpan.FromSeconds(6):CheckInterval;
            if(!closing&&page==Home&&pingRefresh!=null)pingRefresh.IsEnabled=DisplayNode!=null&&!Busy&&!Testing;
        }
    }
}
