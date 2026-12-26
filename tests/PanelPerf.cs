using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Collections.Generic;

partial class Shell
{
    internal void MeasurePanel()
    {
        s.GraphPeriod=300;s.Cumulative=true;
        running=s;current=s.Active;
        try{
            for(int i=0;i<301;i++)samples.Add(new TrafficPoint{Time=i,Sent=400*i,Received=1600*i});
            RenderOverview();
            for(int i=0;i<2;i++){
                var app=AppDomain.CurrentDomain;
                long bytes=app.MonitoringTotalAllocatedMemorySize;
                var timer=Stopwatch.StartNew();
                for(int j=0;j<1000;j++){
                    samples.RemoveAt(0);
                    var last=samples[samples.Count-1];
                    last.Time++;last.Sent+=400;last.Received+=1600;samples.Add(last);
                    RenderMetrics(false);
                }
                timer.Stop();
                if(rxValue.Text!=Words.Size(480000)||txValue.Text!=Words.Size(120000))throw new Exception("window total");
                Console.WriteLine("metrics1000_ms={0:F2} allocated_bytes={1}",timer.Elapsed.TotalMilliseconds,app.MonitoringTotalAllocatedMemorySize-bytes);
            }
        }finally{running=null;current=null;}
    }
}
class PanelPerf
{
    [STAThread] static void Main(){
        AppDomain.MonitoringIsEnabled=true;
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyPerf-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=1,Theme=1,AnimationMode=2};
        state.Nodes.Add(new Node{Config=new Dictionary<string,object>{{"tag","BRIDGE-Germany DE"},{"type","http"},{"server","127.0.0.1"},{"server_port",8080}},Last=40,Good=1});
        state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        shell.ContentRendered+=(o,e)=>{try{shell.MeasurePanel();}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}finally{shell.Close();}};
        app.Run(shell);
        File.Delete(Path.Combine(Store.Dir,"state"));if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir);
    }
}
