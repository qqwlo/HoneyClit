using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class Shell
{
    readonly DispatcherTimer retryTimer=new DispatcherTimer();
    Node retryNode;
    bool linkFailed,interrupted;
    bool RetryPending {get{return retryTimer.IsEnabled;}}
    // An isolated window never sends external probes. Tests can supply a
    // controlled implementation that also checks which outbound was selected.
#if TEST
    Func<Engine,string,CancellationToken,Task<bool?>> pathOverride=null;
#endif
    Task<bool?> CheckPath(Engine target,string tag,CancellationToken token)
    {
#if TEST
        if(pathOverride!=null)return pathOverride(target,tag,token);
#endif
        if(isolated)return Task.FromResult<bool?>(null);
        return target.TestPath(tag,token);
    }
    void CancelRetry()
    {
        retryTimer.Stop();retryNode=null;
    }
    void QueueRetry(Node failed,int seconds)
    {
        if(closing||Online||(!s.Retry&&!s.Recover)||s.Mode!=3&&!(failed!=null&&failed.IsWarp)&&!s.Nodes.Any(s.Eligible))return;
        retryTimer.Stop();retryNode=failed;
        retryTimer.Interval=TimeSpan.FromSeconds(seconds);retryTimer.Start();
        RefreshPage();
    }
    async Task ResumeConnection()
    {
        var node=retryNode;
        CancelRetry();
        if(closing||Online||(!s.Retry&&!s.Recover))return;
        if(Busy||Testing||updating||flowTesting){QueueRetry(node,5);return;}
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
                if(!feed.Hidden&&s.Feeds.Contains(feed))await ImportOne(null,feed,false,token,direct);
            }
        }finally{if(relay!=null)relay.Stop();}
    }

    async Task<Node> Replacement(Node failed,CancellationToken token)
    {
        await RefreshForRecovery(failed,token);
        token.ThrowIfCancellationRequested();
        phase="autoChecking";await ProbeAll(token);
        var now=DateTime.UtcNow;
        foreach(var key in rejected.Keys.Where(k=>rejected[k]<=now).ToArray())rejected.Remove(key);
        string previous=failed==null?null:failed.Key;
        // A broken TUN may swallow the application's TCP probes. Keep those
        // candidates behind responsive ones and require HTTPS through the
        // separate controller before changing the actual session.
        bool tun=Online&&running.Mode==2;
        var list=Ranked(tun).Where(n=>!rejected.ContainsKey(n.Key)&&n.Key!=previous).ToList();
        // When the program itself crashed, the old endpoint may still work.
        // Never reconnect to the failed endpoint while the old session is active.
        if(!Online&&previous!=null){
            var original=Ranked().FirstOrDefault(n=>!rejected.ContainsKey(n.Key)&&n.Key==previous);
            if(original!=null)list.Add(original);
        }
        if(list.Count==0)return null;
        return await VerifyCandidates(list.ToArray(),token,true);
    }
    async Task<Node> VerifyCandidates(Node[] candidates,CancellationToken token,bool recovery)
    {
        phase="verifyBackup";RefreshPage();
        var controller=new Engine();
        try{
            await controller.StartCandidates(candidates,s.Timeout,token);
            int batch=Math.Max(1,Math.Min(3,s.Parallel));
            for(int offset=0;offset<candidates.Length;offset+=batch){
                token.ThrowIfCancellationRequested();
                if(recovery&&!s.Recover)throw new OperationCanceledException();
                var steps=Enumerable.Range(offset,Math.Min(batch,candidates.Length-offset)).ToArray();
                var results=await Task.WhenAll(steps.Select(i=>CheckPath(controller,"candidate"+i,token)));
                token.ThrowIfCancellationRequested();
                for(int i=0;i<results.Length;i++){
                    var n=candidates[steps[i]];
                    if(results[i]==true&&s.Eligible(n))return n;
                    if(results[i]==false)rejected[n.Key]=DateTime.UtcNow.AddSeconds(90);
                }
                // Retry another batch on the next health cycle when the whole
                // network is down. Keep the current connection intact.
                if(results.All(v=>!v.HasValue)||offset+batch>=12)break;
            }
        }finally{controller.Stop();}
        return null;
    }
    void Lost()
    {
        if(closing||!Online||Busy||engine.Live)return;
        var node=current;
        StopSession();interrupted=node!=null;RefreshPage();Notify(T("coreLost"),true);
        QueueRetry(node,3);
    }
    async Task Health()
    {
        if(!Online||Busy||checking||Testing||closing||current==null)return;
        checking=true;
        var node=current;var run=running;
        try{
            if(node.IsWarp){
                bool connected=await engine.MeasureWarp(node,lifetime.Token);
                if(run!=running||Busy||closing)return;
                linkFailed=!connected;RefreshPage();
                if(connected)failures=0;
                else if(++failures>=2&&(s.Retry||s.Recover)){
                    failures=0;await StartSession(Snapshot(),node,false,false,true);
                }
                return;
            }
            if(!UsesQuic(node))await node.Probe(s.Timeout,lifetime.Token);
            if(run!=running||Busy||closing)return;
            bool? verified=null;
            if(UsesQuic(node)){
                await ProbeProtocol(node,lifetime.Token);verified=node.Last>0;
            }else if(s.Recover||run.Mode==2||linkFailed)verified=await CheckPath(engine,"via",lifetime.Token);
            if(run!=running||Busy||closing)return;
            bool ok=verified??(!s.Recover&&run.Mode!=2&&!linkFailed&&node.Last>0);
            linkFailed=!ok;
            RefreshPage();
            if(ok){failures=0;return;}
            failures++;
            if(s.Recover&&DateTime.UtcNow>=nextRecovery&&!updating){
                await Task.Delay(3500,lifetime.Token);
                if(run!=running||Busy||closing||!s.Recover||updating||Testing)return;
                bool? second=await CheckPath(engine,"via",lifetime.Token);

                if(run!=running||Busy||closing||!s.Recover||updating||Testing)return;
                if(second==true){failures=0;linkFailed=false;RefreshPage();return;}
                nextRecovery=DateTime.UtcNow.AddSeconds(60);
                await StartSession(Snapshot(),node,true,true,true);
            }
            else if(!s.Recover&&failures>=2&&s.Auto&&s.Retry){
                failures=0;await StartSession(Snapshot(),s.Active,true,false,true);
            }
        }catch(OperationCanceledException){}
        catch{if(!closing)Notify(T("noConnectivity"),true);}
        finally{checking=false;if(!closing&&page==Home&&pingRefresh!=null)pingRefresh.IsEnabled=DisplayNode!=null&&!Busy&&!Testing;}
    }
}
