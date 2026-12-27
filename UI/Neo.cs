using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Shell
{
    static Grid Card(UIElement child,double x=22,double y=16)
    {
        var g=new Grid();
        var pane=At(g,new GlassPane{Padding=Pad(x,y),Child=child,BorderThickness=new Thickness(1)});
        pane.SetResourceReference(Border.CornerRadiusProperty,"CardCorner");
        pane.SetResourceReference(Border.BackgroundProperty,"CardFill");
        pane.SetResourceReference(Border.BorderBrushProperty,"CardRim");
        return g;
    }
    static FrameworkElement MiniIcon(string icon){return Icons.Make(icon,18,"Muted");}
    static Button Link(string label,Action click)
    {
        var b=Btn(label,click,null,"Flat");
        b.Padding=Pad(3,0);b.Height=29;b.FontSize=12;b.Foreground=Ink("AccentInk");return b;
    }
    static Button Small(string label,Action click,bool primary=false)
    {
        var b=Btn(label,click,null,primary?"Primary":"Button");
        b.Height=32;b.FontSize=12;b.Padding=Pad(13,0);b.Tag=null;
        if(!primary){b.Background=Ink("Soft");b.Foreground=Ink("Muted");}
        return b;
    }
    static Button MainButton(string label,Action click)
    {
        var b=Btn(label,click,null,"Primary");b.MinWidth=176;b.Height=40;return b;
    }
    static Grid Twin(Grid left,Grid first,Grid second)
    {
        var body=Cols(-2.31,21,-1);
        body.ColumnDefinitions[2].MinWidth=236;
        At(body,left);var side=At(body,Rows(-.97,19,-1),2);
        At(side,first);At(side,second,0,2);
        return body;
    }
    static Border Chip(string label,string color="Good")
    {
        var b=Surface(H(Gap(new Border{Height=7,Width=7,CornerRadius=new CornerRadius(4),Background=Ink(color)},0,0,6),
            Txt(label,11.5,color,true)),0,14,color=="Muted"?"Soft":color+"Tint",null);
        b.VerticalAlignment=VerticalAlignment.Center;b.HorizontalAlignment=HorizontalAlignment.Left;
        b.Padding=Pad(10,5);return b;
    }
    static string When(DateTime value)
    {
        if(value==DateTime.MinValue)return "—";
        int days=(value.Date-DateTime.Today).Days;
        return (Math.Abs(days)<=1?T(days==0?"today":days>0?"tomorrow":"yesterday"):value.ToString("d",Words.Culture))+", "+value.ToString("HH:mm");
    }
}
