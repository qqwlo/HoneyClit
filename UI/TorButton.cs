using System;
using System.Windows;
using System.Windows.Media;

// All contours use the same coordinate system so high-DPI rendering stays sharp.
sealed class TorButtonFace:FrameworkElement
{
    static Color C(string value){return (Color)ColorConverter.ConvertFromString("#"+value);}
    static Brush Linear(string a,string b,double angle){
        var brush=new LinearGradientBrush(C(a),C(b),angle);
        brush.Freeze();return brush;
    }
    static Pen Edge(string color,double width){
        var pen=new Pen(new SolidColorBrush(C(color)),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        pen.Freeze();return pen;
    }
    static RadialGradientBrush Light(string inner,string outer,double x,double y){
        var b=new RadialGradientBrush(C(inner),C(outer)){GradientOrigin=new Point(x,y)};
        return b;
    }
    readonly ScaleTransform scale=new ScaleTransform(1,1);
    readonly RadialGradientBrush glow=Light("BCB366FF","006D2FCF",.5,.51);
    readonly DrawingImage face;
    int state=-1;
    public TorButtonFace(){
        IsHitTestVisible=false;
        RenderTransformOrigin=new Point(.5,.53);RenderTransform=scale;
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            var drop=Light("880F0328","000E021A",.5,.46);
            dc.DrawEllipse(drop,null,new Point(110,191),76,12);
            var bulb=Geometry.Parse("M110 33C105 50 80 57 62 70C39 86 31 109 36 134C42 165 70 186 110 186C150 186 178 165 184 134C189 109 181 86 158 70C140 57 115 50 110 33Z");
            var purple=Light("E9D1FF","522192",.28,.21);
            purple.GradientStops.Add(new GradientStop(C("AF77F7"),.32));
            purple.GradientStops.Add(new GradientStop(C("7136C7"),.72));
            purple.GradientStops.Add(new GradientStop(C("481779"),.91));
            dc.DrawGeometry(purple,new Pen(Linear("F2DCFF","9F72E5",70),1.6),bulb);
            dc.PushClip(bulb);
            dc.DrawGeometry(Linear("DF842FF0","A336095A",85),null,Geometry.Parse("M110 30C112 70 165 88 164 130C163 155 139 180 110 187C180 187 198 139 188 85L110 30Z"));
            dc.DrawGeometry(Linear("688326EE","C933126C",68),null,Geometry.Parse("M110 28C112 65 61 88 62 128C63 158 91 179 110 187C84 151 88 143 88 117C88 84 111 65 110 28Z"));
            dc.DrawGeometry(Linear("7ADAABFF","35542090",65),null,Geometry.Parse("M110 29C113 63 134 81 134 113C134 146 117 174 110 186C144 171 163 145 159 115C155 82 110 63 110 29Z"));
            foreach(string shape in new[]{
                "M110 38C107 63 49 76 48 120C47 158 78 182 109 186",
                "M110 39C110 75 68 84 65 121C62 152 85 175 110 186",
                "M110 39C106 71 88 85 88 121C88 151 103 177 110 186",
                "M110 39C112 77 136 89 135 121C134 150 117 181 110 186",
                "M110 39C113 74 157 80 160 121C163 151 133 181 110 186",
                "M110 39C115 67 178 70 178 123C178 158 147 183 110 186"
            })dc.DrawGeometry(null,new Pen(Linear("A8FFEFFF","44B583FF",78),1.45),Geometry.Parse(shape));
            dc.DrawEllipse(Light("74FFFFFF","00F9EDFF",.44,.35),null,new Point(79,79),41,27);
            dc.DrawGeometry(null,Edge("A1F9EBFF",2.4),Geometry.Parse("M45 99C49 86 67 72 78 67"));
            dc.DrawGeometry(null,Edge("59DFB8FF",2),Geometry.Parse("M176 145C166 168 139 181 119 182"));
            dc.Pop();
            dc.DrawGeometry(Linear("E7C8FF","883ED8",56),Edge("8FF1DFFF",.9),
                Geometry.Parse("M110 47C103 34 85 35 83 14C102 15 110 24 110 43C110 25 123 12 141 11C139 28 116 32 110 47Z"));
            dc.DrawGeometry(null,Edge("DFE7C6FF",1.3),Geometry.Parse("M92 21L110 43Q118 28 132 18"));
            dc.DrawEllipse(Linear("72FAEFFF","48C5A3FF",60),Edge("7FF8EFFF",1.3),new Point(110,120),37,37);
            dc.DrawEllipse(Linear("74451B85","97261558",65),Edge("7AA25DE4",1),new Point(110,120),34.5,34.5);
            dc.DrawGeometry(null,Edge("FFFFFFFF",3.9),Geometry.Parse("M110 101L110 118 M98 108A17 17 0 1 0 122 108"));
        }
        drawing.Freeze();
        face=new DrawingImage(drawing);face.Freeze();
        SetState(0);
    }
    internal void SetState(int next){
        if(state==next)return;
        double end=next==2?.98:next==1?.5:.13;
        if(state<0)glow.Opacity=end;
        else Motion.To(glow,Brush.OpacityProperty,glow.Opacity,end,360);
        state=next;
    }
    internal void Hover(bool over){
        double end=over?1.045:1;
        Motion.To(scale,ScaleTransform.ScaleXProperty,scale.ScaleX,end,235);
        Motion.To(scale,ScaleTransform.ScaleYProperty,scale.ScaleY,end,235);
    }
    protected override void OnRender(DrawingContext dc){
        double k=Math.Min(ActualWidth,ActualHeight)/220;
        if(k<=0)return;
        dc.PushTransform(new ScaleTransform(k,k));
        dc.DrawEllipse(glow,null,new Point(110,116),109,103);
        dc.DrawImage(face,new Rect(34,11,152,192));
        dc.Pop();
    }
}
