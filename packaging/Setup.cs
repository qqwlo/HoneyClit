using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Honey Clit Setup")]
[assembly: AssemblyVersion("1.22.0.0")]
[assembly: AssemblyProduct("Honey Clit")]
class Setup {
 static readonly Assembly Self=Assembly.GetExecutingAssembly();
 static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","HoneyClit",
#if CHECK
 "PackageTest"
#else
 "Client"
#endif
 );
 static readonly string Client=Path.Combine(Root,"Honey Clit.exe");
 static bool busy,done;
 static Window window;
 static T Find<T>(string id) where T:class{return (T)window.FindName(id);}
 static Brush Ink(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}
 static void Theme(bool dark){
  string[] names={"Back","Ink","Muted","Soft","Line","Accent","ButtonInk"};
  string[] colors=dark?new[]{"#121515","#F4F7F6","#ACB9B5","#202524","#333D39","#91E5C2","#10231A"}
                       :new[]{"#F5F8FC","#172333","#4E5C70","#E8EFF8","#D3DFED","#285F9F","#FFFFFF"};
  for(int i=0;i<names.Length;i++)window.Resources[names[i]]=Ink(colors[i]);
  window.Resources["Back"]=new LinearGradientBrush(((SolidColorBrush)window.Resources["Back"]).Color,
    (Color)ColorConverter.ConvertFromString(dark?"#090B0B":"#E4ECFA"),55);
 }
 static void Enter(string name,int delay){
  if(!SystemParameters.ClientAreaAnimation)return;
  var el=Find<FrameworkElement>(name);
  var offset=new TranslateTransform();el.RenderTransform=offset;
  var fade=new DoubleAnimation(.1,1,TimeSpan.FromMilliseconds(230)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
  var lift=new DoubleAnimation(7,0,TimeSpan.FromMilliseconds(290)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
  el.Opacity=.1;offset.Y=7;fade.BeginTime=lift.BeginTime=TimeSpan.FromMilliseconds(delay);
  el.BeginAnimation(UIElement.OpacityProperty,fade);
  offset.BeginAnimation(TranslateTransform.YProperty,lift);
 }
 static void Stage(string title,string hint,string detail,string sub,string caption){
  Find<TextBlock>("TitleText").Text=title;Find<TextBlock>("Hint").Text=hint;
  Find<TextBlock>("Detail").Text=detail;Find<TextBlock>("PathLabel").Text=sub;
  Find<Button>("Action").Content=caption;
  Find<CheckBox>("Desktop").Visibility=busy||done?Visibility.Hidden:Visibility.Visible;
  Find<Button>("Action").IsEnabled=Find<Button>("Exit").IsEnabled=!busy;
  Enter("Body",0);Enter("Action",45);
 }
 static bool Running(){
  Mutex m;
  if(!Mutex.TryOpenExisting(@"Local\HoneyClit.Instance",out m))return false;
  m.Dispose();return true;
 }
 static void Install(bool desktop
#if CHECK
 ,bool corrupt=false
#endif
 ){
  // CreateNew and the open handle prevent replacement between validation and execution.
  string file=Path.Combine(Path.GetTempPath(),"HoneySetup-"+Guid.NewGuid().ToString("N")+".exe");
  bool created=false;
  try{
   using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    using(var data=Self.GetManifestResourceStream("Payload"))data.CopyTo(output);
#if CHECK
    if(corrupt)output.SetLength(output.Length-1);
#endif
   }
   using(var guard=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    using(var hash=SHA256.Create())
     if(BitConverter.ToString(hash.ComputeHash(guard)).Replace("-","")!=PayloadHash.Value)throw new InvalidDataException();
    var start=new ProcessStartInfo(file,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /TASKS="+(desktop?"desktop":"\"\"")){
     UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory,CreateNoWindow=true};
    using(var p=Process.Start(start)){
     p.WaitForExit();if(p.ExitCode!=0||!File.Exists(Client))throw new IOException();
    }
   }
  }finally{if(created)try{File.Delete(file);}catch(IOException){}}
 }
 static async void Click(object sender,RoutedEventArgs e){
  if(busy)return;
  try{
   if(done){
    Process.Start(new ProcessStartInfo(Client){UseShellExecute=false,WorkingDirectory=Root});
    window.Close();return;
   }
   if(Running()){
    Stage("Приложение открыто","Выберите «Выйти» в меню трея и повторите установку.","Подключение останется активным до выхода","Профиль сохранится при обновлении","Повторить");return;
   }
   busy=true;
   bool desktop=Find<CheckBox>("Desktop").IsChecked==true;
   Stage("Устанавливаем","Проверяем пакет и копируем файлы приложения.","Подождите несколько секунд","Все компоненты уже в пакете","Установка…");
   await Task.Run(()=>Install(desktop));
   busy=false;done=true;
   Stage("Установка завершена","Откройте Honey Clit и добавьте подписку или импортируйте конфигурацию VPN.","Honey Clit в меню «Пуск»","Для удаления откройте «Установленные приложения»","Открыть  →");
  }catch{
   busy=false;
   Stage(done?"Не удалось открыть":"Установка прервана","Проверьте доступ к папке, свободное место и целостность пакета.","Повторите попытку","При необходимости скачайте установщик заново","Повторить");
  }
 }
 [STAThread] static int Main(){
  var app=new Application();
  using(var xml=Self.GetManifestResourceStream("Layout"))window=(Window)XamlReader.Load(xml);
  Theme((int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0);
  using(var ico=Self.GetManifestResourceStream("Earth")){
   var frames=new IconBitmapDecoder(ico,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
   window.Icon=Find<Image>("Earth").Source=frames[0];
   foreach(var frame in frames)if(frame.PixelWidth==64)Find<Image>("Earth").Source=frame;
  }
  var box=Find<CheckBox>("Desktop");
  if(File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Honey Clit.lnk"))){
   box.IsEnabled=false;box.IsChecked=false;box.Content="Существующий ярлык останется без изменений";
  }
  window.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)window.DragMove();};
  window.Closing+=(s,e)=>e.Cancel=busy;
  window.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!busy)window.Close();};
  Find<Button>("Exit").Click+=(s,e)=>window.Close();
  Find<Button>("Action").Click+=Click;
  window.Loaded+=(s,e)=>{Enter("Body",0);Enter("Action",65);};
#if CHECK
  window.ShowActivated=false;window.ShowInTaskbar=false;window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-8000;
  window.ContentRendered+=async(s,e)=>{
   foreach(bool dark in new[]{true,false}){
    Theme(dark);box.IsEnabled=true;box.IsChecked=true;box.Content="Создать ярлык на рабочем столе";
    await Task.Delay(480);
    var bmp=new RenderTargetBitmap(542,392,96,96,PixelFormats.Pbgra32);bmp.Render(window);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var f=File.Create("build/setup-"+(dark?"dark":"light")+".png"))png.Save(f);
   }
   try{
    await Task.Run(()=>{
     try{Install(false,true);throw new Exception("Damaged package accepted");}
     catch(InvalidDataException){}
     Install(false);
    });
    app.Shutdown(0);
   }catch(Exception err){File.WriteAllText("build/setup-failure.log",err.ToString());app.Shutdown(1);}
  };
#endif
  return app.Run(window);
 }
}
