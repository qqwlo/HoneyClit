using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

partial class Engine
{
    sealed class CounterResponse : HttpMessageHandler
    {
        internal byte[] Data;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel){
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(Data)});
        }
    }
    internal async Task CounterChecks(){
        var source=new CounterResponse();
        using(counters=new HttpClient(source)){
            string item=Store.Json(new{metadata=new{host="example.test",port=443},chains=new[]{"local"},
                downloadTotal=5,uploadTotal=6,download=8877,upload=5533});
            string large="{\"connections\":["+string.Join(",",Enumerable.Repeat(item,500))+
                "],\"downloadTotal\":8589934593,\"uploadTotal\":17}\n";
            foreach(var text in new[]{large,"{\"connections\":null,\"downloadTotal\":8589934593,\"uploadTotal\":17}",
                "{\"connections\":[],\"downloadTotal\":8589934593,\"memory\":3989504,\"uploadTotal\":17}\n",
                "{ \"uploadTotal\": 17, \"connections\": ["+item+"], \"downloadTotal\": 8589934593 }",
                "{\"downloadTotal\":8589934593,\"uploadTotal\":17,\"extra\":{\"connections\":[],\"downloadTotal\":1,\"uploadTotal\":2}}"}){
                source.Data=Encoding.UTF8.GetBytes(text);
                var totals=await Totals();
                if(totals[0]!=8589934593L||totals[1]!=17)throw new Exception("wrong cumulative counters");
            }
            source.Data=Encoding.UTF8.GetBytes("{\"connections\":["+item+"]}");
            bool missing=false;
            try{await Totals();}catch(System.Runtime.Serialization.SerializationException){missing=true;}
            if(!missing)throw new Exception("nested counters accepted");
            source.Data=Encoding.UTF8.GetBytes(large);
            long start=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
            var sw=Stopwatch.StartNew();
            for(int i=0;i<100;i++)await Totals();
            sw.Stop();
            Console.WriteLine("100 reads x 500 connections, ms={0:F2} bytes={1}",sw.Elapsed.TotalMilliseconds,
                AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-start);
        }
        counters=null;
    }
}
class CounterPerf
{
    static void Main(){
        AppDomain.MonitoringIsEnabled=true;
        new Engine().CounterChecks().GetAwaiter().GetResult();
    }
}
