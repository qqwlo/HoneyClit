using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

partial class Shell
{
    Window trayPanel;
    static readonly Brush trayInk=Design.TrayBrush("Text"),trayMuted=Design.TrayBrush("Muted"),
        trayGreen=Design.TrayBrush("Good"),trayOrange=Design.TrayBrush("Orange"),trayRed=Design.TrayBrush("Danger"),
        trayLine=Design.TrayBrush("Line"),trayHover=Design.TrayBrush("UpTint");
    void CloseTrayPanel(){
        var host=trayPanel;
        if(host==null)return;
        // Close can synchronously raise Deactivated before Closed.
        trayPanel=null;
        host.Close();
    }
    void ShowTrayPanel(){
        if(closing||Dispatcher.HasShutdownStarted)return;
        if(trayPanel!=null){CloseTrayPanel();return;}
        var point=Forms.Cursor.Position;
        var area=Forms.Screen.FromPoint(point).WorkingArea;
        var host=trayPanel=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowActivated=!isolated,ShowInTaskbar=false,Topmost=true,AllowsTransparency=true,Background=Brushes.Transparent,
            SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.Manual,
            FontFamily=Design.Face,UseLayoutRounding=true,Title=App.Product};
        host.Closing+=(o,e)=>{if(trayPanel==host)trayPanel=null;};
        host.Deactivated+=(o,e)=>{
            if(trayPanel!=host||Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(()=>{
                if(trayPanel==host&&!host.IsActive)CloseTrayPanel();
            }));
        };
        host.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;if(trayPanel==host)CloseTrayPanel();}
            else if((e.Key==Key.Down||e.Key==Key.Up)&&!(Keyboard.FocusedElement is ListBoxItem)){
                e.Handled=true;
                var focused=Keyboard.FocusedElement as UIElement;
                if(focused!=null)focused.MoveFocus(new TraversalRequest(e.Key==Key.Down?FocusNavigationDirection.Next:FocusNavigationDirection.Previous));
            }
        };
        var source=HwndSource.FromHwnd(new WindowInteropHelper(host).EnsureHandle());
        Action position=()=>{
            if(trayPanel!=host||source==null||source.IsDisposed||source.CompositionTarget==null)return;
            if(isolated){host.Left=-8000;host.Top=80;return;}
            var transform=source.CompositionTarget.TransformFromDevice;
            var anchor=transform.Transform(new Point(point.X,point.Y));
            var top=transform.Transform(new Point(area.Left,area.Top));
            var bottom=transform.Transform(new Point(area.Right,area.Bottom));
            host.MaxHeight=bottom.Y-top.Y-12;
            host.Left=Math.Max(top.X+6,Math.Min(anchor.X-20,bottom.X-host.ActualWidth-6));
            host.Top=Math.Max(top.Y+6,Math.Min(anchor.Y-host.ActualHeight-6,bottom.Y-host.ActualHeight-6));
        };
        host.SizeChanged+=(o,e)=>position();
        host.Content=TrayContent(0);
        position();host.Show();if(isolated||trayPanel!=host)return;
        host.Activate();
        if(trayPanel==host)host.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void TrayPage(int id){
        var host=trayPanel;
        if(host==null)return;
        host.Content=TrayContent(id);
        if(!isolated&&trayPanel==host)host.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void TrayOpen(int target){CloseTrayPanel();Reveal();Navigate(target);}
    async void TrayConnect(Node node){
        CloseTrayPanel();
        if(Busy||closing||registering||!s.Nodes.Contains(node)||!s.Listed(node))return;
        if(current==node&&Online){await Toggle();return;}
        var desired=Snapshot();desired.Auto=false;
        if(desired.Mode==3)desired.Mode=s.LastProxyMode;
        if(desired.Policy!=0&&desired.Mode!=2&&desired.Mode!=State.SmartMode&&RouteRule.Parse(desired.Rules).Any(r=>r.IsProgram)){
            Reveal();Notify(T("badMode"),true);return;
        }
        await StartSession(desired,node,false);
        if(!closing&&(!Online||current!=node)&&!IsVisible)Reveal();
    }
    static TextBlock TrayText(string label,Brush ink,double size=13,bool strong=false){
        var text=Txt(label,size,null,strong);text.Foreground=ink;return text;
    }
    Button TrayRow(string icon,string title,Action click,Brush color=null,string value=null,bool next=false){
        var left=After(Icons.Make(icon,17),TrayText(title,color??trayInk,13.5,true),11);
        var right=H(value==null?null:TrayText(value,trayMuted,12),next?Gap(Icons.Make("chevron",14),7):null);
        var b=ButtonBox(Between(left,right,6),click,"Flat",title);
        b.Height=38;b.Foreground=color??trayMuted;b.Padding=Pad(12,0);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Loaded+=(o,e)=>{
            var overlay=b.Template.FindName("over",b) as Border;
            if(overlay!=null){overlay.Background=trayHover;overlay.CornerRadius=new CornerRadius(10);}
        };
        return b;
    }
    static Border TrayRule(){return Gap(new Border{Background=trayLine,Height=1},10,6,10,6);}
    FrameworkElement TrayContent(int id){
        var list=V();list.VerticalAlignment=VerticalAlignment.Top;
        var selected=DisplayNode;
        if(id==0){
            var brand=new Image{Source=Icons.Brand(),Width=32,Height=32};
            var status=Busy?T(phase):RetryPending?T("retrySoon"):unmeasured?T("noMeasure"):SignalMissing?T("connectionLost"):Online?T("connected"):T("offline");
            var color=Busy||RetryPending||unmeasured?trayOrange:SignalMissing?trayRed:Online?trayGreen:trayMuted;
            var header=Between(After(brand,V(TrayText(App.Product,trayInk,15,true),
                TrayText(Online&&selected!=null?DisplayTitle(selected):T("mode"+s.Mode),trayMuted,12)),10),
                TrayText("●  "+status,color,11,true),5);
            var open=ButtonBox(header,()=>TrayOpen(Home),"Flat",T("open"));
            open.Height=56;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            list.Children.Add(open);
            var action=TrayRow("power",T(Busy||RetryPending?"cancel":Online?"disconnect":"connect"),()=>{
                CloseTrayPanel();
                if(!Online&&!Busy&&!RetryPending&&s.Active==null&&s.Mode!=3)Reveal();
                ToggleRequest();
            },trayInk,Online&&selected!=null?Latency(selected):null);
            action.Background=Design.TrayBrush("Line");action.IsEnabled=!Busy||CanCancel;
            list.Children.Add(action);
            list.Children.Add(TrayRule());
            list.Children.Add(TrayRow("servers",T("servers"),()=>TrayPage(1),null,null,true));
            list.Children.Add(TrayRow("warp",T("warp"),()=>TrayPage(2),trayInk,Online&&current!=null&&current.IsWarp?"●":null,true));
            list.Children.Add(TrayRow("routes",T("mode"),()=>TrayPage(3),null,T("mode"+s.Mode),true));
            if(s.Mode==State.SmartMode)list.Children.Add(TrayRow("smart",T("smart"),()=>TrayOpen(Smart),null,null,true));
            else list.Children.Add(TrayRow("subscriptions",T("profile"),()=>TrayPage(4),null,T("policy"+s.Policy),true));
            list.Children.Add(TrayRule());
            list.Children.Add(TrayRow("zapret",T("zapret"),()=>TrayOpen(Zapret)));
            list.Children.Add(TrayRow("settings",T("settings"),()=>TrayOpen(Settings)));
            list.Children.Add(TrayRow("close",T("exit"),()=>{CloseTrayPanel();Quit();},trayRed));
        }else{
            int target=id==1?Servers:id==2?Warp:Routes;
            list.Children.Add(TrayRow("back",T(new[]{"","servers","warp","mode","profile"}[id]),()=>TrayPage(0)));
            list.Children.Add(TrayRule());
            if(id<=2){
                var nodes=s.Nodes.Where(n=>n.IsWarp==(id==2)&&s.Listed(n)).OrderByDescending(n=>n==selected).ThenByDescending(n=>n.Star).ToList();
                var items=new ItemList<Node>(n=>{
                    var row=After(Icons.Make(n==selected?"check":n.Star?"star":n.IsWarp?"warp":"servers",16),
                        Between(TrayText(DisplayTitle(n),n==selected&&Online?trayGreen:trayInk,13,true),TrayText(Latency(n),trayMuted,12)),10);
                    row.Height=36;row.SetValue(TextBlock.ForegroundProperty,n==selected&&Online?trayGreen:trayMuted);
                    return Gap(row,10,0,10);
                },T(id==1?"servers":"warp"));
                items.Resources["Hover"]=trayHover;items.Resources["Tint"]=Design.TrayBrush("Divider");
                items.Activate=TrayConnect;
                items.Padding=new Thickness(0);items.Height=Math.Min(7,nodes.Count)*38+4;
                items.ItemsSource=nodes;items.IsEnabled=!Busy&&!registering;
                if(nodes.Count>0)list.Children.Add(items);
                else list.Children.Add(Gap(TrayText(T(id==2?"warpEmpty":"emptyServers"),trayMuted),10,10,10,10));
            }else{
                for(int i=id==3?0:1;i<(id==3?State.SmartMode+1:3);i++){
                    int k=i;bool active=(id==3?s.Mode:s.Policy)==k;
                    var item=TrayRow(active?"check":"minus",T((id==3?"mode":"policy")+k),()=>{
                        CloseTrayPanel();
                        if(id==3)ChangeMode(k);
                        else if(k==1&&RouteSummary.Read(s.Rules).Empty){Reveal();Navigate(Routes);SelectRoutePolicy(k);}
                        else{var d=Snapshot();d.Policy=k;d.Mode=2;if(!SameRoute(d,s))Change(d,s.Active,false);}
                    },active?trayInk:null);
                    item.IsEnabled=!Busy;list.Children.Add(item);
                }
            }
            list.Children.Add(TrayRule());
            list.Children.Add(TrayRow("external",T("open")+" · "+T(Sections[target]),()=>TrayOpen(target),trayInk));
        }
        int order=0;
        foreach(var b in list.Children.OfType<Button>())Motion.RevealItem(b,order++,true);
        var panel=new Border{Width=316,Background=Design.TraySurface,BorderBrush=trayLine,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(10),Child=list};
        panel.Resources["Hover"]=trayHover;
        KeyboardNavigation.SetTabNavigation(panel,KeyboardNavigationMode.Cycle);
        return panel;
    }
}
