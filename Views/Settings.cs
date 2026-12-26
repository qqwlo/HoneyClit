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
            choice("lang",new[]{T("themeAuto"),"Русский","English"},s.Lang,i=>{s.Lang=i;Words.Language(i);BuildShell(Settings);});
            row("theme",Choice(T("customize"),T("theme"),()=>Navigate(Customize),233));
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
        };
        return new PageView(Card(scroll),Btn(T("exit"),Quit,"power"),populate);
    }
}
