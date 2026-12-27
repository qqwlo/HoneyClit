using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

static partial class Design
{
    static Color Alpha(Color c,double a){c.A=(byte)Math.Round(Math.Min(1,Math.Max(0,a))*255);return c;}
    static LinearGradientBrush Blend(Color a,Color b,double x=.2){
        var brush=new LinearGradientBrush(a,b,new Point(x,0),new Point(1-x,1));
        brush.Freeze();return brush;
    }
    public static Color Contrast(Color c){
        return Luminance(c)>.179?System.Windows.Media.Colors.Black:System.Windows.Media.Colors.White;
    }
    // Preserve the picked hue while keeping fine lines legible on either surface.
    public static Color Legible(Color c){
        var goal=Dark?System.Windows.Media.Colors.White:System.Windows.Media.Colors.Black;
        for(int i=0;i<20&&(Dark?Luminance(c)<.43:Luminance(c)>.14);i++)c=Mix(c,goal,.09);
        return c;
    }
    public static Color Ambient(AppearanceSettings s){
        if(AppearanceSettings.IsHex(s.AmbientColor))return ColorOf(s.AmbientColor);
        if(AppearanceSettings.IsHex(s.CustomAccent))return ColorOf(s.CustomAccent);
        return ColorOf(s.Palette==0?"#5588FA":Fills[s.Palette]);
    }
    public static void ApplyColors(AppearanceSettings s){
        bool custom=AppearanceSettings.IsHex(s.CustomAccent);
        bool graphite=!custom&&s.Palette==0;
        var white=System.Windows.Media.Colors.White;
        var black=System.Windows.Media.Colors.Black;
        Accent=custom?ColorOf(s.CustomAccent):ColorOf(graphite&&Dark?"#3D3D3D":Fills[s.Palette]);
        Color ink=custom?Legible(Accent):graphite?Brush("Text").Color:Swatch(s.Palette);
        Color fill=custom?Accent:!Dark?Accent:graphite?ColorOf("#E6EBF5"):ink;
        Color text=Contrast(fill);
        var light=text==white;
        var highlight=Mix(fill,white,light?.025:.16);
        var baseColor=Mix(fill,black,light?.15:.04);
        if(Contrast(highlight)!=text)highlight=fill;
        if(Contrast(baseColor)!=text)baseColor=fill;
        Set("Accent",Accent);Set("AccentInk",ink);Set("OnAccent",text);
        Set("Focus",AppearanceSettings.IsHex(s.Accent)?Legible(ColorOf(s.Accent)):ink);
        Set("Down",AppearanceSettings.IsHex(s.ChartDown)?Legible(ColorOf(s.ChartDown)):ink);
        Set("Up",AppearanceSettings.IsHex(s.ChartUp)?Legible(ColorOf(s.ChartUp)):ColorOf(Dark?"#94ACDA":"#536589"));
        Set("Tint",Alpha(ink,Dark?.15:.105));
        Set("SwitchOn",graphite?ColorOf(Dark?"#6984AF":"#465F82"):Dark?Mix(ink,black,.33):Legible(fill));
        var r=Application.Current.Resources;
        r["PrimaryFill"]=Blend(highlight,baseColor);
        r["PrimaryRim"]=Blend(Alpha(white,.42),Alpha(white,.10));
        r["SwitchFill"]=Blend(Mix(Brush("SwitchOn").Color,white,.10),Brush("SwitchOn").Color);
        r["SwitchThumb"]=Brushes.White;
        r["SelectedFill"]=Blend(Alpha(ink,Dark?.23:.16),Alpha(ink,Dark?.11:.055));
        r["SelectedRim"]=Blend(Alpha(ink,Dark?.40:.22),Alpha(ink,.07));
    }
    public static void ApplyMaterial(AppearanceSettings s,bool redrawBackdrop){
        var r=Application.Current.Resources;
        double glass=s.Glass/100.0;
        var white=System.Windows.Media.Colors.White;
        var shade=ColorOf("#426087");
        var top=Dark?ColorOf("#252C3B"):white;
        var bottom=Dark?ColorOf("#0B101B"):ColorOf("#F7FAFF");
        bool black=Dark&&s.Backdrop==2;
        if(black){top=ColorOf("#1F2024");bottom=ColorOf("#101114");}
        if(redrawBackdrop){
            var background=Wallpaper(s.Backdrop,Ambient(s),s.Glow);
            r["PageFill"]=background;
            r["Frost"]=s.Backdrop==2||s.Glow==0?(ImageSource)null:Frost(background);
        }
        r["RailFill"]=Blend(Alpha(Dark?(black?ColorOf("#101012"):ColorOf("#101622")):white,1-glass*.44),
                              Alpha(Dark?(black?ColorOf("#050506"):ColorOf("#080E1B")):ColorOf("#F1F6FF"),1-glass*.62));
        r["CardFill"]=Blend(Alpha(top,1-glass*.78),Alpha(bottom,1-glass*.57),.08);
        r["CardRim"]=Rim(glass);
        r["PaneFill"]=Blend(Alpha(Dark?ColorOf("#272F40"):white,1-glass*.14),Alpha(Dark?ColorOf("#101725"):ColorOf("#F1F5FD"),1-glass*.09));
        r["ButtonFill"]=Blend(Alpha(Dark?ColorOf("#49556C"):white,1-glass*.69),
            Alpha(Dark?ColorOf("#252C3C"):ColorOf("#DCE7F5"),1-glass*.45));
        r["ButtonRim"]=Blend(Alpha(white,Dark?.28:.94),Alpha(Dark?white:shade,Dark?.09:.21));
        r["ControlFill"]=Blend(Alpha(Dark?ColorOf("#525E74"):white,1-glass*.35),Alpha(Dark?ColorOf("#333F53"):white,1-glass*.17));
        r["CardCorner"]=new CornerRadius(s.Curve);
        r["ButtonCorner"]=new CornerRadius(s.ButtonCurve);
    }
    // Only the static wallpaper needs blurring. Share a small texture across
    // cards; scrolling text, typing and graph updates never regenerate it.
    static ImageSource Frost(Brush wallpaper){
        const int w=240,h=144;
        var image=new DrawingVisual{Effect=new BlurEffect{Radius=8,RenderingBias=RenderingBias.Performance}};
        using(var dc=image.RenderOpen())dc.DrawRectangle(wallpaper,null,new Rect(-6,-4,w+12,h+8));
        var scene=new ContainerVisual();scene.Children.Add(image);
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bitmap.Render(scene);bitmap.Freeze();
        return bitmap;
    }
    static Brush Rim(double glass){
        var shine=new LinearGradientBrush{StartPoint=new Point(.18,0),EndPoint=new Point(.82,1)};
        var c=System.Windows.Media.Colors.White;
        var b=Dark?c:ColorOf("#5B739C");
        shine.GradientStops.Add(new GradientStop(Alpha(c,Dark?.14+.26*glass:.97),0));
        shine.GradientStops.Add(new GradientStop(Alpha(b,Dark?.10:.17),.47));
        shine.GradientStops.Add(new GradientStop(Alpha(b,Dark?.18:.23),1));
        shine.Freeze();return shine;
    }

