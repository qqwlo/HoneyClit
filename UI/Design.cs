using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using Microsoft.Win32;

static class Design
{
    public static bool Dark {get; private set;}
    public static Color Accent {get; private set;}
    public static readonly FontFamily Face = new FontFamily("Segoe UI");
    public static readonly FontFamily Display = new FontFamily("Segoe UI");
    static readonly Dictionary<string, SolidColorBrush> Colors = new Dictionary<string, SolidColorBrush>();
    static readonly Dictionary<string, string[]> Scheme = new Dictionary<string, string[]>
    {
        {"Page",new[]{"#EDF2F9","#000000"}},{"Rail",new[]{"#F3F6FB","#090A0A"}},
        {"Surface",new[]{"#F5F8FC","#151717"}},{"Float",new[]{"#F5F8FD","#1B1D1D"}},
        {"Field",new[]{"#F3F6FB","#0C0D0D"}},{"Soft",new[]{"#E8EFF8","#1B1E1D"}},
        {"Line",new[]{"#D5DFEC","#2B2F2E"}},{"Divider",new[]{"#D6E0EE","#282C2B"}},
        {"Text",new[]{"#172333","#F3F5F4"}},{"Muted",new[]{"#4E5C70","#AFB4B3"}},
        {"Hint",new[]{"#53657A","#A3ABA9"}},{"Track",new[]{"#8D9DB1","#444A49"}},
        {"Hover",new[]{"#154670C2","#13E3E9F5"}},{"Press",new[]{"#284670C2","#26E1E7F5"}},
        {"Yellow",new[]{"#866600","#F3D658"}},{"Orange",new[]{"#B34D04","#FFA45D"}},
        {"Good",new[]{"#007957","#8EE5C2"}},{"GoodTint",new[]{"#E4F4EF","#142622"}},
        {"Danger",new[]{"#A5313A","#FFA0A8"}},{"DangerTint",new[]{"#F7DCE0","#442A30"}},
        {"Warning",new[]{"#8D4706","#FFCE8D"}},{"WarningTint",new[]{"#F5E3CC","#544032"}},
        {"Down",new[]{"#245EA8","#D6DEDC"}},{"DownTint",new[]{"#DBE4FA","#323640"}},
        {"Up",new[]{"#239273","#72CBA8"}},{"UpTint",new[]{"#DDF4EE","#273932"}},
        {"Blue",new[]{"#1E52C5","#D0D9E7"}},{"BlueTint",new[]{"#DCE4F3","#323741"}},
        {"Scrim",new[]{"#6910151E","#9407080B"}}
    };

