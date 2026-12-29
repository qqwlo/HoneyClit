using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// HTTPS over the private managed transport from the same Expert Bundle.
// The reflector is from Tor Browser 16.0.4, defaults/preferences/000-tor-browser.js
// (extensions.torlauncher.bridgedb_targets). No browser cookies or system proxy.
static class TorMoat
{
#if TEST
    internal static Action<string> Diagnostic {get;set;}
#endif
    const string Targets="targets=https://1723079976.rsc.cdn77.org|cdn.zk.mk+www.cdn77.com";
    const string Host="bridges.torproject.org";
    const string Method="CMETHOD meek_lite socks5 127.0.0.1:";
    // A VPN request is only made when the user explicitly selects that route.
    // Use the existing short-lived, authenticated loopback helper so split
    // routing cannot accidentally send a plain request through the local ISP.
    internal static async Task<string> ViaVpn(string procedure,object payload,IWebProxy proxy,CancellationToken cancel){
        if(proxy==null||procedure!="circumvention/settings"&&procedure!="circumvention/defaults")throw new ArgumentException();
        var uri=new Uri("https://"+Host+"/moat/"+procedure);
        if(proxy.IsBypassed(uri)||!proxy.GetProxy(uri).IsLoopback)throw new ArgumentException();
        using(var client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,UseProxy=true,Proxy=proxy})
            {Timeout=TimeSpan.FromSeconds(22),MaxResponseContentBufferSize=131072})
        using(var body=new ByteArrayContent(Encoding.UTF8.GetBytes(Store.Json(payload)))){
            body.Headers.ContentType=new MediaTypeHeaderValue("application/vnd.api+json");
            using(var response=await client.PostAsync(uri,body,cancel).ConfigureAwait(false)){
                if(response.StatusCode!=HttpStatusCode.OK)throw new IOException();
                return new UTF8Encoding(false,true).GetString(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
            }
        }
    }
    static async Task<int> Endpoint(Process transport,CancellationToken cancel){
        int port=0;
        for(int i=0;i<32;i++){
            string line=await transport.StandardOutput.ReadLineAsync().ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            if(line==null||line.Length>4096)break;
            if(line.StartsWith(Method,StringComparison.Ordinal)&&
                (!int.TryParse(line.Substring(Method.Length),out port)||port<1024||port>65535))break;
            if(line=="CMETHODS DONE"&&port!=0)return port;
        }
        throw new IOException("Moat transport");
    }
    internal static async Task<string> Post(string procedure,object payload,CancellationToken cancel,int activePort=0){
        if(procedure!="circumvention/settings"&&procedure!="circumvention/defaults"&&procedure!="check"&&procedure!="fetch")throw new ArgumentException();
        using(var stop=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
            stop.CancelAfter(22000);
            var token=stop.Token;
            if(activePort!=0)return await Exchange(activePort,procedure,payload,token,null).ConfigureAwait(false);
            using(var files=new TorBundle(token)){
                string path=Path.GetFullPath(Path.Combine(files.Folder,@"..\state\pt_state"));
                TorBundle.PrivateDirectory(path);
                var info=new ProcessStartInfo(Path.Combine(files.Folder,"lyrebird.exe")){
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=files.Folder,
                    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
                };
                info.EnvironmentVariables.Remove("TOR_PT_PROXY");
                info.EnvironmentVariables["TOR_PT_MANAGED_TRANSPORT_VER"]="1";
                info.EnvironmentVariables["TOR_PT_STATE_LOCATION"]=path;
                info.EnvironmentVariables["TOR_PT_EXIT_ON_STDIN_CLOSE"]="1";
                info.EnvironmentVariables["TOR_PT_CLIENT_TRANSPORTS"]="meek_lite";
                token.ThrowIfCancellationRequested();
                using(var p=Process.Start(info))
                using(var job=Engine.AttachChild(p))
                using(token.Register(job.Dispose)){
                    try{
                        p.BeginErrorReadLine();
                        int port=await Endpoint(p,token).ConfigureAwait(false);
#if TEST
                        if(Diagnostic!=null)Diagnostic("local adapter ready");
#endif
                        return await Exchange(port,procedure,payload,token,Targets).ConfigureAwait(false);
                    }catch(Exception){token.ThrowIfCancellationRequested();throw;}
                    finally{
                        job.Dispose();
                        try{p.WaitForExit(1000);}catch(InvalidOperationException){}
                    }
                }
            }
        }
    }

    static async Task<string> Exchange(int port,string procedure,object payload,CancellationToken token,string parameters){
        using(var client=await TorSocks.Open(port,Host,443,token,parameters).ConfigureAwait(false))
        using(token.Register(client.Close))
        using(var tls=new SslStream(client.GetStream(),false)){
#if TEST
            if(Diagnostic!=null)Diagnostic("SOCKS handshake complete");
#endif
            await tls.AuthenticateAsClientAsync(Host,null,SslProtocols.Tls12,false).ConfigureAwait(false);
#if TEST
            if(Diagnostic!=null)Diagnostic("TLS verified");
#endif
            var data=Encoding.UTF8.GetBytes(Store.Json(payload));
            var headers=Encoding.ASCII.GetBytes("POST /moat/"+procedure+" HTTP/1.0\r\nHost: "+Host+
                "\r\nContent-Type: application/vnd.api+json\r\nContent-Length: "+data.Length+
                "\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
            await tls.WriteAsync(headers,0,headers.Length).ConfigureAwait(false);
            await tls.WriteAsync(data,0,data.Length).ConfigureAwait(false);
            return await ReadBody(tls,131072).ConfigureAwait(false);
        }
    }

    // Only HTTP/1.0 identity responses are requested. Never follow a redirect or
    // process a compressed, incomplete, unbounded, or unsuccessful reply.
    internal static async Task<string> ReadBody(Stream stream,int limit){
        int size=0,offset=-1,expected=-1;
        var data=new byte[limit+8192];
        while(size<data.Length){
            int n=await stream.ReadAsync(data,size,data.Length-size).ConfigureAwait(false);
            if(n==0)break;
            int start=Math.Max(0,size-3);
            size+=n;
            if(offset<0){
                for(int i=start;i<=Math.Min(size,8192)-4;i++){
                    if(data[i]!=13||data[i+1]!=10||data[i+2]!=13||data[i+3]!=10)continue;
                    offset=i+4;
                    var headers=Encoding.ASCII.GetString(data,0,i).Split(new[]{"\r\n"},StringSplitOptions.None);
                    if(!headers[0].StartsWith("HTTP/1.1 200 ",StringComparison.Ordinal)&&!headers[0].StartsWith("HTTP/1.0 200 ",StringComparison.Ordinal))
                        throw new IOException("HTTP status");
                    foreach(var header in headers.Skip(1)){
                        int k=header.IndexOf(':');
                        if(k<1)throw new IOException();
                        string name=header.Substring(0,k).Trim().ToLowerInvariant(),value=header.Substring(k+1).Trim();
                        if(name=="content-length"){
                            if(expected!=-1||!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out expected)||expected>limit)throw new IOException();
                        }
                        if((name=="transfer-encoding"||name=="content-encoding")&&!value.Equals("identity",StringComparison.OrdinalIgnoreCase))throw new IOException();
                    }
                    break;
                }
                if(offset<0&&size>=8192)throw new IOException();
            }
            if(offset>=0){
                int actual=size-offset;
                if(actual>limit||expected!=-1&&actual>expected)throw new IOException();
                if(actual==expected)break;
            }
        }
        if(offset<0||size<=offset||size-offset>limit||expected>=0&&size-offset!=expected)throw new IOException();
        return new UTF8Encoding(false,true).GetString(data,offset,size-offset);
    }
}
