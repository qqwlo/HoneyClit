using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

// All files are local. Only validated hostnames and IP ranges can come from the network.
static class SmartRules
{
    internal static string DirectoryPath {get{return Path.Combine(Store.Dir,"Smart");}}
    internal static string Targets {get{return Path.Combine(DirectoryPath,"targets.srs");}}
    internal static string Bypass {get{return Path.Combine(DirectoryPath,"direct.json");}}
    internal static readonly string[] YouTube={
        "youtube.com","youtu.be","youtube-nocookie.com","youtubeeducation.com","youtubekids.com",
        "googlevideo.com","ytimg.com","yt.be","ggpht.com","youtubei.googleapis.com","youtube.googleapis.com",
        "youtube-ui.l.google.com","wide-youtube.l.google.com","yt-video-upload.l.google.com",
        "ytimg.l.google.com","yt3.googleusercontent.com","youtubeembeddedplayer.googleapis.com"
    };
    internal static readonly string[] Discord={
        "discord.com","discord.gg","discordapp.com","discordapp.net","discord.media","discordcdn.com",
        "discord.gift","discord.gifts","discord.new","discordstatus.com","discord.dev","discordactivities.com",
        "discordsays.com","dis.gd","discord.co","discord.design","discord.store","discord.tools",
        "discord-activities.com","discordmerch.com","discordpartygames.com",
        "discord-attachments-uploads-prd.storage.googleapis.com"
    };
    internal static readonly string[] AI={
        "chatgpt.com","openai.com","oaistatic.com","oaiusercontent.com","chat.com","sora.com",
        "claude.ai","claude.com","anthropic.com","claudeusercontent.com","claude.site",
        "gemini.google.com","aistudio.google.com","generativelanguage.googleapis.com",
        "makersuite.google.com","ai.google.dev","notebooklm.google.com","alkalimakersuite-pa.clients6.google.com",
        "grok.com","x.ai","copilot.microsoft.com","copilot.cloud.microsoft"
    };
    static readonly string[] AlwaysDirect={"localhost","local","home.arpa","localdomain","lan","internal","msftconnecttest.com","msftncsi.com"};
    static readonly HashSet<string> BroadNames=new HashSet<string>(StringComparer.Ordinal){
        "com.ru","org.ru","net.ru","co.uk","com.ua","com.au","co.jp","github.io","pages.dev",
        "google.com","googleapis.com","googleusercontent.com","yandex.ru","ya.ru","cloudfront.net","amazonaws.com",
        "azurewebsites.net","windows.net","microsoft.com","windows.com","live.com","gstatic.com","cloudflare.com"
    };
    internal static void Configure(Map route,List<Map> rules){
        route["final"]="local";
        route["rule_set"]=new[]{
            new Map{{"type","local"},{"tag","smart-direct"},{"format","source"},{"path",Bypass}},
            new Map{{"type","local"},{"tag","smart-list"},{"format","binary"},{"path",Targets}}
        };
        // Match a known name before local DNS, even if a resolver returns a block page.
        rules.Add(new Map{{"rule_set","smart-direct"},{"action","route"},{"outbound","local"}});
        rules.Add(new Map{{"ip_is_private",true},{"action","route"},{"outbound","local"}});
        rules.Add(new Map{{"domain_suffix",AI.Concat(YouTube).Concat(Discord).ToArray()},{"action","route"},{"outbound","via"}});
        rules.Add(new Map{{"rule_set","smart-list"},{"action","route"},{"outbound","via"}});
        // Only the explicit subnet feed can reclassify a named destination after DNS.
        rules.Add(new Map{{"domain_regex",".+"},{"action","resolve"},{"server","os"}});
        rules.Add(new Map{{"rule_set","smart-list"},{"action","route"},{"outbound","via"}});
    }
    internal static void WriteBypass(bool youtube,bool discord){
        Directory.CreateDirectory(DirectoryPath);
        var hosts=new List<string>(AlwaysDirect);
        if(youtube)hosts.AddRange(YouTube);
        if(discord)hosts.AddRange(Discord);
        var text=Store.Json(new{version=3,rules=new[]{new{domain_suffix=hosts}}});
        lock(AlwaysDirect){
            if(File.Exists(Bypass)&&new FileInfo(Bypass).Length<8192&&File.ReadAllText(Bypass)==text)return;
            File.WriteAllText(Bypass+".tmp",text,new UTF8Encoding(false));
            Replace(Bypass+".tmp",Bypass,null);
        }
    }
    internal static void Replace(string source,string path,string backup){
        if(File.Exists(path))File.Replace(source,path,backup);else File.Move(source,path);
    }
    internal static string Domain(string raw){
        if(raw.Length==0||raw.Length>254)return null;
        string host=raw.ToLowerInvariant();
        if(host.EndsWith(".",StringComparison.Ordinal))host=host.Substring(0,host.Length-1);
        if(host.Length>253||host.IndexOf('.')<1||BroadNames.Contains(host))return null;
        int n=0;bool dash=false,alpha=false;
        foreach(char ch in host){
            if(ch=='.'){
                if(n==0||dash)return null;
                n=0;alpha=false;continue;
            }
            dash=ch=='-';
            if(dash&&n==0)return null;
            if(ch>='a'&&ch<='z')alpha=true;
            else if(!dash&&(ch<'0'||ch>'9'))return null;
            if(++n>63)return null;
        }
        return !alpha||n<2||dash?null:host;
    }
    internal static string Address(string raw,bool subnet){
        int slash=raw.IndexOf('/');
        if(raw.Length>64||subnet!=(slash>0))return null;
        string address=slash<0?raw:raw.Substring(0,slash);
        IPAddress ip;
        if(!IPAddress.TryParse(address,out ip)||address.IndexOf('%')>=0)return null;
        bool v4=ip.AddressFamily==AddressFamily.InterNetwork;
        byte[] b=ip.GetAddressBytes();
        if(v4){
            if(address!=ip.ToString()||b[0]==0||b[0]==10||b[0]==127||b[0]>=224||
              b[0]==100&&b[1]>=64&&b[1]<=127||b[0]==169&&b[1]==254||
              b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168||
              b[0]==198&&(b[1]==18||b[1]==19))return null;
        }else if((b[0]&0xe0)!=0x20)return null;
        int bits=b.Length*8,prefix=bits;
        if(subnet&&(!Int32.TryParse(raw.Substring(slash+1),out prefix)||prefix<(v4?14:32)||prefix>bits))return null;
        for(int i=prefix;i<bits;i++)if((b[i/8]&(128>>(i%8)))!=0)return null;
        return ip.ToString()+"/"+prefix;
    }