    // One static drawing for the whole window. The sidebar, sheets and buttons
    // above it have their own alpha, so text and glyphs remain fully opaque.
    static readonly Rect canvas=new Rect(0,0,1000,600);
    static Geometry Shape(string path){
        var g=Geometry.Parse(path);g.Freeze();return g;
    }
    static readonly Geometry Sweep=Shape("M0,570 C250,515 373,292 612,258 C815,229 907,160 1000,16 L1000,600 0,600 Z");
    static readonly Geometry Crest=Shape("M480,0 C615,124 747,151 901,109 C945,97 981,73 1000,57 L1000,0 Z");
    static readonly Geometry Fold=Shape("M0,437 C219,291 368,269 538,406 C760,583 863,458 1000,304 L1000,600 0,600 Z");
    static void Glow(DrawingContext dc,Color ink,double x,double y,double radiusX,double radiusY,double opacity){
        var point=new Point(x,y);
        var g=new RadialGradientBrush{Center=point,GradientOrigin=point,RadiusX=radiusX,RadiusY=radiusY};
        g.GradientStops.Add(new GradientStop(Alpha(ink,opacity),0));
        g.GradientStops.Add(new GradientStop(Alpha(ink,opacity*.38),.53));
        g.GradientStops.Add(new GradientStop(Alpha(ink,0),1));
        dc.DrawRectangle(g,null,canvas);
    }
    static void Veil(DrawingContext dc,Geometry shape,Color c,double x,double y,double opacity){
        var origin=new Point(x,y);
        var g=new RadialGradientBrush(Alpha(c,opacity),Alpha(c,0)){Center=origin,GradientOrigin=origin,RadiusX=.66,RadiusY=.75};
        dc.DrawGeometry(g,new Pen(g,.85),shape);
    }
    public static Brush Wallpaper(int style,Color tint,int strength){
        if(style==2||strength<=0)return new SolidColorBrush(ColorOf(Dark?"#000000":"#E9EFF7"));
        var drawing=new DrawingGroup{ClipGeometry=new RectangleGeometry(canvas)};
        double amount=strength/100.0;
        var a=Mix(tint,ColorOf("#7695FF"),.18);
        var b=Mix(tint,ColorOf("#51E9E5"),.76);
        var c=Mix(tint,ColorOf("#BC7DFF"),.72);
        using(var dc=drawing.Open()){
            dc.DrawRectangle(Dark?Shade("#090E18","#03060E"):Shade("#EDF4FF","#E0EAF6"),null,canvas);
            Glow(dc,a,.16,.28,.46,.74,amount*(Dark?.41:.52));
            Glow(dc,c,.88,.12,.43,.63,amount*(Dark?.52:.47));
            Glow(dc,b,.64,.99,.59,.63,amount*(Dark?.28:.44));
            Glow(dc,a,.93,.72,.28,.48,amount*.31);
            if(style==0){
                Veil(dc,Sweep,b,.88,.30,amount*(Dark?.25:.41));
                Veil(dc,Crest,Mix(a,System.Windows.Media.Colors.White,.50),.71,.89,amount*(Dark?.33:.56));
                Veil(dc,Fold,Mix(c,a,.56),.21,.06,amount*.38);
            }
        }
        var brush=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=canvas,Stretch=Stretch.Fill};
        brush.Freeze();return brush;
    }
}

