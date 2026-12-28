using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Shell
{
    Border homeFlag,powerRing;
    CountryBackdrop homeBackdrop;
    string powerTone;
    SolidColorBrush powerInk;
    TextBlock rxValue,txValue,pingValue,homeName,homeSummary;
    Button pingRefresh;
    Button themeButton,connectButton,powerButton,serverButton;
    ContentControl connectionChip;
    ToggleButton autoSwitch,lteSwitch;
    TextBlock graphStart;
    Button graphChoice;
    TrafficChart chart;
    TextBlock modeText,policyText,serviceText;
    Node DisplayNode {get{return s.Mode==3?null:Online?current:s.Active;}}
    string LocalAddress {get{return "127.0.0.1:"+s.Port;}}
    static string Latency(Node n)
    {
        if(n==null||n.Good+n.Bad==0)return "—";
        return n.Last>0?n.Last+" "+T("ms"):T("unreachable");
    }
    void PickServer(){Navigate(Servers);}
    void ModeDialog()
    {
        if(Busy)return;
        var panel=V();panel.VerticalAlignment=VerticalAlignment.Top;
        for(int i=0;i<=State.SmartMode;i++){
            int id=i;
            var caption=T("mode"+i)+"  ·  "+T("modeUse"+i);
            panel.Children.Add(Option(caption,new[]{"monitor","globe","routes","right","smart"}[i],
                ()=>{Dismiss();ChangeMode(id);},T("modeGuide"+i,LocalAddress),s.Mode==i,false,
                T("modeBadge"+i),new[]{"Blue","Muted","Warning","Danger","Good"}[i]));
            panel.Children.Add(Line(4));
        }
        panel.Children.Add(Gap(Detail(T("modeSafety")),10,6,10,4));
        OpenDialog(T("modeDialog"),Scroll(panel),641);
    }

    PageView OverviewPage()
    {
        themeButton=IconBtn(Design.Dark?"sun":"moon",T(Design.Dark?"light":"dark"),
            ()=>Theme(Design.Dark?2:1),40,20,"Button");
        themeButton.Tag="round";
        var body=Rows(-.72,20,-1);
        var hero=Cols(-1.63,1,-1);
        var heroFrame=new Border{Child=hero};
        At(body,Card(heroFrame,0,0));
        var activeHost=At(hero,new Grid());
        homeBackdrop=At(activeHost,new CountryBackdrop());
        var active=At(activeHost,Gap(Rows(0,-1,0),0,0,24));
        At(hero,new Border{Background=Ink("Divider")},1);
        var options=At(hero,Gap(Rows(0,-1,1,-1),24,0,0,12),2);
        At(options,Heading(T("auto")));
        connectionChip=new ContentControl{Focusable=false};
        At(active,Between(Heading(T("activeServer")),connectionChip));
        powerTone=null;
        powerInk=new SolidColorBrush(Ink("PowerIdle").Color);
        var power=new PowerFace(powerInk);
        powerRing=power.Ring;
        powerButton=ButtonBox(power,ToggleRequest,"Flat",T("connect"));
        powerButton.HorizontalContentAlignment=HorizontalAlignment.Stretch;powerButton.VerticalContentAlignment=VerticalAlignment.Stretch;
        powerButton.Tag="power";powerButton.Foreground=powerInk;
        powerButton.Width=powerButton.Height=66;powerButton.Padding=new Thickness(0);
        homeName=Txt("",24,"Text",true);
        homeSummary=Txt("",14,"Muted");
        homeFlag=new Border();
        var identity=At(active,After(powerButton,V(homeName,Gap(After(homeFlag,homeSummary,7),0,5)),15),0,1);
        identity.VerticalAlignment=VerticalAlignment.Center;
        identity.HorizontalAlignment=HorizontalAlignment.Left;
        activeHost.SizeChanged+=(o,e)=>{
            identity.MaxWidth=Math.Max(0,activeHost.ActualWidth*.72);
            homeBackdrop.Width=Math.Min(activeHost.ActualWidth*.52,activeHost.ActualHeight*1.65);
        };
        connectButton=Btn("",ToggleRequest,null,"Primary");connectButton.MinWidth=144;
        serverButton=Btn(T("pickServer")+"  ›",PickServer);serverButton.MinWidth=164;
        At(active,H(connectButton,Gap(serverButton,12)),0,2);
        connectButton.ToolTip="Ctrl + Enter";serverButton.ToolTip="Ctrl + K";
        autoSwitch=Switch(s.Auto,T("autoServer"),SetAuto);
        lteSwitch=Switch(s.ExcludeLte,T("noLTE"),SetLteFilter);
        lteSwitch.ToolTip=T("lteHelp");
        At(options,Between(Txt(T("autoServer"),13,"Text",true,true),autoSwitch,6),0,1);
        At(options,Line(),0,2);
        At(options,Between(Txt(T("noLTE"),13,"Text",true,true),lteSwitch,6),0,3);

        var lower=At(body,Cols(-1.64,20,-1),0,2);
        lower.ColumnDefinitions[2].MinWidth=283;
        var network=Rows(0,0,-1,0);
        graphChoice=Small("",GraphDialog);
        At(network,Between(Txt(T("network"),18,"Text",true),graphChoice,3));
        var values=At(network,Gap(Cols(-.95,-1,-1),0,9,0,12),0,1);
        pingValue=Metric(values,0,T("latency"),T("ms"));
        var pingPanel=(StackPanel)values.Children[0];values.Children.RemoveAt(0);
        pingRefresh=At(values,ButtonBox(pingPanel,ProbeCurrent,"Flat",T("test")));
        pingRefresh.Tag="routeRow";
        pingRefresh.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        pingRefresh.Margin=new Thickness(-10,-5,8,-5);
        pingRefresh.Padding=new Thickness(10,5,8,5);
        pingRefresh.Height=double.NaN;
        pingRefresh.ToolTip=new TextBlock{MaxWidth=290,TextWrapping=TextWrapping.Wrap};
        rxValue=Metric(values,1,"↓ "+T("download"),T("mbps"));
        txValue=Metric(values,2,"↑ "+T("upload"),T("mbps"));
        chart=new TrafficChart();
        At(network,Surface(chart,9,14,"Field","Line"),0,2);
        graphChoice.ToolTip=T(Design.Dark?"chartHelpDark":"chartHelp");
        graphStart=Txt("",12,"Hint");At(network,Gap(Between(graphStart,Txt(T("current"),12,"Hint")),0,8),0,3);
        At(lower,Card(network,24,15));

        var route=Rows(0,-1,1,-1);
        var edit=Small(T("changePolicy"),()=>Navigate(s.Mode==State.SmartMode?Smart:Routes));
        var routeTitle=Heading(T("routes"));
        At(route,Between(routeTitle,edit,4));
        modeText=InfoRow(route,1,"routes",T("setMode"),ModeDialog);
        At(route,Line(),0,2);
        policyText=InfoRow(route,3,"subscriptions",T("profile"),()=>Navigate(s.Mode==State.SmartMode?Smart:Routes));
        var side=At(lower,Rows(-1,15,62),2);
        var routing=new Border{Child=route};
        At(side,Card(routing,0,0));
        nextServiceQuery=DateTime.MinValue;
        serviceText=Txt("…",13,"Muted",true);
        var status=ButtonBox(Between(After(Icons.Make("zapret",20,"Muted"),Txt(T("zapret"),14,"Text",true)),serviceText),
            ()=>Navigate(Zapret),"Flat",T("zapret"));
        status.HorizontalContentAlignment=HorizontalAlignment.Stretch;status.Padding=new Thickness(0);
        At(side,Card(status,22,0),0,2);
        routing.SizeChanged+=(o,e)=>{
            bool narrow=routing.ActualWidth<335;
            routeTitle.FontSize=narrow?14:17;
            edit.Padding=Pad(narrow?6:12,0);edit.FontSize=narrow?11:12;
            routing.Padding=Pad(narrow?13:22,routing.ActualHeight<157?6:14);
        };
        body.SizeChanged+=(o,e)=>{
            bool tight=body.ActualHeight<485;
            bool narrow=body.ActualWidth<840;
            body.RowDefinitions[1].Height=lower.ColumnDefinitions[1].Width=Len(tight||narrow?12:20);
            side.RowDefinitions[1].Height=Len(tight?10:15);
            side.RowDefinitions[2].Height=Len(tight?48:62);
            heroFrame.Padding=Pad(narrow?15:24,tight?10:17);
            homeBackdrop.Margin=new Thickness(0,-heroFrame.Padding.Top,0,-heroFrame.Padding.Bottom);
            options.Margin=new Thickness(narrow?14:24,0,0,tight?0:12);
            active.Margin=new Thickness(0,0,narrow?14:24,0);
            powerButton.Width=powerButton.Height=tight?48:66;
            homeName.FontSize=tight||narrow?20:25;
            homeSummary.FontSize=narrow?12:14;
            connectButton.MinWidth=narrow?114:144;serverButton.MinWidth=narrow?130:164;
            connectButton.Height=serverButton.Height=tight?32:40;
            values.Margin=Pad(0,tight?4:9);
            foreach(var text in new[]{rxValue,txValue,pingValue})text.FontSize=narrow?19:25;
        };
        return new PageView(body,themeButton,RenderOverview);
    }
    void GraphDialog()
    {
        var times=new[]{30,60,300};
        var modes=Segments(new[]{T("rate"),T("accumulate")},s.Cumulative?1:0,i=>{s.Cumulative=i==1;Save();RenderMetrics(false);},true);
        var panel=V(modes,Gap(Detail(T(Design.Dark?"chartHelpDark":"chartHelp")),0,12,0,9));
        foreach(int duration in times){
            panel.Children.Add(Option(duration+" "+T("sec"),"clock",()=>{
                s.GraphPeriod=duration;Dismiss();Save();RenderMetrics(false);
            },null,s.GraphPeriod==duration));
        }
        OpenDialog(T("network"),panel);
    }
    static TextBlock InfoRow(Grid grid,int row,string icon,string label,Action action)
    {
        var value=Txt("",13,"Muted");value.TextAlignment=TextAlignment.Right;
        var l=Txt(label,13,"Text",true,true);value.TextWrapping=TextWrapping.Wrap;
        var inner=Cols(18,9,-1.17,6,-1);
        At(inner,MiniIcon(icon));At(inner,l,2);At(inner,value,4);
        var b=At(grid,ButtonBox(inner,action,"Flat",label),0,row);
        b.Tag="routeRow";b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Padding=new Thickness(10,4,10,4);b.Margin=new Thickness(-5,5,-5,5);
        b.Height=double.NaN;b.MinHeight=36;b.MaxHeight=62;
        b.VerticalAlignment=VerticalAlignment.Center;
        l.ToolTip=label;
        return value;
    }
    static TextBlock Metric(Grid grid,int col,string caption,string unit)
    {
        var val=Txt("—",23,"Text",true);
        var units=Gap(Txt(unit,11,"Muted"),5,6);val.Tag=units;
        var number=new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=H(val,units)};
        At(grid,V(number,Gap(Txt(caption,12,"Muted"),0,2)),col);
        return val;
    }
    int ActiveDelay {get{return quality.Count>0?quality.Median:current==null?0:current.Last;}}
    bool SignalMissing {get{return linkFailed||interrupted||quality.Count==0&&current!=null&&current.Last<=0&&current.Bad>0;}}
    bool HighLatency {get{return Online&&ActiveDelay>=150;}}
    void UpdatePowerIndicator()
    {
        string tone=null;
        if(s.Mode!=3){
            if(SignalMissing||RetryPending)tone="PowerLost";
            else if(Online&&current!=null&&ActiveDelay>0)tone=HighLatency?"PowerSlow":"PowerOn";
        }
        if(tone==powerTone)return;
        if(tone==null||powerTone==null)Motion.Fade(powerRing,powerRing.Opacity,tone==null?0:1,210);
        powerTone=tone;
        var color=Ink(tone??"PowerIdle").Color;
        Motion.Tint(powerInk,SolidColorBrush.ColorProperty,color);

    }

    void RenderOverview()
    {
        var n=DisplayNode;bool direct=s.Mode==3;
        bool empty=!direct&&n==null;
        UpdateChip(connectionChip);
        UpdatePowerIndicator();
        var action=T(Busy||RetryPending?"cancel":empty?s.Nodes.Count>0?"subscriptions":"add":Online?"disconnect":"connect");
        System.Windows.Automation.AutomationProperties.SetName(powerButton,action);
        powerButton.ToolTip=powerTone==null?action:T(powerTone)+" · "+action;
        homeName.Text=direct?T("directTitle"):empty?T("serverEmpty"):!Online&&s.Auto?T("autoTitle"):DisplayTitle(n);
        homeName.ToolTip=homeName.Text;
        var code=n==null||s.Auto&&!Online?null:Code(n);
        if((string)homeFlag.Tag!=code){homeFlag.Tag=code;homeFlag.Child=code==null?null:Countries.FlagImage(code,22);}
        homeBackdrop.SetCountry(Online&&!Busy&&!RetryPending&&!direct&&!SignalMissing?code:null,s.FlagStyle);
        if((string)connectButton.Tag!=action){connectButton.Tag=action;Relabel(connectButton,action,"power");}
        serverButton.IsEnabled=!Busy;
        powerButton.IsEnabled=connectButton.IsEnabled=!Busy||CanCancel;
        lteSwitch.IsChecked=s.ExcludeLte;lteSwitch.IsEnabled=!Busy&&!direct;
        autoSwitch.IsEnabled=!Busy&&!direct&&(n==null||!n.IsWarp);
        if(n!=null&&n.IsWarp)lteSwitch.IsEnabled=false;
        autoSwitch.IsChecked=s.Auto&&!direct;
        pingRefresh.IsEnabled=n!=null&&!Busy&&!Testing&&!checking;
        autoSwitch.ToolTip=T(n!=null&&n.IsWarp?"warpManual":direct?"directAuto":"autoHint");
        modeText.Text=T("mode"+s.Mode);modeText.ToolTip=T("modeHelp"+s.Mode,LocalAddress);
        policyText.Text=direct?T("directTitle"):s.Mode==State.SmartMode?T("smartProfile"):T("policy"+s.Policy);policyText.ToolTip=policyText.Text;
        if(IsLoaded)UpdateServiceLabel();
        RenderMetrics(false);
    }
    bool serviceQuery;
    DateTime nextServiceQuery;
    async void UpdateServiceLabel()
    {
        if(serviceQuery||closing||DateTime.UtcNow<nextServiceQuery)return;
        serviceQuery=true;
        try{
            var status=await System.Threading.Tasks.Task.Run(()=>FlowService.Status());
            if(closing)return;
            bool on=status==System.ServiceProcess.ServiceControllerStatus.Running;
            serviceText.Text=(on?"●  ":"")+T(status==null?"flowReady":on?"serviceOn":status==System.ServiceProcess.ServiceControllerStatus.Stopped?"serviceOff":"wait");
            serviceText.Foreground=Ink(on?"Good":"Muted");
            nextServiceQuery=DateTime.UtcNow.AddSeconds(2);
        }finally{serviceQuery=false;}
    }
    void UpdateChip(ContentControl holder)
    {
        bool direct=!Busy&&Online&&s.Mode==3, bad=SignalMissing,slow=!Busy&&!bad&&HighLatency;
        string key=direct?"mode3":Busy?phase:RetryPending?"retrySoon":unmeasured?"noMeasure":slow?"PowerSlow":linkFailed||interrupted?"connectionLost":bad?"tcpFailed":Online?"connected":"offline";
        string color=direct?"Muted":unmeasured||slow||Busy||RetryPending?"Warning":bad?"Danger":Online?"Good":"Muted";
        if((string)holder.Tag==key+color)return;
        holder.Tag=key+color;holder.Content=Chip(T(key),color);
    }
    static string Rate(double bps)
    {
        double rate=bps*8/1000000;
        return rate>0&&rate<.01?"<0,01".Replace(",",Words.Russian?",":"."):rate.ToString("0.##",Words.Culture);
    }
    void RenderMetrics(bool animate)
    {
        if(page!=Home||chart==null||Motion.Suspended||dialogOpen)return;
        var n=DisplayNode;
        UpdatePowerIndicator();
        homeSummary.Text=phase=="autoChecking"&&Busy?TestProgressText:
            (n==null?s.Mode==3?LocalAddress:T("welcomeHint"):Region(n))+(Online?" · "+T("session")+" "+Words.Time(clock.Elapsed):"");
        homeSummary.ToolTip=homeSummary.Text;
        var total=chart.Plot(samples,s.GraphPeriod,Online,animate&&(IsActive||isolated),s.Cumulative);
        if(s.Cumulative){
            rxValue.Text=Words.Size(total.Down);txValue.Text=Words.Size(total.Up);
        }else{
            rxValue.Text=Rate(rx);txValue.Text=Rate(tx);
        }
        ShowIf((TextBlock)rxValue.Tag,!s.Cumulative);
        ShowIf((TextBlock)txValue.Tag,!s.Cumulative);
        bool live=Online&&n==current&&n!=null&&!n.IsWarp;
        int ms=live?unmeasured?0:ActiveDelay:n==null?0:n.Last;
        bool silent=live?linkFailed:n!=null&&n.Last==0&&n.Bad>0;
        pingValue.Text=silent?T("unreachable"):ms>0?ms.ToString():"—";
        ShowIf((TextBlock)pingValue.Tag,!silent&&ms>0);
        pingValue.Foreground=Ink(unmeasured?"Muted":silent?"Danger":live?DelayTone(ms):PingTone(n));
        var hint=live?T("pathPing",quality.Count,quality.Variation,quality.Misses,Environment.NewLine):
            n!=null&&n.IsWarp?T(Online?"test":"warpCheck"):T("tcpHint");
        var tip=(TextBlock)pingRefresh.ToolTip;
        if(tip.Text!=hint)tip.Text=hint;
        pingRefresh.IsEnabled=n!=null&&!Busy&&!Testing&&!checking;
        string label=T(s.Cumulative?"volume":"rate")+" · "+s.GraphPeriod+" "+T("sec")+" ▾";
        if((string)graphChoice.Tag!=label){graphChoice.Tag=label;Relabel(graphChoice,label);}
        graphStart.Text="−"+s.GraphPeriod+" "+T("sec");
    }
}
