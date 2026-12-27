using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Shell
{
    static void AssertCheck(bool value,string label)
    {
        if(!value)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static int PortOf(TcpListener server){return ((IPEndPoint)server.LocalEndpoint).Port;}
    static async Task TestRefreshRelay()
    {
        var helper=new Engine();
        var dest=new TcpListener(IPAddress.Loopback,0);dest.Start();
        try{
            var relay=(WebProxy)await helper.StartRefreshPath(CancellationToken.None);
            foreach(bool allowed in new[]{false,true}){
                using(var client=new TcpClient("127.0.0.1",relay.Address.Port)){
                    var credentials=(NetworkCredential)relay.Credentials;
                    var auth=allowed?"Proxy-Authorization: Basic "+Convert.ToBase64String(Encoding.ASCII.GetBytes(credentials.UserName+":"+credentials.Password))+"\r\n":"";
                    string address="127.0.0.1:"+PortOf(dest);
                    byte[] req=Encoding.ASCII.GetBytes("CONNECT "+address+" HTTP/1.1\r\nHost: "+address+"\r\n"+auth+"\r\n");
                    var stream=client.GetStream();stream.ReadTimeout=3000;
                    stream.Write(req,0,req.Length);
                    var reply=new byte[512];
                    int n=stream.Read(reply,0,reply.Length);
                    AssertCheck(Encoding.ASCII.GetString(reply,0,n).Contains(allowed?" 200 ":" 407 "),"temporary TUN feed route authentication "+allowed);
                    if(allowed){
                        using(var peer=await dest.AcceptTcpClientAsync()){
                            peer.ReceiveTimeout=2500;stream.WriteByte(64);
                            AssertCheck(peer.GetStream().ReadByte()==64,"temporary route reaches loopback");
                        }
                    }
                }
            }
        }finally{helper.Stop();dest.Stop();}
    }

    public async Task RecoveryChecks()
    {
        await TestRefreshRelay();
        var endpoints=Enumerable.Range(0,24).Select(i=>new TcpListener(IPAddress.Loopback,0)).ToArray();
        foreach(var listener in endpoints)listener.Start();
        Func<int,string,string> node=(index,name)=>"http://127.0.0.1:"+PortOf(endpoints[index])+"#"+name;
        int downloads=0;
        try{
            s.Check=3600;s.Timeout=750;s.Port=PortOf(endpoints[5]);endpoints[5].Stop();
            s.Recover=true;s.ExcludeLte=true;s.Parallel=3;s.Hours=0;
            var feed=new Feed{Name="main",Url="https://example.invalid/synthetic"};
            var hidden=new Feed{Name="extra",Hidden=true,Url="https://example.invalid/hidden"};
            downloadFeed=(f,t)=>Task.FromResult(f.Hidden?node(3,"hidden"):node(0,"initial")+"\n"+node(4,"A-LtE"));
            AssertCheck(await ImportOne("",feed,false)&&await ImportOne("",hidden,false),"two isolated feeds");
            var lte=s.Nodes[1];var original=s.Active;
            lte.Alias="manual";
            AssertCheck(!s.Eligible(lte)&&s.Visible(lte)&&!s.Visible(s.Nodes[2]),"LTE original label and hidden source");
            OpenServers("main");
            AssertCheck(nodeList.Items.Count==1&&!nodeList.Items.Contains(lte),"LTE hidden in subscription list");
            SetLteFilter(false);
            AssertCheck(nodeList.Items.Count==2&&nodeList.Items.Contains(lte),"LTE restored without refresh");
            ChooseNode(lte);
            AssertCheck(s.Active==lte,"manual LTE allowed when visible");
            SetLteFilter(true);
            AssertCheck(s.Active==original&&!s.Listed(lte),"hidden LTE no longer selected");
            pathOverride=(a,b,c)=>Task.FromResult<bool?>(true);
            await Toggle(true);
            AssertCheck(Online&&current==original&&lte.Good==0&&s.Nodes[2].Good==0,"startup excludes LTE even with manual selection");
            int healthChecks=0,probes=0;
            var old=engine.Core;
            pathOverride=(core,tag,ct)=>{
                if(core==engine){
                    if(core.Core==old)healthChecks++;
                    return Task.FromResult<bool?>(core.Core!=old);
                }
                probes++;
                if(!core.Live||!engine.Live||engine.Core!=old)throw new Exception("old connection closed too early");
                return Task.FromResult<bool?>(tag=="candidate1");
            };
            downloadFeed=(f,t)=>{
                downloads++;
                if(f.Hidden||f.Name!="main")throw new Exception("wrong source");
                f.ReadTraffic(new[]{"total=500; upload=20; download=40"});
                f.Title="New title";
                return Task.FromResult(node(1,"backup-1")+"\n"+node(2,"backup-2")+"\n"+node(4,"LTE-only"));
            };
            await Health();
            AssertCheck(healthChecks==2&&downloads==1&&probes==2,"double failure, new subscription data and end-to-end backup checks");
            AssertCheck(Online&&engine.Live&&engine.Core!=old&&current==s.Active&&current!=lte&&current!=original&&s.Eligible(current),"automatic replacement committed");
            AssertCheck(!s.Nodes.Contains(original)&&s.Feeds[0].Remaining()==440&&s.Feeds[0].Title=="New title","new quota, title and endpoint set persisted");
            var savedSelection=current;
            var brokenWarp=new Node{Config=new Dictionary<string,object>{{"tag","WARP"},{"type","awg"},{"server","invalid"}},WarpConfig="invalid"};
            s.Nodes.Add(brokenWarp);
            var manual=Snapshot();manual.Auto=false;
            await StartSession(manual,brokenWarp,false);
            AssertCheck(Online&&engine.Live&&current==savedSelection&&s.Active==savedSelection,"failed WARP restores subscription");
            s.Nodes.Remove(brokenWarp);
            var live=engine.Core;var selected=current;var savedFeed=s.Feeds[0];
            pathOverride=(core,tag,ct)=>Task.FromResult<bool?>(false);
            downloadFeed=(f,t)=>Task.FromResult("<html>error</html>");
            rejected.Clear();
            await StartSession(Snapshot(),current,true,true,true);
            AssertCheck(Online&&engine.Core==live&&current==selected&&s.Feeds[0]==savedFeed&&savedFeed.Failure!="","failed update and rejected backup preserve session/cache");
            var lastFailure=savedFeed.Failure;int eventCount=s.FeedEvents.Count;
            downloadFeed=async(f,t)=>{await Task.Delay(15000,t);return "";};
            var operationTask=StartSession(Snapshot(),current,true,true,true);
            AssertCheck(Busy&&updating,"recovery can be canceled");
            await Toggle();await operationTask;
            AssertCheck(!Busy&&!updating&&engine.Core==live&&current==selected&&savedFeed.Failure==lastFailure&&eventCount==s.FeedEvents.Count,"cancel keeps prior state and history");
            s.Recover=false;pathOverride=(a,b,c)=>Task.FromResult<bool?>(true);
            await Health();AssertCheck(engine.Live&&!linkFailed&&engine.Core==live,"monitoring without automatic recovery");
            await Toggle();
            AssertCheck(!Online&&!engine.Live,"clean stop");
            var active=s.Feeds[0];ToggleHidden(active);
            AssertCheck(s.Active==null&&!s.Nodes.Any(s.Eligible)&&!s.Nodes.Any(s.Visible),"all feeds hidden");
            ToggleHidden(active);
            AssertCheck(s.Active!=null&&s.Nodes.Any(s.Eligible)&&!s.Feeds[0].Hidden,"show feed again");
            QueueRetry(s.Active,60);await Toggle();
            AssertCheck(!RetryPending&&!Online,"cancel pending reconnection");
            var unavailable=node(0,"offline-start");endpoints[0].Stop();
            s.Merge(Import.Parse(unavailable),"main");
            s.Recover=true;s.Auto=false;rejected.Clear();
            await s.Active.Probe(s.Timeout);
            AssertCheck(!Ranked().Any()&&Ranked(true).Single()==s.Active,"TUN fallback can verify unconfirmed TCP targets independently");
            int newFetch=0;
            downloadFeed=(f,t)=>{newFetch++;return Task.FromResult(node(2,"fresh-on-connect"));};
            pathOverride=(core,tag,ct)=>Task.FromResult<bool?>(true);
            await Toggle();
            AssertCheck(Online&&s.Active.Name=="fresh-on-connect"&&newFetch==1&&!RetryPending,"failed first connection refreshes feed with auto selection off");
            Navigate(Home,false);await Task.Delay(260);
            quality.Reset();quality.Record(200);RenderOverview();
            AssertCheck(Motion.Enabled&&powerInk.HasAnimatedProperties&&powerTone=="PowerSlow","latency color animation active");
            await Task.Delay(320);
            AssertCheck(powerInk.Color==Ink("PowerSlow").Color,"animated orange reached");
            s.Retry=s.Recover=false;engine.Stop();Lost();
            await Task.Delay(320);
            AssertCheck(interrupted&&!RetryPending&&powerTone=="PowerLost"&&powerInk.Color==Ink("PowerLost").Color,"unexpected proxy exit stays red without retry");
            await Toggle();await Task.Delay(320);
            AssertCheck(Online&&!interrupted&&powerTone=="PowerOn"&&powerInk.Color==Ink("PowerOn").Color,"reconnect fades to green");
            await Toggle();
            pathOverride=(a,b,c)=>Task.FromResult<bool?>(false);
            await Toggle(false);
            AssertCheck(!Online&&!engine.Live,"unverified session stays offline");
            s.Merge(Import.Parse(node(1,"first")+"\n"+node(2,"second")),"main");
            s.Auto=true;
            int attempts=0,backups=0;
            pathOverride=(core,tag,ct)=>{
                if(tag=="via")return Task.FromResult<bool?>(++attempts>1);
                backups++;return Task.FromResult<bool?>(true);
            };
            await Toggle();
            AssertCheck(Online&&attempts==2&&backups==1&&!rejected.ContainsKey(current.Key),"auto retries another endpoint after HTTPS failure");
            await Toggle();
            s.Merge(Import.Parse(node(2,"responsive")+"\nhy2://pass@127.0.0.1:443?sni=example.org#slow"),"main");
            pathOverride=async(core,tag,ct)=>{await Task.Delay(20000,ct);return true;};
            var elapsed=System.Diagnostics.Stopwatch.StartNew();
            var ready=await StartupCandidates(CancellationToken.None);
            AssertCheck(ready.Length==1&&!UsesQuic(ready[0])&&elapsed.ElapsedMilliseconds>=5700&&elapsed.ElapsedMilliseconds<9000&&!Testing,"slow probe canceled after six seconds, responsive candidate kept");
            var q=new LinkQuality();
            foreach(int ms in new[]{210,240,1900,220,225})q.Record(ms);
            AssertCheck(q.Median==225&&q.Slow==0&&q.Count==5,"median discards one latency spike");
            q.Record(0);
            AssertCheck(q.Count==5&&q.Misses==1&&q.Median==232,"failed checks counted separately");
            s.Merge(Import.Parse(String.Join("\n",Enumerable.Range(7,17).Select(i=>node(i,"server"+i)))),"main");
            int checkedBackups=0;
            delayOverride=(e,tag,t)=>{
                checkedBackups++;
                return Task.FromResult<int?>(tag=="candidate15"?80:0);
            };
            var many=s.Nodes.Where(s.Eligible).ToArray();
            var last=await VerifyCandidates(many,CancellationToken.None,false);
            AssertCheck(last==many[15]&&checkedBackups>=16,"autoselect reaches a working server beyond the first twelve");
            rejected.Clear();
            s.Recover=s.Retry=true;
            s.Merge(Import.Parse(node(7,"start")),"main");
            int reads=0;
            downloadFeed=(f,t)=>{reads++;return Task.FromResult(node(8,"better"));};
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(60);
            await Toggle();
            var originalProcess=engine.Core;
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(null);
            await Health();await Health();
            AssertCheck(unmeasured&&engine.Core==originalProcess&&reads==0,"missing controller reading does not trigger a disconnect");
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(e.Core==originalProcess?1200:110);
            await Health();await Health();
            AssertCheck(reads==0&&engine.Core==originalProcess,"two slow samples do not switch");
            await Health();
            AssertCheck(Online&&current.Name=="better"&&reads==1&&quality.Median==110,"three slow samples refresh feed and switch server");
            reads=0;
            downloadFeed=(f,t)=>{reads++;return Task.FromResult(Online?node(8,"better"):node(9,"cold"));};
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(Online?0:115);
            await Health();
            AssertCheck(Online&&current.Name=="cold"&&reads==2&&!RetryPending,"failed live refresh disconnects, fetches directly and verifies a fresh server");
            reads=0;
            downloadFeed=(f,t)=>{reads++;return Task.FromResult(node(9,"cold"));};
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(0);
            await Health();
            AssertCheck(!Online&&!engine.Live&&!Busy&&RetryPending&&reads==2,"no infinite connecting state on complete outage");
            await ResumeConnection();await ResumeConnection();
            AssertCheck(!Online&&!RetryPending&&!engine.Live&&!Busy&&retryCount==2&&reads==4,"retries terminate after two attempts");
            delayOverride=(e,tag,t)=>Task.FromResult<int?>(90);
            await Toggle();
            AssertCheck(Online&&retryCount==0,"manual connection resets retry budget");
            await Toggle();
        }finally{
            if(Online||engine.Live)StopSession();
            foreach(var listener in endpoints)listener.Stop();
        }
    }
}
class RecoveryTest
{
    [STAThread] static void Main()
    {
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyRecovery-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=2,Theme=1};
        Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        shell.Loaded+=async(o,e)=>{
            try{await shell.RecoveryChecks();}
            catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
            finally{shell.EmergencyCleanup();shell.Close();}
        };
        app.Run(shell);
        if(Directory.Exists(Store.Dir)){File.Delete(Path.Combine(Store.Dir,"state"));Directory.Delete(Store.Dir);}
    }
}
