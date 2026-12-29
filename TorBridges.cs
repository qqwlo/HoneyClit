using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

sealed class TorOptions
{
    internal const string Storage="tor-settings";
    public bool Accepted;
    public int Scope;
    public bool Russia;
    public string Transport="auto";
    public string LastBuiltIn="";
    public string Bridges="";
    public List<string> Programs=new List<string>();
    internal static readonly string[] Modes={"auto","obfs4","snowflake","webtunnel","direct"};
    internal static TorOptions Load(){
        var o=Store.Read<TorOptions>(Storage);
        if(!Modes.Contains(o.Transport))o.Transport="auto";
        if(o.Scope<TorSystem.Browser||o.Scope>TorSystem.Tunnel)o.Scope=TorSystem.Browser;
        o.Bridges=o.Bridges??"";
        if(o.Programs==null)o.Programs=new List<string>();
        o.Programs=o.Programs.Where(p=>TorPrograms.Supported(p,false)).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        return o;
    }
}

sealed class TorRoute
{
    internal readonly string Transport;
    internal readonly string[] Bridges;
    internal readonly bool BuiltIn;
    internal TorRoute(string type,string[] lines,bool bundled=false){
        Transport=type;Bridges=lines;BuiltIn=bundled;
    }
}

static class TorBridges
{
    internal const int MaxInput=32768;
    internal const string Website="https://bridges.torproject.org/";
    static readonly Regex Fingerprint=new Regex(@"\A[0-9a-fA-F]{40}\z");
    static readonly Regex Certificate=new Regex(@"\A[A-Za-z0-9+/]{70}(?:==)?\z");
    static readonly string[] SnowKeys={"fingerprint","url","front","fronts","ice","utls-imitate","ampcache","broker","sqsqueue","sqscreds","utls"};
    static bool PublicAddress(IPAddress ip){
        if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
        if(IPAddress.IsLoopback(ip)||ip.Equals(IPAddress.IPv6Any)||ip.IsIPv6LinkLocal||ip.IsIPv6Multicast||ip.IsIPv6SiteLocal)return false;
        var b=ip.GetAddressBytes();
        if(b.Length==16)return (b[0]&254)!=252;
        return b[0]!=0&&b[0]!=10&&b[0]!=127&&b[0]<224&&!(b[0]==169&&b[1]==254)&&
            !(b[0]==192&&b[1]==168)&&!(b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    static bool Https(string value){
        Uri u;IPAddress ip;
        return Uri.TryCreate(value,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.UserInfo.Length==0&&
            u.Host.Length>0&&!u.IsLoopback&&(!IPAddress.TryParse(u.DnsSafeHost,out ip)||PublicAddress(ip));
    }
    internal static string ParseLine(string input){
        string line=input.Trim();
        if(line.StartsWith("Bridge ",StringComparison.OrdinalIgnoreCase))line=line.Substring(7).TrimStart();
        if(line.Length==0||line.Length>4096||line.Any(c=>c<' '||c>'~'||c=='#'||c=='\\'||c=='"'||c=='\''))throw new FormatException();
        var parts=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length<2||parts.Length>22)throw new FormatException();
        string type=parts[0]=parts[0].ToLowerInvariant();
        if(type!="obfs4"&&type!="snowflake"&&type!="webtunnel")throw new FormatException();
        string endpoint=parts[1];
        int colon=endpoint.LastIndexOf(':');int port;IPAddress address;
        if(colon<1||!int.TryParse(endpoint.Substring(colon+1),out port)||port<1||port>65535||
           !IPAddress.TryParse(endpoint.Substring(0,colon),out address)||!PublicAddress(address)||
           address.AddressFamily==AddressFamily.InterNetworkV6&&(endpoint[0]!='['||endpoint.IndexOf('%')>=0))throw new FormatException();
        int i=2;
        if(i<parts.Length&&Fingerprint.IsMatch(parts[i]))i++;
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        for(;i<parts.Length;i++){
            int split=parts[i].IndexOf('=');
            if(split<1||split==parts[i].Length-1)throw new FormatException();
            var name=parts[i].Substring(0,split);
            var value=parts[i].Substring(split+1);
            if(fields.ContainsKey(name))throw new FormatException();
            if(type=="obfs4"&&name!="cert"&&name!="iat-mode"||
               type=="webtunnel"&&name!="url"&&name!="ver"&&name!="servername"||
               type=="snowflake"&&!SnowKeys.Contains(name))throw new FormatException();
            if((name=="url"||name=="ampcache")&&!Https(value)||name=="fingerprint"&&!Fingerprint.IsMatch(value))throw new FormatException();
            fields.Add(name,value);
        }
        if(type=="obfs4"&&(!fields.ContainsKey("cert")||!Certificate.IsMatch(fields["cert"])||
           !fields.ContainsKey("iat-mode")||!new[]{"0","1","2"}.Contains(fields["iat-mode"])))throw new FormatException();
        if(type=="webtunnel"&&!fields.ContainsKey("url"))throw new FormatException();
        return string.Join(" ",parts);
    }
    internal static string[] Parse(string raw){
        if(raw==null||raw.Length>MaxInput)throw new FormatException();
        var lines=raw.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)
            .Where(s=>!string.IsNullOrWhiteSpace(s)).Select(ParseLine).Distinct().ToArray();
        if(lines.Length>24)throw new FormatException();
        return lines;
    }
    internal static List<TorRoute> Routes(string mode,string text,Dictionary<string,string[]> defaults,string lastBuiltIn=null){
        if(!TorOptions.Modes.Contains(mode))throw new FormatException();
        var list=new List<TorRoute>();
        if(mode=="direct"){list.Add(new TorRoute("direct",new string[0]));return list;}
        var custom=Parse(text);
        foreach(var group in custom.GroupBy(line=>line.Split(' ')[0]))
            if(mode=="auto"||mode==group.Key)list.Add(new TorRoute(group.Key,group.ToArray()));
        // A fixed transport with supplied bridges must use only those bridges.
        if(mode=="auto"||list.Count==0){
            var kinds=mode=="auto"&&lastBuiltIn!="obfs4"?new[]{"snowflake","obfs4"}:new[]{"obfs4","snowflake"};
            foreach(var kind in kinds){
                string[] lines;
                if((mode=="auto"||kind==mode)&&defaults.TryGetValue(kind,out lines)&&lines.Length!=0){
                    var validated=lines.Select(ParseLine).Where(v=>v.StartsWith(kind+" ",StringComparison.Ordinal)&&!custom.Contains(v)).ToArray();
                    if(validated.Length>0)list.Add(new TorRoute(kind,validated,true));
                }
            }
        }
        return list;
    }

    // Tor Project rdsys, doc/moat.md. Request settings only after an explicit click.
    sealed class Answer {public Entry[] settings{get;set;}}
    sealed class Entry {public Record bridges{get;set;}}
    sealed class Record {public string type{get;set;}public string[] bridge_strings{get;set;}}
    internal static string ReadMoat(string json){
        var answer=new JavaScriptSerializer{MaxJsonLength=131072,RecursionLimit=10}.Deserialize<Answer>(json);
        var lines=new List<string>();
        if(answer!=null&&answer.settings!=null)foreach(var entry in answer.settings){
            if(entry==null||entry.bridges==null||entry.bridges.bridge_strings==null)continue;
            foreach(string raw in entry.bridges.bridge_strings){
                if(string.IsNullOrEmpty(raw))continue;
                try{
                    string clean=ParseLine(raw);
                    if(clean.StartsWith(entry.bridges.type+" ",StringComparison.Ordinal)&&!lines.Contains(clean))lines.Add(clean);
                }catch(FormatException){}
                if(lines.Count>=12)break;
            }
            if(lines.Count>=12)break;
        }
        string output=string.Join(Environment.NewLine,lines);
        if(output.Length==0||output.Length>MaxInput)throw new FormatException();
        return output;
    }
    static Task<string> Post(string path,object payload,CancellationToken cancel,int port){
        return Task.Run(()=>TorMoat.Post(path,payload,cancel,port),cancel);
    }
    internal static string SelectBridges(string json,string[] types){
        var matches=Parse(ReadMoat(json)).Where(s=>types.Contains(s.Split(' ')[0])).ToArray();
        if(matches.Length==0)throw new FormatException();
        return string.Join(Environment.NewLine,matches);
    }
    internal static async Task<string> Request(string mode,CancellationToken cancel,int port=0,bool russia=false,IWebProxy vpn=null){
        if(port!=0&&vpn!=null)throw new ArgumentException();
        string[] types=mode=="webtunnel"||mode=="obfs4"||mode=="snowflake"?new[]{mode}:new[]{"webtunnel","obfs4","snowflake"};
        var request=new Dictionary<string,object>{{"transports",types}};
        if(russia)request["country"]="ru";
        Func<string,object,Task<string>> post=(path,data)=>vpn==null?Post(path,data,cancel,port):TorMoat.ViaVpn(path,data,vpn,cancel);
        string json=await post("circumvention/settings",request).ConfigureAwait(false);
        try{return SelectBridges(json,types);}
        catch(FormatException){
            // Some exit countries have no settings. The documented defaults
            // endpoint takes only transports, never the country parameter.
            cancel.ThrowIfCancellationRequested();
        }
        return SelectBridges(await post("circumvention/defaults",new{transports=types}).ConfigureAwait(false),types);
    }
    internal static async Task<string> ViaVpn(string mode,Node node,CancellationToken cancel,bool russia){
        if(node==null||node.IsWarp)throw new InvalidOperationException();
        var relay=new Engine();
        try{
            var proxy=await relay.StartRefreshPath(cancel,node).ConfigureAwait(false);
            return await Request(mode,cancel,0,russia,proxy).ConfigureAwait(false);
        }finally{relay.Stop();}
    }
    // On explicit request only. An existing Tor connection must never be
    // replaced with an unprotected request, even if it dies mid-request.
    internal static async Task<string> Acquire(string mode,CancellationToken cancel,int port,bool russia,Action snowflake){
        try{return await Request(mode,cancel,port,russia).ConfigureAwait(false);}
        catch(Exception){
            cancel.ThrowIfCancellationRequested();
            if(port!=0||mode=="snowflake")throw;
        }
        snowflake();
        using(var bootstrap=CancellationTokenSource.CreateLinkedTokenSource(cancel))
        using(var gate=new TorSocks(0)){
            bootstrap.CancelAfter(155000);
            var online=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var session=new TorSession(gate,v=>{if(v.Stage=="torOnline")online.TrySetResult(true);});
            var run=session.Run("snowflake","",bootstrap.Token);
            string result=null;
            try{
                if(await Task.WhenAny(run,online.Task).ConfigureAwait(false)==online.Task)
                    result=await Request(mode,bootstrap.Token,gate.Port,russia).ConfigureAwait(false);
            }catch(Exception){}
            bootstrap.Cancel();
            await run.ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            if(string.IsNullOrEmpty(result))throw new InvalidOperationException();
            return result;
        }
    }

    // The compatibility endpoints are optional. The user must explicitly
    // request the image and enter its answer. Never persist either value.
    internal sealed class Challenge {
        internal string Token,Kind;
        internal byte[] Picture;
    }
    sealed class Envelope {public Item[] data{get;set;}}
    sealed class Item {
        public string type{get;set;}
        public string[] transport{get;set;}
        public string image{get;set;}
        public string challenge{get;set;}
        public string[] bridges{get;set;}
    }
    static Item Response(string json,string type){
        var parsed=new JavaScriptSerializer{MaxJsonLength=131072,RecursionLimit=10}.Deserialize<Envelope>(json);
        var entry=parsed==null||parsed.data==null?null:parsed.data.FirstOrDefault(e=>e!=null&&e.type==type);
        if(entry==null)throw new FormatException();
        return entry;
    }
    internal static Challenge ReadChallenge(string json,string[] types){
        var data=Response(json,"moat-challenge");
        if(data.transport==null||string.IsNullOrEmpty(data.challenge)||data.challenge.Length>8192||
           string.IsNullOrEmpty(data.image)||data.image.Length>100000)throw new FormatException();
        string type=data.transport.FirstOrDefault(x=>types.Contains(x));
        var image=Convert.FromBase64String(data.image);
        if(type==null||image.Length<4||image[0]!=255||image[1]!=216||image[2]!=255)throw new FormatException();
        return new Challenge{Token=data.challenge,Kind=type,Picture=image};
    }
    internal static async Task<Challenge> FetchChallenge(string mode,CancellationToken token,int port=0){
        string[] types=mode=="webtunnel"||mode=="obfs4"?new[]{mode}:new[]{"obfs4","webtunnel"};
        var payload=new{data=new[]{new{type="client-transports",version="0.1.0",supported=types}}};
        return ReadChallenge(await Post("fetch",payload,token,port).ConfigureAwait(false),types);
    }
    internal static string ReadSolution(string json,string kind){
        var data=Response(json,"moat-bridges");
        if(data.bridges==null)throw new FormatException();
        var matches=Parse(string.Join(Environment.NewLine,data.bridges)).Where(s=>s.StartsWith(kind+" ",StringComparison.Ordinal)).ToArray();
        if(matches.Length==0)throw new FormatException();
        return string.Join(Environment.NewLine,matches);
    }
    internal static async Task<string> SubmitChallenge(Challenge challenge,string answer,CancellationToken token,int port=0){
        if(challenge==null||string.IsNullOrWhiteSpace(answer)||answer.Length>64)throw new FormatException();
        var payload=new{data=new[]{new{type="moat-solution",id="2",version="0.1.0",transport=challenge.Kind,
            challenge=challenge.Token,qrcode="false",solution=answer.Trim()}}};
        return ReadSolution(await Post("check",payload,token,port).ConfigureAwait(false),challenge.Kind);
    }
}
