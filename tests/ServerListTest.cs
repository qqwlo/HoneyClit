using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

partial class Shell
{
    void RequireRows(int count,string label){
        if(nodeList.Items.Count!=count)throw new Exception(label+": "+nodeList.Items.Count+" rows");
    }
    internal void MeasureSearch(){
        Navigate(Servers,false);
        RequireRows(1000,"all");
        string[] queries={"G","Ge","Ger","Germany","Германия","FI","Helsinki","http","group 3","city 42","no matches",""};
        Action search=()=>{foreach(var word in queries)serverSearch.Text=word;};
        search();
        long start=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
        var sw=Stopwatch.StartNew();
        for(int i=0;i<4;i++)search();
        sw.Stop();
        Console.WriteLine("48 searches, 1000 servers: {0:F1} ms, allocated {1} bytes",sw.Elapsed.TotalMilliseconds,
            AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-start);
        serverSearch.Text="Германия";RequireRows(500,"country");
        serverSearch.Text="group 3";RequireRows(100,"feed");
        s.Feeds[3].Hidden=true;s.EnsureVisible();RenderList();RequireRows(0,"hide");
        s.Feeds[3].Hidden=false;s.Feeds[3].Title="Changed";s.EnsureVisible();RenderList();
        RequireRows(0,"old title");serverSearch.Text="changed";RequireRows(100,"new title");
        serverSearch.Clear();
        foreach(var n in s.Nodes)n.Alias="LTE test";
        s.EnsureVisible();RenderList();RequireRows(0,"LTE");
        if(s.Active!=null||serverEmpty.Content==null)throw new Exception("LTE empty state");
        Navigate(Home,false);Navigate(Smart,false);Navigate(Servers,false);
        SetLteFilter(false);RequireRows(1000,"show LTE");
        if(s.Active==null)throw new Exception("no selection");
        serverSearch.Text="changed";RequireRows(100,"before page switch");
        Navigate(Subscriptions,false);
        if(nodeList.ItemsSource!=null||nodeList.SelectedItem!=null||feedRows.Children.Count<10)throw new Exception("server rows retained");
        Navigate(Home,false);
        if(feedRows.Children.Count!=0||historyRows.Children.Count!=0)throw new Exception("subscription rows retained");
        Navigate(Servers,false);RequireRows(100,"restored search");
        serverSearch.Clear();
        if(nodeList.SelectedItem!=s.Active)throw new Exception("active selection lost");
        s.Nodes[0].Alias="Paris";serverSearch.Text="Paris";RequireRows(1,"rename");
        s.Nodes[0].Alias="";s.Nodes[0].Config["tag"]="Oslo NO";
        serverSearch.Text="Oslo";RequireRows(1,"changed tag");
        Console.WriteLine("Search, rename, hidden feeds and empty selection OK");
    }
}
class ServerListTest
{
    [STAThread] static void Main(){
        AppDomain.MonitoringIsEnabled=true;
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyList-"+Guid.NewGuid().ToString("N"));
        var app=new Application();
        var state=new State{Lang=1,Theme=1,AnimationMode=2};
        for(int i=0;i<10;i++)state.Feeds.Add(new Feed{Name="test"+i,Title="Group "+i});
        for(int i=0;i<1000;i++){
            var cfg=new Dictionary<string,object>{{"tag",(i%2==0?"Berlin DE ":"Helsinki FI ")+"city "+i},
                {"type","http"},{"server","127.0.0.1"},{"server_port",8000+i}};
            state.Nodes.Add(new Node{Group="test"+i%10,Config=cfg,Last=i%100+1});
        }
        state.Normalize();Words.Language(state.Lang);Design.Start();Design.Apply(state);
        var shell=new Shell(state,true){ShowInTaskbar=false,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-8000,Top=80};
        shell.ContentRendered+=(o,e)=>{
            try{shell.MeasureSearch();}
            catch(Exception error){Console.WriteLine(error);Environment.ExitCode=1;}
            finally{shell.Close();}
        };
        app.Run(shell);
        File.Delete(Path.Combine(Store.Dir,"state"));
        if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir);
    }
}
