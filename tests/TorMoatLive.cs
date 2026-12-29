using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// Online opt-in probe. Does not log, submit, or persist a bridge or challenge.
class TorMoatLive
{
    static async Task Probe(string purpose){
        TorMoat.Diagnostic=step=>Console.WriteLine("Moat "+step);
        using(var cancel=new CancellationTokenSource(190000)){
            if(purpose=="image"){
                var result=await TorBridges.FetchChallenge("obfs4",cancel.Token);
                Console.WriteLine("Moat provided image: "+(result.Picture.Length>0));
            }else{
                var result=await TorBridges.Acquire(purpose=="webtunnel"?"webtunnel":"auto",cancel.Token,0,true,
                    ()=>Console.WriteLine("Trying a temporary Snowflake route"));
                Console.WriteLine("Moat validated bridge count: "+TorBridges.Parse(result).Length);
            }
        }
    }
    static int Main(string[] args){
        Store.Dir=Path.Combine(Path.GetTempPath(),"HoneyMoat-"+Guid.NewGuid().ToString("N"));
        try{
            Probe(args.Length==1?args[0]:"settings").GetAwaiter().GetResult();
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
        finally{
            SpinWait.SpinUntil(()=>{
                try{if(Directory.Exists(Store.Dir))Directory.Delete(Store.Dir,true);return true;}
                catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
            },4000);
        }
    }
}
