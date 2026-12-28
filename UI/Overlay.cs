using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class Shell
{
    Grid overlay;
    Border dialog,toast;
    bool dialogOpen;
    IInputElement focusBefore;
    Action dialogDismiss;
    readonly DispatcherTimer toastTimer=new DispatcherTimer();
#if TEST
    readonly Queue<string> events=new Queue<string>();
#endif

    void BuildOverlay()
    {
        overlay=At(root,new Grid{Visibility=Visibility.Collapsed,Background=Ink("Scrim")});
        Panel.SetZIndex(overlay,4);
        dialog=At(overlay,Surface(null,22,18,"Surface","Line"));
        dialog.SetResourceReference(Border.BackgroundProperty,"PaneFill");
        dialog.SetResourceReference(Border.BorderBrushProperty,"CardRim");
        dialog.SetResourceReference(Border.CornerRadiusProperty,"CardCorner");
        dialog.HorizontalAlignment=HorizontalAlignment.Center;
        dialog.VerticalAlignment=VerticalAlignment.Center;
        dialog.Margin=new Thickness(24,44,24,24);
        KeyboardNavigation.SetTabNavigation(dialog,KeyboardNavigationMode.Cycle);
        overlay.MouseDown+=(o,e)=>{if(e.OriginalSource==overlay)Dismiss();};
        toast=At(root,Surface(null,0,13,"Float","Line"));
        Panel.SetZIndex(toast,5);toast.VerticalAlignment=VerticalAlignment.Bottom;
        toast.HorizontalAlignment=HorizontalAlignment.Center;toast.MaxWidth=590;
        toast.Padding=new Thickness(14,9,8,9);
        toast.Margin=new Thickness(18,18,18,25);toast.Visibility=Visibility.Collapsed;
        toastTimer.Tick-=HideToast;toastTimer.Tick+=HideToast;
    }

    void HideToast(object sender=null,EventArgs args=null){toastTimer.Stop();ShowIf(toast,false);}

    // Callers supply only app-owned status text, never raw exceptions, links or imported names.
    void Notify(string message,bool error=false,bool remember=true)
    {
#if TEST
        if(remember){
            events.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"   "+message);
            while(events.Count>40)events.Dequeue();
        }
#endif
        if(closing||toast==null)return;
        HideToast();
        toast.Child=After(Icons.Make(error?"warning":"checkCircle",20,error?"Danger":"Muted"),
            Between(Txt(message,13.5,"Text",true,true),IconBtn("close",T("close"),()=>HideToast(),28,15)));
        AutomationProperties.SetName(toast,message);
        ShowIf(toast,true);Motion.Enter(toast,0,12);
        toastTimer.Interval=TimeSpan.FromSeconds(error?7:4);
        toastTimer.Start();
    }

    void OpenDialog(string heading,FrameworkElement child,double width=475,FrameworkElement initial=null,
                    FrameworkElement footer=null,Action onDismiss=null)
    {
        if(closing)return;
        if(!dialogOpen)focusBefore=Keyboard.FocusedElement;
        else Dismiss(false);
        dialogOpen=true;dialogDismiss=onDismiss;
        UpdateCadence();
        overlay.IsHitTestVisible=true;
        HideToast();
        workspace.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(workspace,KeyboardNavigationMode.None);
        var grid=Rows(0,-1,0);
        var close=IconBtn("close",T("close"),()=>Dismiss(),32,18);
        At(grid,Gap(Between(Txt(heading,20,"Text",true),close),0,0,0,17));
        At(grid,child,0,1);
        if(footer!=null)At(grid,Gap(footer,0,18),0,2);
        dialog.Width=width;dialog.Child=grid;
        AutomationProperties.SetName(dialog,heading);
        ShowIf(overlay,true);
        Motion.Fade(overlay,0,1,195);Motion.Enter(dialog,0,8);
        Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
            if(dialogOpen&&dialog.Child==grid)(initial??close).Focus();
        }));
    }

    void Dismiss(bool restore=true)
    {
        if(!dialogOpen)return;
        if(restore&&historyBlur!=null&&Motion.Enabled){
            FadeHistory();
            return;
        }
        dialogOpen=false;
        var action=dialogDismiss;dialogDismiss=null;
        var layer=overlay;var sheet=dialog;
        layer.IsHitTestVisible=false;
        Action finish=()=>{
            if(layer==overlay&&dialogOpen)return;
            ShowIf(layer,false);sheet.Child=null;
        };
        if(restore&&!historyClosing&&Motion.Enabled)Motion.Exit(layer,150,finish);
        else finish();
        workspace.IsHitTestVisible=true;
        KeyboardNavigation.SetTabNavigation(workspace,KeyboardNavigationMode.Continue);
        if(restore&&focusBefore!=null){Keyboard.Focus(focusBefore);focusBefore=null;}
        if(action!=null)action();
        if(restore&&!closing&&!dialogOpen){
            UpdateCadence();
            if(page==Home)RenderMetrics(false);
        }
        if(historyPending&&restore)Dispatcher.BeginInvoke(new Action(ShowPendingHistory));
        if(updatePending)Dispatcher.BeginInvoke(new Action(ShowPendingUpdate));
    }

    FrameworkElement Actions(Button accept)
    {
        var row=H(Gap(Btn(T("cancel"),()=>Dismiss(),null,"Flat"),0,0,9),accept);
        row.HorizontalAlignment=HorizontalAlignment.Right;
        return row;
    }
    void Confirm(string heading,string detail,string action,Action yes,bool danger=false)
    {
        var accept=Btn(action,()=>{Dismiss();yes();},null,danger?"DangerButton":"Primary");
        OpenDialog(heading,Txt(detail,14,"Muted",false,true),462,null,Actions(accept));
    }

    void EditName(string heading,string value,Func<string,bool> change)
    {
        var box=Field(value,heading);box.MaxLength=90;
        var accept=Btn(T("save"),()=>{
            string trimmed=box.Text.Trim();
            if(trimmed.Length==0||!change(trimmed)){Notify(T("invalid"),true);return;}
            Dismiss();Save();RefreshPage();
        },null,"Primary");
        accept.IsDefault=true;
        OpenDialog(heading,box,442,box,Actions(accept));
        box.SelectAll();
    }

    Button Option(string titleText,string icon,Action click,string subtitle=null,bool active=false,bool danger=false,
                  string tag=null,string tone="Muted")
    {
        var caption=Txt(titleText,14,danger?"Danger":"Text",true);
        FrameworkElement header=tag==null?(FrameworkElement)caption:Between(caption,Badge(tag,tone,tone+"Tint"),8);
        var text=subtitle==null?header:V(header,Gap(Detail(subtitle),0,4));
        var row=After(Icons.Make(icon,19,danger?"Danger":active?"AccentInk":"Muted"),
            active?Between(text,Icons.Make("check",18,"AccentInk")):text,13);
        var button=ButtonBox(row,click,"Flat",titleText);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Height=double.NaN;button.MinHeight=44;button.Padding=Pad(13,11);
        if(active)button.Background=Ink("Tint");
        return button;
    }

    void SelectDialog(string name,string[] choices,int current,Action<int> change,string[] details=null,string[] icons=null)
    {
        var list=V();
        Button focus=null;
        for(int i=0;i<choices.Length;i++)
        {
            int k=i;
            var option=Option(choices[k],icons==null?"list":icons[k],()=>{Dismiss();change(k);},
                details==null?null:details[k],current==k);
            list.Children.Add(Gap(option,0,0,0,3));
            if(current==k)focus=option;
        }
        OpenDialog(name,Scroll(list),510,focus);
    }

    Button Choice(string label,string name,Action open,double width=double.NaN)
    {
        var b=ButtonBox(Between(Txt(label,13.5,null,true),Icons.Make("expand",15,"Hint"),14),open,"Button",name+": "+label);
        b.Width=width;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=Pad(13,0);return b;
    }
}
