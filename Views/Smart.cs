using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Shell
{
    Button SmartSource(string label,string url){
        var b=ButtonBox(H(Txt(label,12,"AccentInk",true),Gap(Icons.Make("external",13,"AccentInk"),5)),
            ()=>{try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch{Notify(T("smartLinkError"),true);}},"Flat",label);
        b.Height=28;b.Padding=Pad(5,0);b.ToolTip=url;
        return b;
    }
    static Grid SmartLine(string icon,string title,string hint,string color="Muted",string fill="Soft"){
        return After(Token(icon,color,fill,36),V(Txt(T(title),14,"Text",true),Gap(Detail(T(hint)),0,2)),11);
    }
    static TextBlock SmartStamp(StackPanel parent,string label){
        var value=Txt("—",13,"Text",true);
        value.TextAlignment=TextAlignment.Right;
        parent.Children.Add(Gap(Between(Txt(T(label),13,"Muted",false,true),value,6),0,6,0,6));
        return value;
    }
    static string SmartTime(long ticks){
        if(ticks<=0||ticks>DateTime.MaxValue.Ticks)return "—";
        return new DateTime(ticks,DateTimeKind.Utc).ToLocalTime().ToString(Words.Russian?"dd.MM.yyyy, HH:mm":"MMM d, yyyy HH:mm",Words.Culture);
    }
    PageView SmartPage(){
        var layout=Cols(-1.14,18,-1);
        var left=V();var right=V();
        left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Top;
        At(layout,Card(Scroll(Gap(left,0,0,5)),21,18));
        At(layout,Card(Scroll(Gap(right,0,0,5)),21,18),2);
        var enabled=Switch(s.Mode==State.SmartMode,T("smartEnable"),SetSmartMode);
        enabled.ToolTip=T("smartOffHint");
        left.Children.Add(Between(After(Token("smart","AccentInk","Tint",37),Heading(T("smartEnable")),10),enabled,4));
        left.Children.Add(Gap(Detail(T("smartScope")),0,10));
        var active=Txt("",14,"Text",true);
        var state=Txt("",12,"Muted",true);
        var power=Btn(T("connect"),SmartPower,"power","Primary");
        power.Padding=Pad(13,0);power.Height=36;power.FontSize=13;
        left.Children.Add(Gap(Between(V(active,Gap(state,0,3)),power,6),0,15));
        left.Children.Add(Line(15));
        left.Children.Add(SmartLine("lock","smartVia","smartViaHint","AccentInk","Tint"));
        left.Children.Add(Gap(SmartLine("globe","smartDirect","smartDirectHint"),0,12));
        left.Children.Add(Line(15));
        left.Children.Add(Heading(T("smartBypass")));
        left.Children.Add(Gap(Detail(T("smartBypassHint")),0,6,0,7));
        var youtube=Switch(s.DirectYouTube,"YouTube",v=>SetSmartBypass(v,s.DirectDiscord));
        var discord=Switch(s.DirectDiscord,"Discord",v=>SetSmartBypass(s.DirectYouTube,v));
        left.Children.Add(Gap(Between(After(Icons.Make("play",17,"Muted"),Txt("YouTube",14,"Text",true),10),youtube),0,4,0,4));
        left.Children.Add(Line(3));
        left.Children.Add(Gap(Between(After(Icons.Make("signal",17,"Muted"),Txt("Discord",14,"Text",true),10),discord),0,4));

        var badge=new ContentControl{Focusable=false};
        right.Children.Add(Between(Heading(T("smartDatabase")),badge,5));
        var summary=Cols(-1,1,-1,1,-1);
        var counts=new TextBlock[3];
        var keys=new[]{"smartDomains","smartAddresses","smartNetworks"};
        for(int i=0;i<3;i++){
            counts[i]=Txt("—",21,"Text",true);
            var stat=V(new Viewbox{Child=counts[i],StretchDirection=StretchDirection.DownOnly},
                    Gap(Txt(T(keys[i]),12,"Muted",false,true),0,4));
            stat.HorizontalAlignment=HorizontalAlignment.Center;
            At(summary,stat,2*i);
            if(i!=2)At(summary,new Border{Background=Ink("Divider"),Margin=Pad(0,4)},2*i+1);
        }
        var stats=Surface(summary,0,16,"Field","Line");
        stats.Padding=Pad(6,15);
        right.Children.Add(Gap(stats,0,16,0,12));
        var updated=SmartStamp(right,"lastUpdate");
        var checkedAt=SmartStamp(right,"smartLastCheck");
        var next=SmartStamp(right,"nextCheck");
        var warning=Txt("",13,"Warning",false,true);
        right.Children.Add(Gap(warning,0,8));
        right.Children.Add(Gap(Detail(T("smartEvery")),0,10));
        right.Children.Add(Line(16));
        right.Children.Add(Txt(T("smartSources"),14,"Text",true));
        var links=new WrapPanel();
        links.Children.Add(SmartSource("Antifilter","https://antifilter.download/"));
        links.Children.Add(SmartSource("Re:filter","https://github.com/1andrevich/Re-filter-lists"));
        links.Children.Add(SmartSource("itdoginfo","https://github.com/itdoginfo/allow-domains"));
        right.Children.Add(Gap(links,-5,6));
        var update=Btn(T("smartUpdate"),async()=>await UpdateSmart(true),"refresh","Primary");
        Action refresh=()=>{
            bool selected=s.Mode==State.SmartMode,connected=selected&&Online;
            bool available=smartRecord!=null;
            enabled.IsChecked=selected;enabled.IsEnabled=!Busy&&!smartWriting;
            if(!smartWriting){youtube.IsChecked=s.DirectYouTube;discord.IsChecked=s.DirectDiscord;}
            youtube.IsEnabled=discord.IsEnabled=!Busy&&!smartWriting;
            var node=connected?current:s.Active;
            active.Text=node==null?T("serverEmpty"):!connected&&s.Auto?T("autoTitle"):DisplayTitle(node);
            active.ToolTip=active.Text;
            state.Text=T(Busy?phase:!selected?"smartPaused":RetryPending?"retrySoon":!connected?"offline":
                SignalMissing?"connectionLost":unmeasured?"noMeasure":"connected");
            state.Foreground=Ink(!connected||Busy?"Muted":SignalMissing?"Danger":unmeasured?"Warning":"Good");
            Relabel(power,T(Busy||selected&&RetryPending?"cancel":connected?"disconnect":Online?"smartSwitch":"connect"),"power");
            power.IsEnabled=(!Busy||CanCancel&&selected)&&!smartWriting;
            update.IsEnabled=!smartBusy;
            Relabel(update,T(smartBusy?"updating":"smartUpdate"),"refresh");
            badge.Content=Chip(T(smartBusy?"smartGetting":!available?"smartNoData":smartError!=null?"smartCached":"smartAvailable"),
                smartBusy||!available?"Muted":smartError!=null?"Warning":"Good");
            var figures=available?new[]{smartRecord.Domains,smartRecord.Addresses,smartRecord.Networks}:null;
            for(int i=0;i<3;i++)counts[i].Text=available?figures[i].ToString("N0",Words.Culture):"—";
            updated.Text=available?SmartTime(smartRecord.Changed):"—";
            checkedAt.Text=available?SmartTime(smartRecord.Checked):"—";
            next.Text=!selected?T("smartPaused"):smartBusy?T("updating"):SmartTime(SmartNext.Ticks);
            warning.Text=smartError==null?"":T(smartError);
            ShowIf(warning,smartError!=null);
        };
        refresh();
        LoadSmartPage();
        return new PageView(layout,update,refresh);
    }
    async void LoadSmartPage(){await ReadSmart();}
}
