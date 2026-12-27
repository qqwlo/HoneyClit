using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Microsoft.Win32;

static partial class Design
{
    public static bool Dark {get; private set;}
    public static Color Accent {get; private set;}
    static readonly string[] Fills={"#353535","#08775C","#2162D1","#6945C8","#B54E1B"};
    static readonly string[] Highlights={"#F1F4FA","#63E6BF","#87BFFF","#C5A3FF","#FFAE79"};
    public static Color Swatch(int i){return ColorOf(Dark?Highlights[i]:Fills[i]);}
    public static readonly FontFamily Face = new FontFamily("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
    static readonly Dictionary<string, SolidColorBrush> Colors = new Dictionary<string, SolidColorBrush>();
    static readonly Dictionary<string, string[]> Scheme = new Dictionary<string, string[]>
    {
        {"Page",new[]{"#E8EFF8","#060911"}},{"Rail",new[]{"#F7FAFF","#0D111B"}},
        {"Surface",new[]{"#FCFDFF","#181D29"}},{"Float",new[]{"#FFFFFF","#202533"}},
        {"Field",new[]{"#B3FFFFFF","#74060A13"}},{"Soft",new[]{"#16536684","#15D4E1FF"}},
        {"Line",new[]{"#36567092","#33CDDEFF"}},{"Divider",new[]{"#23516B91","#20CBDFFF"}},
        {"Text",new[]{"#121C30","#F6F8FF"}},{"Muted",new[]{"#41516B","#BECAE0"}},
        {"Hint",new[]{"#50607A","#A1AEC8"}},{"Track",new[]{"#828FA4","#535E73"}},
        {"Hover",new[]{"#12000000","#13FFFFFF"}},{"Press",new[]{"#25000000","#26FFFFFF"}},
        {"SwitchOn",new[]{"#828282","#606060"}},{"PowerRim",new[]{"#BFBFBF","#444444"}},{"PowerIdle",new[]{"#545454","#C0C0C0"}},
        {"PowerOn",new[]{"#02815C","#61E8AF"}},{"GraphGrid",new[]{"#30546D94","#36ADBEDB"}},
        {"Yellow",new[]{"#866600","#F3D658"}},{"Orange",new[]{"#B34D04","#FFA45D"}},
        {"MutedTint",new[]{"#E1E9F6","#283142"}},{"Good",new[]{"#006D50","#78EDBE"}},{"GoodTint",new[]{"#D2F6EA","#133B36"}},
        {"Danger",new[]{"#A5313A","#FFA0A8"}},{"DangerTint",new[]{"#F7DCE0","#442A30"}},
        {"DangerFill",new[]{"#BB343F","#B53840"}},
        {"Warning",new[]{"#8D4706","#FFCE8D"}},{"WarningTint",new[]{"#F5E3CC","#544032"}},
        {"Down",new[]{"#383838","#F2F2F2"}},{"DownTint",new[]{"#EAEAEA","#303030"}},
        {"Up",new[]{"#646464","#BABABA"}},{"UpTint",new[]{"#F1F1F1","#252525"}},
        {"Blue",new[]{"#383838","#DDDDDD"}},{"BlueTint",new[]{"#ECECEC","#303030"}},
        {"Scrim",new[]{"#56304462","#89010814"}}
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
        else if(b.Color!=c)b.Color=c;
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
        ApplyColors(s);
        ApplyMaterial(s,true);
        Set("PowerSlow",ColorOf(Dark?"#FFC18F":"#B65613"));
        Set("PowerLost",ColorOf(Dark?"#FF6975":"#CC3549"));
        var r=Application.Current.Resources;
        r["PowerFace"]=Dark?Shade("#3D495A","#111929",.3):Shade("#FFFFFF","#D9E5F4",.3);
        r["PowerBezel"]=Dark?Shade("#8897B2","#111522"):Shade("#BDCEE6","#FFFFFF");
        ApplyMotion(s);
    }
    public static void ApplyMotion(State s){
        Motion.Reduced=s.AnimationMode==2||s.AnimationMode==0&&!SystemParameters.ClientAreaAnimation;
        Motion.Speed=s.Tempo;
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
    static int speed=100;
    public static int Speed {
        get{return speed;}
        set{
            int next=Math.Max(60,Math.Min(150,value));
            if(speed==next)return;
            speed=next;
            Array.Clear(entrances,0,entrances.Length);
        }
    }
    public static TimeSpan Duration(double ms){return TimeSpan.FromMilliseconds(ms*100/speed);}
    public static void To(Animatable target,DependencyProperty property,double from,double to,double ms=180,bool clockTime=false)
    {
        target.BeginAnimation(property,null);
        target.SetValue(property,to);
        if(!Enabled||Math.Abs(from-to)<.0001)return;
        target.BeginAnimation(property,Tween(from,to,ms,clockTime));
    }
    public static void Tint(Animatable target,DependencyProperty property,Color to)
    {
        Color from=(Color)target.GetValue(property);
        target.BeginAnimation(property,null);target.SetValue(property,to);
        if(!Enabled||from==to)return;
        var animation=new ColorAnimation(from,to,Duration(270)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        target.BeginAnimation(property,animation);
    }
    static DoubleAnimation Tween(double from,double to,double ms,bool clockTime=false)
    {
        // The graph tracks an absolute sample interval. UI speed must not
        // stretch that interval past the next sample.
        var animation=new DoubleAnimation(from,to,clockTime?TimeSpan.FromMilliseconds(ms):Duration(ms))
        {
            EasingFunction=clockTime?null:new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        return animation;
    }
    public static void Fade(UIElement element,double from=0,double to=1,double ms=170)
    {
        element.BeginAnimation(UIElement.OpacityProperty,null);
        element.Opacity=to;
        if(Enabled&&Math.Abs(from-to)>.001)element.BeginAnimation(UIElement.OpacityProperty,Tween(from,to,ms));
    }
    public static void Exit(UIElement element,double ms,Action ended)
    {
        if(!Enabled){ended();return;}
        var animation=new DoubleAnimation(element.Opacity,0,Duration(ms)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
        };
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        animation.Completed+=(o,e)=>ended();
        element.BeginAnimation(UIElement.OpacityProperty,animation);
    }
    // Capture only this application's content, in memory, during an explicit
    // theme switch. Bound the transient GPU surface even on a 4K monitor.
    public static Image Still(FrameworkElement content){
        if(!Enabled||!content.IsVisible||content.ActualWidth<1||content.ActualHeight<1)return null;
        double scale=Math.Min(1,Math.Sqrt(1600000/(content.ActualWidth*content.ActualHeight)));
        try{
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth*scale),
                (int)Math.Ceiling(content.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(content);bitmap.Freeze();
            return new Image{Source=bitmap,Stretch=Stretch.Fill,IsHitTestVisible=false};
        }catch(InvalidOperationException){return null;}
        catch(System.Runtime.InteropServices.COMException){return null;}
    }
    public static void Enter(FrameworkElement target,double x=0,double y=8)
    {
        if(!Enabled)return;
        var offset=target.RenderTransform as TranslateTransform;
        bool continuing=offset!=null&&!offset.IsFrozen&&offset.HasAnimatedProperties&&(Math.Abs(offset.X)+Math.Abs(offset.Y)>.05);
        Fade(target,continuing?target.Opacity:.64,1,260);
        if(offset==null||offset.IsFrozen)target.RenderTransform=offset=new TranslateTransform();
        To(offset,TranslateTransform.XProperty,continuing?offset.X:x,0,325);
        To(offset,TranslateTransform.YProperty,continuing?offset.Y:y,0,325);
    }
    public static void RevealItem(FrameworkElement element,int order,bool tray=false)
    {
        if(Reduced||(!tray&&Suspended)||!element.IsEnabled)return;
        // Animate a separate transform so pointer feedback stays independent.
        var shift=new TranslateTransform();
        var old=element.RenderTransform as TransformGroup;
        var scale=old!=null&&old.Children.Count>0?old.Children[0] as ScaleTransform:element.RenderTransform as ScaleTransform;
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
        int kind=opacity?1:0,delay=index*17,duration=opacity?245:305;
        double from=opacity?.48:4,to=opacity?1:0;
        if(entrances[kind,index]!=null)return entrances[kind,index];
        var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(delay>0)animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(Duration(delay))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(Duration(delay+duration)),
            new CubicEase{EasingMode=EasingMode.EaseOut}));
        Timeline.SetDesiredFrameRate(animation,RefreshRate);
        animation.Freeze();
        return entrances[kind,index]=animation;
    }
    public static void Clickable(Button button)
    {
        button.MouseEnter+=(o,e)=>Hover(button,true);
        button.MouseLeave+=(o,e)=>Hover(button,false);
        button.IsEnabledChanged+=(o,e)=>{if(!button.IsEnabled){Hover(button,false);Press(button,1);}};
        button.PreviewMouseLeftButtonDown+=(o,e)=>Press(button,.982);
        button.PreviewMouseLeftButtonUp+=(o,e)=>Press(button,1);
        button.LostMouseCapture+=(o,e)=>Press(button,1);
    }
    static void Hover(Button b,bool enter)
    {
        if(b.Template==null||!b.IsLoaded)return;
        var plate=b.Template.FindName("over",b) as Border;
        if(plate==null)return;
        double end=enter&&b.IsEnabled?1:0;
        if(plate.Opacity!=end||plate.HasAnimatedProperties)Fade(plate,plate.Opacity,end,enter?180:265);
    }
    static void Press(Button button,double to)
    {
        if(to!=1&&(!Enabled||!button.IsEnabled))return;
        var group=button.RenderTransform as TransformGroup;
        var t=group==null?button.RenderTransform as ScaleTransform:group.Children[0] as ScaleTransform;
        if(to==1&&(t==null||t.IsFrozen||t.ScaleX==1&&!t.HasAnimatedProperties))return;
        if(t==null||t.IsFrozen)button.RenderTransform=t=new ScaleTransform();
        To(t,ScaleTransform.ScaleXProperty,t.ScaleX,to,to==1?265:135);
        To(t,ScaleTransform.ScaleYProperty,t.ScaleY,to,to==1?265:135);
    }
}
