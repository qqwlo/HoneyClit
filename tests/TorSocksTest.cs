using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// This local SOCKS fixture validates the relay and disconnect behavior without
// a public connection. Only TorLive exercises a real Tor circuit.
class TorSocksTest
{
    internal static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException(label);
        Console.WriteLine("OK "+label);
    }
    static async Task<byte[]> Read(Stream s,int n){
        var b=new byte[n];int count=0;
        while(count<n){
            int size=await s.ReadAsync(b,count,n-count);
            if(size==0)throw new EndOfStreamException();
            count+=size;
        }
        return b;
    }
    static Task Write(Stream s,params byte[] bytes){return s.WriteAsync(bytes,0,bytes.Length);}
    static async Task<bool> Closed(TcpClient client){
        try{
            var input=client.GetStream();
            return await input.ReadAsync(new byte[1],0,1)==0;
        }catch(IOException){return true;}catch(InvalidOperationException){return true;}catch(SocketException){return true;}
    }
    static async Task<TcpClient> Accept(TcpListener server,string host){
        var target=await server.AcceptTcpClientAsync();
        var stream=target.GetStream();
        var greeting=await Read(stream,3);
        if(greeting[0]!=5||greeting[1]!=1||greeting[2]!=0)throw new InvalidDataException();
        await Write(stream,5,0);
        var req=await Read(stream,5);
        var name=await Read(stream,req[4]);
        var port=await Read(stream,2);
        Check(req[0]==5&&req[1]==1&&req[2]==0&&req[3]==3&&port[0]==1&&port[1]==187&&
            Encoding.ASCII.GetString(name)==host,"hostname at remote SOCKS5 endpoint, TCP 443");
        await Write(stream,5,0,0,1,127,0,0,1,0,0);
        return target;
    }
    static async Task<bool> Refused(int port){
        try{using(await TorSocks.Open(port,"example.invalid",443,CancellationToken.None))return false;}
        catch(IOException){return true;}catch(SocketException){return true;}catch(InvalidOperationException){return true;}
    }
    static async Task Invalid(int port,byte command,byte addressType){
        using(var client=new TcpClient()){
            await client.ConnectAsync(IPAddress.Loopback,port);
            var s=client.GetStream();
            await Write(s,5,1,0);
            await Read(s,2);
            await Write(s,5,command,0,addressType);
            var result=await Read(s,10);
            Check(result[1]!=0,"reject command "+command+" ATYP "+addressType);
        }
    }
    static async Task Exercise(){
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        try{
            int testPort=((IPEndPoint)listener.LocalEndpoint).Port;
            using(var gate=new TorSocks(testPort)){
                Check(gate.Port!=testPort&&await Refused(gate.Port),"busy port fallback and no default route");
                gate.Route(testPort);
                await Invalid(gate.Port,1,1);
                await Invalid(gate.Port,1,4);
                await Invalid(gate.Port,3,3);
                using(var auth=new TcpClient()){
                    await auth.ConnectAsync(IPAddress.Loopback,gate.Port);
                    await Write(auth.GetStream(),5,1,2);
                    Check((await Read(auth.GetStream(),2))[1]==255,"no unnegotiated auth fallback");
                }
                Check(!listener.Pending(),"invalid requests never forwarded");
                const string ordinary="not-a-real-site.invalid";
                var accept=Accept(listener,ordinary);
                using(var browser=await TorSocks.Open(gate.Port,ordinary,443,CancellationToken.None))
                using(var remote=await accept){
                    var outgoing=browser.GetStream();var incoming=remote.GetStream();
                    await Write(outgoing,23,44,55);
                    browser.Client.Shutdown(SocketShutdown.Send);
                    Check((await Read(incoming,3))[2]==55&&await incoming.ReadAsync(new byte[1],0,1)==0,"upstream sees end of request");
                    await Write(incoming,91,92);
                    Check((await Read(outgoing,2))[1]==92,"remaining response after FIN");
                }
                var onion=new string('a',56)+".onion";
                var next=Accept(listener,onion);
                using(var connecting=new TcpClient())
                using(var browser=await TorSocks.Open(gate.Port,onion,443,CancellationToken.None))
                using(var remote=await next){
                    await connecting.ConnectAsync(IPAddress.Loopback,gate.Port);
                    await Write(connecting.GetStream(),5,1,0);
                    await Read(connecting.GetStream(),2);
                    gate.Route(0);
                    Check(await Closed(remote)&&await Closed(browser)&&await Closed(connecting),"disconnect closes both sides and pending handshake");
                    Check(await Refused(gate.Port)&&!listener.Pending(),"no new connection after loss");
                }
                gate.Route(testPort);
                var retry=Accept(listener,ordinary);
                using(var browser=await TorSocks.Open(gate.Port,ordinary,443,CancellationToken.None))
                using(var remote=await retry){
                    gate.Dispose();
                    Check(await Closed(browser)&&await Closed(remote),"dispose breaks both directions");
                }
            }
        }finally{listener.Stop();}
    }
    static int Main(){
        try{
            var run=Exercise();
            if(Task.WhenAny(run,Task.Delay(10000)).GetAwaiter().GetResult()!=run)throw new TimeoutException();
            run.GetAwaiter().GetResult();return 0;
        }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message);return 1;}
    }
}
