using System;
using System.Text;
using System.Web.Script.Serialization;

class ImportTest
{
    static string B64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
    static void Check(bool value) { if (!value) throw new Exception(); }

    static int Main()
    {
        try {
            const string uuid = "00000000-0000-4000-8000-000000000001";
            string vm = new JavaScriptSerializer().Serialize(new {add="example.org", port=443, id=uuid, net="ws", tls="tls", path="/x"});
            string bundle = string.Join("\n", new[]{
                "vless://" + uuid + "@example.org:443?security=reality&sni=example.org&pbk=" + new string('A',43) + "&sid=aa&type=grpc&serviceName=test#A",
                "vmess://" + B64(vm) + "#B",
                "trojan://pa%3Ass@example.org:443?type=ws&path=%2Fx#C",
                "ss://" + B64("aes-128-gcm:abc") + "@example.org:8388#D",
                "ss://" + B64("aes-128-gcm:abc@example.org:8388") + "#Duplicate",
                "socks5://usr:pwd@[::1]:8080#E",
                "http://example.org#F",
                "https://example.org:8443#G"});
            Engine.Validate(Import.Parse("hy2://pass@example.org:443?sni=example.org#Test"));
            var servers = Import.Parse(B64(bundle));
            Engine.Validate(servers); Check(servers.Count == 7 && (string)servers[2]["password"] == "pa:ss" && System.Net.IPAddress.Parse((string)servers[4]["server"]).Equals(System.Net.IPAddress.IPv6Loopback));
            foreach (string bad in new[]{null,"","{}", "http://invalid:0", "https://example.org/secret", "http://example.org?token=redacted", "socks://example.org:1234#%0a","ss://invalid", "vmess://xxx", "vless://invalid@host:443","trojan://pwd@x:123?type=xhttp","trojan://pwd@x:443?security=reality", bundle+"\nmalformed"})
            {
                try { Import.Parse(bad); throw new Exception("Invalid accepted " + bad.Substring(0, Math.Min(30,bad.Length))); }
                catch (FormatException) { }
            }
            Check(Import.Parse("proxies:\n  - name: Demo\n    type: vless\n    server: example.org\n    port: 443\n    uuid: "+uuid+"\n    tls: true")[0].ContainsKey("tls"));
            Check(Import.Parse(B64("{\"outbounds\":[{\"type\":\"socks\",\"server\":\"example.org\",\"server_port\":1080}]}")).Count==1);
            Check(Import.Parse("{\"outbounds\":[{\"protocol\":\"vless\",\"settings\":{\"vnext\":[{\"address\":\"example.org\",\"port\":443,\"users\":[{\"id\":\""+uuid+"\"}]}]}}]}").Count==1);
            int skipped;
            var mixed = B64(bundle + "\nvless://" + uuid + "@example.org:443?type=kcp&security=tls#unsupported");
            var valid = Import.Parse(mixed,true,out skipped);
            Check(valid.Count==7 && skipped==1);
            Check(Store.IsSubscription("https://example.org/sub/token") && !Store.IsSubscription("https://example.org:443"));
            try { Import.Parse("vless://"+uuid+"@example.org:443?type=kcp",true,out skipped);throw new Exception("All invalid"); }
            catch(FormatException) {}
            Check(Store.ProviderTitle("base64:"+B64("🌿 Пример").TrimEnd('='))=="🌿 Пример");
            Check(Store.ProviderTitle("https://example.invalid/sensitive")=="");
            Check(Store.ProviderTitle("base64:invalid$")=="");
            var state=new State();
            var first=new Feed{Name="group1"};var second=new Feed{Name="group2"};
            state.Feeds.Add(first);state.Feeds.Add(second);
            state.Merge(Import.Parse("http://127.0.0.1:8080#Filter Europe"),first.Name);
            Check(state.Eligible(state.Active));
            state.Merge(Import.Parse("http://127.0.0.1:8080#LTE+ Europe"),second.Name);
            Check(state.Nodes.Count==1&&state.Active==null&&!state.Eligible(state.Nodes[0]));
            second.Hidden=true;state.EnsureVisible();
            Check(state.Eligible(state.Active)&&state.Active.Name=="Filter Europe");
            first.Hidden=true;second.Hidden=false;state.EnsureVisible();
            Check(state.Active==null&&!state.Eligible(state.Nodes[0])&&state.Nodes[0].Name=="LTE+ Europe");
            state.ExcludeLte=false;state.EnsureVisible();
            Check(state.Active==state.Nodes[0]&&state.Eligible(state.Active));
            state.ExcludeLte=true;state.EnsureVisible();
            state=Store.Parse<State>(Store.Json(state));state.Normalize();
            state.Feeds[1].Hidden=true;state.Feeds[0].Hidden=false;state.EnsureVisible();
            Check(state.Eligible(state.Active)&&state.Active.Name=="Filter Europe");
            Console.WriteLine("Group-specific provider labels and LTE eligibility passed.");
            Console.WriteLine("Import validation passed.");
            return 0;
        } catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
}

