using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

partial class Shell
{
    void ResetAppearance(){
        s.ApplyLook(new AppearanceSettings());
        Theme(s.Theme);
    }

    static FrameworkElement Level(string key,int start,int min,int max,string suffix,Action<int> update){
        var slider=new Slider{Style=StyleOf("Level"),Minimum=min,Maximum=max,TickFrequency=1,SmallChange=1,
            LargeChange=max>50?10:4,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=start};
        AutomationProperties.SetName(slider,T(key));
        var n=Txt(start+suffix,12,"Muted",true);
        n.TextAlignment=TextAlignment.Right;n.Width=43;
        slider.ValueChanged+=(o,e)=>{
            int value=(int)Math.Round(e.NewValue);
            n.Text=value+suffix;update(value);
        };
        var label=Txt(T(key),13,"Text",true);
        label.MinWidth=106;
        return Gap(After(label,Between(slider,n,6),10),0,4);
    }

    static Button ColorButton(string label,Action edit){
        var b=Small(label,edit);b.Padding=Pad(10,0);
        AutomationProperties.SetName(b,label);
        return b;
    }
    static void ButtonColor(Button button,Color color,string text){
        button.Content=H(Gap(ColorDot(color,15),0,0,7),Txt(text,12,"Text",true));
        button.ToolTip=ColorModel.Hex(color);
    }

