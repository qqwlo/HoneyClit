using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

partial class Shell
{
    readonly Stopwatch clock=new Stopwatch();
    readonly List<TrafficPoint> samples=new List<TrafficPoint>();
    readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly DispatcherTimer health=new DispatcherTimer();
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    CancellationTokenSource operation,probe;
    string phase="";
    State running;
    Node current;
    readonly NetworkGuard guard=new NetworkGuard();
    long down,up,stamp;
    double rx,tx;
    int failures,completed,count,scanOffset;
    bool checking;
    DateTime nextRecovery;
    readonly Dictionary<string,DateTime> rejected=new Dictionary<string,DateTime>();
    Task reading;
    bool Online {get{return running!=null;}}
    bool Busy {get{return operation!=null;}}
    bool Testing {get{return probe!=null;}}
    bool CanCancel {get{return Busy&&phase!="stopping"&&phase!="switching";}}
    string TestProgressText {get{return T("testing")+" "+completed+" / "+count;}}

    void BeginTimers()
    {
        pulse.Tick+=async(o,e)=>{if(Online)await ReadStats();};
        health.Tick+=async(o,e)=>await Health();
        retryTimer.Tick+=async(o,e)=>await ResumeConnection();
        feedTimer.Tick+=async(o,e)=>await RefreshDue();
        smartTimer.Tick+=(o,e)=>ScheduleSmart();
    }
    void UpdateCadence()
    {
        bool visible=IsVisible&&WindowState!=System.Windows.WindowState.Minimized&&page==Home&&!dialogOpen;
        if(!visible&&chart!=null)chart.Settle();
        var target=TimeSpan.FromSeconds(visible?1:10);
        bool resuming=visible&&pulse.Interval>target;
        if(pulse.Interval!=target)pulse.Interval=target;
        pulse.IsEnabled=!closing&&Online;
        if(resuming&&pulse.IsEnabled&&engine.Live&&clock.ElapsedMilliseconds-stamp>=1000)ReadStats();
    }
    Task ReadStats()
    {
        if(reading==null||reading.IsCompleted)reading=ReadCounters();
        return reading;
    }
    async Task ReadCounters()
    {
        var p=engine.Core;
        try{
            var totals=await engine.Totals();
            if(p!=engine.Core||!Online||closing)return;
            long now=clock.ElapsedMilliseconds;
            double dt=Math.Max(1,now-stamp)/1000d;
            rx=Math.Max(0,totals[0]-down)/dt;tx=Math.Max(0,totals[1]-up)/dt;
            stamp=now;down=totals[0];up=totals[1];
            if(dt>12)samples.Clear();
            samples.Add(new TrafficPoint{Time=now/1000d,Down=rx,Up=tx,Received=down,Sent=up});
            while(samples.Count>2&&samples[1].Time<now/1000d-301)samples.RemoveAt(0);
            if(!Motion.Suspended&&page==Home)RenderMetrics(true);
            
        }catch(System.Net.Http.HttpRequestException){}catch(TaskCanceledException){}
        catch(Exception){if(Online&&!closing)Notify(T("operationError"),true);}
    }

    static bool UsesQuic(Node n){return (string)n.Config["type"]=="hysteria2";}
    async Task ProbeProtocol(Node n,CancellationToken cancel,Engine pool=null,int index=0)
    {
        if(!UsesQuic(n)){await n.Probe(s.Timeout,cancel);return;}
        bool active=n==current&&Online;
        Engine temp=null;
        try{
            if(!active&&pool==null){
                temp=pool=new Engine();
                await pool.StartCandidates(new[]{n},s.Timeout,cancel);
            }
            int? delay=await MeasurePath(active?engine:pool,active?"via":"candidate"+index,cancel);
            cancel.ThrowIfCancellationRequested();
            n.RecordDelay(delay??0);
        }catch(OperationCanceledException){throw;}
        catch{n.RecordDelay(0);}
        finally{if(temp!=null)temp.Stop();}
    }

