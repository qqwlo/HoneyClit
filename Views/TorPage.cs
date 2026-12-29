using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Shell
{
    static Color TorColor(string night,string day){
        return (Color)ColorConverter.ConvertFromString("#"+(Design.Dark?night:day));
    }
    static Brush Violet(){return new SolidColorBrush(TorColor("D2ADFF","6430A2"));}
    static Grid TorPanel(UIElement body,bool prominent=false){
        var card=Card(body,20,17);
        var pane=(Border)card.Children[0];
        var bg=new LinearGradientBrush{StartPoint=new Point(.02,.01),EndPoint=new Point(.9,1)};
        bg.GradientStops.Add(new GradientStop(TorColor(prominent?"F13A225B":"EC241B36","F7FFFFFF"),0));
        bg.GradientStops.Add(new GradientStop(TorColor(prominent?"F2221239":"EA181123",prominent?"E8ECDDFF":"E7F5EFFF"),.57));
        bg.GradientStops.Add(new GradientStop(TorColor("F40D0B14","F8FFFDFF"),1));
        bg.Freeze();
        pane.Background=bg;
        pane.BorderBrush=new LinearGradientBrush(TorColor("82BB8AFF","FFFFFFFF"),TorColor("31594786","885E4193"),72);
        return card;
    }
    static Button TorAccent(string label,Action click,string icon=null){
        var b=Btn(label,click,icon);
        b.Height=35;b.FontSize=13;b.Padding=Pad(13,0);b.Foreground=Brushes.White;
        b.Background=new LinearGradientBrush(TorColor("954CDF","8547CF"),TorColor("6731AE","562296"),70);
        b.BorderBrush=new SolidColorBrush(TorColor("80D9ADFF","61A062F5"));
        return b;
    }
    static FrameworkElement TorTitle(string icon,string titleText){
        var glyph=Icons.Make(icon,19);
        var frame=Surface(glyph,6,11,"Soft",null);
        frame.Background=new SolidColorBrush(TorColor("3CBA83F7","157132B9"));
        frame.SetValue(TextElement.ForegroundProperty,Violet());
        return After(frame,Heading(T(titleText)),10);
    }

    PageView TorPage(){
        var layout=Cols(-1.07,17,-1);
        var left=Rows(0,-1,0,0);
        var right=Rows(0,15,-1);
        At(layout,TorPanel(left,true));
        At(layout,right,2);
        var about=Btn(T("torInfo"),TorHelp,"info");
        about.FontSize=13;about.Height=36;about.Padding=Pad(14,0);
        var network=Txt("",13,"Text",true);
        var dot=new Ellipse{Width=7,Height=7,VerticalAlignment=VerticalAlignment.Center};
        var light=Surface(H(dot,Gap(network,7)),0,16,"Soft",null);
        light.Padding=Pad(11,6);light.VerticalAlignment=VerticalAlignment.Center;
        At(left,Between(TorTitle("tor","torNetwork"),light,6));

        var center=Rows(-1,0,0,0);
        At(left,Gap(center,0,6,0,14),0,1);
        var face=new TorButtonFace{Width=220,Height=220};
        var touch=new Grid{Width=220,Height=220,Background=Brushes.Transparent};
        At(touch,face);
        var button=torPower=ButtonBox(touch,ToggleTor,"Flat",T("connect"));
        button.Padding=new Thickness(0);button.Width=button.Height=220;
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        button.MouseEnter+=(o,e)=>face.Hover(true);
        button.MouseLeave+=(o,e)=>face.Hover(false);
        var scale=new Viewbox{Child=button,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};
        At(center,scale);
        var headline=Txt("",23,"Text",true);
        headline.HorizontalAlignment=HorizontalAlignment.Center;
        At(center,new Viewbox{Child=headline,StretchDirection=StretchDirection.DownOnly,MaxHeight=35},0,1);
        var detail=Txt("",13,"Muted",false,true);
        detail.TextAlignment=TextAlignment.Center;
        At(center,Gap(detail,5,6,5),0,2);
        var meter=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=new SolidColorBrush(TorColor("30C3A6FF","23704DBC"))};
        var bar=new Border{Background=new LinearGradientBrush(TorColor("9150E4","6935B0"),TorColor("E2B1FF","AA65E5"),0),
            HorizontalAlignment=HorizontalAlignment.Stretch,CornerRadius=new CornerRadius(2)};
        var fill=new ScaleTransform(0,1);bar.RenderTransform=fill;meter.Child=bar;
        At(center,Gap(meter,18,14,18),0,3);
        At(left,Line(0),0,2);
        var address=Txt("—",16,"Text",true);
        var copy=IconBtn("copy",T("torCopy"),()=>{
            if(torProxy==null)return;
            try{Clipboard.SetText("socks5h://127.0.0.1:"+torProxy.Port);Notify(T("copied"));}
            catch{Notify(T("torCopyError"),true);}
        },36,16,"Button");
        At(left,Gap(Between(V(Txt(T("torProxy"),12,"Muted",true),Gap(address,0,3)),copy),0,12),0,3);

        var bridgePanel=V();
        var mode=Choice("",T("torTransport"),ChooseTransport,148);
        mode.Height=34;
        bridgePanel.Children.Add(Between(TorTitle("routes","torBridges"),mode,5));
        var bridgeDetail=Txt("",13,"Muted",false,true);
        bridgePanel.Children.Add(Gap(bridgeDetail,0,12,0,13));
        var actions=Cols(-1,9,-1);
        var get=At(actions,TorAccent(T("torGet"),()=>EditTorBridges(true)));
        var edit=At(actions,Btn(T("torEditBridges"),()=>EditTorBridges(false),"edit"),2);
        edit.Height=35;edit.FontSize=13;
        edit.Padding=get.Padding=Pad(7,0);
        bridgePanel.Children.Add(actions);
        var link=Switch(torUseVpn,T("torUseVpn"),value=>{
            if(torSession!=null)return;
            torUseVpn=value;
            if(torStatus.Stage=="torNoEntry")torStatus=new TorStatus("torOff");
            RefreshPage();
        });
        var entry=Between(Txt(T("torUseVpn"),13,"Text",true,true),link,6);
        entry.ToolTip=T("torUseVpnHint");
        bridgePanel.Children.Add(Gap(entry,0,10));
        At(right,TorPanel(bridgePanel));
        var apps=Rows(0,-1);
        var scope=Choice("",T("torRoute"),ChooseTorScope,154);scope.Height=34;
        At(apps,Between(TorTitle("monitor","torRoute"),scope,5));
        var choose=Btn(T("torChoose"),PickTorProgram,"plus");
        choose.Height=33;choose.FontSize=13;choose.Padding=Pad(13,0);
        var programs=Between(TorTitle("app","torPrograms"),choose,7);
        var rows=V();rows.VerticalAlignment=VerticalAlignment.Top;
        var hint=Txt("",13,"Muted",false,true);
        var release=Btn(T("torRelease"),ResetTorRoute,"restore");
        release.Height=34;release.FontSize=13;
        var body=V(Gap(hint,0,10,3,10),programs,rows,release);
        body.VerticalAlignment=VerticalAlignment.Top;
        At(apps,Scroll(body),0,1);
        At(right,TorPanel(apps),0,2);
        string previousApps=null,previousMode=null;
        Action refresh=()=>{
            var status=torStatus;
            bool online=status.Stage=="torOnline",active=torSession!=null;
            bool idle=status.Stage=="torOff",failed=!online&&!idle&&!active;
            bool held=!active&&torSystem!=null;
            bool browser=torOptions.Scope==TorSystem.Browser;
            bool stopping=status.Stage=="torStopping";
            face.SetState(online?2:active?1:0);
            network.Text=online?T("connected"):failed?T("torError"):active?status.Percent+"%":T("off");
            network.Foreground=online?Ink("Good"):failed?Ink("Danger"):active?Violet():Ink("Muted");
            dot.Fill=network.Foreground;
            headline.Text=T(status.Stage);
            if(idle)detail.Text=T(torWindows.Count==0?"torOffHint":"torPaused");
            else if(stopping)detail.Text=T("torPrivacy");
            else if(held&&torSystem.Live)detail.Text=T("torHeldHint");
            else if(online&&torOptions.Scope==TorSystem.Proxy)detail.Text=T("torProxyOnline");
            else if(online||failed||status.Stage=="torRecheck")detail.Text=T(status.Stage+"Hint");
            else detail.Text=status.Transport==null?T("torPrivacy"):status.Total>1?
                T("torAttempt",TorModeName(status.Transport),status.Attempt,status.Total):TorModeName(status.Transport);
            double target=status.Percent/100d;
            if(Math.Abs(fill.ScaleX-target)>.0001)Motion.To(fill,ScaleTransform.ScaleXProperty,fill.ScaleX,target,280);
            meter.Visibility=active&&!online?Visibility.Visible:Visibility.Collapsed;
            button.IsEnabled=!stopping&&!torFetching;
            string action=T(online?"disconnect":active?"cancel":held&&!torSystem.Live?"torRelease":"connect");
            AutomationProperties.SetName(button,action);button.ToolTip=action;
            copy.IsEnabled=online&&torProxy!=null;
            address.Text=torProxy!=null?"127.0.0.1:"+torProxy.Port:T("torPrivacy");
            mode.IsEnabled=!active;
            entry.Visibility=torOptions.Scope!=TorSystem.Tunnel&&(torUseVpn||TorEntryServer()!=null)?
                Visibility.Visible:Visibility.Collapsed;
            link.IsChecked=torUseVpn;
            link.IsEnabled=!active&&!held;
            get.IsEnabled=!torFetching&&(!active&&!held||online);
            edit.IsEnabled=!active||online;
            mode.ToolTip=active?T("torBridgeBlocked"):null;
            if(previousMode!=torOptions.Transport){
                previousMode=torOptions.Transport;
                string name=TorModeName(previousMode);
                mode.Content=Between(Txt(name,13,null,true),Icons.Make("expand",15,"Hint"),7);
                AutomationProperties.SetName(mode,T("torTransport")+" "+name);
            }
            int count=torOptions.Bridges.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)
                .Count(line=>torOptions.Transport=="auto"||line.StartsWith(torOptions.Transport+" ",StringComparison.Ordinal));
            bridgeDetail.Text=active&&status.Transport!=null&&status.Count>0?
                T("torBridgeRunning",TorModeName(status.Transport),T(status.BuiltIn?"torBuiltIn":"torManual"),status.Count):
                torOptions.Transport=="direct"?T("torDirectHint"):count>0?T("torConfigured",count):
                torOptions.Transport=="webtunnel"?T("torNeedBridgeHint"):T("torAvailable");
            scope.IsEnabled=CanChangeTorScope();
            scope.ToolTip=scope.IsEnabled?null:T("torScopeLocked");
            choose.IsEnabled=!torOpening&&torOptions.Programs.Count<8;
            string key=torOptions.Scope+"|"+online+"|"+stopping+"|"+held+"|"+torPending+"|"+torOpening+"|"+
                string.Join("|",torOptions.Programs.Select(p=>p+":"+torWindows.ContainsKey(p)));
            if(key==previousApps)return;
            previousApps=key;
            string title=ScopeName(torOptions.Scope);
            scope.Content=Between(Txt(title,13,null,true),Icons.Make("expand",15,"Hint"),6);
            AutomationProperties.SetName(scope,T("torRoute")+" "+title);
            hint.Text=T(browser?"torAppsHint":torOptions.Scope==TorSystem.Proxy?"torScopeProxyHint":"torScopeTunHint");
            programs.Visibility=browser?Visibility.Visible:Visibility.Collapsed;
            release.Visibility=held?Visibility.Visible:Visibility.Collapsed;
            rows.Children.Clear();
            if(!browser){
                var note=Surface(V(Txt(T(torOptions.Scope==TorSystem.Proxy?"torProxyNote":"torTunNote"),13,"Text",true,true),
                    Gap(Detail(T("torRestoreHint")),0,5)),12,14,"Soft","Line");
                rows.Children.Add(Gap(note,0,0,0,9));
                return;
            }
            if(torOptions.Programs.Count==0){
                var empty=Surface(V(Txt(T("torAppsEmpty"),13,"Text",true,true),Gap(Txt(T("torSupport"),12,"Muted",false,true),0,5)),13,15,"Soft","Line");
                empty.Background=new SolidColorBrush(TorColor("225A3E82","10653FAB"));
                rows.Children.Add(Gap(empty,0,9));
            }
            foreach(var path in torOptions.Programs){
                bool open=torWindows.ContainsKey(path);
                bool waiting=torPending==path;
                FrameworkElement run=open?(FrameworkElement)Badge(T(torOpening&&torWindows[path].Starting?"torOpening":online?"torRunning":"torBlocked"),online?"Good":"Muted","Soft"):
                    waiting?Btn(T("cancel"),()=>{torPending=null;RefreshPage();}):
                    TorAccent(T("torRun"),()=>ConfirmTorProgram(path),"play");
                run.IsEnabled=open||waiting||!stopping&&!torOpening&&!torFetching&&torPending==null;
                if(waiting)run.ToolTip=T("torAwaiting");
                var remove=IconBtn("close",T("torRemove"),()=>RemoveTorProgram(path),29,14);
                remove.IsEnabled=!open&&!waiting;
                var label=Txt(TorPrograms.Name(path),13,"Text",true);
                label.TextTrimming=TextTrimming.CharacterEllipsis;
                rows.Children.Add(Gap(Between(label,H(run,Gap(remove,5)),6),0,7,0,3));
                if(waiting)rows.Children.Add(Detail(T("torAwaiting")));
            }
        };
        return new PageView(layout,about,refresh);
    }
}
