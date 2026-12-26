using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

class FlagTest {
 [STAThread] static void Main(){
  var app=new Application();
  app.Startup+=async (sender,args)=>{
   try{
    foreach(int theme in new[]{1,2}){
     Design.Apply(new State{Theme=theme,AnimationMode=2});
     var backdrop=new CountryBackdrop();
     backdrop.Width=260;
     backdrop.Measure(new Size(260,296));backdrop.Arrange(new Rect(0,0,260,296));
     var layer=(Canvas)backdrop.Children[0];
     var picture=(Border)layer.Children[0];
     ImageSource previous=null;
     int count=0;
     AppDomain.MonitoringIsEnabled=true;
     long allocated=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
     var timer=System.Diagnostics.Stopwatch.StartNew();
     foreach(string line in System.IO.File.ReadAllLines("UI/Countries.txt")){
      string code=line.Split('|')[0];
      backdrop.SetCountry(code);
      backdrop.UpdateLayout();
      if(!(picture.Width>0&&picture.Height>0)||Canvas.GetLeft(picture)>100||Canvas.GetLeft(picture)+picture.Width<260)throw new Exception(code);
      count++;
      var source=((ImageBrush)picture.Background).ImageSource;
      if(source==null||source==previous||layer.Opacity<=0||backdrop.IsHitTestVisible)throw new Exception(code);
      previous=source;
     }
     Console.WriteLine("Flags {0}: {1} ms, allocated {2} bytes",theme,timer.ElapsedMilliseconds,AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-allocated);
     backdrop.SetCountry(null);
     await System.Threading.Tasks.Task.Delay(350);
     if(layer.Opacity!=0)throw new Exception("Disconnect");
     Console.WriteLine(count+" flags and disconnect OK, theme "+theme);
    }
    app.Shutdown(0);
   }catch(Exception e){Console.WriteLine(e);app.Shutdown(1);}
  };
  Environment.ExitCode=app.Run();
 }
}