    async Task ProbeAll(CancellationToken token,string group=null)
    {
        if(Testing||s.Nodes.Count==0)return;
        probe=CancellationTokenSource.CreateLinkedTokenSource(token);
        var cancel=probe.Token;
        var list=s.Nodes.Where(n=>(group==null||n.InGroup(group))&&s.Eligible(n)).ToArray();count=list.Length;completed=0;
        if(Busy&&count>0){
            // Advance past unresponsive first entries on the next bounded scan.
            int offset=scanOffset%count;
            list=list.Skip(offset).Concat(list.Take(offset)).OrderBy(n=>n.Last>0?0:1).ToArray();
            scanOffset=(offset+Math.Max(1,s.Parallel))%count;
        }
        RefreshPage();
        Engine pool=null;
        try{
            var quic=list.Where(UsesQuic).ToArray();
            if(quic.Length>0){
                pool=new Engine();
                await pool.StartCandidates(quic,s.Timeout,cancel);
            }
            int next=0;
            Func<Task> worker=async()=>{
                while(next<list.Length){
                    cancel.ThrowIfCancellationRequested();
                    var n=list[next++];
                    if(Busy&&!UsesQuic(n))await n.Probe(Math.Min(s.Timeout,1600),cancel);
                    else await ProbeProtocol(n,cancel,pool,UsesQuic(n)?Array.IndexOf(quic,n):0);
                    completed++;
                    if(closing)return;
                    if(page==Servers)UpdateProbe(n);
                    if(page==Home&&!Motion.Suspended&&phase=="autoChecking"){
                        homeSummary.Text=TestProgressText;
                        homeSummary.ToolTip=homeSummary.Text;
                    }
                }
            };
            await Task.WhenAll(Enumerable.Range(0,Math.Min(count,s.Parallel)).Select(i=>worker()));
            if(!Busy&&!closing)Notify(T("testDone",completed,list.Count(n=>n.Last>0)));
        }catch(OperationCanceledException){throw;}
        catch{if(!closing)Notify(T("badStart"),true);}
        finally{
            if(pool!=null)pool.Stop();
            probe.Dispose();probe=null;
            if(!closing){Save();RefreshPage();}
        }
    }
    async void ProbeCurrent()
    {
        if(DisplayNode!=null)await ProbeSingle(DisplayNode);
    }
    async Task ProbeSingle(Node n)
    {
        if(n==null||Busy||Testing||closing||checking||updating)return;
        probe=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        completed=0;count=1;RefreshPage();
        try{
            if(n.IsWarp){
                if(n!=current||!Online){Notify(T("warpCheck"));return;}
                await engine.MeasureWarp(n,probe.Token);linkFailed=n.Last==0;
            }else if(n==current&&Online){
                var session=running;
                var delay=await MeasurePath(engine,"via",probe.Token);
                if(session!=running||closing)return;
                RecordPath(delay);
            }else await ProbeProtocol(n,probe.Token);
            if(!closing){completed=1;Save();}
        }catch(OperationCanceledException){}
        finally{probe.Dispose();probe=null;if(!closing)RefreshPage();}
    }
    async void TestRequest(){await TestGroup(null);}
    async Task TestGroup(string group)
    {
        if(Busy||updating||checking)return;
        if(Testing){probe.Cancel();return;}
        try{await ProbeAll(lifetime.Token,group);}catch(OperationCanceledException){}
    }
    async Task<Node[]> StartupCandidates(CancellationToken token)
    {
        var started=DateTime.UtcNow;
        using(var scan=CancellationTokenSource.CreateLinkedTokenSource(token)){
            scan.CancelAfter(6000);
            try{await ProbeAll(scan.Token);}
            catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
        }
        token.ThrowIfCancellationRequested();
        var now=DateTime.UtcNow;
        foreach(var key in rejected.Keys.Where(k=>rejected[k]<=now).ToArray())rejected.Remove(key);
        var keys=new EndpointKeys();
        return Ranked().Where(n=>n.TestedUtc>=started).GroupBy(n=>keys.Get(n.Config))
            .OrderBy(g=>rejected.ContainsKey(g.Key)).Select(g=>g.First()).ToArray();
    }
    void SetLteFilter(bool enabled)
    {
        if(Busy)return;
        s.ExcludeLte=enabled;s.EnsureVisible();Save();
        if(page!=Settings)RefreshPage();
    }
    void SetAuto(bool value){if(!Busy){s.Auto=value;Save();if(page!=Settings)RefreshPage();}}
    void ChangeMode(int id)
    {
        if(Busy||s.Mode==id)return;
        var desired=Snapshot();desired.Mode=id;
        Change(desired,s.Active,false);
    }
    void ChooseNode(Node node)
    {
        if(Busy||!s.Listed(node)||!s.Nodes.Contains(node))return;
        var desired=Snapshot();desired.Auto=false;
        if(desired.Mode==3)desired.Mode=s.LastProxyMode;
        Change(desired,node,false);
    }
    State Snapshot()
    {
        return new State{Mode=s.Mode,Policy=s.Policy,Rules=s.Rules,Port=s.Port,Mtu=s.Mtu,Timeout=s.Timeout,Auto=s.Auto,
            DirectYouTube=s.DirectYouTube,DirectDiscord=s.DirectDiscord};
    }
    void Commit(State desired,Node node)
    {
        bool smartChanged=(desired.Mode==State.SmartMode)!=(s.Mode==State.SmartMode);
        if(smartChanged&&desired.Mode==State.SmartMode)s.BeforeSmartMode=s.Mode;
        if(desired.Mode==3&&s.Mode!=3)s.LastProxyMode=s.Mode;
        s.Mode=desired.Mode;s.Policy=desired.Policy;s.Rules=desired.Rules;s.Auto=desired.Auto;
        if(node!=null&&s.Nodes.Contains(node))s.Selected=s.Nodes.IndexOf(node);
        if(smartChanged)ScheduleSmart();
    }
    async void Change(State desired,Node node,bool reselect)
    {
        await ChangeAsync(desired,node,reselect);
    }
    async Task ChangeAsync(State desired,Node node,bool reselect)
    {
        if(Busy||closing)return;
        try{
            if(desired.Mode!=3&&desired.Mode!=State.SmartMode&&desired.Policy!=0){
                var rules=RouteRule.Parse(desired.Rules);
                if(desired.Policy==1&&rules.Count==0){Notify(T("routeEmpty"),true);return;}
                if(desired.Mode!=2&&rules.Any(r=>r.IsProgram)){Notify(T("badMode"),true);return;}
            }
        }catch(FormatException){Notify(T("ruleError"),true);return;}
        if(!Online){
            CancelRetry();interrupted=false;Commit(desired,node);Save();RefreshPage();return;
        }
        await StartSession(desired,node,reselect);
    }
    async void ToggleRequest(){await Toggle();}
    async Task Toggle(bool startup=false)
    {
        if(closing)return;
        if(Busy){if(CanCancel)operation.Cancel();return;}
        if(!startup)retryCount=0;
        if(!Online){
            if(RetryPending){CancelRetry();interrupted=false;RefreshPage();return;}
            if(s.Mode!=3&&s.Active==null){
                if(s.Nodes.Count>0)Navigate(Subscriptions);else ImportDialog();
                return;
            }
            await StartSession(Snapshot(),s.Active,true,false,startup);return;
        }
        operation=new CancellationTokenSource();phase="stopping";RefreshPage();
        try{await ReadStats();StopSession();}
        finally{EndOperation();}
    }
    async Task StartSession(State desired,Node node,bool reselect,bool recovering=false,bool automatic=false)
    {
        if(Busy||closing)return;
        if(torSystem!=null&&(torOptions.Scope==TorSystem.Tunnel||desired.Mode==1||desired.Mode==State.SmartMode)){
            if(!automatic)Notify(T("torOwnsRoute"),true);
            return;
        }
        if(Testing||updating||serviceBusy||flowTesting||smartWriting){Notify(T("busy"),true);return;}
        if(desired.Mode!=3&&node==null&&!recovering){Notify(T("serverEmpty"),true);return;}
        CancelRetry();
        if(!automatic)retryCount=unstableSwitches=0;
        var deadline=Stopwatch.StartNew();
        operation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        operation.CancelAfter(75000);
        var token=operation.Token;
        var previous=running;var previousNode=current;
        bool rollback=false,failed=false,retry=false;
        bool damaged=(recovering||automatic&&reselect)&&Online&&(linkFailed||quality.Slow>=3)&&node!=null&&!node.IsWarp;
        bool fresh=false;
        bool leavingWarp=previousNode!=null&&previousNode.IsWarp&&node!=null&&!node.IsWarp&&desired.Mode!=3&&!desired.Auto;
        var requested=node;
        Node[] candidates=null;
        string errorKey=node!=null&&node.IsWarp?"warpFailed":"badStart";
        try{
            phase="connecting";RefreshPage();
            if(desired.Mode==3)node=null;
            else if(node!=null&&node.IsWarp&&!(reselect&&desired.Auto)){
                if(!s.Nodes.Contains(node))return;
                recovering=false;
            }else{
                if(!recovering){
                    if(reselect&&desired.Auto||automatic&&(!s.Nodes.Contains(node)||!s.Eligible(node))){
                        phase="autoChecking";
                        candidates=await StartupCandidates(token);
                        if(damaged&&candidates.Length>1){
                            var keys=new EndpointKeys();
                            string previousKey=keys.Get(requested.Config);
                            candidates=candidates.OrderBy(n=>keys.Get(n.Config)==previousKey).ToArray();
                        }
                        node=candidates.FirstOrDefault();
                        // Preflight auto-selected tunnels before restarting
                        // the adapter and the user's running Zapret service.
                        if(desired.Mode==2&&candidates.Length>1){
                            node=await VerifyCandidates(candidates.Take(CandidateLimit).ToArray(),token,false);
                            if(node!=null)candidates=candidates.OrderBy(n=>n!=node).ToArray();
                        }
                    }else if(!leavingWarp&&!UsesQuic(node)){
                        await node.Probe(s.Timeout,token);
                        if(node.Last==0)node=null;
                    }
                    if(node==null){
                        if(s.Recover&&(automatic||reselect))recovering=true;
                        else{
                            if(damaged){StopSession();interrupted=true;}
                            retry=automatic&&!Online&&s.Retry;
                            Notify(T(!s.Nodes.Any(s.Eligible)&&(automatic||desired.Auto)?"noEligible":desired.Auto?"noReach":"tcpFailed"),true);return;
                        }
                    }
                }
                if(recovering){
                    node=await Replacement(requested,token,retryCount>0);
                    token.ThrowIfCancellationRequested();
                    if(node==null&&damaged&&s.Recover){
                        // The broken default route can prevent both the feed
                        // request and independent controller from working.
                        StopSession();interrupted=true;fresh=true;
                        node=await Replacement(requested,token,true);
                        token.ThrowIfCancellationRequested();
                    }
                    if(node==null){
                        bool eligible=s.Nodes.Any(s.Eligible);
                        retry=!Online&&eligible;
                        Notify(T(eligible?"noAlternative":"noEligible"),true);return;
                    }
                    if(!s.Recover||!s.Eligible(node))return;
                }
                if((automatic||reselect&&desired.Auto)&&!s.Eligible(node)){Notify(T("noEligible"),true);return;}
            }
            token.ThrowIfCancellationRequested();
            if(desired.Mode==State.SmartMode)await PrepareSmart(desired,node,token);
            if(previous!=null&&Online){
                phase="loadProfile";RefreshPage();
                var cfg=Engine.Config(desired,node,38401,"preflight");
                await Task.Run(()=>Engine.Check(cfg));
                token.ThrowIfCancellationRequested();
                phase="switching";RefreshPage();await ReadStats();
                token.ThrowIfCancellationRequested();
                StopSession();rollback=!damaged;
                if(leavingWarp&&!UsesQuic(node)){
                    await node.Probe(s.Timeout,token);
                    if(node.Last==0){errorKey="tcpFailed";throw new InvalidOperationException();}
                }
            }
            phase="connecting";RefreshPage();
            bool retryPath=false;
            try{await LaunchSession(desired,node,token);}
            catch(System.IO.IOException e){
                if(e.Message!="pathUnavailable"||fresh||node==null||node.IsWarp||
                    ((candidates==null||candidates.Length<2)&&!(s.Recover&&(damaged||reselect))))throw;
                StopSession();
                retryPath=true;
            }
            if(retryPath){
                token.ThrowIfCancellationRequested();
                node=candidates==null?null:await VerifyCandidates(candidates.Skip(1).Take(CandidateLimit).ToArray(),token,false);
                if(node==null&&s.Recover&&(damaged||reselect)){
                    recovering=true;
                    node=await Replacement(requested,token,true);
                }
                token.ThrowIfCancellationRequested();
                if(node==null)throw new System.IO.IOException("pathUnavailable");
                phase="connecting";RefreshPage();
                await LaunchSession(desired,node,token);
            }
            if(recovering)Notify(T("recovered"));
            token.ThrowIfCancellationRequested();
            Commit(desired,node);rollback=false;
            nextRecovery=recovering||damaged?DateTime.UtcNow.AddMinutes(3):DateTime.MinValue;
        }catch(OperationCanceledException){
            if(!closing&&deadline.ElapsedMilliseconds>=74900){
                if(damaged)StopSession();
                failed=true;errorKey="connectionTimeout";
            }
            if(!Online||running==desired)StopSession();
        }catch(Exception error){
            if(error.Message=="smartUnavailable"||error.Message=="smartProxyConflict"||error.Message=="smartWriteError")errorKey=error.Message;
            if(error.Message=="pathUnavailable")errorKey="noConnectivity";
            if(error.Message=="tunAdmin"||error.Message=="tunConflict"||error.Message=="flowResume")errorKey=error.Message;
            if(node!=null&&node.IsWarp){
                switch(error.Message){
                    case "send":errorKey="warpSend";break;
                    case "noReply":errorKey="warpNoReply";break;
                    case "handshake":errorKey="warpHandshake";break;
                    case "path":errorKey="warpPath";break;
                    case "endpoint":errorKey="warpEndpointError";break;
                    case "https":errorKey="warpHttps";break;
                    case "invalid":errorKey="warpInvalid";break;
                }
            }
            if(!Online||running==desired||damaged)StopSession();
            failed=true;
            retry=(s.Recover&&recovering||automatic&&node!=null&&node.IsWarp&&s.Retry)&&
                (errorKey=="noConnectivity"||errorKey=="badStart"||node!=null&&node.IsWarp);
        }finally{
            // C# 5 has no await in finally. A healthy previous session can
            // still be restored below if a requested change failed.
            if(!rollback){
                if(failed&&!closing)Notify(T(errorKey),true);
                EndOperation();
                if(retry&&!Online&&!closing&&!token.IsCancellationRequested)QueueRetry(requested,retryCount==0?10:30);
            }
        }
        if(rollback){
            if(!closing){
                try{
                    await LaunchSession(previous,previousNode,lifetime.Token);
                    if(failed)Notify(T(errorKey)+" "+T("restored"),true);
                }catch{StopSession();if(!closing)Notify(T(errorKey)+" "+T("warpRestoreFailed"),true);}
            }
            EndOperation();
            if(retry&&!Online&&!closing&&!token.IsCancellationRequested)QueueRetry(requested,retryCount==0?10:30);
        }
    }
    async Task LaunchSession(State cfg,Node node,CancellationToken cancel)
    {
        if(isolated&&cfg.Mode!=0&&cfg.Mode!=3)throw new InvalidOperationException();
        cancel.ThrowIfCancellationRequested();
        if(!isolated)guard.Ensure(cfg.Mode);
        await engine.Start(cfg,node,()=>{if(!closing)Dispatcher.BeginInvoke(new Action(Lost));},cancel);
        cancel.ThrowIfCancellationRequested();
        quality.Reset();
        if(cfg.Mode==3||!node.IsWarp){
            var delay=await MeasurePath(engine,"via",cancel);
            if(node!=null&&UsesQuic(node))node.RecordDelay(delay??0);
            cancel.ThrowIfCancellationRequested();
            if(!(delay>0)&&!(isolated&&delay==null)){
                if(node!=null)rejected[node.Key]=DateTime.UtcNow.AddSeconds(90);
                throw new System.IO.IOException("pathUnavailable");
            }
            if(node!=null&&delay>0)quality.Record(delay.Value);
        }
        if(!engine.Live)throw new InvalidOperationException();
        if(cfg.Mode==1||cfg.Mode==State.SmartMode)engine.EnableSystemProxy(cfg.Port);
        if(node!=null)rejected.Remove(node.Key);
        running=cfg;current=node;failures=0;linkFailed=interrupted=unmeasured=false;
        samples.Add(new TrafficPoint{Time=0});
        clock.Restart();health.Interval=CheckInterval;health.Start();
    }
    void EndOperation()
    {
        if(operation!=null)operation.Dispose();
        operation=null;phase="";
        if(!closing&&torSystem==null)guard.ReleaseIfIdle(Online?running.Mode:-1);
        if(!closing){UpdateCadence();Save();RefreshPage();if(Online&&!engine.Live)Lost();}
    }
    void StopSession()
    {
        if(smartRelay!=null)smartRelay.Cancel();
        pulse.Stop();health.Stop();quality.Reset();
        running=null;current=null;linkFailed=unmeasured=false;clock.Reset();samples.Clear();down=up=stamp=0;rx=tx=0;
        try{engine.Stop();}catch(Exception e){Notify(T(e.Message=="flowResume"?"flowResume":"restoreError"),true);}
        if(!closing&&!Busy&&torSystem==null)guard.ReleaseIfIdle(-1);
    }
    void StopWork()
    {
        ShutdownTor();
        CancelRetry();lifetime.Cancel();health.Stop();pulse.Stop();feedTimer.Stop();smartTimer.Stop();
        StopSession();guard.Dispose();
    }
    async void Quit()
    {
        if(closing)return;
        if(Busy){if(CanCancel)operation.Cancel();else{Notify(T("busy"));return;}}
        if(Online)await ReadStats();
        closing=true;Close();
    }
}
