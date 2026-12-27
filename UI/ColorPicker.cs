using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

static class ColorModel
{
    static byte Byte(double channel){return (byte)Math.Round(Math.Min(1,Math.Max(0,channel))*255);}
    public static string Hex(Color c){return String.Format(CultureInfo.InvariantCulture,"#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
    public static Color FromHsv(double h,double s,double v){
        double i=(h-Math.Floor(h))*6,f=i-Math.Floor(i);
        byte hi=Byte(v),lo=Byte(v*(1-s)),rise=Byte(v*(1-s*(1-f))),fall=Byte(v*(1-s*f));
        switch((int)i){
            case 0:return Color.FromRgb(hi,rise,lo);
            case 1:return Color.FromRgb(fall,hi,lo);
            case 2:return Color.FromRgb(lo,hi,rise);
            case 3:return Color.FromRgb(lo,fall,hi);
            case 4:return Color.FromRgb(rise,lo,hi);
            default:return Color.FromRgb(hi,lo,fall);
        }
    }
    public static void ToHsv(Color c,ref double h,out double s,out double v){
        double r=c.R,g=c.G,b=c.B;
        double max=Math.Max(r,Math.Max(g,b)),range=max-Math.Min(r,Math.Min(g,b));
        v=max/255;s=max==0?0:range/max;
        if(range==0)return;
        double sector=max==r?(g-b)/range:max==g?2+(b-r)/range:4+(r-g)/range;
        h=(sector<0?sector+6:sector)/6;
    }
}

// Saturation/value plane and hue strip share the same pointer and keyboard model.
sealed class Spectrum : FrameworkElement
{
    readonly bool strip;
    static readonly LinearGradientBrush rainbow=Rainbow();
    static readonly Brush white=new LinearGradientBrush(Colors.White,Colors.Transparent,new Point(0,.5),new Point(1,.5));
    static readonly Brush black=Design.Shade("#00000000","#FF000000");
    double hue,x,y;
    public Action<double,double> Pick;
    public Spectrum(bool strip,string label){
        this.strip=strip;Height=strip?28:148;Focusable=true;Cursor=Cursors.Cross;
        AutomationProperties.SetName(this,label);
        IsKeyboardFocusedChanged+=(o,e)=>InvalidateVisual();
    }
    static LinearGradientBrush Rainbow(){
        var b=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        for(int i=0;i<=6;i++)b.GradientStops.Add(new GradientStop(ColorModel.FromHsv(i/6.0,1,1),i/6.0));
        b.Freeze();return b;
    }
    public void ShowColor(double h,double s,double v){
        hue=h;x=strip?h:s;y=strip?.5:1-v;
        AutomationProperties.SetItemStatus(this,strip?Math.Round(360*h)+"°":Math.Round(s*100)+"%, "+Math.Round(v*100)+"%");
        InvalidateVisual();
    }
    Rect Area(){return new Rect(8,strip?7:8,Math.Max(1,ActualWidth-16),Math.Max(1,ActualHeight-(strip?14:16)));}
    protected override void OnRender(DrawingContext dc){
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        var r=Area();
        var c=ColorModel.FromHsv(hue,1,1);
        if(strip)dc.DrawRoundedRectangle(rainbow,null,r,7,7);
        else{
            dc.DrawRoundedRectangle(new SolidColorBrush(c),null,r,14,14);
            dc.DrawRoundedRectangle(white,null,r,14,14);
            dc.DrawRoundedRectangle(black,null,r,14,14);
        }
        var p=new Point(r.X+r.Width*x,r.Y+r.Height*y);
        if(IsKeyboardFocused)dc.DrawRoundedRectangle(null,new Pen(Design.Brush("Focus"),1),Rect.Inflate(r,4,4),strip?11:18,strip?11:18);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90,0,0,0)),null,new Point(p.X,p.Y+1),9,9);
        dc.DrawEllipse(new SolidColorBrush(strip?c:ColorModel.FromHsv(hue,x,1-y)),new Pen(Brushes.White,2.5),p,7,7);
    }
    static double Unit(double v){return Math.Max(0,Math.Min(1,v));}
    void Update(Point p){
        var r=Area();
        Pick(Unit((p.X-r.X)/r.Width),Unit((p.Y-r.Y)/r.Height));
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
        Focus();CaptureMouse();Update(e.GetPosition(this));e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(!IsMouseCaptured)return;
        if(e.LeftButton!=MouseButtonState.Pressed){ReleaseMouseCapture();return;}
        Update(e.GetPosition(this));e.Handled=true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
        if(!IsMouseCaptured)return;
        Update(e.GetPosition(this));ReleaseMouseCapture();e.Handled=true;
    }
    protected override void OnKeyDown(KeyEventArgs e){
        double d=(strip?1.0/360:.01)*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1);
        switch(e.Key){
            case Key.Left:Pick(Unit(x-d),y);break;
            case Key.Right:Pick(Unit(x+d),y);break;
            case Key.Up:if(strip)Pick(Unit(x+d),y);else Pick(x,Unit(y-d));break;
            case Key.Down:if(strip)Pick(Unit(x-d),y);else Pick(x,Unit(y+d));break;
            case Key.Home:Pick(0,y);break;
            case Key.End:Pick(1,y);break;
            default:base.OnKeyDown(e);return;
        }
        e.Handled=true;
    }
}

