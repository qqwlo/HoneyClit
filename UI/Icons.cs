using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// All line icons share a 24-unit grid, round caps and a single optical stroke.
static class Icons
{
    static readonly Dictionary<string, Geometry> Shapes = new Dictionary<string, Geometry>();
    static void Add(string key, string path)
    {
        var g = Geometry.Parse(path);
        g.Freeze();
        Shapes.Add(key, g);
    }

    static Icons()
    {
        Add("tor","M11.5 4C11 2.8 10 2 9 1.5 M12.5 4C13.5 2.4 15 1.6 16.3 1.5 M12 4C11 8 3.6 9.2 3.6 14.5C3.6 19 7.3 22 12 22C16.7 22 20.4 19 20.4 14.5C20.4 9.2 13 8 12 4Z M12 5C12 10 7.7 10.5 7.7 15C7.7 18 9.6 20.4 12 22C14.4 20.4 16.3 18 16.3 15C16.3 10.5 12 10 12 5 M12 6V21");
        Add("smart","M5 19V17C5 11 12 13 12 7V4 M12 7C12 13 19 11 19 17V19 M2 16L5 19L8 16 M16 16L19 19L22 16 M9 5L12 2L15 5");
        Add("warp","M6 18H18A4 4 0 1 0 17.4 10A6.2 6.2 0 0 0 5.3 11A3.6 3.6 0 0 0 6 18Z");
        Add("subscriptions","M2 7L12 2 22 7 12 12Z M2 12L12 17 22 12 M2 17L12 22 22 17");
        Add("home", "M3 10.5L12 3 21 10.5V19Q21 21 19 21H14.7V14H9.3V21H5Q3 21 3 19Z");
        Add("servers", "M5 3H19Q21 3 21 5V9Q21 11 19 11H5Q3 11 3 9V5Q3 3 5 3Z M5 14H19Q21 14 21 16V19Q21 21 19 21H5Q3 21 3 19V16Q3 14 5 14Z M7 7H7.5 M7 17.5H7.5 M15 7H17 M15 17.5H17");
        Add("routes","M5 4H10A3.5 3.5 0 0 1 10 11H6.5A3.5 3.5 0 0 0 6.5 18H21 M17 14L21 18 17 22");
        Add("zapret", "M12 2.5C15 4.5 18 5.2 20 5.6V11Q20 18 12 21.5Q4 18 4 11V5.6Q8.5 4.8 12 2.5Z M13.5 7.5L9.5 12H14.5L10.5 16.5");
        Add("settings", "M10 2.5H14L14.9 5.2 17 6.4 19.8 5.9 21.8 9.3 19.8 11.3V13L21.7 15 19.7 18.4 17 17.7 14.9 18.9 14 21.5H10L9.1 18.9 7 17.7 4.3 18.4 2.3 15 4.2 13V11L2.2 9 4.2 5.6 7 6.4 9.1 5.2Z M15.3 12A3.3 3.3 0 1 1 8.7 12A3.3 3.3 0 1 1 15.3 12");
        Add("moon","M20.8 14.2A9 9 0 1 1 9.8 3.2A8 8 0 0 0 20.8 14.2Z");
        Add("sun","M16.4 12A4.4 4.4 0 1 1 7.6 12A4.4 4.4 0 1 1 16.4 12 M12 2V4 M12 20V22 M2 12H4 M20 12H22 M5 5L6.6 6.6 M17.4 17.4L19 19 M5 19L6.6 17.4 M17.4 6.6L19 5");
        Add("monitor","M4 4H20Q22 4 22 6V15Q22 17 20 17H4Q2 17 2 15V6Q2 4 4 4Z M12 17V21 M8 21H16");
        Add("globe","M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M3 12H21 M12 3Q4 12 12 21 M12 3Q20 12 12 21");
        Add("power","M12 2.5V12 M6.8 5.7A8.5 8.5 0 1 0 17.2 5.7");
        Add("plus","M5 12H19 M12 5V19");
        Add("minus","M5 12H19");
        Add("close","M5 5L19 19 M19 5L5 19");
        Add("maximize","M5 5H19V19H5Z");
        Add("restore","M5 8H16V19H5Z M8 8V5H19V16H16");
        Add("down","M12 3V21 M5 14L12 21 19 14");
        Add("up","M12 21V3 M5 10L12 3 19 10");
        Add("chevron","M9 5L16 12 9 19");
        Add("expand","M5 9L12 16 19 9");
        Add("back","M15 5L8 12 15 19");
        Add("right","M3 12H21 M14 5L21 12 14 19");
        Add("more","M5 12H5.5 M11.8 12H12.3 M18.5 12H19");
        Add("search","M17 10A7 7 0 1 1 3 10A7 7 0 1 1 17 10 M15 15L21 21");
        Add("check","M4 12L9 17 20 6");
        Add("checkCircle","M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M8 12L11 15 16 9");
        Add("info","M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 11V16 M12 7.7V8");
        Add("warning","M10.3 4Q12 1 13.7 4L22 18Q23.2 20.5 20.5 20.5H3.5Q.8 20.5 2 18Z M12 9V13 M12 16.4V16.6");
        Add("refresh","M20 9A8.5 8.5 0 0 0 5.3 6.5L3.2 9 M3.2 4V9H8.2 M4 15A8.5 8.5 0 0 0 18.7 17.5L20.8 15 M20.8 20V15H15.8");
        Add("clock","M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 7V12L15 14");
        Add("signal","M4 19V17 M9 19V13 M14 19V9 M19 19V5");
        Add("transfer","M7 19V5L3 9 M7 5L11 9 M17 5V19L13 15 M17 19L21 15");
        Add("lightning","M14 2L4 14H11L10 22 20 10H13Z");
        Add("star","M12 2.5L15 8.7 21.9 9.7 16.9 14.5 18.1 21.3 12 18 5.9 21.3 7.1 14.5 2.1 9.7 9 8.7Z");
        Add("pin","M12 22S4.5 15.5 4.5 9.5A7.5 7.5 0 1 1 19.5 9.5Q19.5 15.5 12 22Z M14.5 9.5A2.5 2.5 0 1 1 9.5 9.5A2.5 2.5 0 1 1 14.5 9.5");
        Add("link","M9 14.8L15 8.8 M10.5 6.5L12.7 4.3A5 5 0 0 1 19.7 11.3L17.5 13.5 M6.5 10.5L4.3 12.7A5 5 0 0 0 11.3 19.7L13.5 17.5");
        Add("clip","M9 5H6Q4 5 4 7V20Q4 22 6 22H18Q20 22 20 20V7Q20 5 18 5H15 M9 3H15V7H9Z M8 12H16 M8 16H13");
        Add("copy","M10 9H20V21H10Q8 21 8 19V11Q8 9 10 9Z M5 16H3V3H15V5");
        Add("edit","M4 15L16.2 2.8Q17 2 18 3L21 6Q22 7 21 8L9 20 3 21Z M14 5L19 10 M13 21H21");
        Add("delete","M3 6H21 M9 6V3H15V6 M5 6L6.2 20Q6.4 21 7.5 21H16.5Q17.6 21 17.8 20L19 6 M10 10V17 M14 10V17");
        Add("file","M5 3H14L19 8V21H5Z M14 3V8H19 M9 12H15 M9 16H14");
        Add("folder","M2 7Q2 5 4 5H9L11 7H20Q22 7 22 9V18Q22 20 20 20H4Q2 20 2 18Z M2 10H22");
        Add("filter","M3 6H10 M15 6H21 M3 18H6 M11 18H21 M3 12H14 M19 12H21 M10 4V8H14V4Z M6 16V20H10V16Z M14 10V14H18V10Z");
        Add("sort","M7 20V4L3 8 M7 4L11 8 M17 4V20L13 16 M17 20L21 16");
        Add("lock","M5 10H19V21H5Z M8 10V7A4 4 0 0 1 16 7V10 M12 14V17");
        Add("eye","M2 12Q12 -3 22 12Q12 27 2 12Z M15 12A3 3 0 1 0 9 12A3 3 0 1 0 15 12Z");
        Add("eyeOff","M3 3L21 21 M10 5Q17 4 22 12Q21 14 19 16 M6 7Q3 10 2 12Q8 21 16 18 M9 9Q7 15 15 15");
        Add("customize","M3 6H6 M10 6H21 M3 12H14 M18 12H21 M3 18H8 M12 18H21 M6 6a2 2 0 1 0 4 0a2 2 0 1 0 -4 0 M14 12a2 2 0 1 0 4 0a2 2 0 1 0 -4 0 M8 18a2 2 0 1 0 4 0a2 2 0 1 0 -4 0");
        Add("list","M4 6H5 M9 6H21 M4 12H5 M9 12H21 M4 18H5 M9 18H21");
        Add("app","M3 4H21V20H3Z M3 9H21 M7 6.5H7.2");
        Add("ip","M9 3L6 21 M17 3L14 21 M3 9H21 M3 15H21");
        Add("play","M6 4L20 12 6 20Z");
        Add("stop","M5 5H19V19H5Z");
        Add("external","M14 3H21V10 M21 3L11 13 M10 5H4V20H19V14");
        Add("key","M4 5H20Q22 5 22 7V17Q22 19 20 19H4Q2 19 2 17V7Q2 5 4 5Z M6 9H6.2 M10 9H10.2 M14 9H14.2 M18 9H18.2 M6 12H6.2 M10 12H10.2 M14 12H14.2 M18 12H18.2 M8 15H16");
    }

