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
            if (!text.Contains("://")) text = Decode(Regex.Replace(text,@"\s+","")).TrimStart('\ufeff');
            var results = new List<Map>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var serializer = new JavaScriptSerializer();
            foreach (string line in text.Split(new[]{'\r','\n'}, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (trimmed == "" || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                Require(results.Count + skipped < 4096);
                Map result;
                try { result=ParseOne(trimmed); }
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