    public static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
    public static Color Mix(Color a,Color b,double p)
    {
        return Color.FromArgb((byte)(a.A+(b.A-a.A)*p),(byte)(a.R+(b.R-a.R)*p),
            (byte)(a.G+(b.G-a.G)*p),(byte)(a.B+(b.B-a.B)*p));
    }
    static double Linear(byte b)
    {
        double v=b/255.0;
        return v<.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
    }
    static double Luminance(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static void Set(string token,Color c)
    {
        SolidColorBrush b;
        if(!Colors.TryGetValue(token,out b)||b.IsFrozen)
        {
            b=new SolidColorBrush(c);
            Application.Current.Resources[token]=Colors[token]=b;
        }
        else b.Color=c;
    }
    public static SolidColorBrush Brush(string token){return Colors[token];}
    public static LinearGradientBrush Shade(string top,string bottom,double x=.5)
    {
        var b=new LinearGradientBrush(ColorOf(top),ColorOf(bottom),new Point(x,0),new Point(1-x,1));
        b.Freeze();return b;
    }
    public static Brush Paint(string name){return (Brush)Application.Current.Resources[name];}
    public static void Start()
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
        {
            var styles=(ResourceDictionary)XamlReader.Load(stream);
            Application.Current.Resources.MergedDictionaries.Add(styles);
        }
    }
    public static void Apply(State s)
    {
        bool systemDark=false;
        try{systemDark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}
        catch{}
        Dark=s.Theme==1||s.Theme==0&&systemDark;
        foreach(var pair in Scheme)Set(pair.Key,ColorOf(pair.Value[Dark?1:0]));
        Color accent;
        try{accent=ColorOf(s.Accent);}catch{accent=ColorOf("#F6B942");}
        accent.A=255;
        bool standard=accent==ColorOf("#F6B942")||accent==ColorOf("#3268E1");
        if(standard)accent=ColorOf(Dark?"#3B4441":"#285F9F");
        Accent=accent;
        var darkInk=ColorOf("#19170F");
        Set("Accent",accent);
        Set("OnAccent",Luminance(accent)>.20?darkInk:System.Windows.Media.Colors.White);
        var ink=accent;
        for(int i=0;i<20 && (Dark?Luminance(ink)<.45:Luminance(ink)>.139);i++)
            ink=Mix(ink,Dark?System.Windows.Media.Colors.White:System.Windows.Media.Colors.Black,.09);
        Set("AccentInk",ink);
        Set("Tint",Brush("Soft").Color);
        if(standard)Set("AccentInk",ColorOf(Dark?"#8EE5C2":"#235EA7"));
        Set("PowerOn",ColorOf(Dark?"#88E5C1":"#007957"));
        Set("PowerSlow",ColorOf(Dark?"#FFC18F":"#BD611A"));
        Set("PowerLost",ColorOf(Dark?"#FF6975":"#CC3549"));
        var gradient=new LinearGradientBrush(Mix(accent,System.Windows.Media.Colors.White,.17),Mix(accent,System.Windows.Media.Colors.Black,.13),65);
        var r=Application.Current.Resources;
        r["PrimaryFill"]=standard?(Dark?Shade("#474E4C","#303533",.1):Shade("#3269A9","#235791",.1)):gradient;
        r["SwitchFill"]=standard?(Dark?Shade("#307D59","#2A7452"):Shade("#3C78BD","#326CB0")):gradient;
        r["SwitchThumb"]=standard?System.Windows.Media.Brushes.White:Brush("OnAccent");
        r["ButtonFill"]=Dark?Shade("#1D201F","#161817",.18):Shade("#F0F4FA","#E9EEF7",.18);
        r["ButtonRim"]=Brush("Line");
        r["PageFill"]=Brush("Page");
        r["RailFill"]=Brush("Rail");
        r["CardFill"]=Dark?Shade("#D2222524","#DF0A0B0B",.13):Shade("#D5FFFFFF","#89F4F7FF",.2);
        r["CardRim"]=Dark?Shade("#414644","#141515",.1):Shade("#FFFFFF","#BDCBE1",.18);
        Set("Focus",Mix(Brush("Text").Color,ink,.78));
        Motion.Reduced=s.AnimationMode==2||s.AnimationMode==0&&!SystemParameters.ClientAreaAnimation;
    }
}

