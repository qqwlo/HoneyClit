using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Shell
{
    void ResetAppearance()
    {
        var defaults=new State();
        s.CompactMenu=s.HideIntro=s.ReduceMotion=false;
        s.Palette=s.FlagStyle=0;
        s.Accent=defaults.Accent;s.AnimationMode=defaults.AnimationMode;
        Theme(defaults.Theme);
    }

    void ChooseFocus()
    {
        var c=Ink("Focus").Color;
        using(var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B)}){
            if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
            s.Accent=String.Format("#{0:X2}{1:X2}{2:X2}",dialog.Color.R,dialog.Color.G,dialog.Color.B);
            Theme(s.Theme);
        }
    }

    PageView CustomizationPage()
    {
        var left=V();var right=V();
        left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Top;
        var body=Cols(-1,16,-1);
        At(body,Card(Scroll(left),20,18));
        At(body,Card(Scroll(right),20,18),2);
        left.Children.Add(Heading(T("lookTheme")));
        left.Children.Add(Gap(Segments(new[]{T("lookSystem"),"AMOLED",T("lookLight")},s.Theme,
            i=>{if(i!=s.Theme)Theme(i);},true),0,11));
        left.Children.Add(Line(17));
        left.Children.Add(Between(Heading(T("lookAccent")),Txt(T("palette"+s.Palette),13,"Muted")));
        var swatches=H();
        for(int i=0;i<5;i++){
            int k=i;
            var dot=Surface(null,0,15,"Soft",null);
            dot.Width=dot.Height=28;
            dot.Background=new SolidColorBrush(Design.Swatch(i));
            if(k==s.Palette)dot.Child=Icons.Make("check",16,Design.Dark?"Page":"Rail");
            var swatch=ButtonBox(dot,()=>{if(s.Palette!=k){s.Palette=k;Theme(s.Theme);}},"Flat",T("palette"+i));
            swatch.Width=swatch.Height=40;swatch.Padding=new Thickness(0);swatch.ToolTip=T("palette"+i);
            System.Windows.Automation.AutomationProperties.SetItemStatus(swatch,k==s.Palette?T("on"):T("off"));
            swatches.Children.Add(Gap(swatch,0,0,5));
        }
        left.Children.Add(Gap(swatches,-4,8,0,7));
        var focus=Small(T("choose"),ChooseFocus);focus.ToolTip=T("accent");
        left.Children.Add(Between(Txt(T("lookFocus"),14,"Text",true),focus));
        left.Children.Add(Line(17));
        left.Children.Add(Heading(T("motion")));
        left.Children.Add(Gap(Segments(new[]{T("lookSystem"),T("on"),T("off")},s.AnimationMode,i=>{
            s.ReduceMotion=false;s.AnimationMode=i;Design.ApplyMotion(s);Save();
            Motion.Enter(left,0,3);
        },true),0,11));
        left.Children.Add(Gap(Detail(T("switchHelp")),0,10,6));
        right.Children.Add(Heading(T("lookPreview")));
        var sample=new Grid{Height=115};
        var art=At(sample,new CountryBackdrop{Width=140});
        var sampleLabel=V(Txt(T("activeServer"),16,"Text",true),
            Gap(After(Countries.FlagImage("RU",19),Txt(Countries.Name("RU"),13,"Muted"),7),0,6));
        At(sample,Gap(sampleLabel,16,0,130));
        right.Children.Add(Gap(Surface(sample,0,15,"Field","Line"),0,11,0,15));
        right.Children.Add(Txt(T("lookCard"),14,"Text",true));
        var hints=new[]{T("lookArtHint"),T("lookFlagHint"),T("lookNoneHint")};
        var choices=Enumerable.Range(0,3).Select(i=>T("art"+i)).ToArray();
        var slot=new ContentControl{Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        right.Children.Add(Gap(slot,0,8));
        Action preview=null;
        preview=()=>{
            art.SetCountry("RU",s.FlagStyle);
            slot.Content=Choice(choices[s.FlagStyle],T("lookCard"),()=>SelectDialog(T("lookCard"),choices,s.FlagStyle,i=>{
                s.FlagStyle=i;Save();preview();
            },hints));
        };
        preview();
        right.Children.Add(Line(16));
        Action<string,bool,Action<bool>> toggle=(key,val,change)=>right.Children.Add(Gap(Between(
            Txt(T(key),14,"Text",true,true),Switch(val,T(key),v=>{change(v);ResizeLayout();Save();})),0,6,6,8));
        toggle("lookCompact",s.CompactMenu,v=>s.CompactMenu=v);
        toggle("lookSubtitles",!s.HideIntro,v=>s.HideIntro=!v);
        return new PageView(body,Btn(T("reset"),()=>Confirm(T("lookDefaults"),T("lookConfirm"),T("reset"),ResetAppearance),"refresh"));
    }
}
