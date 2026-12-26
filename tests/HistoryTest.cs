using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class Shell
{
    async Task TestHistory()
    {
        Hide();
        CheckHistory();
        if(dialogOpen||!historyPending)throw new Exception("Hidden startup");
        Reveal();
        await Task.Delay(260);
        if(!dialogOpen||historyBlur==null||historyPending)throw new Exception("First reveal");
        var source=PresentationSource.FromVisual(this);
        var esc=new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        RaiseEvent(esc);
        await Task.Delay(250);
        if(!esc.Handled||dialogOpen||workspace.Effect!=null)throw new Exception("Escape");
        CheckHistory();
        if(dialogOpen||historyPending)throw new Exception("Duplicate automatic display");
        versionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!dialogOpen||historyBlur==null)throw new Exception("Version button");
        Dismiss();
        await Task.Delay(250);
        Store.Save(new HistoryMarker{Version="1.01-beta"},"history-seen");
        CheckHistory();
        if(!dialogOpen||Store.Read<HistoryMarker>("history-seen").Version!=App.Version)throw new Exception("Update");
        Console.WriteLine("History OK, theme "+s.Theme);
    }

    public Task RunHistoryTest(){return TestHistory();}
}

class HistoryTest
{
    [STAThread] static void Main()
    {
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Design.Start();
        app.Startup+=async(o,e)=>{
            try{
                foreach(int theme in new[]{1,2}){
                    Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyHistory-"+Guid.NewGuid().ToString("N"));
                    var state=new State{Theme=theme,Lang=theme};
                    Words.Language(state.Lang);Design.Apply(state);
                    var shell=new Shell(state,true){ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000};
                    try{shell.Show();await Task.Delay(350);await shell.RunHistoryTest();}
                    finally{
                        shell.EmergencyCleanup();shell.Close();
                        if(Directory.Exists(Store.Dir)){
                            File.Delete(Path.Combine(Store.Dir,"history-seen"));
                            File.Delete(Path.Combine(Store.Dir,"state"));
                            Directory.Delete(Store.Dir);
                        }
                    }
                }
            }catch(Exception error){Console.WriteLine(error);Environment.ExitCode=1;}
            app.Shutdown(Environment.ExitCode);
        };
        app.Run();
    }
}