    PageView CustomizationPage(){
        var left=V();var right=V();
        left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Top;
        var body=Cols(-1,16,-1);
        At(body,Card(Scroll(Gap(left,0,0,9)),20,18));
        At(body,Card(Scroll(Gap(right,0,0,9)),20,18),2);
        var library=Small(T("lookStyles"),StyleLibrary);
        library.Content=ButtonLabel(T("lookStyles"),"subscriptions",15);
        left.Children.Add(Between(Heading(T("lookTheme")),library));
        left.Children.Add(Gap(Segments(new[]{T("lookSystem"),T("lookDark"),T("lookLight")},s.Theme,
            i=>{if(i!=s.Theme)Theme(i);},true,new[]{"monitor","moon","sun"}),0,9));
        left.Children.Add(Line(10));
        var name=Txt("",13,"Muted",true);
        left.Children.Add(Between(Heading(T("lookAccent")),name));
        var swatches=H();
        var dots=new Border[6];
        var buttons=new Button[6];
        Action refresh=null;
        Action applyColors=()=>{
            Design.ApplyColors(s);Design.ApplyMaterial(s,true);
            if(chart!=null)chart.InvalidateVisual();
            refresh();Save();
        };
        for(int i=0;i<6;i++){
            int k=i;
            var text=k==5?T("lookCustom"):T("palette"+k);
            var dot=dots[k]=ColorDot(k==5?Design.Accent:Design.Swatch(k),27);
            var bezel=Surface(dot,3,18,"Soft",null);bezel.Background=Brushes.Transparent;
            bezel.BorderThickness=new Thickness(1.5);
            var b=buttons[k]=ButtonBox(bezel,()=>{
                if(k==5){
                    ChooseColor(T("lookAccent"),Design.Accent,value=>{s.CustomAccent=value;applyColors();});
                }else{ s.Palette=k;s.CustomAccent="";applyColors(); }
            },"Flat",text);
            b.Width=b.Height=40;b.Padding=new Thickness(0);b.ToolTip=text;b.Tag="round";
            swatches.Children.Add(Gap(b,0,0,4));
        }
        left.Children.Add(Gap(swatches,-4,6,0,4));
        var focus=ColorButton(T("choose"),()=>ChooseColor(T("lookFocus"),
            AppearanceSettings.IsHex(s.Accent)?Design.ColorOf(s.Accent):Ink("Focus").Color,value=>{
                s.Accent=value;s.FocusChosen=value.Length!=0;applyColors();
            }));
        left.Children.Add(Between(Txt(T("lookFocus"),14,"Text",true),focus));
        left.Children.Add(Line(10));

        var sample=new Grid{Height=115};
        var art=At(sample,new CountryBackdrop{Width=140,HorizontalAlignment=HorizontalAlignment.Right});
        art.Margin=new Thickness(0,0,5,0);
        var demo=Surface(Icons.Make("power",21,"OnAccent"),0,22,"Soft",null);
        demo.Width=demo.Height=42;demo.SetResourceReference(Border.BackgroundProperty,"PrimaryFill");
        var sampleLabel=V(Txt(T("activeServer"),16,"Text",true),
            Gap(After(Countries.FlagImage("RU",19),Txt(Countries.Name("RU"),13,"Muted"),7),0,5));
        var demoRow=At(sample,After(demo,sampleLabel,12));
        var demoGraph=new TrafficChart{Height=29,IsHitTestVisible=false};
        demoGraph.Plot(new[]{0,3,2,6,6,3,5,11,7,9,13,10,14,9,10,7,11,13,17,14,18}.Select((p,i)=>
            new TrafficPoint{Time=i*1.5,Down=p,Up=(p+4*(i%3))*.41}).ToList(),30,true,false,false);
        demoGraph.VerticalAlignment=VerticalAlignment.Bottom;
        At(sample,Gap(demoGraph,16,0,125,10));
        demoRow.Margin=new Thickness(16,0,100,26);
        sample.SizeChanged+=(o,e)=>{
            bool tight=sample.ActualWidth<340;
            art.Width=tight?95:145;
            demoRow.Margin=new Thickness(tight?10:16,0,tight?70:105,26);
            demoGraph.Margin=new Thickness(16,0,tight?87:146,10);
        };
        var sampleCard=Card(sample,0,0);
        Action replay=()=>{
            Motion.Enter(sampleCard,0,6);
            Motion.RevealItem(demo,1);
        };
        var replayButton=IconBtn("play",T("lookTest"),replay,30,17);
        var tempo=Level("lookTempo",s.Tempo,60,150,"%",i=>{s.Tempo=i;Design.ApplyMotion(s);Save();});
        Action updateMotion=()=>{
            Design.ApplyMotion(s);
            tempo.IsEnabled=replayButton.IsEnabled=!Motion.Reduced;
        };
        updateMotion();
        left.Children.Add(Heading(T("motion")));
        var mode=Segments(new[]{T("lookSystem"),T("on"),T("off")},s.AnimationMode,i=>{
            s.ReduceMotion=false;s.AnimationMode=i;updateMotion();Save();replay();
        },true);
        mode.ToolTip=T("switchHelp");
        left.Children.Add(Gap(mode,0,8));left.Children.Add(tempo);
        left.Children.Add(Line(10));
        var light=ColorButton(T("lookLightColor"),()=>ChooseColor(T("lookLightColor"),Design.Ambient(s),value=>{
            s.AmbientColor=value;applyColors();
        }));
        left.Children.Add(Between(Heading(T("lookMaterial")),light));
        left.Children.Add(Level("lookGlass",s.Glass,0,100,"%",i=>{s.Glass=i;Design.ApplyMaterial(s,false);Save();}));
        var intensity=Level("lookGlow",s.Glow,0,100,"%",i=>{s.Glow=i;Design.ApplyMaterial(s,true);Save();});
        left.Children.Add(intensity);
        left.Children.Add(Line(14));
        left.Children.Add(Heading(T("lookShape")));
        left.Children.Add(Level("lookCards",s.Curve,6,32,"",i=>{s.Curve=i;Design.ApplyMaterial(s,false);Save();}));
        left.Children.Add(Level("lookButtons",s.ButtonCurve,5,20,"",i=>{s.ButtonCurve=i;Design.ApplyMaterial(s,false);Save();}));

        right.Children.Add(Between(Heading(T("lookPreview")),replayButton));
        right.Children.Add(Gap(sampleCard,0,9,0,12));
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
        right.Children.Add(Line(10));
        Action<string,bool,Action<bool>> toggle=(key,val,change)=>right.Children.Add(Gap(Between(
            Txt(T(key),14,"Text",true,true),Switch(val,T(key),v=>{change(v);ResizeLayout();Save();})),0,5,0,7));
        toggle("lookCompact",s.CompactMenu,v=>s.CompactMenu=v);
        toggle("lookSubtitles",!s.HideIntro,v=>s.HideIntro=!v);
        right.Children.Add(Line(10));
        right.Children.Add(Heading(T("lookBackdrop")));
        var backs=Cols(-1,8,-1,8,-1);
        var skies=new Border[3];
        for(int i=0;i<3;i++){
            int k=i;
            var label=T(new[]{"lookWave","lookHaze","lookPlain"}[i]);
            var thumb=skies[i]=Surface(null,0,12,"Soft","Line");thumb.Height=48;
            var caption=Txt(label,12,"Muted",true);caption.TextAlignment=TextAlignment.Center;
            var b=ButtonBox(V(thumb,Gap(caption,0,5)),()=>{s.Backdrop=k;applyColors();},"Flat",label);
            b.Padding=new Thickness(1);b.Height=75;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            At(backs,b,i*2);
        }
        right.Children.Add(Gap(backs,0,8));
        right.Children.Add(Line(14));
        right.Children.Add(Heading(T("lookChart")));
        var down=ColorButton(T("download"),()=>ChooseColor(T("download"),AppearanceSettings.IsHex(s.ChartDown)?Design.ColorOf(s.ChartDown):Ink("Down").Color,
            value=>{s.ChartDown=value;applyColors();}));
        var up=ColorButton(T("upload"),()=>ChooseColor(T("upload"),AppearanceSettings.IsHex(s.ChartUp)?Design.ColorOf(s.ChartUp):Ink("Up").Color,
            value=>{s.ChartUp=value;applyColors();}));
        var graphColors=Cols(-1,9,-1);At(graphColors,down);At(graphColors,up,2);
        right.Children.Add(Gap(graphColors,0,12));
        var wheel=new LinearGradientBrush{StartPoint=new Point(0,.15),EndPoint=new Point(1,.85)};
        for(int i=0;i<7;i++)wheel.GradientStops.Add(new GradientStop(ColorModel.FromHsv(i/7.0,.73,1),i/6.0));
        wheel.Freeze();
        refresh=()=>{
            int index=AppearanceSettings.IsHex(s.CustomAccent)?5:s.Palette;
            name.Text=index==5?s.CustomAccent:T("palette"+s.Palette);
            for(int i=0;i<6;i++){
                var dot=dots[i];
                if(i==5)dot.Background=index==5?(Brush)new SolidColorBrush(Design.Accent):wheel;
                dot.Child=i==5&&index!=5?Icons.Make("plus",16,"OnAccent"):null;
                ((Border)buttons[i].Content).BorderBrush=i==index?Ink("AccentInk"):Brushes.Transparent;
                AutomationProperties.SetItemStatus(buttons[i],T(i==index?"on":"off"));
            }
            ButtonColor(focus,Ink("Focus").Color,T("choose"));
            ButtonColor(light,Design.Ambient(s),T("lookLightColor"));
            ButtonColor(down,Ink("Down").Color,T("download"));
            ButtonColor(up,Ink("Up").Color,T("upload"));
            demoGraph.InvalidateVisual();
            intensity.IsEnabled=light.IsEnabled=s.Backdrop!=2;
            for(int i=0;i<3;i++){
                var thumb=skies[i];
                thumb.Background=Design.Wallpaper(i,Design.Ambient(s),100);
                thumb.BorderBrush=Ink(i==s.Backdrop?"AccentInk":"Line");
                thumb.BorderThickness=new Thickness(i==s.Backdrop?2:1);
                thumb.Child=null;
                if(i==s.Backdrop){
                    var tick=Gap(Token("check","OnAccent","Accent",20),0,0,8);
                    tick.SetResourceReference(Border.BackgroundProperty,"PrimaryFill");
                    tick.HorizontalAlignment=HorizontalAlignment.Right;
                    thumb.Child=tick;
                }
            }
        };
        refresh();
        return new PageView(body,Btn(T("reset"),()=>Confirm(T("lookDefaults"),T("lookConfirm"),T("reset"),ResetAppearance),"refresh"));
    }
}
