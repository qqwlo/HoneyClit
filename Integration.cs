using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Shell
{
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int w,int h);
    [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr window,IntPtr region,bool repaint);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
    bool nativeRound,usingRegion;
    void ConfigureWindowFrame()
    {
        hwnd=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        ApplyFrameColor();
        SizeChanged+=(o,e)=>UpdateCorners();
        StateChanged+=(o,e)=>UpdateCorners();
        DpiChanged+=(o,e)=>Dispatcher.BeginInvoke(new Action(UpdateCorners));
        Loaded+=(o,e)=>UpdateCorners();
    }
    void UpdateCorners()
    {
        if(hwnd==null||hwnd.IsDisposed||WindowState==WindowState.Minimized)return;
        if(nativeRound||WindowState==WindowState.Maximized){
            if(usingRegion){SetWindowRgn(hwnd.Handle,IntPtr.Zero,true);usingRegion=false;}
            return;
        }
        // Classic composition and remote sessions may lack rounded DWM frames.
        var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(this);
        int width=(int)Math.Round(ActualWidth*dpi.DpiScaleX),height=(int)Math.Round(ActualHeight*dpi.DpiScaleY);
        if(width<32||height<32)return;
        int diameter=(int)Math.Round(20*dpi.DpiScaleX);
        var region=CreateRoundRectRgn(0,0,width+1,height+1,diameter,diameter);
        if(region==IntPtr.Zero)return;
        if(SetWindowRgn(hwnd.Handle,region,true)==0)DeleteObject(region);else usingRegion=true;
    }
    readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    Forms.NotifyIcon tray;
    HwndSource hwnd;
    void ApplyFrameColor()
    {
        if(hwnd==null)return;
        int corners=2,actual;
        nativeRound=DwmSetWindowAttribute(hwnd.Handle,33,ref corners,4)==0&&
            DwmGetWindowAttribute(hwnd.Handle,33,out actual,4)==0&&actual==2&&!SystemParameters.IsRemoteSession;
        UpdateCorners();
        int dark=Design.Dark?1:0;DwmSetWindowAttribute(hwnd.Handle,20,ref dark,4);
    }
    void NetworkChanged(object sender,EventArgs args)
    {
        if(!closing)Dispatcher.BeginInvoke(new Action(()=>{if(closing)return;if(RetryPending){retryTimer.Stop();retryTimer.Interval=TimeSpan.FromSeconds(3);retryTimer.Start();}if(!Online)return;settle.Stop();settle.Start();}));
    }
    void PowerChanged(object sender,PowerModeChangedEventArgs e)
    {
        if(e.Mode==PowerModes.Resume)NetworkChanged(sender,e);
    }
    void Appearance(object sender,UserPreferenceChangedEventArgs e)
    {
        if(!closing)Dispatcher.BeginInvoke(new Action(()=>{if(!closing){bool old=Design.Dark;Design.Apply(s);if(Design.Dark!=old&&!dialogOpen)Theme(s.Theme);else ApplyFrameColor();}}));
    }
    bool windowsHooked;
    void HookWindows()
    {
        windowsHooked=true;
        hwnd.AddHook(HotkeyMessage);Bind(s.Hotkey);
        NetworkChange.NetworkAddressChanged+=NetworkChanged;
        SystemEvents.PowerModeChanged+=PowerChanged;
        SystemEvents.UserPreferenceChanged+=Appearance;
        settle.Tick+=async(o,e)=>{settle.Stop();await Health();};
        tray=new Forms.NotifyIcon{Text=App.Product,Icon=Icons.TrayIcon(),Visible=true};
        tray.MouseClick+=(o,e)=>{
            if(closing)return;
            if(e.Button==Forms.MouseButtons.Left){CloseTrayPanel();Reveal();}
            if(e.Button==Forms.MouseButtons.Right)ShowTrayPanel();
        };
    }
    void ExplainTray()
    {
        if(s.CloseHint||tray==null)return;
        tray.ShowBalloonTip(3000,App.Product,T("trayHint"),Forms.ToolTipIcon.Info);s.CloseHint=true;Save();
    }
    void UnhookWindows()
    {
        NetworkChange.NetworkAddressChanged-=NetworkChanged;
        SystemEvents.PowerModeChanged-=PowerChanged;
        SystemEvents.UserPreferenceChanged-=Appearance;settle.Stop();
        if(hwnd!=null&&!hwnd.IsDisposed){UnregisterHotKey(hwnd.Handle,71);hwnd.RemoveHook(HotkeyMessage);}
        CloseTrayPanel();
        if(tray!=null){tray.Visible=false;tray.Icon.Dispose();tray.Dispose();}
    }
    void Bind(int index)
    {
        if(hwnd==null||isolated)return;
        UnregisterHotKey(hwnd.Handle,71);
        if(index!=0&&!RegisterHotKey(hwnd.Handle,71,0x4003,(uint)" HJKP"[index])){index=0;Notify(T("shortcutTaken"),true);}
        s.Hotkey=index;
    }
    IntPtr HotkeyMessage(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(msg==0x312&&wp.ToInt32()==71){handled=true;Dispatcher.BeginInvoke(new Action(ToggleRequest));}
        return IntPtr.Zero;
    }
}
