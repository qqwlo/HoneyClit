using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Threading.Tasks;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

// Two-process startup test. Only use a temporary profile created by this executable.
partial class Shell
{
    static void Require(bool v,string message){if(!v)throw new Exception(message);}
    static Button FindAction(DependencyObject scope,string name){
        var b=scope as Button;
        if(b!=null&&AutomationProperties.GetName(b)==name)return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(scope);i++){
            var found=FindAction(VisualTreeHelper.GetChild(scope,i),name);
            if(found!=null)return found;
        }
        return null;
    }
    async Task DeviceFlow(){
        var first=s.Feeds[0];
        int calls=0;
        const string scope="https://example.invalid";
        downloadFeed=(f,t)=>{
            calls++;
            if(f.DeviceOrigin!=scope)throw new FeedException("deviceRequired",scope);
            f.ReadTraffic(new[]{"upload=10;download=15;total=100"});
            return Task.FromResult("socks5://127.0.0.1:31001#Demo");
        };
        Require(!await ImportOne("",first,false)&&calls==1&&!dialogOpen,"no unattended device confirmation");
        var skip=ImportOne("",first,false,interactive:true);
        await Task.Delay(90);
        Require(dialogOpen&&calls==2,"device question");Dismiss();
        Require(!await skip&&calls==2&&string.IsNullOrEmpty(first.DeviceOrigin),"cancel never grants permission");
        var accept=ImportOne("",first,false,interactive:true);
        await Task.Delay(160);UpdateLayout();
        var action=FindAction(dialog,T("deviceAllow"));
        Require(action!=null&&calls==3,"consent button");
        action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(await accept&&calls==4&&s.Feeds[0].DeviceOrigin==scope,"single retry with consent");
        Require(await ImportOne("",s.Feeds[0],false)&&calls==5&&!dialogOpen,"automatic refresh after consent");
        var stored=Store.Read<State>();
        Require(stored.Feeds[0].DeviceOrigin==scope,"permission persisted");
        DeviceMenu(s.Feeds[0]);await Task.Delay(110);UpdateLayout();
        FindAction(dialog,T("deviceForget")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(string.IsNullOrEmpty(Store.Read<State>().Feeds[0].DeviceOrigin),"permission revoked");
        Console.WriteLine("Device consent, cancellation, retry, refresh and revocation OK");
    }
    async Task GroupRefreshTest(){
        var good=s.Feeds[0];
        var bad=new Feed{Name="unavailable",Url="https://example.invalid/unavailable"};
        var hidden=new Feed{Name="hidden",Url="https://example.invalid/hidden",Hidden=true};
        s.Feeds.Add(bad);s.Feeds.Add(hidden);
        SaveNow();
        var initial=File.ReadAllBytes(Path.Combine(Store.Dir,"state"));
        int calls=0;
        bool unmodified=false;
        downloadFeed=(f,t)=>{
            calls++;
            if(f.Name==bad.Name){
                unmodified=initial.SequenceEqual(File.ReadAllBytes(Path.Combine(Store.Dir,"state")));
                throw new FeedException("denied");
            }
            f.Title="Demo";f.ReadTraffic(new[]{"upload=10;download=15;total=100"});
            return Task.FromResult("socks5://127.0.0.1:31001#Demo");
        };
        await UpdateFeeds(new[]{good,bad,hidden},false);
        var stored=Store.Read<State>();
        Require(unmodified&&calls==2,"batch should save once and skip hidden feeds");
        Require(!updating&&inFlight==null&&stored.Feeds.Count==3&&stored.Nodes.Count==1&&
            stored.Feeds[1].Failure=="denied"&&stored.Feeds[0].Remaining()==75,"partial batch not persisted");
        s.Feeds.Remove(bad);s.Feeds.Remove(hidden);
        s.FeedEvents.RemoveAll(item=>item.Name==bad.Name);
        SaveNow();
        Console.WriteLine("Grouped refresh, partial failure and hidden subscription OK");
    }
    public async Task CheckFeed(bool second)
    {
        if(second){
            Require(!Design.Dark&&s.Theme==2&&s.Lang==2&&!Words.Russian,"theme after restart");
            Require(s.Nodes.Count==1&&s.Nodes[0].Star&&s.Feeds.Count==1&&s.Feeds[0].Remaining()==75,"saved profile");
            Require(s.AnimationMode==1&&s.ExcludeLte&&s.Recover&&s.Cumulative&&s.GraphPeriod==300,"saved connection and graph settings");
            Require(s.Feeds[0].Hidden&&s.Active==null&&s.Feeds[0].Title=="Demo","hidden feed after restart");
            Require(LoadFlow()&&options.Strategy==3&&options.Game==2,"saved Flowseal options");
            Console.WriteLine("Second process: theme, language, quota, favorite, visibility, strategy, recovery and graph settings OK");
        }else{
            bool blocked=false;
            try{await DownloadForImport(new Feed(),new FeedPayload());}
            catch(InvalidOperationException){blocked=true;}
            Require(blocked,"isolated import requires a local fixture");
            const string uri="https://example.invalid/private";
            Store.Save(new Feed{Url=uri},"pending-feed");
            downloadFeed=(f,t)=>{
                f.Title="Demo";f.ReadTraffic(new[]{"Total=100;download=15;UPLOAD=10"});
                return Task.FromResult("socks5://127.0.0.1:31001#🇷🇺 SMART-Россия [S+]");
            };
            await PendingFeed();
            Require(s.Feeds.Count==1&&s.Nodes.Count==1&&s.Feeds[0].Remaining()==75,"pending import");
            Require(!events.Any(item=>item.Contains(uri)),"secret exposure");
            await DeviceFlow();
            await GroupRefreshTest();
            var f0=s.Feeds[0];var stamp=f0.Updated;
            SetInterval(12);
            Require(FeedDelay(stamp)==TimeSpan.FromHours(12),"scheduled exact visible refresh");
            f0.Hidden=true;Require(FeedDelay(stamp)==null,"no timer with hidden feeds");f0.Hidden=false;
            SetInterval(0);Require(FeedDelay(stamp)==null,"updates disabled");SetInterval(12);
            Require(FeedDelay(stamp.AddDays(1))==TimeSpan.FromSeconds(1),"overdue after resume");
            string collision=T("subscriptions")+" 3";
            var other=new Feed{Name=collision};
            s.Feeds.Add(other);
            Require(NextFeedName()!=collision,"free name after deletion");
            s.Feeds.Remove(other);
            var savedFormat=f0.Profile;
            int requested=-1;
            downloadFeed=(f,t)=>{requested=f.Profile;return Task.FromResult("<html>error</html>");};
            Require(!await ImportOne("",f0,false,formatOverride:2)&&requested==2&&f0.Profile==savedFormat,"failed import keeps format");
            downloadFeed=(f,t)=>Task.FromResult("<html>error</html>");
            Require(!await ImportOne("",f0,false)&&s.Feeds[0]==f0&&f0.Updated==stamp&&f0.Remaining()==75&&s.Nodes.Count==1,"cache lost on parse failure");
            var feed=new Feed();
            feed.ReadTraffic(new[]{"download=150; total=100"});Require(feed.Remaining()==0,"over quota");
            feed.ReadTraffic(new[]{"total=300"});Require(!feed.HasUsage()&&feed.Limit==300,"unknown usage");
            feed.ReadTraffic(new[]{"total=0; upload=-1;download=33"});Require(feed.Limit==0&&feed.Used==33,"no limit");
            s.Nodes[0].Star=true;s.Lang=2;s.AnimationMode=1;s.ExcludeLte=true;s.Recover=true;
            s.Cumulative=true;s.GraphPeriod=300;ToggleHidden(f0);
            Require(LoadFlow(),"embedded options");options.Strategy=3;options.Game=2;SaveFlow();
            Words.Language(s.Lang);Theme(2);
            Console.WriteLine("Feed cache, quota edge cases and pending import OK");
        }
        foreach(var theme in new[]{1,2}){
            Theme(theme);
            foreach(var section in new[]{Home,Servers,Subscriptions,Routes,Zapret,Settings}){
                Navigate(section,true);
                await Task.Delay(45);
                UpdateLayout();
            }
        }
        Navigate(Subscriptions);
        ImportDialog();await Task.Delay(120);Dismiss();
        Navigate(Home);ModeDialog();await Task.Delay(120);Dismiss();
        Console.WriteLine("Navigation, animations and dialogs OK");
    }
}
class Subscription
{
    [STAThread] static void Main(string[] args)
    {
        try{
            Guid id;if(args.Length!=2||!Guid.TryParse(args[0],out id))throw new ArgumentException();
            Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTest-"+id.ToString("N"));
            bool second=args[1]=="reload";
            if(!second&&Directory.Exists(Store.Dir))throw new IOException();
            var app=new Application();
            var state=Store.Read<State>();state.Normalize();
            Words.Language(state.Lang);Design.Start();Design.Apply(state);
            var f=new Shell(state,true){ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
            f.Loaded+=async(o,e)=>{
                try{await f.CheckFeed(second);}
                catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
                finally{f.Close();}
            };
            app.Run(f);
            if(second){File.Delete(Path.Combine(Store.Dir,"state"));Directory.Delete(Store.Dir);}
        }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
    }
}
