using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

sealed class CountryBackdrop : Grid
{
    readonly Border picture;
    readonly Canvas layer;
    readonly BlurEffect blur=new BlurEffect{KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Quality};
    string country;
    bool showPortrait;
    readonly Brush flagMask=FadeMask(true,0,0,.08,44,.20,190,.32,255,1,255);
    static readonly ImageBrush[] artwork=new ImageBrush[2];

    static ImageBrush Russia()
    {
        int index=Design.Dark?1:0;
        if(artwork[index]!=null)return artwork[index];
        using(var stream=typeof(CountryBackdrop).Assembly.GetManifestResourceStream(Design.Dark?"Russia.Dark.png":"Russia.Light.png")){
            var image=new BitmapImage();
            image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();
            image.Freeze();
            var brush=new ImageBrush(image);
            brush.Freeze();
            return artwork[index]=brush;
        }
    }

    static LinearGradientBrush FadeMask(bool horizontal,params double[] stops)
    {
        var mask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=horizontal?new Point(1,0):new Point(0,1)};
        for(int i=0;i<stops.Length;i+=2)
            mask.GradientStops.Add(new GradientStop(Color.FromArgb((byte)stops[i+1],255,255,255),stops[i]));
        return mask;
    }

    public CountryBackdrop()
    {
        IsHitTestVisible=false;
        ClipToBounds=true;
        HorizontalAlignment=HorizontalAlignment.Right;
        layer=new Canvas{Opacity=0,ClipToBounds=true};
        Children.Add(layer);
        picture=new Border{Effect=blur,OpacityMask=flagMask};
        layer.Children.Add(picture);
        SizeChanged+=(o,e)=>Fit();
        RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
    }

    void SetMask(bool portrait)
    {
            if(portrait){
                OpacityMask=null;
                layer.OpacityMask=FadeMask(false,0,0,.12,255,.78,255,.915,116,1,0);
                picture.OpacityMask=FadeMask(true,0,0,.21,255,.85,255,1,0);
                picture.Effect=null;
                return;
            }
            picture.Effect=blur;
            picture.OpacityMask=flagMask;
            var x=FadeMask(true,0,0,.18,22,.37,115,.55,212,.76,250,.88,255,1,235);
            var y=FadeMask(false,.16,0,.23,55,.32,222,.42,255,.72,255,.87,172,1,0);
            x.MappingMode=y.MappingMode=BrushMappingMode.Absolute;
            x.EndPoint=new Point(ActualWidth,0);
            y.EndPoint=new Point(0,ActualHeight);
            x.Freeze();y.Freeze();
            OpacityMask=x;layer.OpacityMask=y;
    }

    void Fit()
    {
        var fill=picture.Background as ImageBrush;
        if(fill==null||ActualHeight<=0||ActualWidth<=0)return;
        double ratio=fill.ImageSource.Width/fill.ImageSource.Height;
        SetMask(showPortrait);
        if(showPortrait){
            double height=Math.Min(ActualHeight*.75,ActualWidth*.92/ratio);
            picture.Width=height*ratio;picture.Height=height;
            Canvas.SetLeft(picture,ActualWidth-picture.Width);
            Canvas.SetTop(picture,ActualHeight*.96-height);
            return;
        }
        double h=Math.Max(ActualHeight*.81,ActualWidth*.86/ratio);
        // Keep the centre of round emblems and the crossing of Nordic flags visible.
        double anchor=.5,focus=.70;
        switch(country){
            case "US":anchor=.4;focus=.78;h=ActualHeight*.92;break;
            case "FR":case "IT":case "IE":case "BE":case "RO":case "TD":case "ML":case "CI":
                focus=.55;break;
            case "SE":case "FI":case "NO":case "DK":case "IS":case "FO":case "AX":
                anchor=.36;focus=.61;break;
        }
        double w=h*ratio;
        picture.Width=w;picture.Height=h;
        Canvas.SetLeft(picture,Math.Max(ActualWidth-w+2,ActualWidth*focus-w*anchor));
        Canvas.SetTop(picture,ActualHeight*.555-h/2);
        blur.Radius=Math.Min(20,ActualHeight*(country=="US"?.025:.060));
    }

    public void SetCountry(string code,int style=0)
    {
        code=style==2||String.IsNullOrEmpty(code)?null:code;
        bool portrait=code=="RU"&&style==0;
        if(country==code&&showPortrait==portrait)return;
        showPortrait=portrait;
        country=code;
        var source=portrait?Russia():Countries.FlagBrush(code);
        if(source==null){
            Motion.Fade(layer,layer.Opacity,0,220);
            return;
        }
        picture.Background=source;
        Fit();
        Motion.Fade(layer,0,portrait?1:Design.Dark?.89:.78,240);
    }
}
