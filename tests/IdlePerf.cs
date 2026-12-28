using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

partial class Shell
{
    void AddTestSample(int time,bool animate)
    {
        samples.Add(new TrafficPoint{Time=time,Sent=400*time,Received=1600*time,Down=time%4*400,Up=time%9*70});
        if(samples.Count>301)samples.RemoveAt(0);
        RenderMetrics(animate);
    }
    async Task MeasureState(string name,bool update,bool animate,int seconds)
    {
        await Task.Delay(470);
        using(var proc=Process.GetCurrentProcess()){
            var start=proc.TotalProcessorTime;
            var sw=Stopwatch.StartNew();
            var allocated=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            for(int i=0;i<seconds;i++){
                if(update)AddTestSample(1+(int)samples.Last().Time,animate);
                await Task.Delay(1000);
            }
            proc.Refresh();
            var cpu=(proc.TotalProcessorTime-start).TotalMilliseconds;
            Console.WriteLine("{0} cpu_core_pct={1:F2} private_mib={2:F1} handles={3} allocated_kib={4:F1}",
                name,100*cpu/sw.Elapsed.TotalMilliseconds,proc.PrivateMemorySize64/1048576d,proc.HandleCount,
                (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-allocated)/1024d);
        }
    }
    internal async Task MeasureIdle()
    {
        Console.WriteLine("tier={0} motion={1} visible={2}",RenderCapability.Tier>>16,Motion.Enabled,IsVisible);
        await MeasureState("offline",false,false,2);
        running=s;current=s.Active;clock.Restart();
        try{
            for(int i=0;i<300;i++)samples.Add(new TrafficPoint{Time=i,Sent=400*i,Received=1600*i,Down=i%4*400,Up=i%9*70});
            AddTestSample(300,false);RenderOverview();
            if(dialogOpen||chart==null||!chart.IsVisible||chart.ActualWidth<=0||Motion.Suspended)throw new Exception("chart not visible");
            await MeasureState("still",true,false,3);
            await MeasureState("chart",true,true,4);
            if(rxValue.Text.Length==0)throw new Exception("empty download");
            ShowHistory();
            if(!dialogOpen||historyBlur==null||pulse.Interval!=TimeSpan.FromSeconds(10))throw new Exception("dialog cadence");
            pulse.Stop(); // The test supplies samples instead of running the network core.
            rxValue.Text="pending";
            await MeasureState("dialog",true,true,4);
            if(rxValue.Text!="pending")throw new Exception("modal redraw");
            Dismiss();await Task.Delay(450);
            if(dialogOpen||historyBlur!=null||pulse.Interval!=TimeSpan.FromSeconds(1)||rxValue.Text=="pending")throw new Exception("dismiss");
            pulse.Stop();
            Hide();
            if(!Motion.Suspended||pulse.Interval!=TimeSpan.FromSeconds(10))throw new Exception("hidden cadence");
            pulse.Stop();
            await MeasureState("hidden",true,true,2);
        }finally{running=null;current=null;clock.Stop();pulse.Stop();}
    }
}

class IdlePerf
{
    [STAThread] static void Main(string[] args){
        if(args.Contains("--software"))RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        AppDomain.MonitoringIsEnabled=true;
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyIdle-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=1,Theme=1,AnimationMode=1,GraphPeriod=300,Cumulative=true,WindowWidth=946,WindowHeight=696};
        state.Nodes.Add(new Node{Config=new Dictionary<string,object>{{"tag","Frankfurt DE"},{"type","http"},{"server","127.0.0.1"},{"server_port",8080}},Last=41,Good=1});
        state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        bool first=true;
        shell.ContentRendered+=async(o,e)=>{
            if(!first)return;
            first=false;
            try{await shell.MeasureIdle();}
            catch(Exception error){Console.WriteLine(error);Environment.ExitCode=1;}
            finally{shell.Close();}
        };
        app.Run(shell);
        foreach(var name in new[]{"state","history-seen"})File.Delete(Path.Combine(Store.Dir,name));
        if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir);
    }
}
