using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

struct TrafficPoint
{
    public double Time,Down,Up,Received,Sent;
}

sealed class TrafficChart : FrameworkElement
{
    TrafficPoint[] points=new TrafficPoint[0];
    int range,index=-1,count;
    double max;
    bool active,volume;
    readonly TranslateTransform slide=new TranslateTransform();
    internal static TrafficPoint[] WindowSamples(IList<TrafficPoint> data,int seconds,bool cumulative)
    {
        TrafficPoint[] copy=null;
        double peak;
        Fill(data,seconds,cumulative,ref copy,out peak);
        return copy??new TrafficPoint[0];
    }
    // The labels and the plotted series share one interpolated window.
    static int Fill(IList<TrafficPoint> data,int seconds,bool cumulative,ref TrafficPoint[] result,out double peak)
    {
        peak=0;
        if(data.Count==0)return 0;
        double start=Math.Max(0,data[data.Count-1].Time-seconds);
        int i=0;
        while(i+1<data.Count&&data[i+1].Time<=start)i++;
        var first=data[i];
        if(first.Time<start&&i+1<data.Count){
            var next=data[i+1];
            double t=(start-first.Time)/(next.Time-first.Time);
            first.Time=start;
            first.Received+=(next.Received-first.Received)*t;
            first.Sent+=(next.Sent-first.Sent)*t;
            first.Down+=(next.Down-first.Down)*t;
            first.Up+=(next.Up-first.Up)*t;
        }
        int length=data.Count-i;
        if(result==null)result=new TrafficPoint[length];
        else if(result.Length<length)result=new TrafficPoint[Math.Max(length,Math.Max(16,result.Length*2))];
        for(int j=0;j<length;j++){
            var p=j==0?first:data[i+j];
            if(cumulative){
                p.Down=Math.Max(0,p.Received-first.Received);
                p.Up=Math.Max(0,p.Sent-first.Sent);
            }
            result[j]=p;
            peak=Math.Max(peak,Math.Max(p.Down,p.Up));
        }
        return length;
    }
    public void Settle()
    {
        if(!slide.HasAnimatedProperties&&slide.X==0)return;
        slide.BeginAnimation(TranslateTransform.XProperty,null);slide.X=0;
    }
    public TrafficPoint Plot(IList<TrafficPoint> data,int seconds,bool running,bool animate,bool cumulative)
    {
        bool emptyBefore=max==0&&range==seconds&&active==running&&volume==cumulative;
        range=seconds;active=running;volume=cumulative;
        count=Fill(data,seconds,cumulative,ref points,out max);
        var last=count==0?new TrafficPoint():points[count-1];
        index=-1;
        if(emptyBefore&&max==0){Settle();return last;}
        if(max>0&&animate&&Motion.Enabled&&IsVisible&&count>1&&ActualWidth>0&&!IsMouseOver){
            double step=last.Time-points[count-2].Time;
            double travel=step*ActualWidth/seconds;
            // A 300-second graph often moves less than two pixels per sample.
            // Keep the display cadence but leave the compositor idle between samples.
            if(step>1.8||travel<.5)Settle();
            else Motion.To(slide,TranslateTransform.XProperty,travel,0,
                Math.Min(step*850,Math.Min(360,120+travel*16)),true);
        }else Settle();
        if(IsMouseOver)Track(System.Windows.Input.Mouse.GetPosition(this).X);
        InvalidateVisual();
        return last;
    }
    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Track(e.GetPosition(this).X);
    }
    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);index=-1;InvalidateVisual();
    }
    void Track(double x)
    {
        if(count<2||max==0||ActualWidth<=0)return;
        double time=points[count-1].Time-range*(1-x/ActualWidth);
        int next=-1;
        if(time>=points[0].Time-.5){
            next=0;
            while(next+1<count&&Math.Abs(points[next].Time-time)>Math.Abs(points[next+1].Time-time))next++;
        }
        if(index==next)return;
        index=next;Settle();InvalidateVisual();
    }
    string Value(double value)
    {
        return volume?Words.Size(value):(value*8/1000000).ToString("0.##",Words.Culture)+" "+Words.Get("mbps");
    }
    void CursorLabel(DrawingContext dc,double w,double h,double peak,double bottom,double top,double end)
    {
        if(index<0||index>=count)return;
        var sample=points[index];
        double x=w*(1-(end-sample.Time)/range);
        dc.DrawLine(new Pen(Design.Brush("Hint"),1),new Point(x,top),new Point(x,bottom));
        foreach(bool down in new[]{true,false}){
            double y=bottom-(down?sample.Down:sample.Up)*(bottom-top)/peak;
            dc.DrawEllipse(Design.Brush(down?"Down":"Up"),new Pen(Design.Brush("Surface"),1.3),new Point(x,y),4,4);
        }
        var age=(int)Math.Round(end-sample.Time);
        var label=Text((age>0?"−"+age+" "+Words.Get("sec"):Words.Get("current"))+"    ↓ "+Value(sample.Down)+"    ↑ "+Value(sample.Up),11.5);
        if(label.Width>w-22)label=Text("↓ "+Value(sample.Down)+"    ↑ "+Value(sample.Up),10.5);
        label.SetForegroundBrush(Design.Brush("Text"));
        double offset=Math.Min(Math.Max(2,x-label.Width/2-8),Math.Max(2,w-label.Width-19));
        double y0=sample.Down+sample.Up>peak*1.1?h-label.Height-11:2;
        dc.DrawRoundedRectangle(Design.Brush("Float"),new Pen(Design.Brush("Line"),1),new Rect(offset,y0,label.Width+16,label.Height+8),6,6);
        dc.DrawText(label,new Point(offset+8,y0+4));
    }

    FormattedText Text(string label,double size)
    {
        return new FormattedText(label,Words.Culture,FlowDirection.LeftToRight,new Typeface(Design.Face,FontStyles.Normal,
            FontWeights.Normal,FontStretches.Normal),size,Design.Brush("Hint"),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<140||h<24)return;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
        double top=8,bottom=h-8;
        double end=count==0?0:points[count-1].Time;
        double peak=Math.Max(1,max*1.12);
        double right=w;
        var line=new Pen(Design.Brush("GraphGrid"),1){DashStyle=new DashStyle(new[]{3d,4},0)};
        int rows=h<110?2:3;
        for(int j=0;j<=rows;j++)
        {
            double y=top+Math.Round((bottom-top)*j/rows)+.5;
            dc.DrawLine(line,new Point(0,y),new Point(right,y));
        }
        if(max<=0)
        {
            var label=Text(Words.Get(active?"idleTraffic":"noTraffic"),w<240?11:13);
            label.MaxTextWidth=Math.Max(10,w-8);label.TextAlignment=TextAlignment.Center;
            if(label.Height>h-3)return;
            var center=new Point(right/2,(bottom+top)/2);
            dc.DrawRoundedRectangle(Design.Brush("Field"),null,
                new Rect(center.X-label.Width/2-12,center.Y-label.Height/2-4,label.Width+24,label.Height+8),5,5);
            dc.DrawText(label,new Point(center.X-label.MaxTextWidth/2,center.Y-label.Height/2));
            return;
        }
        dc.PushClip(new RectangleGeometry(new Rect(0,0,right+3,bottom+3)));
        dc.PushTransform(slide);
        for(int series=0;series<2;series++)
        {
            bool down=series==0;
            var brush=Design.Brush(down?"Down":"Up");
            Point last=new Point();
            var fill=new StreamGeometry();var outline=new StreamGeometry();
            using(var area=fill.Open())
            using(var curve=outline.Open())
            {
                for(int i=0;i<count;i++)
                {
                    var p=points[i];
                    last=new Point(right*(1-(end-p.Time)/range),bottom-(down?p.Down:p.Up)*(bottom-top)/peak);
                    if(i==0){
                        area.BeginFigure(new Point(last.X,bottom),true,true);
                        curve.BeginFigure(last,false,false);
                    }else curve.LineTo(last,true,true);
                    area.LineTo(last,true,i!=0);
                }
                area.LineTo(new Point(right+16,last.Y),true,false);
                area.LineTo(new Point(right+16,bottom),true,false);
                curve.LineTo(new Point(right+16,last.Y),true,true);
            }
            fill.Freeze();outline.Freeze();
            var c=brush.Color;c.A=(byte)(down?40:19);
            var clear=brush.Color;clear.A=0;
            dc.DrawGeometry(new LinearGradientBrush(c,clear,90),null,fill);
            dc.DrawGeometry(null,new Pen(brush,down?2.3:1.55){DashStyle=down?DashStyles.Solid:DashStyles.Dash},outline);
            dc.DrawEllipse(brush,null,last,3,3);
        }
        dc.Pop();
        CursorLabel(dc,w,h,peak,bottom,top,end);
        dc.Pop();
    }
}
