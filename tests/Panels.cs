using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

partial class Shell
{
    static IEnumerable<ButtonBase> ControlsIn(DependencyObject parent){
        if(parent is ButtonBase)yield return (ButtonBase)parent;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            foreach(var b in ControlsIn(VisualTreeHelper.GetChild(parent,i)))yield return b;
    }
    ButtonBase FindControl(string label){
        root.UpdateLayout();
        var result=ControlsIn(dialogOpen?(DependencyObject)dialog:root).FirstOrDefault(b=>b.IsVisible&&AutomationProperties.GetName(b)==label);
        if(result==null)throw new Exception("button "+label);
        return result;
    }
    void PressControl(string label){
        var b=FindControl(label);
        if(!b.IsEnabled)throw new Exception("disabled "+label);
        if(b is ToggleButton)((ToggleButton)b).IsChecked=((ToggleButton)b).IsChecked!=true;
        b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,b));
    }
    void PanelImage(string name){
        root.UpdateLayout();
        var image=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create("build/screens/"+name+".png"))encoder.Save(file);
    }
    static void Expect(bool condition,string label){
        if(!condition)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static IEnumerable<T> Parts<T>(DependencyObject root) where T:DependencyObject{
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var item in Parts<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    async Task CheckStudio(){
        var old=Store.Parse<State>("{\"Accent\":\"#F6B942\",\"Palette\":1,\"Theme\":2,\"Glass\":-999,\"Looks\":[null]}");
        old.Normalize();
        Expect(old.Accent==""&&old.Palette==1&&old.Glass==0&&old.Tempo==100&&old.Theme==2&&old.Looks.Count==0,"legacy appearance");
        var rng=new Random(1);
        for(int i=0;i<4096;i++){
            var c=Color.FromRgb((byte)rng.Next(256),(byte)rng.Next(256),(byte)rng.Next(256));
            double h=0,a,b;ColorModel.ToHsv(c,ref h,out a,out b);
            if(ColorModel.FromHsv(h,a,b)!=c)throw new Exception("HSV round trip");
        }
        PressControl(T("lookCustom"));await Task.Delay(110);PanelImage("studio-picker-small");
        var fields=Parts<TextBox>(dialog).ToArray();
        var layers=Parts<Spectrum>(dialog).ToArray();
        Expect(fields.Length==4&&layers.Length==2&&dialog.ActualHeight<=ActualHeight-60,"picker fits");
        layers[1].Pick(.5,.5);layers[0].Pick(1,0);
        Expect(fields[0].Text=="#00FFFF","hue and saturation");
        fields[0].Text="#BBBBBX";Expect(!FindControl(T("apply")).IsEnabled,"hex validation");
        fields[0].Text="12abCD";Expect(fields[2].Text=="171","hex to RGB");
        fields[1].Text="260";Expect(!FindControl(T("apply")).IsEnabled,"RGB validation");
        fields[1].Text="78";Expect(fields[0].Text=="#4EABCD","RGB to hex");
        PressControl(T("cancel"));Expect(s.CustomAccent==""&&s.RecentColors.Count==0&&workspace.Effect==null,"cancel restores color");
        Width=1238;Height=690;await Task.Delay(125);
        PressControl(T("lookCustom"));await Task.Delay(120);
        Parts<TextBox>(dialog).First().Text="#60D5FF";PanelImage("studio-picker");
        PressControl(T("apply"));Expect(s.CustomAccent=="#60D5FF"&&s.RecentColors.Single()==s.CustomAccent,"custom accent");
        PressControl(T("choose"));await Task.Delay(60);
        Parts<TextBox>(dialog).First().Text="#FFC566";PressControl(T("apply"));
        Expect(s.FocusChosen&&s.Accent=="#FFC566","custom focus");
        PressControl(T("lookPlain"));root.UpdateLayout();PanelImage("studio-plain");
        PressControl(T("lookWave"));
        var levels=Parts<Slider>(root).ToArray();
        levels.Single(x=>AutomationProperties.GetName(x)==T("lookGlass")).Value=85;
        levels.Single(x=>AutomationProperties.GetName(x)==T("lookCards")).Value=30;
        levels.Single(x=>AutomationProperties.GetName(x)==T("lookButtons")).Value=9;
        levels.Single(x=>AutomationProperties.GetName(x)==T("lookTempo")).Value=90;
        Expect(s.Glass==85&&s.Curve==30&&s.ButtonCurve==9&&Motion.Speed==90,"live material and speed");
        PressControl(T("lookStyles"));PressControl(T("lookSave"));root.UpdateLayout();
        Parts<TextBox>(dialog).Single().Text="Полярное сияние";PressControl(T("save"));
        SaveNow();var saved=Store.Read<State>();saved.Normalize();
        Expect(saved.Looks.Count==1&&!Store.Json(saved.Looks[0]).Contains("Rules")&&saved.Looks[0].Glass==85,"style serialization without network settings");
        PressControl(T("lookStyles"));await Task.Delay(100);PanelImage("studio-library");
        PressControl(T("style3"));await Task.Delay(100);
        Expect(s.Backdrop==2&&s.CustomAccent==""&&s.Looks.Count==1,"built-in style");
        PressControl(T("lookStyles"));PressControl("Полярное сияние");await Task.Delay(100);
        Expect(s.Glass==85&&s.CustomAccent=="#60D5FF"&&s.Rules=="app.exe","restore named style");
        PanelImage("studio-dark");
        PressControl(T("lookStyles"));PressControl(T("delete")+" Полярное сияние");PressControl(T("delete"));
        Expect(s.Looks.Count==0,"delete style");Dismiss();
        s.ApplyLook(new AppearanceSettings{Palette=1,Theme=1,AnimationMode=2});Theme(1);
        await Task.Delay(100);
    }
    internal async Task ExercisePanels(){
        await Task.Delay(150);
        Navigate(Routes,false);
        PressControl(T("policy1"));
        await Task.Delay(150);
        Expect(s.Mode==1&&s.Policy==0,"empty include keeps existing connection settings");
        rulesEditor.Text="# note\r\n\r\nexample.org\r\n10.0.0.1/43";
        await Task.Delay(300);
        PressControl(T("routeErrorLine",4));
        Expect(rulesEditor.SelectedText.Trim()=="10.0.0.1/43","focus on invalid line");
        rulesEditor.Text="example.org\r\n*.example.org\r\n192.0.2.0/24";
        AppendRules(new[]{"browser.exe","BROWSER.EXE","client.exe"});
        await Task.Delay(300);
        var summary=RouteSummary.Read(rulesEditor.Text);
        Expect(!summary.Invalid&&summary.Apps==2&&summary.Domains==1&&summary.Networks==1,"unique rule counts");
        Expect(s.Mode==2&&s.Policy==1&&s.Rules.Contains("browser.exe"),"EXE selects TUN and saves without Apply");
        Navigate(Smart,false);await Task.Delay(100);
        Expect(s.Mode==2&&!smartTimer.IsEnabled,"opening Smart keeps TUN selected");
        PanelImage("smart-empty");
        PressControl(T("smartEnable"));await Task.Delay(100);
        Expect(s.Mode==State.SmartMode&&s.BeforeSmartMode==2&&s.Policy==1&&s.Rules.Contains("browser.exe"),"Smart preserves EXE rules");
        PressControl("YouTube");await Task.Delay(100);
        Expect(!s.DirectYouTube&&s.DirectDiscord&&File.ReadAllText(SmartRules.Bypass).Contains("discord.com")&&!File.ReadAllText(SmartRules.Bypass).Contains("youtube.com"),"independent service switches");
        PressControl("Discord");await Task.Delay(110);
        Expect(!s.DirectYouTube&&!s.DirectDiscord,"both services routed by the list");
        SaveNow();
        var storedSmart=Store.Read<State>();storedSmart.Normalize();
        Expect(storedSmart.Mode==State.SmartMode&&!storedSmart.DirectYouTube&&!storedSmart.DirectDiscord,"new mode and switches persisted");
        PressControl("YouTube");await Task.Delay(110);PressControl("Discord");await Task.Delay(110);
        smartRecord=new SmartRecord{Domains=82108,Addresses=34809,Networks=69,Checked=DateTime.UtcNow.Ticks,Changed=DateTime.UtcNow.Ticks};
        RefreshPage();PanelImage("smart-dark");
        Width=800;Height=550;await Task.Delay(100);PanelImage("smart-small");
        Navigate(Home,false);await Task.Delay(70);PanelImage("smart-home");
        Expect(modeText.Text==T("mode4")&&policyText.Text==T("smartProfile"),"Smart home profile");
        ModeDialog();await Task.Delay(50);FindControl(T("mode4")+"  ·  "+T("modeUse4"));Dismiss();
        Navigate(Smart,false);PressControl(T("smartEnable"));await Task.Delay(100);
        Expect(s.Mode==2&&s.Rules.Contains("browser.exe")&&s.Policy==1,"restore TUN selection and EXE rules");
        Width=1274;Height=696;await Task.Delay(120);
        Navigate(Customize,false);PressControl(T("palette1"));await Task.Delay(80);
        Expect(s.Palette==1&&Design.Brush("AccentInk").Color==Design.Swatch(1),"accent");
        Navigate(Routes,false);await Task.Delay(90);
        Expect(routeDraft.Mode==2&&rulesEditor.Text.Contains("browser.exe"),"draft survives navigation and palette changes");
        PanelImage("routing-preview");
        PressControl(T("policy2"));await Task.Delay(180);
        Expect(routeDraft.Policy==2&&s.Policy==2&&s.Mode==2,"exclude auto-saves in TUN");
        PressControl(T("policy1"));await Task.Delay(180);
        Expect(s.Policy==1,"include auto-saves in TUN");
        rulesEditor.Text=String.Join("\n",Enumerable.Range(1,2048).Select(i=>"test"+i+".example.org"));
        await Task.Delay(230);
        rulesEditor.Text="app.exe";
        await Task.Delay(950);
        Expect(s.Rules=="app.exe"&&routeDraft.Rules==s.Rules,"latest draft wins over large import");
        Width=800;Height=550;await Task.Delay(150);
        PanelImage("routing-small");
        Navigate(Customize,false);await Task.Delay(150);
        PanelImage("look-small");
        await CheckStudio();
        PressControl(T("lookCard")+": "+T("art0"));PressControl(T("art1"));
        PressControl(T("lookCompact"));PressControl(T("lookSubtitles"));
        PressControl(T("lookLight"));await Task.Delay(120);
        Width=1274;Height=696;await Task.Delay(180);
        Expect(s.FlagStyle==1&&s.CompactMenu&&s.HideIntro&&compact&&!intro.IsVisible&&!Design.Dark,"customization applied");
        PanelImage("look-preview");
        SaveNow();
        var saved=Store.Read<State>();
        Expect(saved.FlagStyle==1&&saved.Palette==1&&saved.CompactMenu&&saved.HideIntro&&saved.Rules==s.Rules,"saved settings separate from edits");
        PressControl(T("reset"));PressControl(T("reset"));await Task.Delay(110);
        Expect(!s.CompactMenu&&!s.HideIntro&&s.FlagStyle==0&&s.Palette==0&&s.Mode==2&&s.Policy==1&&s.Rules==saved.Rules,"appearance reset preserves routing");
        s.Lang=2;Words.Language(2);BuildShell(Routes);
        await Task.Delay(100);PanelImage("routing-en");
        rulesEditor.Text="invalid / network";await Task.Delay(290);
        Expect(s.Rules==saved.Rules,"invalid input never overwrites saved routes");
        PressControl(T("routeRevert"));
        Expect(routeDraft.Rules==saved.Rules,"restore saved list");
        Navigate(Customize,false);await Task.Delay(120);PanelImage("look-en");
        PressControl(T("on"));await Task.Delay(180);
        PressControl(T("lookCustom"));await Task.Delay(320);
        Dismiss();await Task.Delay(300);
        Expect(workspace.Effect==null&&!dialogOpen&&!overlay.IsVisible,"animated picker closes");
        PressControl(T("lookLight"));await Task.Delay(430);
        Expect(!Design.Dark&&root.Children.OfType<Image>().Count()==0,"theme transition released");
        Navigate(Smart,false);await Task.Delay(90);PanelImage("smart-light");
        Navigate(Customize,false);
        PressControl(T("lookCustom"));await Task.Delay(330);PanelImage("studio-picker-light");
        Dismiss();await Task.Delay(300);
    }
}
class Panels
{
    [STAThread] static void Main(){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyPanels-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory("build/screens");
        var app=new Application();
        var state=new State{Mode=1,Lang=1,Theme=1,AnimationMode=2};
        Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var w=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        w.Loaded+=async(o,e)=>{try{await w.ExercisePanels();}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}finally{w.Close();}};
        app.Run(w);
        File.Delete(Path.Combine(Store.Dir,"state"));
        if(File.Exists(SmartRules.Bypass))File.Delete(SmartRules.Bypass);
        if(Directory.Exists(SmartRules.DirectoryPath))Directory.Delete(SmartRules.DirectoryPath);
        if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir);
    }
}
