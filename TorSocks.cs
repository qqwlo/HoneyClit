using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// The public port stays reserved while a managed browser is open. It has only one
// possible upstream, a loopback Tor listener. No target is resolved on this PC.
sealed class TorSocks:IDisposable
{
    readonly TcpListener listener;
    readonly object sync=new object();
    readonly Dictionary<TcpClient,TcpClient> clients=new Dictionary<TcpClient,TcpClient>();
    int upstream;
    bool closed;
    internal readonly int Port;
    internal readonly bool Numeric;
#if TEST
    internal Action<string> TestTarget {get;set;}
#endif
    internal bool Connected {get{lock(sync)return !closed&&upstream!=0;}}
    internal TorSocks(int preferred=9050,bool numeric=false){
        Numeric=numeric;
        try{listener=Listen(preferred);}
        catch(SocketException){listener=Listen(0);}
        Port=((IPEndPoint)listener.LocalEndpoint).Port;
        Accept();
    }
    static TcpListener Listen(int port){
        var l=new TcpListener(IPAddress.Loopback,port){ExclusiveAddressUse=true};
        try{l.Start(64);return l;}catch{l.Stop();throw;}
    }
    internal void Route(int port){
        lock(sync){
            if(closed||port==upstream)return;
            upstream=port;
            CloseClients();
        }
    }
    void CloseClients(){
        foreach(var pair in clients.ToArray()){
            pair.Key.Close();pair.Value.Close();
        }
        clients.Clear();
    }
    async void Accept(){
        try{
            while(true){
                var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                int port;TcpClient tor;
                lock(sync){
                    if(closed||upstream==0||clients.Count>=128){client.Close();continue;}
                    tor=new TcpClient(AddressFamily.InterNetwork);
                    clients.Add(client,tor);port=upstream;
                }
                Relay(client,tor,port);
            }
        }catch(ObjectDisposedException){}catch(SocketException){}catch(InvalidOperationException){}
    }
    static async Task Read(Stream input,byte[] buffer,int offset,int size){
        while(size>0){
            int n=await input.ReadAsync(buffer,offset,size).ConfigureAwait(false);
            if(n<=0)throw new EndOfStreamException();
            size-=n;offset+=n;
        }
    }
    static async Task Send(Stream stream,params byte[] bytes){
        await stream.WriteAsync(bytes,0,bytes.Length).ConfigureAwait(false);
    }
    static bool External(IPAddress ip){
        if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
        if(IPAddress.IsLoopback(ip))return false;
        var b=ip.GetAddressBytes();
        if(b.Length==16)return (b[0]&0xe0)==0x20&&!TorSystem.IsFake(ip);
        return b[0]!=0&&b[0]!=10&&b[0]!=127&&b[0]<224&&
            !(b[0]==169&&b[1]==254)&&!(b[0]==172&&b[1]>=16&&b[1]<32)&&
            !(b[0]==192&&b[1]==168)&&!(b[0]==100&&b[1]>=64&&b[1]<128)&&!TorSystem.IsFake(ip);
    }
    async Task<byte[]> Request(Stream input){
        var bytes=new byte[260];
        await Read(input,bytes,0,2).ConfigureAwait(false);
        if(bytes[0]!=5||bytes[1]==0)return null;
        int n=bytes[1];
        await Read(input,bytes,0,n).ConfigureAwait(false);
        if(Array.IndexOf(bytes,(byte)0,0,n)<0){await Send(input,5,255).ConfigureAwait(false);return null;}
        await Send(input,5,0).ConfigureAwait(false);
        await Read(input,bytes,0,4).ConfigureAwait(false);
        bool numeric=Numeric&&(bytes[3]==1||bytes[3]==4);
        if(bytes[0]!=5||bytes[1]!=1||bytes[2]!=0||bytes[3]!=3&&!numeric){
            await Send(input,5,8,0,1,0,0,0,0,0,0).ConfigureAwait(false);return null;
        }
        if(numeric){
            int size=bytes[3]==1?4:16;
            await Read(input,bytes,4,size+2).ConfigureAwait(false);
            var raw=new byte[size];Array.Copy(bytes,4,raw,0,size);
            if(!External(new IPAddress(raw))||(bytes[size+4]|bytes[size+5])==0){
                await Send(input,5,2,0,1,0,0,0,0,0,0).ConfigureAwait(false);return null;
            }
            Array.Resize(ref bytes,size+6);
            return bytes;
        }
        await Read(input,bytes,4,1).ConfigureAwait(false);
        int length=bytes[4];
        if(length==0||length>253)return null;
        await Read(input,bytes,5,length+2).ConfigureAwait(false);
        string name=Encoding.ASCII.GetString(bytes,5,length);
        IPAddress literal;
        if(!name.Contains(".")||IPAddress.TryParse(name,out literal)||name.Any(c=>!(c>='a'&&c<='z'||c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='-'||c=='.'||c=='_')))
            return null;
        Array.Resize(ref bytes,length+7);
        return bytes;
    }
    static async Task Negotiate(Stream tor,byte[] request,string ptArgs=null){
        byte method=ptArgs==null?(byte)0:(byte)2;
        await Send(tor,5,1,method).ConfigureAwait(false);
        var answer=new byte[2];
        await Read(tor,answer,0,2).ConfigureAwait(false);
        if(answer[0]!=5||answer[1]!=method)throw new IOException();
        if(ptArgs!=null){
            // Only used on the private managed transport socket for Moat.
            if(ptArgs.Length==0||ptArgs.Length>255)throw new FormatException();
            var param=new byte[ptArgs.Length+4];
            param[0]=1;param[1]=(byte)ptArgs.Length;
            Encoding.ASCII.GetBytes(ptArgs,0,ptArgs.Length,param,2);
            param[param.Length-2]=1;
            await Send(tor,param).ConfigureAwait(false);
            await Read(tor,answer,0,2).ConfigureAwait(false);
            if(answer[0]!=1||answer[1]!=0)throw new IOException();
        }
        await Send(tor,request).ConfigureAwait(false);
    }
    static async Task<bool> Pump(Stream input,Stream output,Socket destination){
        try{
            await input.CopyToAsync(output,16384).ConfigureAwait(false);
            destination.Shutdown(SocketShutdown.Send);
            return true;
        }catch(IOException){}catch(ObjectDisposedException){}catch(SocketException){}
        return false;
    }
    async void Relay(TcpClient client,TcpClient tor,int port){
        try{
            using(client)
            using(tor){
                var input=client.GetStream();
                using(var timeout=new CancellationTokenSource(15000))
                using(timeout.Token.Register(client.Close))
                using(timeout.Token.Register(tor.Close)){
                    var request=await Request(input).ConfigureAwait(false);
                    if(request==null)return;
                    await tor.ConnectAsync(IPAddress.Loopback,port).ConfigureAwait(false);
                    await Negotiate(tor.GetStream(),request).ConfigureAwait(false);
#if TEST
                    if(request[3]==3&&TestTarget!=null)TestTarget(Encoding.ASCII.GetString(request,5,request[4]));
#endif
                }
                var conn=tor.GetStream();
                var server=tor.Client;var browser=client.Client;
                if(server==null||browser==null)return;
                var upload=Pump(input,conn,server);
                var download=Pump(conn,input,browser);
                var first=await Task.WhenAny(upload,download).ConfigureAwait(false);
                // A request may end with FIN while a response is still in flight.
                if(first==upload&&await first.ConfigureAwait(false)&&!download.IsCompleted){
                    using(var grace=new CancellationTokenSource(30000))
                    using(grace.Token.Register(tor.Close))
                        await download.ConfigureAwait(false);
                }
            }
        }catch(IOException){}catch(InvalidOperationException){}catch(SocketException){}
        finally{lock(sync)clients.Remove(client);}
    }
    internal static async Task<TcpClient> Open(int port,string name,int remotePort,CancellationToken cancel,string ptArgs=null){
        if(name.Length>253||name.Length==0)throw new FormatException();
        var client=new TcpClient(AddressFamily.InterNetwork);
        try{
            using(cancel.Register(client.Close)){
                await client.ConnectAsync(IPAddress.Loopback,port).ConfigureAwait(false);
                var stream=client.GetStream();
                var req=new byte[name.Length+7];
                req[0]=5;req[1]=1;req[3]=3;req[4]=(byte)name.Length;
                Encoding.ASCII.GetBytes(name,0,name.Length,req,5);
                req[req.Length-2]=(byte)(remotePort>>8);req[req.Length-1]=(byte)remotePort;
                await Negotiate(stream,req,ptArgs).ConfigureAwait(false);
                var response=new byte[260];
                await Read(stream,response,0,4).ConfigureAwait(false);
                if(response[0]!=5||response[1]!=0)throw new IOException();
                int bytes=response[3]==1?4:response[3]==4?16:0;
                if(response[3]==3){await Read(stream,response,0,1).ConfigureAwait(false);bytes=response[0];}
                if(bytes==0)throw new IOException();
                await Read(stream,response,0,bytes+2).ConfigureAwait(false);
            }
            return client;
        }catch{client.Close();throw;}
    }
    sealed class Verdict {public bool IsTor{get;set;}}
    internal static Task<bool> Verify(int port,CancellationToken token,int timeout=20000){
        return VerifyThrough((name,ct)=>Open(port,name,443,ct),token,timeout);
    }
    internal static async Task<bool> VerifyThrough(Func<string,CancellationToken,Task<TcpClient>> dial,CancellationToken token,int timeout=20000){
        const string host="check.torproject.org";
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
            deadline.CancelAfter(timeout);
            try{
                using(var client=await dial(host,deadline.Token).ConfigureAwait(false))
                using(deadline.Token.Register(client.Close))
                using(var tls=new SslStream(client.GetStream(),false)){
                    await tls.AuthenticateAsClientAsync(host,null,SslProtocols.Tls12,false).ConfigureAwait(false);
                    await Send(tls,Encoding.ASCII.GetBytes("GET /api/ip HTTP/1.0\r\nHost: "+host+"\r\nAccept: application/json\r\nConnection: close\r\n\r\n")).ConfigureAwait(false);
                    byte[] data=new byte[16384];
                    int length=0;
                    while(length<data.Length){
                        int n=await tls.ReadAsync(data,length,data.Length-length).ConfigureAwait(false);
                        if(n==0)break;
                        length+=n;
                        string text=Encoding.ASCII.GetString(data,0,length);
                        int pos=text.IndexOf("\r\n\r\n",StringComparison.Ordinal);
                        if(pos<0)continue;
                        if(!text.StartsWith("HTTP/1.1 200 ")&&!text.StartsWith("HTTP/1.0 200 "))return false;
                        string body=text.Substring(pos+4).Trim();
                        if(body.StartsWith("{")&&body.EndsWith("}"))return Store.Parse<Verdict>(body).IsTor;
                    }
                }
            }catch(Exception){token.ThrowIfCancellationRequested();}
            return false;
        }
    }
    public void Dispose(){
        lock(sync){
            if(closed)return;
            closed=true;listener.Stop();
            CloseClients();
        }
    }
}
