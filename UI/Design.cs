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
    static readonly string[] Fills={"#353535","#126344","#225FA6","#6845A3","#964023"};
    static readonly string[] Highlights={"#EAEAEA","#7FE0B2","#91C4FF","#CCAAFF","#FFAD86"};
    public static Color Swatch(int i){return ColorOf(Dark?Highlights[i]:Fills[i]);}
    public static readonly FontFamily Face = new FontFamily("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
    static readonly Dictionary<string, SolidColorBrush> Colors = new Dictionary<string, SolidColorBrush>();
    static readonly Dictionary<string, string[]> Scheme = new Dictionary<string, string[]>
    {
        {"Page",new[]{"#EAEAEA","#020202"}},{"Rail",new[]{"#FFFFFF","#060606"}},
        {"Surface",new[]{"#FFFFFF","#161616"}},{"Float",new[]{"#FFFFFF","#202020"}},
        {"Field",new[]{"#FBFBFB","#101010"}},{"Soft",new[]{"#EBEBEB","#242424"}},
        {"Line",new[]{"#DADADA","#363636"}},{"Divider",new[]{"#E3E3E3","#303030"}},
        {"Text",new[]{"#212121","#F4F4F4"}},{"Muted",new[]{"#404040","#CDCDCD"}},
        {"Hint",new[]{"#595959","#AAAAAA"}},{"Track",new[]{"#C1C1C1","#343434"}},
        {"Hover",new[]{"#12000000","#13FFFFFF"}},{"Press",new[]{"#25000000","#26FFFFFF"}},
        {"SwitchOn",new[]{"#828282","#606060"}},{"PowerRim",new[]{"#BFBFBF","#444444"}},{"PowerIdle",new[]{"#545454","#C0C0C0"}},
        {"PowerOn",new[]{"#16821B","#8EF28A"}},{"GraphGrid",new[]{"#D1D1D1","#505050"}},
        {"Yellow",new[]{"#866600","#F3D658"}},{"Orange",new[]{"#B34D04","#FFA45D"}},
        {"MutedTint",new[]{"#EEEEEE","#292929"}},{"Good",new[]{"#107B19","#94EF90"}},{"GoodTint",new[]{"#E5F6E4","#162819"}},
        {"Danger",new[]{"#A5313A","#FFA0A8"}},{"DangerTint",new[]{"#F7DCE0","#442A30"}},
        {"DangerFill",new[]{"#BB343F","#B53840"}},
        {"Warning",new[]{"#8D4706","#FFCE8D"}},{"WarningTint",new[]{"#F5E3CC","#544032"}},
        {"Down",new[]{"#383838","#F2F2F2"}},{"DownTint",new[]{"#EAEAEA","#303030"}},
        {"Up",new[]{"#646464","#BABABA"}},{"UpTint",new[]{"#F1F1F1","#252525"}},
        {"Blue",new[]{"#383838","#DDDDDD"}},{"BlueTint",new[]{"#ECECEC","#303030"}},
        {"Scrim",new[]{"#64000000","#99000000"}}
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
    // The tray uses the AMOLED surface in both app themes.
    internal static Brush TrayBrush(string key){
        var b=new SolidColorBrush(ColorOf(Scheme[key][1]));b.Freeze();return b;
    }
    internal static readonly Brush TraySurface=Shade("#1C1C1C","#101010",.18);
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
        try{systemDark=s.Theme==0&&Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;}
        catch{}
        Dark=s.Theme==1||s.Theme==0&&systemDark;
        foreach(var pair in Scheme)Set(pair.Key,ColorOf(pair.Value[Dark?1:0]));
        int palette=s.Palette;
        Accent=ColorOf(palette==0&&Dark?"#3D3D3D":Fills[palette]);
        Set("Accent",Accent);
        Set("OnAccent",System.Windows.Media.Colors.White);
        Set("AccentInk",palette==0?Brush("Text").Color:Swatch(palette));
        Set("Tint",palette==0?Brush("Soft").Color:Mix(Brush("Surface").Color,Swatch(palette),Dark?.15:.10));
        if(palette!=0){
            Set("SwitchOn",Accent);
            Set("Down",Swatch(palette));
        }
        Set("PowerSlow",ColorOf(Dark?"#FFC18F":"#B65613"));
        Set("PowerLost",ColorOf(Dark?"#FF6975":"#CC3549"));
        var r=Application.Current.Resources;
        r["PrimaryFill"]=palette!=0?(Brush)Brush("Accent"):Dark?Shade("#474747","#333333",.16):Shade("#404040","#303030",.12);
        r["SwitchFill"]=Brush("SwitchOn");
        r["SwitchThumb"]=System.Windows.Media.Brushes.White;
        r["ButtonFill"]=Dark?Shade("#292929","#212121"):Shade("#F1F1F1","#E6E6E6");
        r["ButtonRim"]=Brush("Line");
        r["PageFill"]=Brush("Page");
        r["RailFill"]=Brush("Rail");
        r["CardFill"]=Dark?Shade("#191919","#0E0E0E",.12):Shade("#FFFFFF","#FCFCFC",.15);
        r["CardRim"]=Dark?(Brush)Shade("#393939","#232323",.2):Brush("Line");
        r["PowerFace"]=Dark?Shade("#303030","#1D1D1D",.35):Shade("#F9F9F9","#DCDCDC",.35);
        r["PowerBezel"]=Dark?Shade("#494949","#101010"):Shade("#C9C9C9","#FFFFFF");
        Color focus=palette==0?Brush("Muted").Color:Swatch(palette);
        if(!string.IsNullOrEmpty(s.Accent)&&s.Accent!="#F6B942"&&s.Accent!="#3268E1")try{
            var custom=ColorOf(s.Accent);custom.A=255;
            if(Dark?Luminance(custom)>.32:Luminance(custom)<.2)focus=custom;
        }catch(FormatException){}catch(NotSupportedException){}
        Set("Focus",focus);
        ApplyMotion(s);
    }
    public static void ApplyMotion(State s){Motion.Reduced=s.AnimationMode==2||s.AnimationMode==0&&!SystemParameters.ClientAreaAnimation;}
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
        var animation=new ColorAnimation(from,to,TimeSpan.FromMilliseconds(215)){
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
