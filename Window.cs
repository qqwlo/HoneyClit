using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

partial class Shell : Window
{
    const int Home=0, Servers=1, Routes=2, Zapret=3, Warp=4, Settings=5,Customize=6,Subscriptions=7,Smart=8,TorTab=9;
    static readonly string[] Sections={"home","servers","routes","zapret","warp","settings","customize","subscriptions","smart","tor"};
    static readonly int[] MenuPages={Home,Servers,Subscriptions,Warp,Routes,Smart,TorTab,Zapret,Customize,Settings};
    readonly State s;
    readonly Engine engine=new Engine();
    readonly bool isolated;
    bool closing,compact,firstFrame,navQueued;
    int page=-1;
    Grid root,workspace,rail,mainArea;
    ContentControl content;
    Border sidebar;
    TextBlock versionLabel;
    Panel commands;
    TextBlock intro,title;
    Button zoomButton;
    Button[] nav=new Button[Sections.Length];
    TextBlock[] navNames=new TextBlock[Sections.Length];
    Border navHighlight;
    TranslateTransform highlightPosition=new TranslateTransform();
    readonly Dictionary<int,PageView> pages=new Dictionary<int,PageView>();
    readonly DispatcherTimer saveLater=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};

    sealed class PageView
    {
        public FrameworkElement Body,Actions;
        public Action Refresh;
        public PageView(FrameworkElement body,FrameworkElement actions=null,Action refresh=null)
        {Body=body;Actions=actions;Refresh=refresh;}
    }

    public Shell(State state,bool test=false)
    {
        s=state;isolated=test;
        Title=App.Product;
        Width=Math.Min(SystemParameters.WorkArea.Width,s.WindowWidth>=800?s.WindowWidth:1274);
        Height=Math.Min(SystemParameters.WorkArea.Height,s.WindowHeight>=550?s.WindowHeight:696);
        MinWidth=Math.Min(800,SystemParameters.WorkArea.Width);
        MinHeight=Math.Min(550,SystemParameters.WorkArea.Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=Design.Face;FontSize=14;Foreground=Ink("Text");Background=Ink("Page");
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowChrome.SetWindowChrome(this,new WindowChrome{
            CaptionHeight=44,CornerRadius=new CornerRadius(10),GlassFrameThickness=new Thickness(0),
            ResizeBorderThickness=SystemParameters.WindowResizeBorderThickness,UseAeroCaptionButtons=false
        });
        saveLater.Tick+=(o,e)=>SaveNow();
        BeginTimers();BuildShell(Home);
        PreviewKeyDown+=Shortcuts;
        StateChanged+=(o,e)=>WindowChanged();
        SizeChanged+=(o,e)=>ResizeLayout();
        IsVisibleChanged+=(o,e)=>UpdateVisibility();
        Deactivated+=(o,e)=>{if(chart!=null)chart.Settle();};
        SourceInitialized+=(o,e)=>{
            ConfigureWindowFrame();
            if(isolated)return;
            if(s.Maximized)WindowState=WindowState.Maximized;
        };
        Loaded+=(o,e)=>{if(!firstFrame&&!closing)RevealActions();};
        ContentRendered+=FirstFrame;
        Closing+=OnWindowClosing;
        Closed+=(o,e)=>EmergencyCleanup();
    }

    void FirstFrame(object sender,EventArgs args)
    {
        ContentRendered-=FirstFrame;
        if(closing)return;
        firstFrame=true;
        PositionNav(false);
        UpdateCorners();
        UpdateServiceLabel();
        // Repaint after WindowChrome has changed the native client rectangle.
        root.InvalidateVisual();
        if(!isolated)Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(StartBackground));
    }
    void RevealActions()
    {
        if(!Motion.Enabled)return;
        if(page==Home){
            Motion.RevealItem(connectButton,0);
            Motion.RevealItem(serverButton,1);
            Motion.RevealItem(themeButton,2);
        }else if(commands.Children.Count>0){
            var action=commands.Children[0] as FrameworkElement;
            if(action!=null)Motion.RevealItem(action,0);
        }
    }
    async void StartBackground()
    {
        if(closing)return;
        HookWindows();
        ScheduleSmart();
        UpdateLoop();
        if(s.Min)Hide();
        CheckHistory();
        await PendingFeed();
        if(!closing&&s.Connect&&(s.Active!=null||s.Mode==3))await Toggle(true);
        if(!closing)await RefreshDue();
        if(!closing&&s.FlowUpdates)FlowDownload("version",true);
    }

    void BuildShell(int target)
    {
        if(content!=null)content.Content=null;
        ReleaseRows(page);
        if(commands!=null)commands.Children.Clear();
        pages.Clear();page=-1;
        root=new Grid();
        root.SetResourceReference(Panel.BackgroundProperty,"PageFill");
        Icon=Icons.Brand();
        if(tray!=null){
            var old=tray.Icon;
            tray.Icon=Icons.TrayIcon();
            if(old!=null)old.Dispose();
        }
        workspace=At(root,Cols(182,-1));
        var caption=At(workspace,Gap(BuildCaption(),0,6,16),1);
        caption.VerticalAlignment=VerticalAlignment.Top;
        sidebar=At(workspace,BuildRail());
        mainArea=At(workspace,Rows(0,0,-1),1);
        title=Txt("",36,"Text",true);
        intro=Txt("",14,"Muted");
        var headline=V(Txt(T("panel"),10,"Muted",true),Gap(title,0,2),Gap(intro,1,1));
        commands=H();
        At(mainArea,Between(headline,commands));
        content=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Focusable=false};
        At(mainArea,content,0,2);
        BuildOverlay();
        Content=root;
        compact=!s.CompactMenu&&(ActualWidth>0?ActualWidth:Width)>=1120;
        ResizeLayout();
        Navigate(target,false);
        WindowChanged();
    }

    Grid BuildCaption()
    {
        var host=new Grid{Height=38,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        var buttons=H();
        foreach(string kind in new[]{"minimize","maximize","close"})
        {
            var b=IconBtn(kind=="minimize"?"minus":kind,T(kind),()=>{
                if(kind=="minimize")WindowState=WindowState.Minimized;
                else if(kind=="maximize")WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
                else Close();
            },35,15);
            b.Tag="caption";b.Height=34;b.Focusable=false;
            if(kind=="maximize")zoomButton=b;
            if(kind=="close"){
                b.MouseEnter+=(o,e)=>{b.Background=Ink("DangerTint");b.Foreground=Ink("Danger");};
                b.MouseLeave+=(o,e)=>{b.Background=Brushes.Transparent;b.Foreground=Ink("Muted");};
            }
            buttons.Children.Add(b);
        }
        At(host,buttons);
        WindowChrome.SetIsHitTestVisibleInChrome(host,true);
        return host;
    }

    Border BuildRail()
    {
        var column=Rows(-1,0);
        rail=Rows(0);
        rail.VerticalAlignment=VerticalAlignment.Center;
        var viewport=At(column,Scroll(rail));
        viewport.VerticalContentAlignment=VerticalAlignment.Center;
        var layer=At(rail,new Canvas{IsHitTestVisible=false});

        navHighlight=Surface(null,0,13,"Tint",null);
        navHighlight.SetResourceReference(Border.BackgroundProperty,"SelectedFill");
        navHighlight.SetResourceReference(Border.BorderBrushProperty,"SelectedRim");
        navHighlight.BorderThickness=new Thickness(1);
        navHighlight.Child=new Border{Width=5,Height=5,Margin=new Thickness(0,0,12,0),Background=Ink("AccentInk"),
            HorizontalAlignment=HorizontalAlignment.Right,CornerRadius=new CornerRadius(3)};
        navHighlight.Height=41;navHighlight.RenderTransform=highlightPosition;
        layer.Children.Add(navHighlight);
        var main=At(rail,V());
        foreach(int i in MenuPages)
        {
            int k=i;
            var strip=Cols(24,-1,0);
            At(strip,Icons.Make(Sections[i],18));
            navNames[k]=At(strip,Gap(Txt(T(i==Smart?"smartNav":Sections[i]),i==Routes?12:13,null,true),5),1);
            var button=nav[i]=ButtonBox(strip,()=>Navigate(k),"Flat",T(Sections[k]));
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Height=41;button.Margin=new Thickness(0,2.5,0,2.5);
            main.Children.Add(button);
        }
        versionLabel=Txt(App.DisplayVersion,12,"Muted");
        versionLabel.TextAlignment=TextAlignment.Center;
        versionButton=At(column,ButtonBox(versionLabel,ShowHistory,"Flat",HistoryTitle+" "+App.DisplayVersion),0,1);
        versionButton.VerticalAlignment=VerticalAlignment.Bottom;
        versionButton.Padding=new Thickness(2);
        versionButton.Height=40;versionButton.Margin=new Thickness(4,0,4,5);
        versionButton.ToolTip=HistoryTitle;
        rail.SizeChanged+=(o,e)=>PositionNav(false);
        rail.Loaded+=(o,e)=>PositionNav(false);
        var bar=Surface(column,0,0,"Rail","Line");
        bar.SetResourceReference(Border.BackgroundProperty,"RailFill");
        bar.BorderThickness=new Thickness(0,0,1,0);
        return bar;
    }

    void PositionNav(bool animate)
    {
        if(page<0||rail.ActualWidth<=0||!nav[page].IsLoaded)return;
        double top=nav[page].TranslatePoint(new Point(),rail).Y;
        navHighlight.Width=rail.ActualWidth;
        if(animate)Motion.To(highlightPosition,TranslateTransform.YProperty,highlightPosition.Y,top,290);
        else {highlightPosition.BeginAnimation(TranslateTransform.YProperty,null);highlightPosition.Y=top;}
    }

    void ResizeLayout()
    {
        if(workspace==null)return;
        double w=ActualWidth>1?ActualWidth:Width;
        bool narrow=s.CompactMenu||w<1120;
        double inset=w<980?17:w<1200?23:32;
        bool low=ActualHeight>0&&ActualHeight<653;
        title.FontSize=low?28:40;
        mainArea.Margin=new Thickness(inset,low?45:49,inset,low?15:30);
        mainArea.RowDefinitions[1].Height=Len(low?12:21);
        ShowIf(intro,!low&&!s.HideIntro);
        if(compact!=narrow)
        {
            compact=narrow;
            versionLabel.Text=compact?App.DisplayVersion.Replace(" ","\n"):App.DisplayVersion;
            workspace.ColumnDefinitions[0].Width=Len(compact?74:182);
            sidebar.Padding=Pad(compact?10:12,0);
            ShowIf(navHighlight.Child,!compact);
            for(int i=0;i<nav.Length;i++)
            {
                if(nav[i]==null)continue;
                ShowIf(navNames[i],!compact);
                nav[i].ToolTip=compact?T(Sections[i]):null;
                nav[i].HorizontalContentAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
                nav[i].Padding=new Thickness(compact?0:9,0,compact?0:5,0);
            }
        }
        if(!navQueued&&firstFrame){
            navQueued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{navQueued=false;PositionNav(false);}));
        }
    }

    // Both pages rebuild their rows on entry. A cached page must not retain old
    // server configurations or the subscriptions captured by button handlers.
    void ReleaseRows(int section)
    {
        if(section==Servers&&nodeList!=null){
            nodeList.ItemsSource=null;
            serverEmpty.Content=serverStatus.Content=null;
        }
        if(section==Subscriptions&&feedRows!=null){
            feedRows.Children.Clear();
            historyRows.Children.Clear();
        }
    }

    void Navigate(int section,bool animate=true)
    {
        if(closing||dialogOpen)return;
        if(section==TorTab&&!TorAccess())return;
        if(page==section){RefreshPage();return;}
        int previous=page;
        page=section;
        PageView view;
        if(!pages.TryGetValue(page,out view))
        {
            switch(page)
            {
                case Home:view=OverviewPage();break;
                case Servers:view=ServerPage();break;
                case Subscriptions:view=SubscriptionsPage();break;
                case Routes:view=RoutingPage();break;
                case Warp:view=WarpPage();break;
                case Zapret:view=ZapretPage();break;
                case Settings:view=SettingsPage();break;
                case Customize:view=CustomizationPage();break;
                case Smart:view=SmartPage();break;
                case TorTab:view=TorPage();break;
                default:throw new ArgumentOutOfRangeException("section");
            }
            pages.Add(page,view);
        }
        title.Text=T(page==Home?"connection":Sections[page]);intro.Text=T("intro"+page);
        commands.Children.Clear();
        if(view.Actions!=null)commands.Children.Add(view.Actions);
        content.Content=view.Body;
        ReleaseRows(previous);
        for(int k=0;k<nav.Length;k++)
        {
            if(nav[k]==null)continue;
            nav[k].Foreground=Ink(k==page?"AccentInk":"Muted");
            navNames[k].Foreground=Ink(k==page?"Text":"Muted");
            AutomationProperties.SetItemStatus(nav[k],T(k==page?"on":"off"));
        }
        RefreshPage();
        if(rail.IsLoaded)PositionNav(animate&&previous>=0);
        if(animate&&previous>=0){
            Motion.Enter(view.Body,0,Array.IndexOf(MenuPages,previous)<Array.IndexOf(MenuPages,page)?5:-5);
            RevealActions();
        }
        UpdateCadence();
    }

    void RefreshPage()
    {
        PageView view;
        if(pages.TryGetValue(page,out view)&&view.Refresh!=null)view.Refresh();
    }

    void Theme(int theme)
    {
        var old=!dialogOpen&&Motion.Enabled?Motion.Still(root):null;
        s.Theme=theme;Design.Apply(s);ApplyFrameColor();
        Background=Ink("Page");Foreground=Ink("Text");BuildShell(page);Save();
        if(old!=null&&Motion.Enabled){
            var host=root;
            At(host,old);Panel.SetZIndex(old,1);
            Motion.Exit(old,265,()=>{host.Children.Remove(old);old.Source=null;});
        }
    }

    void WindowChanged()
    {
        if(root==null)return;
        if(WindowState!=WindowState.Minimized)s.Maximized=WindowState==WindowState.Maximized;
        root.Margin=WindowState==WindowState.Maximized?SystemParameters.WindowResizeBorderThickness:new Thickness();
        zoomButton.Content=Icons.Make(WindowState==WindowState.Maximized?"restore":"maximize",16);
        if(WindowState==WindowState.Minimized&&s.Tray&&!isolated)Hide();
        UpdateVisibility();
    }

    void UpdateVisibility()
    {
        Motion.Suspended=!IsVisible||WindowState==WindowState.Minimized;
        UpdateCadence();
        if(firstFrame&&!Motion.Suspended&&!closing&&page>=0){
            root.InvalidateVisual();
            RefreshPage();
            ShowPendingHistory();
            ShowPendingUpdate();
        }
    }

    void Shortcuts(object sender,KeyEventArgs e)
    {
        if(dialogOpen){
            if(e.Key==Key.Escape){Dismiss();e.Handled=true;}
            return;
        }
        if(Keyboard.Modifiers!=ModifierKeys.Control)return;
        if(e.Key>=Key.D1&&e.Key<=Key.D5)Navigate(MenuPages[(int)e.Key-(int)Key.D1]);
        else if(e.Key==Key.D6)Navigate(Zapret);
        else if(e.Key==Key.D7)Navigate(Settings);
        else if(e.Key==Key.D8)Navigate(Customize);
        else if(e.Key==Key.D9)Navigate(Smart);
        else if(e.Key==Key.K)PickServer();
        else if(e.Key==Key.I)ImportDialog();
        else if(e.Key==Key.F){Navigate(Servers);FocusSearch();}
        else if(e.Key==Key.Enter){if(page==TorTab)ToggleTor();else ToggleRequest();}
        else if(e.Key==Key.OemComma)Navigate(Settings);
        else return;
        e.Handled=true;
    }

    void Save(){if(closing)return;saveLater.Stop();saveLater.Start();}
    void SaveNow()
    {
        saveLater.Stop();
        try{Store.Save(s);}
        catch{Notify(T("saveError"),true);}
    }

    public void Reveal()
    {
        if(closing)return;
        Show();
        if(WindowState==WindowState.Minimized)WindowState=s.Maximized?WindowState.Maximized:WindowState.Normal;
        Activate();
    }

    void OnWindowClosing(object sender,CancelEventArgs e)
    {
        if(!closing&&!isolated&&s.Tray){e.Cancel=true;Hide();ExplainTray();return;}
        if(!closing&&(Busy||Online)){e.Cancel=true;Dispatcher.BeginInvoke(new Action(Quit));return;}
        closing=true;
        if(WindowState==WindowState.Normal){s.WindowWidth=ActualWidth;s.WindowHeight=ActualHeight;}
        if(WindowState!=WindowState.Minimized)s.Maximized=WindowState==WindowState.Maximized;
        EmergencyCleanup();
        SaveNow();
    }

    bool cleaned;
    public void EmergencyCleanup()
    {
        if(cleaned)return;
        cleaned=closing=true;
        saveLater.Stop();toastTimer.Stop();
        StopWork();
        if(!isolated&&windowsHooked)UnhookWindows();
    }
}
