using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

// Visual children only. The existing button owns focus, commands and input.
sealed class PowerFace : Grid
{
    public readonly Border Ring;
    public PowerFace(SolidColorBrush ink)
    {
        IsHitTestVisible=false;
        var round=new CornerRadius(80);
        Children.Add(new Border{CornerRadius=round,Background=Design.Paint("PowerBezel"),
            Effect=new DropShadowEffect{BlurRadius=6,ShadowDepth=2,Direction=270,Opacity=.28}});
        Children.Add(new Border{Margin=new Thickness(1.5),CornerRadius=round,
            BorderThickness=new Thickness(1),BorderBrush=Design.Brush("PowerRim"),Background=Design.Paint("PowerFace")});
        var halo=new RadialGradientBrush();
        halo.GradientStops.Add(new GradientStop(Colors.White,0));
        halo.GradientStops.Add(new GradientStop(Colors.Transparent,.68));
        halo.GradientStops.Add(new GradientStop(Colors.White,1));
        halo.Freeze();
        Ring=new Border{Margin=new Thickness(2),CornerRadius=round,Opacity=0,
            BorderThickness=new Thickness(1.45),BorderBrush=ink,
            Child=new Border{CornerRadius=round,Background=ink,Opacity=.105,OpacityMask=halo}};
        Children.Add(Ring);
        Children.Add(Icons.Make("power",27));
    }
}
