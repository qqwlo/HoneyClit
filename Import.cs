using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

public static class Import
{
    static void Require(bool ok) { if (!ok) throw new FormatException(); }

    static string Decode(string encoded)
    {
        string b = encoded.Replace('-', '+').Replace('_', '/');
        return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '=')));
    }

    static string Unescape(string value)
    {
        Require(!Regex.IsMatch(value, "%(?![0-9a-fA-F]{2})"));
        string result = Uri.UnescapeDataString(value);
        Require(!result.Any(char.IsControl));
        return result;
    }

    static string Get(Map m, string k, string fallback = "")
    {
        object value;
        return m.TryGetValue(k, out value) && value != null && value.ToString().Length > 0
            ? value.ToString() : fallback;
    }

    static Map Endpoint(string type, string server, int port, string tag)
    {
        Require(port > 0 && port <= 65535 && Uri.CheckHostName(server) != UriHostNameType.Unknown);
        Require(tag.Length <= 256 && !tag.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format));
        return new Map {{"type", type}, {"server", server}, {"server_port", port}, {"tag", tag.Length == 0 ? server : tag}};
    }

    static void Transport(Map output, Map args, bool vmess)
    {
        string kind = Get(args, vmess ? "net" : "type", "tcp").ToLowerInvariant();
        string path = Get(args, "path", "/");
        string host = Get(args, "host");
        Map transport = new Map {{"type", kind}};
        switch (kind)
        {
            case "tcp": case "raw":
                Require(Get(args, vmess ? "type" : "headerType", "none") == "none");
                return;
            case "ws":
                transport["path"] = path;
                if (host != "") transport["headers"] = new Map {{"Host", host}};
                break;
            case "grpc":
                Require(Get(args, "mode", "gun") == "gun");
                transport["service_name"] = Get(args, "serviceName", Get(args, "path"));
                break;
            case "http": case "h2":
                transport["type"] = "http";
                transport["path"] = path;
                if (host != "") transport["host"] = host.Split(',');
                break;
            case "httpupgrade":
                transport["path"] = path;
                if (host != "") transport["host"] = host;
                break;
            default: throw new FormatException();
        }
        output["transport"] = transport;
    }

    static void Tls(Map output, Map args, string security)
    {
        if (security == "none" || security == "") return;
        Require(security == "tls" || security == "reality");
        Map tls = new Map {{"enabled", true}};
        string name = Get(args, "sni", Get(args, "peer"));
        if (name != "") tls["server_name"] = name;
        string alpn = Get(args, "alpn");
        if (alpn != "") tls["alpn"] = alpn.Split(',');
        string fp = Get(args, "fp", security == "reality" ? "chrome" : "");
        if (fp != "" && fp != "none") tls["utls"] = new Map {{"enabled", true}, {"fingerprint", fp}};
        if (security == "reality")
        {
            string key = Get(args, "pbk"), id = Get(args, "sid");
            Require(name != "" && Regex.IsMatch(key, "^[a-zA-Z0-9_-]{43}$") && Regex.IsMatch(id, "^([a-fA-F0-9]{2}){0,8}$"));
            tls["reality"] = new Map {{"enabled", true}, {"public_key", key}, {"short_id", id}};
        }
        output["tls"] = tls;
    }

    static Map VMess(string raw, string tag)
    {
        var json = new JavaScriptSerializer {MaxJsonLength = 65536, RecursionLimit = 8};
        Map args = json.Deserialize<Map>(Decode(raw));
        Require(args != null && args.Values.All(v => v == null || v is string || v is int || v is bool));
        Require(!args.Values.Any(v => v is string && ((string)v).Any(char.IsControl)));
        Map output = Endpoint("vmess", Get(args,"add"), int.Parse(Get(args,"port")), tag == "" ? Get(args,"ps") : tag);
        output["uuid"] = Guid.Parse(Get(args,"id")).ToString();
        output["security"] = Get(args,"scy","auto");
        int aid = int.Parse(Get(args,"aid","0"));
        Require(aid >= 0 && aid <= 65535);
        output["alter_id"] = aid;
        Transport(output, args, true);
        Tls(output, args, Get(args,"tls"));
        return output;
    }

    static Map ParseOne(string line)
    {
        Require(line.Length <= 32768 && !line.Any(char.IsControl));
        int pos = line.IndexOf("://", StringComparison.Ordinal);
        Require(pos > 0);
        string scheme = line.Substring(0, pos).ToLowerInvariant();
        string raw = line.Substring(pos + 3);
        string[] pieces = raw.Split(new[]{'#'}, 2);
        string tag = pieces.Length == 2 ? Unescape(pieces[1]) : "";
        if (scheme == "vmess") return VMess(pieces[0], tag);
        pieces = pieces[0].Split(new[]{'?'}, 2);
        Map args = new Map(StringComparer.OrdinalIgnoreCase);
        if (pieces.Length == 2)
        {
            foreach (string pair in pieces[1].Split('&'))
            {
                if (pair == "") continue;
                string[] kv = pair.Split(new[]{'='}, 2);
                Require(kv.Length == 2);
                args.Add(Unescape(kv[0]), Unescape(kv[1]));
            }
        }
        raw = pieces[0].TrimEnd('/');
        if (scheme == "ss" && !raw.Contains("@")) raw = Decode(raw);
        pos = raw.LastIndexOf('@');
        string user = pos < 0 ? "" : raw.Substring(0, pos);
        string endpoint = raw.Substring(pos + 1);
        Require(endpoint.IndexOfAny(new[]{'/', '\\', '?', '#', '%', '@'}) < 0);
        Uri uri = new Uri("tcp://" + endpoint, UriKind.Absolute);
        int colon = endpoint.LastIndexOf(':');
        int port = colon > endpoint.LastIndexOf(']') ? int.Parse(endpoint.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture) : -1;
        if (port == -1 && (scheme == "https" || scheme == "http")) port = scheme == "https" ? 443 : 80;
        Map output = Endpoint(scheme, uri.Host.Trim('[',']'), port, tag);
        switch (scheme)
        {
            case "vless":
                output["uuid"] = Guid.Parse(Unescape(user)).ToString();
                Require(Get(args, "encryption", "none") == "none");
                if (Get(args, "flow") != "") output["flow"] = Get(args, "flow");
                goto case "trojan";
            case "trojan":
                Require(user != "");
                if (scheme == "trojan") output["password"] = Unescape(user);
                Transport(output, args, false);
                Tls(output, args, Get(args, "security", scheme == "trojan" ? "tls" : "none"));
                break;
            case "hy2": case "hysteria2":
                Require(user!=""&&!args.ContainsKey("obfs")&&!args.ContainsKey("mport"));
                output["type"]="hysteria2";
                output["password"]=Unescape(user);
                Tls(output,args,"tls");
                break;
            case "ss":
                Require(!args.ContainsKey("plugin"));
                output["type"] = "shadowsocks";
                string decoded = Unescape(user);
                if (!decoded.Contains(":")) decoded = Decode(decoded);
                string[] creds = decoded.Split(new[]{':'}, 2);
                Require(creds.Length == 2 && creds[1].Length > 0 && !decoded.Any(char.IsControl));
                Require(Regex.IsMatch(creds[0], "^[A-Za-z0-9-]{1,64}$"));
                output["method"] = creds[0];
                output["password"] = creds[1];
                break;
            case "socks5": case "socks": case "http": case "https":
                Require(args.Count == 0);
                if (scheme.StartsWith("socks", StringComparison.Ordinal))
                {
                    output["type"] = "socks";
                    output["version"] = "5";
                    if (scheme == "socks" && user != "" && !user.Contains(":"))
                        user = Decode(user);
                }
                else
                {
                    output["type"] = "http";
                    if (scheme == "https") Tls(output, args, "tls");
                }
                if (user != "")
                {
                    string[] auth = user.Split(new[]{':'}, 2);
                    Require(auth.Length == 2);
                    output["username"] = Unescape(auth[0]);
                    output["password"] = Unescape(auth[1]);
                }
                break;
            default: throw new FormatException();
        }
        return output;
    }

    static Map Child(Map m,string key){
        object obj;
        return m.TryGetValue(key,out obj)&&obj is Map?(Map)obj:new Map();
    }
    static IEnumerable<object> Entries(object value){
        var array=value as object[];
        if(array!=null){foreach(var item in array)foreach(var row in Entries(item))yield return row;yield break;}
        var m=value as Map;
        if(m!=null){
            foreach(string k in new[]{"outbounds","proxies","links"}){
                object entries;
                if(!m.TryGetValue(k,out entries))continue;
                Require(entries is object[]);
                foreach(var entry in (object[])entries){
                    var child=entry as Map;
                    if(child!=null&&Get(m,"remarks")!="")child["tag"]=Get(m,"remarks");
                    yield return entry;
                }
                yield break;
            }
        }
        yield return value;
    }
    static Map First(Map map,string name){
        object obj;
        var array=map.TryGetValue(name,out obj)?obj as object[]:null;
        Require(array!=null&&array.Length==1&&array[0] is Map);
        return (Map)array[0];
    }
    // Project only endpoint fields. Never copy inbound, DNS, paths or routing from a subscription.
    static Map Structured(Map m){
        Require(m!=null);
        string kind=Get(m,"protocol",Get(m,"type"));
        var ep=m;var user=m;
        var stream=Child(m,"streamSettings");
        var opts=Child(m,"tls");
        if(m.ContainsKey("settings")){
            bool v=kind=="vless"||kind=="vmess";
            ep=First(Child(m,"settings"),v?"vnext":"servers");
            user=v?First(ep,"users"):ep;
        }
        if(kind=="ss")kind="shadowsocks";
        if(kind=="socks5")kind="socks";
        var output=Endpoint(kind,Get(ep,"address",Get(ep,"server")),int.Parse(Get(ep,"port",Get(ep,"server_port"))),Get(m,"name",Get(m,"tag")));
        switch(kind){
            case "vless":case "vmess":
                output["uuid"]=Guid.Parse(Get(user,"uuid",Get(user,"id"))).ToString();
                if(kind=="vless"&&Get(user,"flow")!="")output["flow"]=Get(user,"flow");
                if(kind=="vmess")output["security"]=Get(user,"cipher",Get(user,"security","auto"));
                break;
            case "shadowsocks":case "trojan":case "hysteria2":
                Require(Get(user,"password")!=""&&!m.ContainsKey("plugin")&&!m.ContainsKey("obfs"));
                output["password"]=Get(user,"password");
                if(kind=="shadowsocks"){output["method"]=Get(user,"method",Get(user,"cipher"));Require((string)output["method"]!="");}
                break;
            case "socks":case "http":
                if(ep.ContainsKey("users"))user=First(ep,"users");
                if(Get(user,"username",Get(user,"user"))!=""){
                    output["username"]=Get(user,"username",Get(user,"user"));
                    output["password"]=Get(user,"password",Get(user,"pass"));
                }
                break;
            default:throw new FormatException();
        }
        var tr=Child(m,"transport");
        string net=Get(stream,"network",Get(tr,"type",Get(m,"network","tcp")));
        var ws=Child(stream,"wsSettings");
        if(ws.Count==0)ws=Child(m,"ws-opts");
        if(ws.Count==0)ws=tr;
        var args=new Map{{"type",net},{"path",Get(ws,"path","/")},{"host",Get(Child(ws,"headers"),"Host",Get(ws,"host"))},{"serviceName",Get(Child(stream,"grpcSettings"),"serviceName",Get(tr,"service_name"))}};
        if(kind=="vless"||kind=="vmess"||kind=="trojan")Transport(output,args,false);
        var reality=Child(stream,"realitySettings");
        if(reality.Count==0)reality=Child(opts,"reality");
        if(reality.Count==0)reality=Child(m,"reality-opts");
        string security=Get(stream,"security",reality.Count>0?"reality":kind=="trojan"||kind=="hysteria2"||Get(opts,"enabled",Get(m,"tls")).Equals("true",StringComparison.OrdinalIgnoreCase)?"tls":"none");
        var settings=security=="reality"?reality:Child(stream,"tlsSettings");
        args["sni"]=Get(settings,"serverName",Get(opts,"server_name",Get(m,"servername",Get(m,"sni"))));
        args["pbk"]=Get(reality,"publicKey",Get(reality,"public_key",Get(reality,"public-key")));
        args["sid"]=Get(reality,"shortId",Get(reality,"short_id",Get(reality,"short-id")));
        args["fp"]=Get(settings,"fingerprint",Get(m,"client-fingerprint"));
        Tls(output,args,security);
        return output;
    }
    // Limited Clash YAML subset. No aliases, custom tags or arbitrary object construction.
    static IEnumerable<object> Yaml(string body){
        Map current=null;
        foreach(string raw in body.Split('\n').Skip(1)){
            string line=raw.Trim();
            if(line==""||line.StartsWith("#"))continue;
            if(line.StartsWith("- ")){
                if(current!=null)yield return current;
                current=new Map();line=line.Substring(2).Trim();
            }else if(!char.IsWhiteSpace(raw[0]))break;
            Require(current!=null&&line.Length<32768);
            var fields=line.StartsWith("{")&&line.EndsWith("}")?line.Trim('{','}').Split(','):new[]{line};
            foreach(var field in fields){
                int pos=field.IndexOf(':');Require(pos>0);
                string key=field.Substring(0,pos).Trim(),val=field.Substring(pos+1).Trim();
                Require(val.Length>0&&!"*&!|>".Contains(val[0]));
                if(val[0]=='"'||val[0]==39){Require(val.Length>=2&&val[0]==val[val.Length-1]);val=val.Substring(1,val.Length-2);}
                current.Add(key,val);
            }
        }
        if(current!=null)yield return current;
    }

    public static List<Map> Parse(string text)
    {
        int skipped;
        return Parse(text,false,out skipped);
    }

    public static List<Map> Parse(string text,bool partial,out int skipped)
    {
        skipped=0;
        try
        {
            Require(text != null && text.Length <= 4194304);
            text = text.Trim().TrimStart('\ufeff');
            // Metadata comments may precede a JSON document or Base64 block.
            int offset=0;
            while(offset<text.Length&&text[offset]=='#'){
                int next=text.IndexOf('\n',offset);
                Require(next>=0);
                offset=next+1;
                while(offset<text.Length&&char.IsWhiteSpace(text[offset]))offset++;
            }
            if(offset!=0)text=text.Substring(offset);
            if (!text.Contains("://")&&!text.StartsWith("{")&&!text.StartsWith("[")&&!text.Contains("proxies:"))
                text=Decode(Regex.Replace(text,@"\s+","")).Trim().TrimStart('\ufeff');
            var results = new List<Map>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var serializer = new JavaScriptSerializer{MaxJsonLength=4194304,RecursionLimit=24};
            IEnumerable<object> rows;
            if(text.StartsWith("{")||text.StartsWith("["))rows=Entries(serializer.DeserializeObject(text));
            else if(Regex.IsMatch(text,@"(?m)^proxies:\s*$"))rows=Yaml(text.Substring(text.IndexOf("proxies:",StringComparison.Ordinal)));
            else rows=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            int count=0;
            foreach(object row in rows)
            {
                string trimmed=row is string?((string)row).Trim():null;
                if(trimmed!=null&&(trimmed==""||trimmed.StartsWith("#",StringComparison.Ordinal)))continue;
                Require(++count<=4096);
                Map result;
                try {result=trimmed==null?Structured(row as Map):ParseOne(trimmed);}
                catch (Exception ex) {
                    if (!partial || !(ex is FormatException || ex is ArgumentException || ex is OverflowException || ex is InvalidOperationException)) throw;
                    skipped++;
                    continue;
                }
                object tag = result["tag"];
                result.Remove("tag");
                if (!seen.Add(serializer.Serialize(result))) continue;
                result["tag"] = tag;
                results.Add(result);
            }
            Require(results.Count > 0);
            return results;
        }
        catch (Exception) { throw new FormatException(); }
    }
}
