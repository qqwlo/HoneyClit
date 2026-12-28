using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

partial class Shell
{
    public sealed class HistoryEntry
    {
        public string version {get;set;}
        public string date {get;set;}
        public string[] ru {get;set;}
        public string[] en {get;set;}
    }

    public sealed class HistoryMarker { public string Version {get;set;} }

    Button versionButton;
    BlurEffect historyBlur;
    bool historyPending,historyClosing;
    string HistoryTitle {get{return Words.Russian?"История изменений":"Changelog";}}

    void CheckHistory()
    {
        try{historyPending=Store.Read<HistoryMarker>("history-seen").Version!=App.Version;}
        catch{historyPending=true;}
        ShowPendingHistory();
    }

    void ShowPendingHistory()
    {
        if(historyPending&&IsVisible&&WindowState!=WindowState.Minimized&&!dialogOpen&&!closing)
            ShowHistory();
    }

    void ShowHistory()
    {
        if(dialogOpen||closing)return;
        var list=V();
        list.VerticalAlignment=VerticalAlignment.Top;
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("history.json"))){
            foreach(var entry in Store.Parse<HistoryEntry[]>(reader.ReadToEnd())){
                var date=String.IsNullOrEmpty(entry.date)?
                    (entry.version==App.Version?(Words.Russian?"Текущая версия":"Current version"):(Words.Russian?"Не опубликовано":"Unreleased")):
                    DateTime.ParseExact(entry.date,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("dd.MM.yyyy",CultureInfo.InvariantCulture);
                var head=Between(Heading("v"+entry.version),Detail(date));
                list.Children.Add(Gap(head,0,list.Children.Count==0?0:20,10,5));
                foreach(string text in Words.Russian?entry.ru:entry.en)
                    list.Children.Add(Gap(After(Txt("•",14,"Muted"),Txt(text,14,"Text",false,true)),0,5,12,2));
            }
        }
        var scroll=Scroll(list);
        scroll.MaxHeight=365;
        var close=Btn(T("close"),()=>Dismiss(),null,"Primary");
        close.HorizontalAlignment=HorizontalAlignment.Center;close.MinWidth=126;
        OpenDialog(HistoryTitle,scroll,538,close,close,()=>{
            workspace.Effect=null;historyBlur=null;historyClosing=false;
        });
        BlurWorkspace();
        historyPending=false;
        try{Store.Save(new HistoryMarker{Version=App.Version},"history-seen");}
        catch{Notify(T("saveError"),true);}
    }

    void BlurWorkspace()
    {
        historyBlur=new BlurEffect{Radius=0};
        workspace.Effect=historyBlur;
        Motion.To(historyBlur,BlurEffect.RadiusProperty,0,6,155);
    }

    void FadeHistory()
    {
        if(historyClosing)return;
        historyClosing=true;
        var blur=historyBlur;
        Motion.To(blur,BlurEffect.RadiusProperty,blur.Radius,0,125);
        var animation=new DoubleAnimation(overlay.Opacity,0,Motion.Duration(165)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        };
        animation.Completed+=(o,e)=>{
            if(historyBlur!=blur)return;
            historyBlur=null;
            Dismiss();
        };
        overlay.BeginAnimation(OpacityProperty,animation);
    }
}