partial class Shell
{
    static Border ColorDot(Color color,double size){
        var dot=Surface(null,0,size/2,"Soft","Line");
        dot.Height=dot.Width=size;dot.Background=new SolidColorBrush(color);
        return dot;
    }
    void ChooseColor(string titleText,Color initial,Action<string> apply){
        var plane=new Spectrum(false,T("colorSV"));
        var hueBar=new Spectrum(true,T("colorHue"));
        var before=ColorDot(initial,32);
        var after=ColorDot(initial,32);
        var original=ButtonBox(before,null,"Flat",T("colorBefore"));
        original.Width=original.Height=36;original.Padding=new Thickness(0);original.ToolTip=T("colorBefore");original.Tag="round";
        var fields=new[]{Field("","HEX"),Field("","R"),Field("","G"),Field("","B")};
        var row=Cols(-1.7,8,-1,8,-1,8,-1);
        for(int i=0;i<fields.Length;i++){
            var box=fields[i];
            box.MaxLength=i==0?7:3;box.Padding=Pad(6,4);box.TextAlignment=TextAlignment.Center;
            var caption=Txt(AutomationProperties.GetName(box),11,"Muted",true);
            At(row,V(Gap(caption,5,0,0,4),box),i*2);
        }
        string chosen=null;
        Color value=initial;
        var accept=Btn(T("apply"),()=>{chosen=ColorModel.Hex(value);Dismiss();},null,"Primary");
        accept.IsDefault=true;
        var automatic=Btn(T("colorAuto"),()=>{chosen="";Dismiss();},null,"Flat");
        automatic.ToolTip=T("colorFollow");
        var invalid=Txt(T("colorInvalid"),12,"Danger");
        var footer=Between(H(original,Gap(Icons.Make("right",15,"Hint"),6,0,7),after),
            H(automatic,Gap(Btn(T("cancel"),()=>Dismiss(),null,"Flat"),1,0,6),accept),4);
        double h=0,sat=0,v=0;
        bool updating=false;
        Action<TextBox> refresh=source=>{
            updating=true;
            plane.ShowColor(h,sat,v);hueBar.ShowColor(h,sat,v);
            after.Background=new SolidColorBrush(value);
            string[] strings={ColorModel.Hex(value),value.R.ToString(),value.G.ToString(),value.B.ToString()};
            for(int i=0;i<4;i++){
                fields[i].BorderBrush=Ink("Line");
                if(fields[i]!=source)fields[i].Text=strings[i];
            }
            accept.IsEnabled=true;ShowIf(invalid,false);
            updating=false;
        };
        Action<Color,TextBox> set=(c,box)=>{
            value=c;ColorModel.ToHsv(c,ref h,out sat,out v);refresh(box);
        };
        original.Click+=(o,e)=>set(initial,null);
        plane.Pick=(x,y)=>{sat=x;v=1-y;value=ColorModel.FromHsv(h,sat,v);refresh(null);};
        hueBar.Pick=(x,y)=>{h=x;value=ColorModel.FromHsv(h,sat,v);refresh(null);};
        foreach(var box in fields)box.TextChanged+=(o,e)=>{
            if(updating)return;
            if(box==fields[0]){
                string text=box.Text.Trim();
                if(text.Length==6)text="#"+text;
                if(AppearanceSettings.IsHex(text)){set(Design.ColorOf(text),box);return;}
            }else{
                byte red,green,blue;
                if(Byte.TryParse(fields[1].Text,NumberStyles.None,CultureInfo.InvariantCulture,out red)
                    &&Byte.TryParse(fields[2].Text,NumberStyles.None,CultureInfo.InvariantCulture,out green)
                    &&Byte.TryParse(fields[3].Text,NumberStyles.None,CultureInfo.InvariantCulture,out blue)){
                    set(Color.FromRgb(red,green,blue),box);return;
                }
            }
            box.BorderBrush=Ink("Danger");accept.IsEnabled=false;ShowIf(invalid,true);
        };
        var swatches=Cols();
        int column=0;
        foreach(string hex in s.RecentColors.Concat(new[]{"#FF566F","#FF994A","#FDD269","#42DEA5","#4CCDEF","#4389FF","#9E73FF","#F47CCE","#FEFEFE","#111520"}).Distinct(StringComparer.OrdinalIgnoreCase).Take(10)){
            var c=Design.ColorOf(hex);
            var b=ButtonBox(ColorDot(c,24),()=>set(c,null),"Flat",hex);
            b.Width=b.Height=34;b.Padding=new Thickness(0);b.ToolTip=hex;b.Tag="round";
            swatches.ColumnDefinitions.Add(new ColumnDefinition{Width=Len(-1)});
            At(swatches,b,column++);
        }
        set(initial,null);
        var contentBox=V(Gap(plane,-6,-5,-6),Gap(hueBar,-6,3,-6),Gap(swatches,0,8,0,12),row,Gap(invalid,0,7));
        OpenDialog(titleText,Scroll(contentBox),470,fields[0],footer,()=>{
            workspace.Effect=null;historyBlur=null;historyClosing=false;
            if(chosen==null)return;
            if(chosen.Length>0){
                s.RecentColors.RemoveAll(c=>String.Equals(chosen,c,StringComparison.OrdinalIgnoreCase));
                s.RecentColors.Insert(0,chosen);
                if(s.RecentColors.Count>8)s.RecentColors.RemoveAt(8);
            }
            apply(chosen);
        });
        fields[0].SelectAll();BlurWorkspace();
    }
}
