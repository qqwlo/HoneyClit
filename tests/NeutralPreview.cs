// Run against the dev executable, never its entry point or normal profile.
using System;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Windows.Input;
using Map=System.Collections.Generic.Dictionary<string,object>;

class NeutralPreview {
 static readonly Assembly dev=typeof(State).Assembly;
 const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
 static Window shell;
 static FrameworkElement root;
 static string folder;
 static object Call(string type,string method,params object[] args){
  return dev.GetType(type).GetMethod(method,Any).Invoke(type=="Shell"?shell:null,args);
 }
 static FieldInfo Field(string key){return shell.GetType().GetField(key,Any);}
 static T Get<T>(string key){return (T)Field(key).GetValue(shell);}
 static void Set(string key,object val){Field(key).SetValue(shell,val);}
 static void Require(bool ok,string key){if(!ok)throw new Exception(key);}
 static void Capture(string name,double scale=1){
  root.UpdateLayout();
  var image=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*scale),(int)Math.Ceiling(root.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
  image.Render(root);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
  using(var f=File.Create("build/preview-neutral/"+name+".png"))enc.Save(f);
 }
 static async Task Frame(){await Task.Delay(100);root=Get<FrameworkElement>("root");root.UpdateLayout();}
 static void AtDpi(string name,double scale){
  var dpi=VisualTreeHelper.GetDpi(root);
  shell.Content=null;
  try{
   VisualTreeHelper.SetRootDpi(root,new DpiScale(scale,scale));
   root.Measure(new Size(shell.Width,shell.Height));
   root.Arrange(new Rect(0,0,shell.Width,shell.Height));
   root.UpdateLayout();
   Require(Math.Abs(VisualTreeHelper.GetDpi(root).DpiScaleX-scale)<.01,"DPI");
   Capture(name,scale);
  }finally{VisualTreeHelper.SetRootDpi(root,dpi);shell.Content=root;shell.UpdateLayout();}
 }
 static void CheckNav(){
  var rail=Get<Grid>("rail");var version=Get<Button>("versionButton");
  var p=rail.TranslatePoint(new Point(),root).Y;
  var y=version.TranslatePoint(new Point(),root).Y;
  Require(p+rail.ActualHeight<=y+1&&Math.Abs(2*p+rail.ActualHeight-y)<3,"nav "+p+" "+y);
  var btn=Get<Button>("powerButton");
  Require(btn.Focusable&&btn.IsTabStop&&btn.ToolTip!=null&&AutomationProperties.GetName(btn).Length>0,"power keyboard");
  Require(btn.PredictFocus(FocusNavigationDirection.Down)!=null,"navigation");
 }
 static async Task Run(){
  folder=Path.Combine(Path.GetTempPath(),"HoneyPreview-"+Guid.NewGuid().ToString("N"));
  dev.GetType("Store").GetField("Dir",Any).SetValue(null,folder);
  var s=new State{Lang=1,Theme=2,Mode=2,Policy=0,Auto=true,ExcludeLte=true,GraphPeriod=300,Cumulative=true,AnimationMode=2};
  var node=new Node{Config=new Map{{"tag","BRIDGE-Германия"},{"type","http"},{"server","example.invalid"},{"server_port",443}},Last=39,Good=1};
  s.Nodes.Add(node);
  Call("Words","Language",1);Call("Design","Start");Call("Design","Apply",s);
  shell=(Window)Activator.CreateInstance(dev.GetType("Shell"),Any,null,new object[]{s,true},null);
  shell.ShowInTaskbar=false;shell.WindowStartupLocation=WindowStartupLocation.Manual;shell.Left=-8000;shell.Top=40;
  shell.Show();await Frame();
  var samples=Get<IList>("samples");var pt=dev.GetType("TrafficPoint");
  double a=0,b=0;
  for(int i=0;i<=300;i++){
   object v=Activator.CreateInstance(pt);
   a+=100+(i%37==0&&i>0?37000:0)+(i==132?240000:i==199?410000:i==247?305000:i==285?209000:0);
   b+=95+(i%43==0&&i>0?45000:0)+(i==132?240000:i==199?690000:i==247?305000:0);
   pt.GetField("Time").SetValue(v,(double)i);pt.GetField("Received").SetValue(v,a);pt.GetField("Sent").SetValue(v,b);samples.Add(v);
  }
  foreach(int theme in new[]{2,1}){
   string prefix=theme==2?"Light":"AMOLED";
   shell.Width=1274;shell.Height=696;Call("Shell","Theme",theme);await Frame();
   foreach(int id in new[]{1,7,4,2,3,5,6,0}){
    Call("Shell","Navigate",id,false);await Frame();Capture(prefix+"-"+id);
   }
   Require(Get<Border>("powerRing").Opacity==0,"offline");
   Set("running",s);Set("current",node);
   Call("Shell","RenderOverview");await Frame();CheckNav();
   Require(Get<string>("powerTone")=="PowerOn","connected");
   Capture(prefix);AtDpi(prefix+"-125",1.25);AtDpi(prefix+"-150",1.5);
   foreach(var cc in new[]{"DE","US","NL","JP","SE","GB","FR","CA","RU"}){
    var bg=Get<FrameworkElement>("homeBackdrop");
    node.Config["tag"]="BRIDGE-"+Call("Countries","Name",cc);
    Call("Shell","RenderOverview");
    root.UpdateLayout();
    var host=(FrameworkElement)bg.Parent;
    var pos=bg.TranslatePoint(new Point(),root);
    var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
    bmp.Render(root);var e=new PngBitmapEncoder();
    e.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,new Int32Rect((int)host.TranslatePoint(new Point(),root).X-25,(int)pos.Y-1,(int)host.ActualWidth+26,(int)bg.ActualHeight+2))));
    using(var file=File.Create("build/preview-neutral/"+prefix+"-"+cc+".png"))e.Save(file);
   }
   node.Last=250;Call("Shell","RenderOverview");Require(Get<string>("powerTone")=="PowerSlow","slow");
   Set("linkFailed",true);Call("Shell","RenderOverview");Require(Get<string>("powerTone")=="PowerLost","lost");
   Capture(prefix+"-lost");Set("linkFailed",false);node.Last=39;Call("Shell","RenderOverview");
   shell.Width=800;shell.Height=550;await Frame();CheckNav();Capture(prefix+"-min");AtDpi(prefix+"-min150",1.5);
   s.Mode=3;Call("Shell","RenderOverview");
   Require(Get<Border>("powerRing").Opacity==0,"direct mode");
   s.Mode=2;
   Set("running",null);Set("current",null);Call("Shell","RenderOverview");await Frame();
   var rail=Get<Grid>("rail");
   var scroll=(ScrollViewer)LogicalTreeHelper.GetParent(rail);
   scroll.Height=205;await Frame();
   Require(scroll.ScrollableHeight>0,"navigation scroll");
   scroll.ScrollToEnd();await Frame();
   Require(scroll.VerticalOffset>0&&scroll.TranslatePoint(new Point(0,scroll.ActualHeight),root).Y<=
    Get<Button>("versionButton").TranslatePoint(new Point(),root).Y+1,"version overlap");
   scroll.ClearValue(FrameworkElement.HeightProperty);
   Console.WriteLine(prefix+" OK");
  }
  Require(!(Call("Countries","FlagImage","ZZ",22d) is Border),"unknown flag");
  int count=0;
  foreach(string line in File.ReadAllLines("UI/Countries.txt")){
   var code=line.Split('|')[0];
   var image=Call("Countries","FlagImage",code,22d) as Border;
   Require(image!=null&&((ImageBrush)image.Background).ImageSource.Width>0,code);count++;
  }
  Console.WriteLine("Flags "+count);
  s.AnimationMode=1;Call("Shell","Theme",2);await Frame();
  Set("running",s);Set("current",node);Call("Shell","RenderOverview");
  await Task.Delay(330);
  Require(Get<Border>("powerRing").Opacity==1,"LED fade in");
  Set("running",null);Set("current",null);Call("Shell","RenderOverview");
  await Task.Delay(330);
  Require(Get<Border>("powerRing").Opacity==0,"LED fade out");
  Console.WriteLine("DPI, focus traversal, direct mode, unknown flag and LED transitions OK");
 }
 [STAThread] static int Main(){
  Directory.CreateDirectory("build/preview-neutral");
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(o,e)=>{
   int code=0;
   try{await Run();}catch(Exception ex){Console.WriteLine(ex);code=1;}
   if(shell!=null){Set("running",null);shell.Close();}
   if(folder!=null&&Directory.Exists(folder))File.Delete(Path.Combine(folder,"state"));
   app.Shutdown(code);
  };
  return app.Run();
 }
}
