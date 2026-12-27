using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// Shared layout primitives. All sizes use device-independent units. A negative
// column/row size is a star weight, zero measures its content, positive is fixed.
partial class Shell
{
    static string T(string key,params object[] args){return Words.Get(key,args);}
    static Style StyleOf(string key){return (Style)Application.Current.FindResource(key);}
    static SolidColorBrush Ink(string token){return Design.Brush(token);}
    static Thickness Pad(double x,double y){return new Thickness(x,y,x,y);}
    static TControl Gap<TControl>(TControl control,double l=0,double t=0,double r=0,double b=0) where TControl:FrameworkElement
    {
        control.Margin=new Thickness(l,t,r,b);return control;
    }
    static void ShowIf(UIElement element,bool show){element.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
    static GridLength Len(double n){return n==0?GridLength.Auto:n<0?new GridLength(-n,GridUnitType.Star):new GridLength(n);}
    static Grid Cols(params double[] widths)
    {
        var g=new Grid();
        foreach(var v in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=Len(v)});
        return g;
    }
    static Grid Rows(params double[] heights)
    {
        var g=new Grid();
        foreach(var v in heights)g.RowDefinitions.Add(new RowDefinition{Height=Len(v)});
        return g;
    }
    static TControl At<TControl>(Grid g,TControl c,int col=0,int row=0,int span=1) where TControl:UIElement
    {
        Grid.SetColumn(c,col);Grid.SetRow(c,row);
        if(span!=1)Grid.SetColumnSpan(c,span);
        g.Children.Add(c);return c;
    }
    static Grid Between(UIElement fill,UIElement right,double gap=14)
    {
        var g=Cols(-1,gap,0);At(g,fill);At(g,right,2);return g;
    }
    static Grid After(UIElement left,UIElement fill,double gap=12)
    {
        var g=Cols(0,gap,-1);At(g,left);At(g,fill,2);return g;
    }
    static StackPanel H(params UIElement[] controls)
    {
        var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var c in controls)if(c!=null)p.Children.Add(c);
        return p;
    }
    static StackPanel V(params UIElement[] controls)
    {
        var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        foreach(var c in controls)if(c!=null)p.Children.Add(c);
        return p;
    }
    static TextBlock Txt(string text,double size=14,string token="Text",bool strong=false,bool wrap=false)
    {
        var t=new TextBlock{Text=text,FontSize=size,FontWeight=strong?(size>=20?FontWeights.Bold:FontWeights.SemiBold):FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,
            TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,FontFamily=size>=20?Design.Display:Design.Face};
        if(token!=null)t.Foreground=Ink(token);
        return t;
    }
    static TextBlock Detail(string text){return Txt(text,13,"Muted",false,true);}
    static TextBlock Heading(string text){return Txt(text,17,"Text",true);}
    static Border Surface(UIElement child,double padding=20,double radius=16,string background="Surface",string line="Divider")
    {
        var border=new Border{CornerRadius=new CornerRadius(radius),Background=Ink(background),Padding=new Thickness(padding),Child=child};
        if(line!=null){border.BorderBrush=Ink(line);border.BorderThickness=new Thickness(1);}
        return border;
    }
    static Border Token(string icon,string color="AccentInk",string fill="Tint",int size=40)
    {
        var b=Surface(Icons.Make(icon,Math.Round(size*.51),color),0,size*.30,fill,null);
        b.Width=b.Height=size;b.VerticalAlignment=VerticalAlignment.Center;
        return b;
    }
    static Border Badge(string caption,string color="Muted",string fill="Soft")
    {
        var b=Surface(Txt(caption,12,color,true),0,7,fill,null);
        b.Padding=Pad(8,4);b.VerticalAlignment=VerticalAlignment.Center;
        return b;
    }
    static Border Line(double margin=0)
    {
        return new Border{Background=Ink("Divider"),Height=1,Margin=Pad(0,margin)};
    }
    static ScrollViewer Scroll(UIElement content)
    {
        return new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,PanningMode=PanningMode.VerticalOnly};
    }
    static Button ButtonBox(object content,Action click,string style="Button",string name=null)
    {
        var b=new Button{Content=content,Style=StyleOf(style)};
        if(name!=null)AutomationProperties.SetName(b,name);
        if(click!=null)b.Click+=(o,e)=>{e.Handled=true;click();};
        Motion.Clickable(b);
        return b;
    }
    static FrameworkElement ButtonLabel(string label,string icon=null,double size=17)
    {
        return icon==null ? (FrameworkElement)new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center} :
            H(Gap(Icons.Make(icon,size),0,0,8),new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});
    }
    static void Relabel(Button button,string label,string icon=null)
    {
        button.Content=ButtonLabel(label,icon);AutomationProperties.SetName(button,label);
    }
    static Button Btn(string label,Action click,string icon=null,string style="Button")
    {
        return ButtonBox(ButtonLabel(label,icon),click,style,label);
    }
    static Button IconBtn(string icon,string label,Action click,double width=34,double size=18,string style="Flat")
    {
        var b=ButtonBox(Icons.Make(icon,size),click,style,label);
        b.Padding=new Thickness(0);b.Width=b.Height=width;b.ToolTip=label;return b;
    }
    static TextBox Field(string value,string label)
    {
        var b=new TextBox{Text=value??"",MaxLength=512,FontSize=14,FontFamily=Design.Face};
        AutomationProperties.SetName(b,label);
        return b;
    }
    static Grid HintBox(TextBox box,string hint,string icon=null)
    {
        var grid=new Grid();
        if(icon!=null)box.Padding=new Thickness(35,4,10,4);
        At(grid,box);
        if(icon!=null)
        {
            var glyph=At(grid,Gap(Icons.Make(icon,17,"Muted"),12));
            glyph.IsHitTestVisible=false;
            glyph.HorizontalAlignment=HorizontalAlignment.Left;
        }
        var text=At(grid,Gap(Txt(hint,box.FontSize,"Hint",false,box.AcceptsReturn),icon==null?15:38,0,8));
        text.IsHitTestVisible=false;
        if(box.AcceptsReturn){text.VerticalAlignment=VerticalAlignment.Top;text.Margin=new Thickness(15,12,12,0);}
        ShowIf(text,box.Text.Length==0);
        box.TextChanged+=(o,e)=>ShowIf(text,box.Text.Length==0);
        return grid;
    }
    static ToggleButton Switch(bool value,string label,Action<bool> change)
    {
        var toggle=new ToggleButton{Style=StyleOf("Switch"),IsChecked=value,VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(toggle,label);
        Action<bool> position=animate=>{
            var thumb=toggle.Template.FindName("thumb",toggle) as Ellipse;
            if(thumb==null)return;
            var shift=thumb.RenderTransform as TranslateTransform;
            if(shift==null||shift.IsFrozen)thumb.RenderTransform=shift=new TranslateTransform();
            double end=toggle.IsChecked==true?18:0;
            var lit=toggle.Template.FindName("lit",toggle) as Border;
            if(lit!=null){
                if(animate)Motion.Fade(lit,lit.Opacity,end==0?0:1,240);
                else {lit.BeginAnimation(UIElement.OpacityProperty,null);lit.Opacity=end==0?0:1;}
            }
            if(animate)Motion.To(shift,TranslateTransform.XProperty,shift.X,end,285);
            else {shift.BeginAnimation(TranslateTransform.XProperty,null);shift.X=end;}
        };
        toggle.Loaded+=(o,e)=>position(false);
        toggle.Checked+=(o,e)=>{if(toggle.IsLoaded)position(true);};
        toggle.Unchecked+=(o,e)=>{if(toggle.IsLoaded)position(true);};
        toggle.Click+=(o,e)=>change(toggle.IsChecked==true);
        return toggle;
    }
    static FrameworkElement Segments(string[] labels,int index,Action<int> change,bool equal=false,string[] icons=null)
    {
        var buttons=new List<Button>();
        var layout=new Grid();
        var plate=At(layout,new Border{CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),IsHitTestVisible=false});
        plate.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        plate.SetResourceReference(Border.BorderBrushProperty,"ButtonRim");
        var shift=new TranslateTransform();
        plate.RenderTransform=shift;
        Action<int> select=i=>{
            if(i<0||i>=buttons.Count){ShowIf(plate,false);return;}
            ShowIf(plate,true);
            var cols=layout.ColumnDefinitions;
            double delta=cols[Grid.GetColumn(plate)].Offset+shift.X-cols[i].Offset;
            Grid.SetColumn(plate,i);
            if(plate.IsLoaded)Motion.To(shift,TranslateTransform.XProperty,delta,0,290);
            for(int j=0;j<buttons.Count;j++)
            {
                var button=buttons[j];
                button.Foreground=Ink(j==i?"Text":"Muted");
                AutomationProperties.SetItemStatus(button,j==i?T("on"):T("off"));
            }
        };
        for(int i=0;i<labels.Length;i++)
        {
            int k=i;
            var b=Btn(labels[k],()=>{select(k);change(k);},icons==null?null:icons[k],"Flat");
            b.Height=33;b.FontSize=13;b.Tag="segment";
            if(equal)b.Padding=Pad(3,0);
            layout.ColumnDefinitions.Add(new ColumnDefinition{Width=equal?Len(-1):Len(0)});
            At(layout,b,k);buttons.Add(b);
        }
        select(index);
        return Surface(layout,3,14,"Soft",null);
    }
    static Border EmptyBox(string icon,string title,string detail,Button action=null)
    {
        var label=Txt(title,17,"Text",true,true);label.TextAlignment=TextAlignment.Center;
        var desc=Detail(detail);desc.TextAlignment=TextAlignment.Center;desc.MaxWidth=440;
        if(action!=null)action.HorizontalAlignment=HorizontalAlignment.Center;
        var group=V(Gap(Token(icon,"Muted","Soft",48),0,0,0,12),label,Gap(desc,0,7),action==null?null:Gap(action,0,18));
        group.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Child=group,Padding=new Thickness(16)};
    }
}