sealed class GlassPane : Border
{
    static readonly DependencyProperty FrostProperty=DependencyProperty.Register("Frost",typeof(ImageSource),typeof(GlassPane),
        new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    readonly ImageBrush lens=new ImageBrush{Stretch=Stretch.Fill};
    FrameworkElement frame;
    public GlassPane(){
        SetResourceReference(FrostProperty,"Frost");
        Loaded+=(o,e)=>{
            var window=Window.GetWindow(this);
            frame=window==null?null:window.Content as FrameworkElement;
            if(frame==null)return;
            frame.SizeChanged+=QueueSync;
            QueueSync(null,null);
        };
        SizeChanged+=QueueSync;
        Unloaded+=(o,e)=>{
            if(frame!=null)frame.SizeChanged-=QueueSync;
            frame=null;LayoutUpdated-=Sync;
        };
    }
    void QueueSync(object sender,SizeChangedEventArgs e){
        if(frame==null)return;
        Sync(null,null);
        LayoutUpdated+=Sync;
    }
    void Sync(object sender,EventArgs e){
        LayoutUpdated-=Sync;
        if(frame==null||!frame.IsAncestorOf(this)||frame.ActualWidth<=0||frame.ActualHeight<=0||ActualWidth<2||ActualHeight<2)return;
        var p=TranslatePoint(new Point(),frame);
        lens.Viewbox=new Rect(p.X/frame.ActualWidth,p.Y/frame.ActualHeight,ActualWidth/frame.ActualWidth,ActualHeight/frame.ActualHeight);
    }
    protected override void OnRender(DrawingContext dc){
        lens.ImageSource=GetValue(FrostProperty) as ImageSource;
        if(lens.ImageSource!=null)dc.DrawRoundedRectangle(lens,null,new Rect(RenderSize),CornerRadius.TopLeft,CornerRadius.TopLeft);
        base.OnRender(dc);
    }
}
