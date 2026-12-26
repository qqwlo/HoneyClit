using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
partial class Shell {
 internal void CheckFirstFrame(){
  if(!IsVisible||root.ActualWidth<700||content.ActualWidth<500||title.ActualHeight<10||
     !powerButton.IsVisible||powerButton.ActualWidth<40||chart.ActualWidth<100||navHighlight.ActualWidth<10)
     throw new Exception("incomplete layout");
 }
 internal void RefreshBenchmark(){
  var sw=Stopwatch.StartNew();
  for(int i=0;i<80;i++)RefreshPage();
  Console.WriteLine("refresh80_ms="+sw.ElapsedMilliseconds);
 }
}
class Startup {
 [STAThread] public static void Main(string[] args){
  var sw=Stopwatch.StartNew();
  Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyStartup-"+Guid.NewGuid().ToString("N"));
  var app=new Application();Console.WriteLine("app="+sw.ElapsedMilliseconds);
  var state=new State{Lang=1,Theme=1,AnimationMode=1};
  for(int i=0;i<50;i++)state.Nodes.Add(new Node{Config=new System.Collections.Generic.Dictionary<string,object>{{"tag","Frankfurt DE "+i},{"type","http"},{"server","127.0.0.1"},{"server_port",8080}}});
  state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);Console.WriteLine("design="+sw.ElapsedMilliseconds);
  var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
  Console.WriteLine("shell="+sw.ElapsedMilliseconds);
  shell.SourceInitialized+=(o,e)=>Console.WriteLine("source="+sw.ElapsedMilliseconds);
  shell.Loaded+=(o,e)=>Console.WriteLine("loaded="+sw.ElapsedMilliseconds);
  if(args.Length>0&&args[0]=="max")shell.WindowState=WindowState.Maximized;
  bool seen=false;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
  timer.Tick+=(o,e)=>{throw new TimeoutException("no first frame");};timer.Start();
  shell.ContentRendered+=(o,e)=>{
    if(seen)return;seen=true;timer.Stop();
    Console.WriteLine("first_ms="+sw.ElapsedMilliseconds);
    shell.CheckFirstFrame();
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)shell.ActualWidth,(int)shell.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    bmp.Render((System.Windows.Media.Visual)shell.Content);
    var pixels=new int[bmp.PixelWidth*bmp.PixelHeight];
    bmp.CopyPixels(pixels,bmp.PixelWidth*4,0);
    int bright=0;
    foreach(int pixel in pixels)if(((pixel>>16)&255)>170&&((pixel>>8)&255)>170)bright++;
    if(bright<500)throw new Exception("blank first frame");
    Console.WriteLine("bright_pixels="+bright);
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
    using(var output=File.Create("build/first-frame.png"))encoder.Save(output);
    shell.RefreshBenchmark();shell.Close();
  };
  app.Run(shell);
  if(!seen)throw new Exception("not shown");
  File.Delete(Path.Combine(Store.Dir,"state"));Directory.Delete(Store.Dir);
 }
}
