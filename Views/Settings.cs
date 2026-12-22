using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Shell
{
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    PageView SettingsPage()
    {
        var list=V();list.VerticalAlignment=VerticalAlignment.Top;
        var scroll=Scroll(list);
        Action populate=()=>{
            list.Children.Clear();
            Action<string,FrameworkElement> row=(key,control)=>list.Children.Add(Gap(Between(Txt(T(key),14,"Text",true),control),0,6,6,6));
            Action<string,bool,Action<bool>> toggle=(key,val,change)=>row(key,Switch(val,T(key),v=>{change(v);Save();}));
            Action<string,string[],int,Action<int>> choice=(key,opts,i,change)=>row(key,
                Choice(opts[i],T(key),()=>SelectDialog(T(key),opts,i,k=>{change(k);Save();RefreshPage();}),233));
            Action<string,int,int,int,Action<int>> number=(key,val,min,max,assign)=>row(key,Choice(val.ToString(),T(key),
                ()=>EditName(T(key)+" ("+min+"–"+max+")",val.ToString(),v=>{
                    int n;if(!int.TryParse(v,out n)||n<min||n>max)return false;assign(n);return true;
                }),140));
            choice("lang",new[]{T("themeAuto"),"Русский","English"},s.Lang,i=>{s.Lang=i;Words.Language(i);BuildShell(Settings);});
            choice("theme",new[]{T("themeAuto"),T("dark"),T("light")},s.Theme,Theme);
            row("accent",Btn(T("choose"),()=>{
                using(var f=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(s.Accent)}){
                    if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK){s.Accent=System.Drawing.ColorTranslator.ToHtml(f.Color);Theme(s.Theme);}
                }
            },null,"Primary"));
            choice("motion",new[]{T("themeAuto"),T("on"),T("off")},s.AnimationMode,i=>{
                s.ReduceMotion=false;s.AnimationMode=i;Design.Apply(s);Motion.Enter(list);
            });
            list.Children.Add(Gap(Detail(T("switchHelp")),0,0,0,6));
            list.Children.Add(Line(11));
            list.Children.Add(Heading("Honey Clit  "+App.DisplayVersion));
            toggle("appUpdates",s.AppUpdates,v=>{
                s.AppUpdates=v;
                if(v)CheckRelease(false);
                else try{Updates.Discard();updateStatus=null;RefreshPage();}catch{Notify(T("updateFailed"),true);}
            });
            var checkUpdate=Btn(T(checkingRelease?"updateChecking":"updateCheck"),()=>CheckRelease(true));
            checkUpdate.IsEnabled=!checkingRelease;
            list.Children.Add(Gap(Between(Txt(T(Updates.Ready?"updateReady":updateStatus??"updateHint"),13,"Muted",false,true),checkUpdate,10),0,6,6,6));
            list.Children.Add(Line(11));
#if !PORTABLE
            toggle("startWindows",Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,App.Product,null)!=null,v=>{
                if(isolated)return;
                try{using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                    if(v)key.SetValue(App.Product,"\""+App.Executable+"\"");else key.DeleteValue(App.Product,false);
                }}catch{Notify(T("access"),true);RefreshPage();}
            });
#endif
            toggle("minimized",s.Min,v=>s.Min=v);
            toggle("closeTray",s.Tray,v=>s.Tray=v);
            toggle("autoconnect",s.Connect,v=>s.Connect=v);
            toggle("reconnect",s.Retry,v=>{s.Retry=v;if(!v&&!s.Recover)CancelRetry();});
            toggle("recover",s.Recover,v=>{
                s.Recover=v;
                if(!v){linkFailed=false;if(!s.Retry)CancelRetry();}
                if(v&&Online&&!Busy)Dispatcher.BeginInvoke(new Action(async()=>await Health()));
            });
            list.Children.Add(Gap(Detail(T("recoveryHint")),0,0,0,8));
            toggle("autoServer",s.Auto,SetAuto);
            toggle("noLTE",s.ExcludeLte,SetLteFilter);
            list.Children.Add(Gap(Detail(T("lteHelp")),0,0,0,6));
            choice("shortcut",new[]{T("off"),"Ctrl + Alt + H","Ctrl + Alt + J","Ctrl + Alt + K","Ctrl + Alt + P"},s.Hotkey,Bind);
            list.Children.Add(Gap(Detail(T("shortcutsHelp")),0,10));
            list.Children.Add(Line(15));
            list.Children.Add(Heading(T("net")));
            list.Children.Add(Gap(Detail(T("netHint")),0,6,0,10));
            number("localPort",s.Port,1024,65535,v=>s.Port=v);
            number("tcpTimeout",s.Timeout,500,60000,v=>s.Timeout=v);
            number("parallel",s.Parallel,1,16,v=>s.Parallel=v);
            number("check",s.Check,15,3600,v=>{s.Check=v;health.Interval=TimeSpan.FromSeconds(v);});
            row("MTU",Choice(s.Mtu.ToString(),"MTU",()=>EditName("MTU (1280–9000)",s.Mtu.ToString(),v=>{
                int n;if(!int.TryParse(v,out n)||n<1280||n>9000)return false;s.Mtu=n;return true;
            }),140));
        };
        return new PageView(Card(scroll),Btn(T("exit"),Quit,"power"),populate);
    }
}
