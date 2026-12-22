using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Runs only in the user-confirmed elevated helper, with no proxy credentials,
// application profile, arbitrary test URLs or shell commands.
sealed class FlowTrial : Window
{
    static readonly string[] Targets={"https://discord.com/","https://www.youtube.com/"};
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    readonly TextBlock stage,detail,score;
    readonly ProgressBar progress;
    readonly Button stop;
    bool complete;
    int result=FlowService.Canceled;
    static string T(string key,params object[] args){return Words.Get(key,args);}
    static TextBlock Label(string text,double size,string color="Text")
    {
        return new TextBlock{Text=text,FontSize=size,Foreground=Design.Brush(color),TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,0,0,12),FontFamily=Design.Face};
    }
    FlowTrial(FlowPackage pkg,string path,FlowOptions options)
    {
        Title="Honey Clit · Zapret";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;ResizeMode=ResizeMode.NoResize;
        Width=505;SizeToContent=SizeToContent.Height;
        Background=Design.Brush("Page");Foreground=Design.Brush("Text");
        var panel=new StackPanel{Margin=new Thickness(25)};
        panel.Children.Add(Label(T("flowTrial"),22));
        panel.Children.Add(Label(T("flowTargets"),14,"Muted"));
        stage=Label(T("wait"),16);stage.FontWeight=FontWeights.SemiBold;
        panel.Children.Add(stage);
        progress=new ProgressBar{Minimum=0,Maximum=pkg.Strategies.Length,Height=7,
            Background=Design.Brush("Soft"),Foreground=Design.Brush("Accent"),Margin=new Thickness(0,0,0,15)};
        panel.Children.Add(progress);
        score=Label("",14,"Good");panel.Children.Add(score);
        detail=Label("",13,"Muted");panel.Children.Add(detail);
        stop=new Button{Content=T("cancel"),Style=(Style)FindResource("Button"),MinWidth=130,HorizontalAlignment=HorizontalAlignment.Right};
        stop.Click+=(o,e)=>CancelTest();
        Closing+=(o,e)=>{if(!complete){e.Cancel=true;CancelTest();}};
        panel.Children.Add(stop);Content=panel;
        Loaded+=async(o,e)=>{
            try{result=await Evaluate(pkg,path,options.Clone(),cancel.Token);}
            catch(OperationCanceledException){result=FlowService.Canceled;}
            catch{result=FlowService.Failed;}
            finally{complete=true;cancel.Dispose();Close();}
        };
    }
    void CancelTest()
    {
        if(cancel.IsCancellationRequested)return;
        stop.IsEnabled=false;stage.Text=T("stopping");cancel.Cancel();
    }
    static async Task<int> Measure(string url,CancellationToken token)
    {
        using(var handler=new HttpClientHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false})
        using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(4)})
        {
            client.DefaultRequestHeaders.ConnectionClose=true;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("HoneyClit/0.3");
            var clock=Stopwatch.StartNew();
            try{
                using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false))
                {
                    if((int)response.StatusCode>=200&&(int)response.StatusCode<400)
                        return Math.Max(1,(int)clock.ElapsedMilliseconds);
                }
            }catch(HttpRequestException){}catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
            return -1;
        }
    }
    static Task<int[]> Round(CancellationToken token){return Task.WhenAll(Targets.Select(url=>Measure(url,token)));}
    // Full HTTPS response headers from both destinations twice. A failed
    // request cannot win by timing out faster than a successful request.
    internal static int Score(int[] first,int[] second)
    {
        if(first.Length!=Targets.Length||second.Length!=Targets.Length||first.Concat(second).Any(v=>v<=0))return int.MaxValue;
        return first.Sum()+second.Sum();
    }
    async Task<int> Evaluate(FlowPackage pkg,string path,FlowOptions options,CancellationToken token)
    {
        int best=-1,bestScore=int.MaxValue,passing=0,started=0;
        stage.Text=T("flowDirect");
        int[] baseline=await Round(token);
        detail.Text=T("flowBaseline",baseline.Count(t=>t>0),Targets.Length);
        int start=options.Strategy;
        for(int i=0;i<pkg.Strategies.Length;i++)
        {
            token.ThrowIfCancellationRequested();
            options.Strategy=(start+i)%pkg.Strategies.Length;
            stage.Text=(i+1)+" / "+pkg.Strategies.Length+"    "+pkg.Strategies[options.Strategy];
            if(FlowService.AnotherEngine())return FlowService.Active;
            using(var child=Process.Start(pkg.Command(path,options,false)))
            {
                using(var job=Engine.AttachChild(child))
                try{
                    child.BeginOutputReadLine();child.BeginErrorReadLine();
                    await Task.Delay(700,token);
                    if(child.HasExited){if(i>=2&&started==0)return FlowService.Failed;continue;}
                    started++;
                    int[] first=await Round(token);
                    if(child.HasExited||first.Any(v=>v<=0))continue;
                    int[] second=await Round(token);
                    if(child.HasExited)continue;
                    int total=Score(first,second);
                    if(total==int.MaxValue)continue;
                    passing++;
                    if(total<bestScore){
                        best=options.Strategy;bestScore=total;
                        score.Text=T("flowResult",pkg.Strategies[best],Math.Max(1,bestScore/4));
                    }
                }finally{
                    if(!child.HasExited)child.Kill();
                    if(!child.WaitForExit(3000))throw new TimeoutException();
                    progress.Value=i+1;
                }
            }
            if(passing>=3)break;
            await Task.Delay(160,token);
        }
        token.ThrowIfCancellationRequested();
        return best<0?FlowService.NoMatch:FlowService.BestBase+best;
    }
    internal static int Run(FlowPackage pkg,string path,FlowOptions options,int language,int theme)
    {
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        Words.Language(language);Design.Start();Design.Apply(new State{Theme=theme});
        var trial=new FlowTrial(pkg,path,options);
        app.Run(trial);
        return trial.result;
    }
}
