using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Peers;


partial class Shell
{
    static async Task Frame(int ms=75)
    {
        await Task.Delay(ms);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }
    void Capture(string name,double zoom=1)
    {
        root.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*zoom),(int)Math.Ceiling(root.ActualHeight*zoom),96*zoom,96*zoom,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=File.Create("build/screens/"+name+".png"))encoder.Save(file);
    }
    static void Check(bool success,string what)
    {
        if(!success)throw new Exception(what);
        Console.WriteLine("OK "+what);
    }
    async Task RunTraffic(TcpListener server)
    {
        // One loopback-only HTTP CONNECT endpoint. The payload is echoed through the actual core.
        var echo=Task.Run(async()=>{
            for(int i=0;i<2;i++){
                using(var peer=await server.AcceptTcpClientAsync()){
                    var stream=peer.GetStream();
                    var data=new byte[32768];
                    int n=await stream.ReadAsync(data,0,data.Length);
                    if(n==0)continue;
                    if(!Encoding.ASCII.GetString(data,0,n).StartsWith("CONNECT"))throw new Exception("CONNECT");
                    byte[] hello=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n");
                    await stream.WriteAsync(hello,0,hello.Length);
                    var packet=new byte[16384];
                    while(true){
                        int received=0;
                        while(received<packet.Length){
                            int size=await stream.ReadAsync(packet,received,packet.Length-received);
                            if(size==0)return;
                            received+=size;
                        }
                        await stream.WriteAsync(packet,0,packet.Length);
                        if(Full)await stream.WriteAsync(packet,0,packet.Length);
                    }
                }
            }
        });
        var free=new TcpListener(IPAddress.Loopback,0);free.Start();s.Port=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();
        await Toggle();
        Check(Online&&engine.Live,"core connected in local mode");
        using(var client=new TcpClient("127.0.0.1",s.Port)){
            var stream=client.GetStream();
            var data=Encoding.ASCII.GetBytes("CONNECT 192.0.2.1:443 HTTP/1.1\r\nHost: 192.0.2.1:443\r\n\r\n");
            await stream.WriteAsync(data,0,data.Length);
            var buffer=new byte[16384];
            int read=await stream.ReadAsync(buffer,0,buffer.Length);
            Check(Encoding.ASCII.GetString(buffer,0,read).Contains("200"),"CONNECT via loopback");
            for(int i=0;i<(Full?312:8);i++){
                int packets=Full?1+(int)(6+4*Math.Sin(i*.21)+2*Math.Cos(i*.63)+i/35):i%4+1;
                for(int j=0;j<packets;j++){
                    await stream.WriteAsync(buffer,0,buffer.Length);
                    int left=buffer.Length*(Full?2:1);
                    while(left>0){read=await stream.ReadAsync(buffer,0,Math.Min(left,buffer.Length));if(read==0)throw new IOException();left-=read;}
                }
                await Frame(210);if(!Full)await ReadStats();
            }
        }
        await echo;
        Check(up>0&&down>0,"traffic meters");
    }
    void DpiCapture(string file,double dpi)
    {
        var node=root;
        Content=null;
        try{
            VisualTreeHelper.SetRootDpi(node,new DpiScale(dpi,dpi));
            node.Measure(new Size(Width,Height));node.Arrange(new Rect(0,0,Width,Height));node.UpdateLayout();
            Check(Math.Abs(VisualTreeHelper.GetDpi(node).DpiScaleX-dpi)<.01,"DPI "+dpi+" "+file);
            Capture(file,dpi);
        }finally{
            VisualTreeHelper.SetRootDpi(node,new DpiScale(1,1));Content=node;
        }
    }
    static bool Full {get{return Environment.GetEnvironmentVariable("HONEY_TEST_FULL")=="1";}}
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T)yield return (T)root;
        int n=VisualTreeHelper.GetChildrenCount(root);
        for(int i=0;i<n;i++)foreach(var match in Descendants<T>(VisualTreeHelper.GetChild(root,i)))yield return match;
    }
    void CheckChart()
    {
        var series=new[]{
            new TrafficPoint{Time=0},
            new TrafficPoint{Time=15,Received=600,Sent=30,Down=40,Up=2},
            new TrafficPoint{Time=36,Received=1600,Sent=150,Down=20,Up=5}};
        var area=TrafficChart.WindowSamples(series,30,true);
        Check(area.Length==3&&area[0].Time==6&&area[0].Down==0&&area[1].Down==360&&area[2].Down==1360&&area[2].Up==138,"cumulative interval with interpolated boundary");
        var rate=TrafficChart.WindowSamples(series,30,false);
        Check(rate.Last().Down==20&&series[0].Time==0,"rate view and unchanged samples");
        var node=new Node{Good=1};
        var expected=new[]{"Danger","Good","Yellow","Orange","Danger"};
        int index=0;
        foreach(var ms in new[]{0,79,80,150,300}){
            node.Last=ms;Check(PingTone(node)==expected[index++],"ping tone "+ms);
        }
        Check(PingTone(new Node())=="Hint","untested server stays neutral");
    }
    async Task DialogChecks()
    {
        Navigate(Servers,false);await Frame(240);
        sortButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Frame(245);Capture("sort-overlay");
        Check(dialogOpen&&nodeList.IsEnabled&&!workspace.IsHitTestVisible&&nodeList.Background==Brushes.Transparent,"modal keeps list enabled and blocks background input");
        Dismiss();Check(workspace.IsHitTestVisible&&!dialogOpen,"modal closes");
        Navigate(Home,false);await Frame(230);
        ModeDialog();await Frame(245);Capture("connection-modes");
        Check(Descendants<Button>(dialog).Count()>=5,"four connection mode explanations");
        Dismiss();GraphDialog();await Frame(240);Capture("graph-settings");Dismiss();
        Navigate(Routes,false);await Frame(240);
        await ShowProcessPicker();await Frame(130);
        var apps=Descendants<ItemList<AppEntry>>(dialog).Single();
        var rows=apps.Items.Cast<AppEntry>().ToArray();
        Check(rows.Any(x=>x.Name.Equals("UI.exe",StringComparison.OrdinalIgnoreCase)&&x.Icon!=null),"native running process icons");
        foreach(string exe in new[]{"Codex.exe","zen.exe"}){
            var matching=rows.Where(x=>x.Name.Equals(exe,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matching.Length>0)Check(matching.Any(x=>x.Icon!=null),"process icon "+exe);
        }
        var filterBox=Descendants<TextBox>(dialog).First();
        filterBox.Text="UI.exe";await Frame();Check(apps.Items.Count>0,"process search");
        var chosen=rows.First(x=>x.Name.Equals("UI.exe",StringComparison.OrdinalIgnoreCase));
        apps.Activate(chosen);Check(rulesEditor.Text.EndsWith("UI.exe"),"insert process rule");
        rulesEditor.Clear();
        Navigate(Zapret,false);await Frame(230);Capture("Zapret-Dark");
        Check(Descendants<TextBlock>(this.content).Any(x=>x.Text=="Zapret")&&
            !Descendants<TextBlock>(this.content).Any(x=>x.Text.Contains("Flowseal module")||x.Text.Contains("Модуль Flowseal")),"Zapret card title");
        Check(options!=null&&flow.Strategies.Length==24,"embedded strategy catalog in UI");
        Compatibility();await Frame(700);Capture("zapret-compatibility");Dismiss();
        FlowRules();await Frame(235);Capture("zapret-lists");Dismiss();
        EditGamePorts();await Frame(235);Capture("zapret-ports");Dismiss();
        Navigate(Settings,false);await Frame(235);Capture("Settings-Dark");
        Check(!Descendants<TextBlock>(root).Any(t=>t.Text==T("net")||t.Text==T("localPort")),"network section removed");
        Navigate(Warp,false);await Frame(235);Capture("Warp-Dark");
        int before=s.Nodes.Count;
        var random=new byte[64];using(var rng=System.Security.Cryptography.RandomNumberGenerator.Create())rng.GetBytes(random);
        var fixture="[Interface]\nPrivateKey = "+Convert.ToBase64String(random,0,32)+"\nAddress = 172.16.0.2/32\nJc = 3\nJmin = 45\nJmax = 104\n[Peer]\nPublicKey = "+Convert.ToBase64String(random,32,32)+"\nAllowedIPs = 0.0.0.0/0\nEndpoint = 162.159.192.1:4500";
        var exported=Store.Json(new{containers=new[]{new{container="amnezia-awg",awg=new{last_config=Store.Json(new{config=fixture})}}}});
        var key="vpn://"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(exported)).TrimEnd('=').Replace('+','-').Replace('/','_');
        Check(IsAmneziaInput(key),"Amnezia key detection");
        AddWarp(key,"",false);
        for(int i=0;i<100&&registering;i++)await Frame(60);
        Check(s.Nodes.Count==before+1&&s.Nodes.Last().IsWarp&&!s.Eligible(s.Nodes.Last()),"WARP import, manual only");
        Check(Store.Read<State>().Nodes.Last().WarpConfig==fixture,"WARP protected profile roundtrip");
        var warpNode=s.Nodes.Last();
        Check(s.Active==warpNode&&!s.Auto,"Amnezia selected");
        Navigate(Servers,false);await Frame(150);
        Check(nodeList.Items.Cast<Node>().Contains(warpNode),"Amnezia server list");
        Navigate(Warp,false);await Frame(150);
        foreach(int mode in new[]{0,1,2}){
            var config=Engine.Config(new State{Mode=mode},warpNode,38401,"preflight");
            Check(!Store.Json(config).Contains("PrivateKey"),"WARP secret isolation "+mode);
            Engine.Check(config);
        }
        await Frame(220);Capture("Warp-Profile");
        ShowTrayPanel();
        try{
            foreach(int id in new[]{0,2,1,3,4}){
                if(id!=0)TrayPage(id);
                await Frame(410);
                var content=(FrameworkElement)trayPanel.Content;
                Check(trayPanel.IsVisible&&content.ActualWidth==316&&content.ActualHeight>90,"tray page "+id);
                var bmp=new RenderTargetBitmap(316,(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
                bmp.Render(content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create("build/screens/Tray-"+id+".png"))png.Save(stream);
            }
        }finally{CloseTrayPanel();}
        Check(trayPanel==null,"tray closed");
        var deactivate=typeof(Window).GetMethod("OnDeactivated",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        for(int round=0;round<10;round++){
            ShowTrayPanel();
            var old=trayPanel;
            old.Closing+=(o,e)=>deactivate.Invoke(old,new object[]{EventArgs.Empty});
            deactivate.Invoke(old,new object[]{EventArgs.Empty});
            if(round%2==0)CloseTrayPanel();else old.Close();
            ShowTrayPanel();
            await Frame(20);
            Check(trayPanel!=null&&trayPanel.IsVisible,"tray reentrant close "+round);
            CloseTrayPanel();
        }
        WarpEdit(warpNode);await Frame(200);Capture("Warp-Edit");Dismiss();
        var legacyText=fixture.Replace("Jmin = 45","Jmin = 48").Replace("Jmax = 104","Jmax = 128");
        var legacyProfile=new Node{Config=new System.Collections.Generic.Dictionary<string,object>{{"tag","WARP · AWG 3.0 · 21.12 12:00"},{"type","awg"},{"server","162.159.192.1"}},WarpConfig=legacyText};
        var legacyState=new State();legacyState.Nodes.Add(legacyProfile);legacyState.Normalize();
        var upgraded=WarpOptions.Candidates(legacyProfile).First();
        Check(legacyProfile.WarpFallback&&legacyProfile.WarpVersion=="3.0"&&WarpOptions.Read(upgraded,"Jc","")=="19"&&
            WarpOptions.Read(upgraded,"PrivateKey","")==WarpOptions.Read(fixture,"PrivateKey","")&&
            WarpOptions.Read(upgraded,"ContentPaddingAddition","")=="10-100"&&WarpOptions.Upgrade(legacyText,"")==legacyText,
            "WARP migration keeps keys and leaves imports unchanged");
        warpNode.WarpFallback=true;
        Check(WarpOptions.Candidates(warpNode).Distinct().Count()==4,"WARP fallback deduplicates ports");
        foreach(var ver in new[]{"2.0","3.0","3.1"}){
            var edit=WarpOptions.Change(fixture+"\nPersistentKeepalive = 25","162.159.193.1:2408","1.1.1.1","1280",ver);
            using(var h=new Engine.WarpProcess()){
                var result=await h.Run(new{Action="import",Config=edit},lifetime.Token);
                Check(result.Error==""&&result.Host=="162.159.193.1","WARP edit "+ver);
            }
        }
        s.Nodes.Remove(warpNode);SaveNow();
        Check(MenuPages.Length==10&&nav.Count(x=>x!=null)==10&&nav[Customize]!=null&&nav[Smart]!=null&&nav[TorTab]!=null,"navigation contains ten destinations");
        s.AnimationMode=2;Design.Apply(s);Check(!Motion.Enabled,"animations off");
        s.AnimationMode=1;Design.Apply(s);Check(Motion.Enabled,"animation override on");
        var actionTest=new Button();
        Motion.RevealItem(actionTest,2);
        Check(actionTest.HasAnimatedProperties&&actionTest.RenderTransform is TransformGroup,"button entrance");
        await Frame(410);
        Check(Math.Abs(actionTest.Opacity-1)<.01&&actionTest.RenderTransform.Value.IsIdentity,"button at rest");
        Navigate(Home,true);await Frame(40);
        var transition=pages[Home].Body;
        Check(transition.HasAnimatedProperties&&transition.RenderTransform.HasAnimatedProperties,"page animation attached");
        await Frame(270);
        Check(Math.Abs(transition.Opacity-1)<.01,"page animation completes");
    }
    public async Task Screens()
    {
        await Frame(220);
        CheckChart();
        int shape;
        bool dwm=DwmGetWindowAttribute(hwnd.Handle,33,out shape,4)==0&&shape==2;
        Check(dwm||usingRegion,"rounded top-level window, DWM="+dwm+", fallback="+usingRegion);
        Console.WriteLine("Window "+ActualWidth+" x "+ActualHeight+" "+Process.GetCurrentProcess().WorkingSet64);
        foreach(var i in new[]{Home,Servers,Subscriptions,Routes,Zapret,Settings}){
            Navigate(i,false);await Frame();Capture("empty-"+i);
        }
        var local=new TcpListener(IPAddress.Loopback,0);local.Start();int port=((IPEndPoint)local.LocalEndpoint).Port;
        var groups=new[]{"Основная","Резервная"};
        foreach(var group in groups){
            var feed=new Feed{Name=group,Url="https://example.invalid/"+s.Feeds.Count};
            downloadFeed=(f,t)=>{
                if(group==groups[0])f.ReadTraffic(new[]{"total=107374182400; download=40802189312; expire=1924992000"});
                return Task.FromResult(group==groups[0]?
                "http://127.0.0.1:"+port+"#🇩🇪 Франкфурт · DE-03\nsocks5://127.0.0.1:31002#Стокгольм · SE-01\nsocks5://127.0.0.1:31003#Амстердам · NL-02":
                "socks5://127.0.0.1:31004#Хельсинки · FI-05\nsocks5://127.0.0.1:31005#Варшава · PL-08");};
            Check(await ImportOne("",feed,false),"fixture import");
        }
        Check(s.Feeds[0].Limit>0&&!s.Feeds[0].HasUpload&&s.Feeds[0].Remaining()==62L*1073741824,"quota without upload");
        Check(Code(s.Nodes[0])=="DE"&&Countries.Detect("SMART-Россия [HYS2]")=="RU"&&Countries.Detect("SMART-Англия")=="GB"&&Countries.Detect("🇫🇮 Любая метка")=="FI","country flags");
        Check(Countries.Detect("Unknown 0123")==""&&Countries.Detect("SMART-Германия [HYS2] I")=="DE","country fallback");
        Navigate(Subscriptions,false);
        var last=s.Feeds[1];
        var goodTime=last.Updated;
        var pending=new TaskCompletionSource<string>();
        downloadFeed=(f,t)=>pending.Task;
        var refresh=ImportOne("",last,false);
        await Frame();Capture("loading");
        Check(updating&&!refreshAll.IsEnabled,"busy state");
        pending.SetException(new IOException());
        Check(!await refresh&&last.Updated==goodTime&&s.Nodes.Count==5,"failure preserves last update");
        OpenServers(last.Name);await Frame();Check(nodeList.Items.Count==2,"filter by subscription");
        OpenServers(null);
        await Frame(220);root.UpdateLayout();
        var start=serverSearch.GetRectFromCharacterIndex(0).Left;
        Console.WriteLine("Search caret "+start);
        Check(start>=35&&start<=41,"search inset");
        ImportDialog();await Frame(240);root.UpdateLayout();
        foreach(var field in Descendants<TextBox>(dialog)){
            field.Text="Test";
            field.UpdateLayout();
            double x=field.GetRectFromCharacterIndex(0).Left;
            Console.WriteLine("Input caret "+x);
            Check(x>=12&&x<=17,"import inset");
        }
        var confidential=Descendants<PrivateInput>(dialog).Single();
        Check(!confidential.Revealed&&confidential.Opacity==0&&!confidential.IsUndoEnabled,"pasted credentials concealed");
        var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(confidential);
        Check(peer!=null&&peer.IsPassword()&&peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Value)==null,"no credentials in automation value");
        Capture("input-masked");
        confidential.Reveal(true);await Frame(50);
        Check(confidential.Opacity==1,"explicit reveal");
        Capture("input-alignment");confidential.Conceal();
        Dismiss();await Frame(220);
        Check(confidential.Text.Length==0&&!confidential.Revealed,"input cleared on close");
        await s.Nodes.Last().Probe(600);
        Check(s.Nodes.Last().Last==0,"unavailable loopback");
        serverSearch.Text="Швеция";Check(nodeList.Items.Count==1,"search by country");serverSearch.Clear();
        var original=s.Active;
        ChooseNode(s.Nodes[1]);Check(s.Active!=original&&!s.Auto,"manual selection");
        Star(s.Active);stars=true;RenderList();Check(nodeList.Items.Count==1,"favorite filter");
        stars=false;ChooseNode(original);SetAuto(true);Check(s.Auto,"automatic choice");SetAuto(false);
        Navigate(Home,false);
        var traffic=RunTraffic(local);try{if(Full)await Frame(61800);else await traffic;}catch{local.Stop();throw;}
        if(Environment.GetEnvironmentVariable("HONEY_GALLERY")=="1"){
            // Documentation fixtures only. Do not apply a route or change Windows settings.
            Store.Save(new TorOptions{Accepted=true},TorOptions.Storage);
            var previewData=new List<TrafficPoint>();
            for(int j=0;j<=60;j++){
                double load=1.6+.32*Math.Sin(j*.65)+.17*Math.Sin(j*2.7)+(j%14)*.05;
                previewData.Add(new TrafficPoint{Time=j,Down=load*1000000,Up=(.25+.12*Math.Cos(j*.52))*1000000});
            }
            s.Mode=2;s.Policy=1;s.Rules="browser.exe\r\nexample.org\r\n192.0.2.0/24";
            routeDraft=Snapshot();routeBase=Snapshot();
            foreach(int lang in new[]{1,2}){
                s.Palette=1;
                s.Lang=lang;Words.Language(lang);
                var ids=new[]{"DE-03","SE-01","NL-02","FI-05","PL-08"};
                var cities=lang==1?new[]{"Франкфурт","Стокгольм","Амстердам","Хельсинки","Варшава"}:new[]{"Frankfurt","Stockholm","Amsterdam","Helsinki","Warsaw"};
                for(int i=0;i<5;i++){s.Nodes[i].Alias=cities[i]+" · "+ids[i];s.Nodes[i].Last=32+17*i;}
                s.Feeds[0].Title=lang==1?"Основная":"Primary";s.Feeds[1].Title=lang==1?"Резервная":"Backup";
                foreach(int screen in new[]{Home,Servers,Subscriptions,Warp,Settings,Zapret,Routes,Customize,Smart,TorTab}){
                    s.Mode=screen==Smart?State.SmartMode:2;
                    if(screen==Smart){
                        smartLoaded=true;
                        var now=DateTime.UtcNow.AddMinutes(-14).Ticks;
                        smartRecord=new SmartRecord{Checked=now,Changed=now,Domains=82108,Addresses=34809,Networks=69};
                    }
                    s.AnimationMode=screen==Customize?1:2;
                    Theme(1);
                    Navigate(screen,false);await Frame(350);
                    if(screen==Home){
                        samples.Clear();samples.AddRange(previewData);
                        rx=samples.Last().Down;tx=samples.Last().Up;RenderMetrics(false);
                    }
                    Capture((lang==1?"ru-":"en-")+screen);
                }
            }
            await Toggle();Theme(1);return;
        }
        foreach(int theme in new[]{2,1}){
            Theme(theme);
            string prefix=theme==2?"Light":"Dark";
            ShowTrayPanel();
            try{
                await Frame(160);
                var menu=(Border)trayPanel.Content;
                var shade=(LinearGradientBrush)menu.Background;
                Check(shade.GradientStops.All(stop=>stop.Color.R<64)&&Online,"dark tray with live local core "+prefix);
            }finally{CloseTrayPanel();}
            var globe=Icons.Brand();
            Check(globe.PixelWidth==256&&globe.Decoder.Frames.Count==10&&Icon==globe,"Earth mark and ten icon sizes "+prefix);
            using(var trayIcon=Icons.TrayIcon())
                Check(trayIcon.Width>=16&&trayIcon.Height==trayIcon.Width,"tray icon "+prefix);
            foreach(int i in new[]{Home,Servers,Subscriptions}){
                Navigate(i,false);await Frame(245);
                Capture(prefix+"-"+i);
                if(i==Home){
                    Check((string)themeButton.ToolTip==T(theme==1?"light":"dark")&&themeButton.Width==40,
                        "compact switch shows destination theme "+prefix);
                    Check(powerTone=="PowerOn"&&powerInk.Color==Ink("PowerOn").Color&&powerRing.Opacity==1,"connected power ring "+prefix);
                    Check(Design.Brush("Accent").Color==Design.ColorOf(theme==1?"#3D3D3D":"#353535"),"theme accent "+prefix);
                    int latency=current.Last,misses=current.Bad;
                    current.Last=149;RenderOverview();Check(powerTone=="PowerOn","normal boundary "+prefix);
                    current.Last=150;RenderOverview();await Frame(70);
                    Check(powerTone=="PowerSlow"&&powerInk.Color==Ink("PowerSlow").Color,"slow power ring "+prefix);
                    if(theme==1)Capture("Dark-slow");
                    current.Last=480;RenderOverview();Check(powerTone=="PowerSlow","high latency still has a signal "+prefix);
                    current.Last=0;current.Bad=1;RenderOverview();await Frame(70);
                    Check(powerTone=="PowerLost"&&powerInk.Color==Ink("PowerLost").Color&&powerRing.Opacity==1,"TCP failure red "+prefix);
                    if(theme==1)Capture("Dark-lost");
                    current.Last=latency;current.Bad=misses;linkFailed=true;RenderOverview();
                    Check(powerTone=="PowerLost"&&powerInk.Color==Ink("PowerLost").Color,"HTTPS failure red "+prefix);
                    linkFailed=false;RenderOverview();
                    Check(powerTone=="PowerOn","restored green "+prefix);
                }
            }
        }
        Navigate(Home,false);s.Cumulative=true;RenderMetrics(false);await Frame(270);Capture("graph-volume");
        Check(rxValue.Text==Words.Size(TrafficChart.WindowSamples(samples,60,true).Last().Down),"cumulative volume matches counter delta");
        s.Cumulative=false;RenderMetrics(false);
        try{await traffic;}finally{local.Stop();}
        await Toggle();Check(!engine.Live&&!Online,"disconnect");
        await Frame(220);Capture("Dark-disconnected");
        Check(powerTone==null&&powerRing.Opacity==0,"disconnected ring hidden");
        ChangeMode(3);await Toggle();
        Check(Online&&powerTone==null&&powerRing.Opacity==0,"direct mode has no proxy indication");
        await Toggle();ChangeMode(0);
        QueueRetry(s.Active,60);
        Check(powerTone=="PowerLost","red while waiting for reconnect");
        await Toggle();Check(powerTone==null,"no alarm after retry cancellation");
        Check(s.History.Count==0,"no new session history");
        downloadFeed=(f,t)=>Task.FromResult("socks5://127.0.0.1:31004#Хельсинки · FI-05");
        await UpdateFeeds(new[]{last},false);
        Check(s.Feeds[1].Failure==""&&s.Nodes.Count==4,"retry replaces failed list");
        ToggleHidden(s.Feeds[1]);Navigate(Subscriptions,false);await Frame(240);Capture("hidden-subscription");
        OpenServers(null);Check(nodeList.Items.Count==3,"hidden subscription removed from server list");
        ToggleHidden(s.Feeds[1]);Check(nodeList.Items.Count==4,"shown subscription returns");
        await TestGroup(s.Feeds[1].Name);
        Check(s.Nodes.Any(n=>n.InGroup(s.Feeds[1].Name)&&n.Bad>0),"probe one subscription");
        HideToast();await DialogChecks();
        SetInterval(0);Check(Due(s.Feeds[0])==DateTime.MaxValue,"auto update disabled");
        SetInterval(12);Check(Due(s.Feeds[0])==s.Feeds[0].Updated.AddHours(12),"refresh interval");
        s.AnimationMode=2;Design.Apply(s);
        Width=800;Height=550;await Frame(240);
        foreach(int i in new[]{Home,Servers,Subscriptions,Routes,Zapret,Settings,Customize}){
            Navigate(i,false);await Frame(90);Capture("minimum-"+i);
        }
        Width=880;Height=570;
        foreach(int variant in new[]{2,1})foreach(int i in new[]{Home,Servers,Subscriptions}){
            if(variant!=s.Theme)Theme(variant);
            Navigate(i,false);await Frame(150);
            Capture("small-"+variant+"-"+i);
            foreach(var scale in new[]{1.25,1.50})DpiCapture("dpi-"+variant+"-"+i+"-"+scale,scale);
        }
    }
}
class UI
{
    [STAThread] public static void Main()
    {
        try{
            Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyTest-"+Guid.NewGuid().ToString());
            Directory.CreateDirectory("build/screens");
            var app=new Application();
            var state=new State{Lang=1,Theme=2,AnimationMode=2};
            Words.Language(state.Lang);Design.Start();Design.Apply(state);
            var f=new Shell(state,true){ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
            f.Loaded+=async(o,e)=>{
                try{await f.Screens();}
                catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
                finally{f.Close();}
            };
            app.Run(f);
            if(Store.Read<State>().Theme!=1)throw new Exception("theme");
            Console.WriteLine("Theme persistence OK");
            File.Delete(Path.Combine(Store.Dir,"state"));
            File.Delete(Path.Combine(Store.Dir,TorOptions.Storage));Directory.Delete(Store.Dir);
        }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
    }
}
