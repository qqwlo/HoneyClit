using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class FeedPerf:HttpMessageHandler
{
    string body;
    int calls;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel)
    {
        calls++;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)});
    }

    void Run()
    {
        var feed=new Feed{Url="https://example.invalid/fixture"};
        var rows=new StringBuilder("invalid\n");
        for(int i=0;i<1000;i++)rows.Append("socks5://example.invalid:").Append(9000+i).Append("#Sample ").Append(i).Append('\n');
        body=rows.ToString();
        var state=new State();
        for(int pass=0;pass<4;pass++){
            long start=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            var sw=Stopwatch.StartNew();
            var parsed=new FeedPayload();
            Store.FetchResponse(feed,CancellationToken.None,this,parsed).GetAwaiter().GetResult();
            if(parsed.Entries==null||parsed.Entries.Count!=1000||parsed.Skipped!=1||calls!=pass+1)
                throw new Exception("incomplete import");
            sw.Stop();
            if(pass!=0)Console.WriteLine("1000 servers: {0} ms, allocated {1:F2} MiB",
                sw.ElapsedMilliseconds,(AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-start)/1048576d);
            start=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            sw.Restart();
            int added=state.Merge(parsed.Entries,"demo");
            sw.Stop();
            if(state.Nodes.Count!=1000||added!=(pass==0?1000:0))throw new Exception("incomplete merge");
            if(pass!=0)Console.WriteLine("merge: {0} ms, allocated {1:F2} MiB",
                sw.ElapsedMilliseconds,(AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-start)/1048576d);
        }
    }
    static void Main(){
        AppDomain.MonitoringIsEnabled=true;
        using(var h=new FeedPerf())h.Run();
    }
}
