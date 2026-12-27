using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Shell
{
    void StyleLibrary(){
        var view=V();
        view.Children.Add(Heading(T("lookPresets")));
        var samples=Cols(-1,9,-1,9,-1,9,-1);
        // Built-ins change material and colors only. Personal styles also
        // remember motion and layout, including the sidebar and flag options.
        var presets=new[]{
            new AppearanceSettings{Palette=2,Glass=82,Glow=79},
            new AppearanceSettings{Palette=1,Glass=73,Glow=86,Backdrop=1,AmbientColor="#00C3A6",Curve=28},
            new AppearanceSettings{Palette=3,Glass=63,Glow=92,AmbientColor="#AF60F0",ChartUp="#E68FDD",Curve=20,ButtonCurve=13},
            new AppearanceSettings{Palette=0,Backdrop=2,Glass=16,Curve=16,ButtonCurve=10}
        };
        Action<AppearanceSettings,bool> load=(a,personal)=>{
            Dismiss();
            if(personal)s.ApplyLook(a);
            else{
                a.Theme=s.Theme;a.FlagStyle=s.FlagStyle;a.CompactMenu=s.CompactMenu;a.HideIntro=s.HideIntro;
                a.AnimationMode=s.AnimationMode;a.ReduceMotion=s.ReduceMotion;a.Tempo=s.Tempo;
                s.ApplyLook(a);
            }
            Theme(s.Theme);
        };
        for(int i=0;i<presets.Length;i++){
            var a=presets[i];var caption=T("style"+i);
            var name=Txt(caption,12,"Text",true);name.TextAlignment=TextAlignment.Center;
            var button=ButtonBox(V(StyleTile(a,63),Gap(name,0,6)),()=>load(a,false),"Flat",caption);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Height=94;button.Padding=Pad(2,0);
            At(samples,button,i*2);
        }
        view.Children.Add(Gap(samples,0,8));
        view.Children.Add(Line(15));
        view.Children.Add(Heading(T("lookStyles")));
        if(s.Looks.Count==0)view.Children.Add(Gap(Detail(T("lookEmpty")),0,7));
        foreach(var a in s.Looks){
            var tile=StyleTile(a,39);tile.Width=61;
            var title=Txt(a.LookName,14,"Text",true);
            var button=ButtonBox(After(tile,title,12),()=>load(a,true),"Flat",a.LookName);
            button.Height=49;button.Padding=Pad(6,0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.ToolTip=a.LookName;
            var trash=IconBtn("delete",T("delete")+" "+a.LookName,()=>Confirm(T("lookDelete",a.LookName),T("lookKeep"),T("delete"),()=>{
                s.Looks.Remove(a);Save();StyleLibrary();
            },true));
            view.Children.Add(Gap(Between(button,trash),0,7));
        }
        var save=Btn(T("lookSave"),SaveStyle,"plus","Primary");
        if(s.Looks.Count>=12){save.IsEnabled=false;view.Children.Add(Gap(Detail(T("lookLimit")),0,8));}
        var footer=Between(new Grid(),save);
        var scroll=Scroll(view);scroll.MaxHeight=382;
        OpenDialog(T("lookStyles"),scroll,560,save.IsEnabled?save:null,footer);
    }
    static Border StyleTile(AppearanceSettings a,double height){
        var card=Surface(null,0,12,"Field","Line");
        card.Height=height;
        card.Background=Design.Wallpaper(a.Backdrop,Design.Ambient(a),a.Glow);
        var pane=Surface(null,0,8,"Surface","Line");
        pane.HorizontalAlignment=HorizontalAlignment.Stretch;pane.Margin=Pad(height*.22,height*.19);
        pane.Background=Design.Paint("CardFill");pane.BorderBrush=Design.Paint("CardRim");
        var dot=ColorDot(AppearanceSettings.IsHex(a.CustomAccent)?Design.ColorOf(a.CustomAccent):Design.Swatch(a.Palette),height*.22);
        dot.HorizontalAlignment=HorizontalAlignment.Left;
        pane.Child=Gap(dot,height*.14);
        card.Child=pane;
        return card;
    }
    void SaveStyle(){
        var input=Field("",T("lookName"));input.MaxLength=36;
        var error=Detail(T("lookExists"));error.Foreground=Ink("Danger");ShowIf(error,false);
        var save=Btn(T("save"),()=>{
            string title=input.Text.Trim();
            if(title.Length==0||title.Any(Char.IsControl)||s.Looks.Count>=12)return;
            if(s.Looks.Any(a=>String.Equals(title,a.LookName,StringComparison.OrdinalIgnoreCase))){ShowIf(error,true);return;}
            s.Looks.Add(s.CaptureLook(title));Save();
            Dismiss();Notify(T("lookSaved"));
        },null,"Primary");
        save.IsDefault=true;save.IsEnabled=false;
        input.TextChanged+=(o,e)=>{ShowIf(error,false);save.IsEnabled=!String.IsNullOrWhiteSpace(input.Text)&&!input.Text.Any(Char.IsControl);};
        OpenDialog(T("lookSave"),V(HintBox(input,T("lookName")),Gap(error,0,6)),434,input,Actions(save));
    }
}
