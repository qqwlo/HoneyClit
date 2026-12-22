using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

// Compile the supplied Earth mark using WPF's path geometry parser. Only the
// local gradients and geometry of this SVG are used, with no external assets.
static class Brand
{
    static readonly XNamespace Svg="http://www.w3.org/2000/svg";
    static readonly int[] Sizes={16,20,24,32,40,48,64,96,128,256};
    static readonly Dictionary<string,string> Light=new Dictionary<string,string>{
        {"#292F3C","#FFFFFF"},{"#11141C","#CAD7E8"},{"#38404E","#ABBBD1"},
        {"#060911","#8295AD"},{"#111620","#F4F8FF"},
        {"#293C55","#E7F5FF"},{"#1B2A40","#BDD9F3"},{"#111927","#8BB6DF"},
        {"#B0C7E4","#4879BB"},{"#84A4CC","#2D5E9D"},{"#5877A2","#183F75"},
        {"#9BB9DB","#7A9FD2"},{"#405C80","#5276A9"},{"#6986A8","#6087B3"}
    };
    static double Num(XElement e,string key,double fallback=0){
        var a=e.Attribute(key);
        return a==null?fallback:double.Parse(a.Value,CultureInfo.InvariantCulture);
    }
    static Point Position(XElement e,string x,string y){return new Point(Num(e,x),Num(e,y));}
    static Color ColorFor(string value,bool light){
        string themed;
        if(light&&Light.TryGetValue(value,out themed))value=themed;
        return (Color)ColorConverter.ConvertFromString(value);
    }
    static BitmapSource Render(XElement root,bool light){
        var palette=new Dictionary<string,Brush>();
        var defs=root.Element(Svg+"defs");
        foreach(var element in defs.Elements()){
            GradientBrush gradient;
            if(element.Name.LocalName=="linearGradient")
                gradient=new LinearGradientBrush{StartPoint=Position(element,"x1","y1"),EndPoint=Position(element,"x2","y2")};
            else if(element.Name.LocalName=="radialGradient"){
                var p=Position(element,"cx","cy");
                gradient=new RadialGradientBrush{Center=p,GradientOrigin=p,RadiusX=Num(element,"r"),RadiusY=Num(element,"r")};
            }else continue;
            gradient.MappingMode=BrushMappingMode.Absolute;
            foreach(var stop in element.Elements(Svg+"stop"))
                gradient.GradientStops.Add(new GradientStop(ColorFor((string)stop.Attribute("stop-color"),light),Num(stop,"offset")));
            palette.Add("url(#"+(string)element.Attribute("id")+")",gradient);
        }
        Func<string,Brush> paint=value=>value==null||value=="none"?null:
            palette.ContainsKey(value)?palette[value]:new SolidColorBrush(ColorFor(value,light));
        var disk=defs.Element(Svg+"clipPath").Element(Svg+"circle");
        var clip=new EllipseGeometry(Position(disk,"cx","cy"),Num(disk,"r"),Num(disk,"r"));
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.PushTransform(new ScaleTransform(2,2));
            foreach(var item in root.Descendants()){
                if(item.Ancestors(Svg+"defs").Any())continue;
                Geometry geometry;
                switch(item.Name.LocalName){
                    case "rect":geometry=new RectangleGeometry(new Rect(Num(item,"x"),Num(item,"y"),Num(item,"width"),Num(item,"height")),Num(item,"rx"),Num(item,"rx"));break;
                    case "circle":geometry=new EllipseGeometry(Position(item,"cx","cy"),Num(item,"r"),Num(item,"r"));break;
                    case "ellipse":geometry=new EllipseGeometry(Position(item,"cx","cy"),Num(item,"rx"),Num(item,"ry"));break;
                    case "path":geometry=Geometry.Parse((string)item.Attribute("d"));break;
                    default:continue;
                }
                bool clipped=item.Ancestors().Any(x=>x.Attribute("clip-path")!=null);
                if(clipped)dc.PushClip(clip);
                var fill=paint((string)(item.Attribute("fill")??item.Parent.Attribute("fill")));
                var stroke=paint((string)(item.Attribute("stroke")??item.Parent.Attribute("stroke")));
                dc.PushOpacity(Num(item,"opacity",1)*Num(item.Parent,"stroke-opacity",1));
                dc.DrawGeometry(fill,stroke==null?null:new Pen(stroke,Num(item,"stroke-width",Num(item.Parent,"stroke-width",1))),geometry);
                dc.Pop();
                if(clipped)dc.Pop();
            }
            dc.Pop();
        }
        var image=new RenderTargetBitmap(512,512,96,96,PixelFormats.Pbgra32);
        image.Render(visual);image.Freeze();return image;
    }
    static byte[] Frame(BitmapSource source,int size){
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        using(var dc=visual.RenderOpen())dc.DrawImage(source,new Rect(0,0,size,size));
        var image=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);image.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var buffer=new MemoryStream()){png.Save(buffer);return buffer.ToArray();}
    }
    static void WriteIcon(string fileName,BitmapSource image){
        var frames=Sizes.Select(n=>Frame(image,n)).ToArray();
        using(var file=new BinaryWriter(File.Create(fileName))){
            file.Write((short)0);file.Write((short)1);file.Write((short)frames.Length);
            int offset=6+16*frames.Length;
            for(int i=0;i<frames.Length;i++){
                byte n=(byte)(Sizes[i]%256);
                file.Write(n);file.Write(n);file.Write((short)0);file.Write((short)1);file.Write((short)32);
                file.Write(frames[i].Length);file.Write(offset);offset+=frames[i].Length;
            }
            foreach(var bytes in frames)file.Write(bytes);
        }
    }
    [STAThread] static void Main(){
        using(var reader=XmlReader.Create("UI/Honey-Clit-Earth.svg",new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null})){
            var root=XElement.Load(reader);
            if((string)root.Attribute("viewBox")!="0 0 256 256")throw new InvalidDataException();
            WriteIcon("Honey.ico",Render(root,false));WriteIcon("UI/Honey.Light.ico",Render(root,true));
        }
    }
}