    public static Viewbox Make(string name, double size, string token = null, bool fill = false)
    {
        var line = new Path {
            Data = Shapes[name], StrokeThickness = name == "more" ? 3.5 : name == "signal" ? 2.6 : 1.85,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        };
        if (token != null) line.SetResourceReference(Shape.StrokeProperty, token);
        else line.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding {
            RelativeSource = System.Windows.Data.RelativeSource.Self, Path = new PropertyPath(TextElement.ForegroundProperty)
        });
        if (fill) line.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("Stroke") { Source = line });
        var box = new Canvas {Width=24, Height=24};
        box.Children.Add(line);
        return new Viewbox { Width=size, Height=size, Child=box, VerticalAlignment=VerticalAlignment.Center, IsHitTestVisible=false };
    }

    static readonly BitmapFrame[] brands=new BitmapFrame[2];
    static System.IO.Stream OpenBrand()
    {
        return typeof(Icons).Assembly.GetManifestResourceStream(Design.Dark?"Honey.ico":"Honey.Light.ico");
    }
    public static BitmapFrame Brand()
    {
        int index=Design.Dark?0:1;
        if(brands[index]==null){
            using(var stream=OpenBrand()){
                var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var frame=decoder.Frames[decoder.Frames.Count-1];
                frame.Freeze();brands[index]=frame;
            }
        }
        return brands[index];
    }
    public static System.Drawing.Icon TrayIcon()
    {
        using(var stream=OpenBrand())
        using(var icon=new System.Drawing.Icon(stream,System.Windows.Forms.SystemInformation.SmallIconSize))
            return (System.Drawing.Icon)icon.Clone();
    }
}