// Only realized rows build visual controls; keyboard focus and selection remain native.
sealed class ItemList<T> : ListBox where T:class
{
    public Func<T,FrameworkElement> Render;
    public Action<T> Activate;
    public ItemList(Func<T,FrameworkElement> render,string label)
    {
        Render=render;
        Background=Brushes.Transparent;BorderThickness=new Thickness(0);
        ItemContainerStyle=(Style)Application.Current.FindResource("RowItem");
        ScrollViewer.SetHorizontalScrollBarVisibility(this,ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(this,ScrollBarVisibility.Auto);
        VirtualizingPanel.SetIsVirtualizing(this,true);
        VirtualizingPanel.SetVirtualizationMode(this,VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(this,ScrollUnit.Pixel);
        VirtualizingPanel.SetCacheLength(this,new VirtualizationCacheLength(.15,.25));
        VirtualizingPanel.SetCacheLengthUnit(this,VirtualizationCacheLengthUnit.Page);
        AutomationProperties.SetName(this,label);
    }
    protected override void PrepareContainerForItemOverride(DependencyObject element,object item)
    {
        base.PrepareContainerForItemOverride(element,item);
        var row=(ListBoxItem)element;
        row.Content=Render((T)item);
        row.PreviewMouseLeftButtonUp-=ClickItem;
        row.PreviewMouseLeftButtonUp+=ClickItem;
    }
    void ClickItem(object sender,MouseButtonEventArgs e)
    {
        var item=(ListBoxItem)sender;
        for(DependencyObject d=e.OriginalSource as DependencyObject;d!=null&&d!=item;d=VisualTreeHelper.GetParent(d))
            if(d is ButtonBase)return;
        if(Activate==null||e.Handled||!item.IsSelected)return;
        var value=ItemContainerGenerator.ItemFromContainer(item) as T;
        if(value!=null){e.Handled=true;Activate(value);}
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.Key==Key.Enter&&Activate!=null&&SelectedItem!=null&&!e.Handled)
        {
            e.Handled=true;Activate((T)SelectedItem);return;
        }
        base.OnKeyDown(e);
    }
    public void RefreshRow(T value)
    {
        var row=ItemContainerGenerator.ContainerFromItem(value) as ListBoxItem;
        if(row!=null&&IsLoaded)row.Content=Render(value);
    }
}