    // ip.lst is DNS-derived. A single address on a shared CDN must not send
    // unrelated hosts through the VPN. Only consider that list for literal IPs.
    internal static void WriteSource(string path,HashSet<string> domains,HashSet<string> addresses,HashSet<string> subnets){
        using(var w=new StreamWriter(path,false,new UTF8Encoding(false))){
            w.Write("{\"version\":3,\"rules\":[{\"domain_suffix\":");
            WriteNames(w,domains);
            w.Write("},{\"ip_cidr\":");WriteNames(w,subnets);
            w.Write("},{\"type\":\"logical\",\"mode\":\"and\",\"rules\":[{\"domain_regex\":[\".+\"],\"invert\":true},{\"ip_cidr\":");
            WriteNames(w,addresses);w.Write("}]}]}");
        }
    }
    static void WriteNames(StreamWriter w,IEnumerable<string> names){
        bool first=true;w.Write('[');
        foreach(var name in names){
            if(!first)w.Write(',');
            w.Write('"');w.Write(name);w.Write('"');first=false;
        }
        w.Write(']');
    }
}

partial class Engine
{
    // Use the same verified core as the session. No downloaded script or configuration is executed.
    internal static void CompileSmart(string folder,CancellationToken cancel){
        using(var locked=new CoreFiles()){
            var start=new ProcessStartInfo(Base+"sing-box.exe","rule-set compile targets.json -o next.srs"){
                WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardError=true,RedirectStandardOutput=true
            };
            using(var process=Process.Start(start)){
                process.BeginErrorReadLine();process.BeginOutputReadLine();
                try{
                    var clock=Stopwatch.StartNew();
                    while(!process.WaitForExit(75)){
                        cancel.ThrowIfCancellationRequested();
                        if(clock.ElapsedMilliseconds>15000)throw new IOException("smartBuildError");
                    }
                    if(process.ExitCode!=0)throw new IOException("smartBuildError");
                }finally{
                    if(!process.HasExited){process.Kill();process.WaitForExit(1200);}
                }
            }
        }
    }
}
