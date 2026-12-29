using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

// One existing sing-box backend per system session. No second virtual adapter
// is created alongside the main VPN. All clients share the revocable SOCKS gate.
sealed class TorSystem:IDisposable
{
    internal const int Browser=0,Proxy=1,Tunnel=2;
    readonly object sync=new object();
    readonly int scope;
    readonly TorSocks gate;
    readonly Action lost;
    Engine core;
    bool closed,restoring;
    int port;
    internal bool Applied {get{lock(sync)return core!=null;}}
    internal bool Live {get{lock(sync)return core!=null&&core.Live;}}
    internal TorSystem(int mode,TorSocks socks,Action onLost){
        if(mode!=Proxy&&mode!=Tunnel)throw new ArgumentException();
        scope=mode;gate=socks;lost=onLost;
    }
    internal static bool IsFake(IPAddress ip){
        var b=ip.GetAddressBytes();
        if(b.Length==4)return b[0]==198&&(b[1]==18||b[1]==19);
        return b[0]==0x20&&b[1]==1&&b[2]==0&&b[3]==2&&b[4]==0&&b[5]==0;
    }
    internal static bool HasAdapter(){
        return NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up&&
            n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.ToString()=="172.25.0.1"));
    }
    // This CONNECT request goes through the actual Windows-proxy listener.
    // The target name is never resolved by the HTTP client.
    internal static async Task<TcpClient> ConnectProxy(int port,string name,CancellationToken cancel){
        var client=new TcpClient(AddressFamily.InterNetwork);
        try{
            using(cancel.Register(client.Close)){
                await client.ConnectAsync(IPAddress.Loopback,port).ConfigureAwait(false);
                var stream=client.GetStream();
                byte[] request=Encoding.ASCII.GetBytes("CONNECT "+name+":443 HTTP/1.1\r\nHost: "+name+":443\r\n\r\n");
                await stream.WriteAsync(request,0,request.Length,cancel).ConfigureAwait(false);
                var data=new byte[4096];
                for(int pos=0;pos<data.Length;pos++){
                    if(await stream.ReadAsync(data,pos,1,cancel).ConfigureAwait(false)==0)break;
                    if(pos>=3&&data[pos]==10&&data[pos-1]==13&&data[pos-2]==10&&data[pos-3]==13){
                        if(Encoding.ASCII.GetString(data,0,pos).StartsWith("HTTP/1.1 200 ",StringComparison.Ordinal)||
                           Encoding.ASCII.GetString(data,0,pos).StartsWith("HTTP/1.0 200 ",StringComparison.Ordinal))return client;
                        break;
                    }
                }
                throw new IOException("CONNECT");
            }
        }catch{client.Close();throw;}
    }
    // Verify a fresh name lookup *and* a TCP connection through Windows.
    // Never use an address from the physical network to attest the tunnel.
    static async Task<TcpClient> ConnectTun(string name,CancellationToken token){
        var lookup=Dns.GetHostAddressesAsync(name);
        if(await Task.WhenAny(lookup,Task.Delay(5000,token)).ConfigureAwait(false)!=lookup)throw new TimeoutException();
        var addresses=await lookup.ConfigureAwait(false);
        var ip=addresses.FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork&&IsFake(x));
        if(ip==null||addresses.Any(x=>!IsFake(x)))throw new IOException("dns");
        var client=new TcpClient(ip.AddressFamily);
        try{
            using(token.Register(client.Close))await client.ConnectAsync(ip,443).ConfigureAwait(false);
            return client;
        }catch{client.Close();throw;}
    }
    internal Task<bool> Verify(CancellationToken token){
        if(scope==Tunnel)return TorSocks.VerifyThrough(ConnectTun,token);
        return TorSocks.VerifyThrough((name,ct)=>ConnectProxy(port,name,ct),token);
    }
    internal async Task<bool> Activate(CancellationToken token){
        token.ThrowIfCancellationRequested();
        lock(sync){
            if(closed)return false;
            if(core!=null&&!core.Live)return false;
        }
        if(Applied){
            if(scope==Proxy?!ProxyBackup.OwnsExclusive(port):!HasAdapter()||ProxyBackup.InUse())return false;
            return await Verify(token).ConfigureAwait(false);
        }
        var next=new Engine();
        bool keep=false;
        try{
            if(ProxyBackup.InUse()||scope==Tunnel&&(!FlowService.Admin()||HasAdapter()))return false;
            port=await next.StartTor(scope,gate.Port,()=>{
                lock(sync){if(closed||core!=next)return;}
                lost();
            },token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if(scope==Tunnel){
                for(int i=0;i<30&&next.Live&&!HasAdapter();i++)await Task.Delay(150,token).ConfigureAwait(false);
                if(!HasAdapter()||!next.Live)return false;
                await Task.Run(()=>FlowService.RestartForTun(),token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
            }
            if(!await Verify(token).ConfigureAwait(false)){
                token.ThrowIfCancellationRequested();
                if(!next.Live||!await Verify(token).ConfigureAwait(false))return false;
            }
            lock(sync){
                token.ThrowIfCancellationRequested();
                if(closed||!next.Live||!gate.Connected)return false;
                if(scope==Proxy){
                    ProxyBackup.Apply(port,true);
                    restoring=true;
                }
                core=next;keep=true;
                return true;
            }
        }finally{if(!keep)next.Stop();}
    }
    public void Dispose(){
        Engine old;
        lock(sync){
            if(closed)return;
            closed=true;old=core;core=null;
        }
        try{if(restoring)ProxyBackup.Restore();}
        finally{if(old!=null)old.Stop();}
    }
}

partial class Engine
{
    internal static Map TorConfig(int scope,int socksPort,int port,int api,string key){
        if(scope!=TorSystem.Proxy&&scope!=TorSystem.Tunnel)throw new ArgumentException();
        bool tun=scope==TorSystem.Tunnel;
        var inbound=tun?
            new Map{{"type","tun"},{"address",new[]{"172.25.0.1/30","fdfe:1234::1/126"}},{"auto_route",true},
                {"strict_route",true},{"dns_mode","hijack"},{"mtu",1420}}:
            new Map{{"type","http"},{"listen","127.0.0.1"},{"listen_port",port}};
        var outbounds=new List<Map>{new Map{{"type","socks"},{"tag","onion"},{"server","127.0.0.1"},
            {"server_port",socksPort},{"version","5"},{"network","tcp"}}};
        var rules=new List<Map>();
        var route=new Map{{"auto_detect_interface",tun},{"rules",rules},{"final","onion"}};
        var cfg=new Map{{"log",new{disabled=true}},{"inbounds",new[]{inbound}},{"outbounds",outbounds},{"route",route},
            {"experimental",new{clash_api=new{external_controller="127.0.0.1:"+api,secret=key}}}};
        if(tun){
            // Only Tor and its bundled pluggable transport can reach the entry
            // bridge. Path matches avoid exempting a different tor.exe by name.
            var runtime=Path.Combine(Store.Dir,"Tor",TorBundle.Version);
            var transport=new[]{Path.Combine(runtime,"tor.exe"),Path.Combine(runtime,"lyrebird.exe")};
            route["find_process"]=true;
            route["default_domain_resolver"]="via-tor";
            rules.Add(new Map{{"port",53},{"action","hijack-dns"}});
            rules.Add(new Map{{"process_path",transport},{"action","route"},{"outbound","entry"}});
            rules.Add(new Map{{"network",new[]{"udp","icmp"}},{"action","reject"}});
            outbounds.Add(new Map{{"type","direct"},{"tag","entry"},{"domain_resolver","transport-dns"}});
            // Only the transport may need real addresses for its own bootstrap.
            // Application A/AAAA answers carry an opaque address. sing-box maps
            // it back to the original name before making a SOCKS5 request.
            cfg["dns"]=new{servers=new object[]{
                new{type="https",tag="via-tor",server="1.1.1.1",detour="onion"},
                new{type="fakeip",tag="names",inet4_range="198.18.0.0/15",inet6_range="2001:2::/48"},
                new{type="https",tag="transport-dns",server="1.1.1.1",detour="entry"}},
                rules=new object[]{
                    new{process_path=transport,action="route",server="transport-dns"},
                    new{query_type=new[]{"A","AAAA"},action="route",server="names",rewrite_ttl=1},
                    new{action="predefined",rcode="NOERROR"}},
                final="via-tor"};
        }
        return cfg;
    }
    internal async Task<int> StartTor(int scope,int socksPort,Action exited,CancellationToken token){
        Prepare();
        int port=FreePort();while(port==Api||port==socksPort)port=FreePort();
        var config=TorConfig(scope,socksPort,port,Api,secret);
        await LaunchCore(config,exited,token).ConfigureAwait(false);
        if(scope==TorSystem.Tunnel)await WaitForTun(config,token).ConfigureAwait(false);
        return port;
    }
}