static class Motion
{
    // Sample at the display cadence. No polling timer runs between animations.
    static readonly int RefreshRate=DisplayRate();
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")]static extern int GetDeviceCaps(IntPtr dc,int capability);
    static int DisplayRate(){
        IntPtr dc=GetDC(IntPtr.Zero);
        if(dc==IntPtr.Zero)return 60;
        try{return Math.Min(240,Math.Max(60,GetDeviceCaps(dc,116)));}
        finally{ReleaseDC(IntPtr.Zero,dc);}
    }
    public static bool Reduced;
    public static bool Suspended;
    public static bool Enabled {get{return !Reduced&&!Suspended;}}
    public static void To(Animatable target,DependencyProperty property,double from,double to,double ms=180)
    {
        target.BeginAnimation(property,null);
        target.SetValue(property,to);
        if(!Enabled||Math.Abs(from-to)<.0001)return;
        target.BeginAnimation(property,Tween(from,to,ms));
    }
    public static void Tint(Animatable target,DependencyProperty property,Color to)
    {
        Color from=(Color)target.GetValue(property);
        target.BeginAnimation(property,null);target.SetValue(property,to);
        if(!Enabled||from==to)return;
        var animation=new ColorAnimation(from,to,TimeSpan.FromMilliseconds(245)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        target.BeginAnimation(property,animation);
    }
    static DoubleAnimation Tween(double from,double to,double ms)
    {
        var animation=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        return animation;
    }
    public static void Fade(UIElement element,double from=0,double to=1,double ms=170)
    {
        element.BeginAnimation(UIElement.OpacityProperty,null);
        element.Opacity=to;
        if(Enabled)element.BeginAnimation(UIElement.OpacityProperty,Tween(from,to,ms));
    }
    public static void Enter(FrameworkElement target,double x=0,double y=8)
    {
        if(!Enabled)return;
        Fade(target,.78,1,210);
        var offset=new TranslateTransform();
        target.RenderTransform=offset;
        To(offset,TranslateTransform.XProperty,x,0,235);
        To(offset,TranslateTransform.YProperty,y,0,235);
    }
    public static void RevealItem(FrameworkElement element,int order,bool tray=false)
    {
        if(Reduced||(!tray&&Suspended)||!element.IsEnabled)return;
        // Animate a separate transform so pointer feedback stays independent.
        var shift=new TranslateTransform();
        var scale=element.RenderTransform as ScaleTransform;
        var group=new TransformGroup();
        group.Children.Add(scale!=null&&!scale.IsFrozen?scale:new ScaleTransform());
        group.Children.Add(shift);
        element.RenderTransform=group;
        int index=Math.Max(0,Math.Min(5,order));
        shift.BeginAnimation(TranslateTransform.YProperty,Entrance(false,index));
        element.BeginAnimation(UIElement.OpacityProperty,Entrance(true,index));
    }
    static readonly DoubleAnimationUsingKeyFrames[,] entrances=new DoubleAnimationUsingKeyFrames[2,6];
    static DoubleAnimationUsingKeyFrames Entrance(bool opacity,int index)
    {
        int kind=opacity?1:0,delay=index*26,duration=opacity?185:235;
        double from=opacity?.24:6,to=opacity?1:0;
        if(entrances[kind,index]!=null)return entrances[kind,index];
        var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(delay>0)animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+duration)),
            new QuadraticEase{EasingMode=EasingMode.EaseOut}));
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        animation.Freeze();
        return entrances[kind,index]=animation;
    }
    public static void Clickable(Button button)
    {
        button.MouseEnter+=(o,e)=>Hover(button,true);
        button.MouseLeave+=(o,e)=>Hover(button,false);
        button.IsEnabledChanged+=(o,e)=>{if(!button.IsEnabled){Hover(button,false);Press(button,1);}};
        button.PreviewMouseLeftButtonDown+=(o,e)=>Press(button,.99);
        button.PreviewMouseLeftButtonUp+=(o,e)=>Press(button,1);
        button.LostMouseCapture+=(o,e)=>Press(button,1);
    }
    static void Hover(Button b,bool enter)
    {
        if(b.Template==null||!b.IsLoaded)return;
        var plate=b.Template.FindName("over",b) as Border;
        if(plate==null)return;
        double end=enter&&b.IsEnabled?1:0;
        if(plate.Opacity!=end||plate.HasAnimatedProperties)Fade(plate,plate.Opacity,end,enter?145:185);
    }
    static void Press(Button button,double to)
    {
        if(to!=1&&(!Enabled||!button.IsEnabled))return;
        var group=button.RenderTransform as TransformGroup;
        var t=group==null?button.RenderTransform as ScaleTransform:group.Children[0] as ScaleTransform;
        if(to==1&&(t==null||t.IsFrozen||t.ScaleX==1&&!t.HasAnimatedProperties))return;
        if(t==null||t.IsFrozen)button.RenderTransform=t=new ScaleTransform();
        To(t,ScaleTransform.ScaleXProperty,t.ScaleX,to,to==1?190:95);
        To(t,ScaleTransform.ScaleYProperty,t.ScaleY,to,to==1?190:95);
    }
}
