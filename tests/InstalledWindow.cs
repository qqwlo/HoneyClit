using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Exercise the exact installed WPF assembly without taking over the user's single instance.
class InstalledWindow {
 [STAThread] public static void Main(string[] args){
  var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
  var app=new Application();
  var temp=Path.Combine(Path.GetTempPath(),"HoneyInstalled-"+Guid.NewGuid().ToString("N"));
  var store=assembly.GetType("Store");
  var dir=store.GetField("Dir");
  if(args.Length>1){
   bool portable=args[1]=="portable";
   string expected=portable?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data"):
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HoneyClit");
   if((string)dir.GetValue(null)!=expected)throw new Exception("Wrong profile root");
   if(portable){
    if(Directory.Exists(expected))throw new Exception("Data already present");
    store.GetMethod("CheckPortable").Invoke(null,null);
    var st=assembly.GetType("State");
    var initial=store.GetMethod("Read").MakeGenericMethod(st).Invoke(null,new object[]{"state"});
    foreach(var field in new[]{"Nodes","Feeds"})
     if(((System.Collections.ICollection)st.GetField(field).GetValue(initial)).Count!=0)throw new Exception("Nonempty profile");
    store.GetMethod("Save").Invoke(null,new object[]{initial,"state"});
    store.GetMethod("Read").MakeGenericMethod(st).Invoke(null,new object[]{"state"});
    File.Delete(Path.Combine(expected,"state"));Directory.Delete(expected);
    Console.WriteLine("Portable empty, protected state roundtrip OK");
   }
  }
  dir.SetValue(null,temp);
  var type=assembly.GetType("State");
  var state=Activator.CreateInstance(type);
  type.GetField("Lang").SetValue(state,1);
  type.GetField("Theme").SetValue(state,2);
  assembly.GetType("Words").GetMethod("Language").Invoke(null,new object[]{1});
  var design=assembly.GetType("Design");
  design.GetMethod("Start").Invoke(null,null);
  design.GetMethod("Apply").Invoke(null,new[]{state});
  var window=(Window)Activator.CreateInstance(assembly.GetType("Shell"),new[]{state,(object)true});
  window.ShowInTaskbar=false;window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-8000;
  bool seen=false;
  window.ContentRendered+=(o,e)=>{
    if(seen)return;seen=true;
    var bitmap=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
    bitmap.Render((Visual)window.Content);
    var pixels=new int[bitmap.PixelWidth*bitmap.PixelHeight];bitmap.CopyPixels(pixels,bitmap.PixelWidth*4,0);
    int dark=0;foreach(int p in pixels)if((p&255)<120&&(p>>24)!=0)dark++;
    if(dark<500)throw new Exception("missing content");
    Console.WriteLine("Installed first frame OK, dark pixels="+dark);
    window.Close();
  };
  app.Run(window);
  File.Delete(Path.Combine(temp,"state"));Directory.Delete(temp);
 }
}
