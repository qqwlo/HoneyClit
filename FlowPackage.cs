using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Binary content and command templates come only from the same pinned upstream package.
// Never run a batch file or accept raw winws2 flags, executables or paths from the UI.
sealed class FlowPackage
{
    internal const string Version="2.0.0";
    internal const string Digest="D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70";
    const string Prefix="zapret-discord-youtube-"+Version+"/";
    readonly Dictionary<string,string> templates=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly string youtubeFlags,youtubeRule;
    readonly string[] actions,extras;
    public readonly string[] Strategies,Youtube,Payloads;
    static Stream Open(){return Assembly.GetExecutingAssembly().GetManifestResourceStream("Flow.zip");}

    static string Read(ZipArchiveEntry entry)
    {
        using(var reader=new StreamReader(entry.Open(),Encoding.UTF8))return reader.ReadToEnd();
    }

    static string CheckedName(ZipArchiveEntry entry)
    {
        var path=entry.FullName.Replace('\\','/');
        if(!path.StartsWith(Prefix,StringComparison.Ordinal)||path.Contains("..")||path.Contains(":"))
            throw new InvalidDataException();
        return path.Substring(Prefix.Length);
    }

    static int Order(string name)
    {
        if(name=="general")return 0;
        var n=Regex.Match(name,@"^general \(ALT(\d*)\)$");
        return n.Success?(n.Groups[1].Length==0?1:int.Parse(n.Groups[1].Value)):100;
    }

    public FlowPackage()
    {
        using(var sha=SHA256.Create())using(var stream=Open())
            if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=Digest)throw new InvalidDataException();
        using(var zip=new ZipArchive(Open(),ZipArchiveMode.Read))
        {
            string service=null;
            var payloads=new List<string>();
            foreach(var entry in zip.Entries)
            {
                string key=CheckedName(entry);
                if(key=="service.bat")service=Read(entry);
                if(key.StartsWith("bin/")&&key.EndsWith(".bin")&&!key.StartsWith("bin/ACTIVE_"))payloads.Add(entry.Name);
                if(!key.StartsWith("general")||!key.EndsWith(".bat")||key.Contains("/"))continue;
                string[] lines=Read(entry).Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
                var arguments=new List<string>();
                bool finished=false;
                foreach(string literal in lines)
                {
                    string line=literal.Trim();
                    if(arguments.Count==0)
                    {
                        if(!line.StartsWith("start ",StringComparison.OrdinalIgnoreCase))continue;
                        const string marker="winws2.exe\"";
                        int p=line.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
                        if(p<0)throw new InvalidDataException();
                        line=line.Substring(p+marker.Length).Trim();
                    }
                    arguments.Add(line.TrimEnd('^',' '));
                    if(!line.EndsWith("^")){finished=true;break;}
                }
                if(!finished)throw new InvalidDataException();
                templates.Add(Path.GetFileNameWithoutExtension(key),string.Join(" ",arguments));
            }
            if(service==null||!service.Contains("LOCAL_VERSION="+Version)||templates.Count==0)throw new InvalidDataException();
            Strategies=templates.Keys.OrderBy(Order).ThenBy(x=>x,StringComparer.Ordinal).ToArray();
            Payloads=(new[]{""}).Concat(payloads.OrderBy(x=>x,StringComparer.Ordinal)).ToArray();
            var choices=Regex.Matches(service,@"(?m)^call :youtube_ws_mode ([\w-]+)(?: ""([^""]+)"")?(?: ""([^""]+)"")?\r?$").Cast<Match>().ToArray();
            Youtube=choices.Select(m=>m.Groups[1].Value).ToArray();
            actions=choices.Select(m=>m.Groups[2].Value).ToArray();
            extras=choices.Select(m=>m.Groups[3].Value).ToArray();
            youtubeFlags=Regex.Match(service,@"(?m)^set ""YoutubeWSOptions=(--[^\r\n]+)""\r?$").Groups[1].Value;
            youtubeRule=Regex.Match(service,@"(?m)^set ""YoutubeWSProfile=(--[^\r\n]+)""\r?$").Groups[1].Value;
            if(Youtube.Length<2||youtubeFlags.Length==0||youtubeRule.Length==0)throw new InvalidDataException();
        }
    }

    // Exclude the local side of Honey Clit's TUN on both packet directions.
    // The physical interface can change without reinstalling the service.
    // WinDivert does not accept negation of grouped expressions.
    internal const string TunFilter=@"--wf-raw-filter=""(ip and ip.SrcAddr != 172.25.0.1 and ip.DstAddr != 172.25.0.1) or (ipv6 and ipv6.SrcAddr != fdfe:1234::1 and ipv6.DstAddr != fdfe:1234::1)""";
    public string Arguments(FlowOptions options)
    {
        options.Validate(this);
        string ws=options.Youtube>0?youtubeFlags+" "+extras[options.Youtube]:"";
        string rule=options.Youtube>0?youtubeRule.Replace("%YoutubeWSActions%",actions[options.Youtube]):"";
        var value=templates[Strategies[options.Strategy]]
            .Replace("%BIN%",@".\").Replace("%LISTS%",@"..\lists\").Replace("%LUA%",@"..\lua\")
            .Replace("%GameFilterTCP%",options.Game==1||options.Game==2?options.Tcp:"12")
            .Replace("%GameFilterUDP%",options.Game==1||options.Game==3?options.Udp:"12")
            .Replace("%YoutubeWSOptions%",ws).Replace("%YoutubeWSProfile%",rule);
        if(value.Contains("%")||value.IndexOfAny(new[]{'\r','\n','|','&','^','>','<'})>=0||value.Length>14500)
            throw new InvalidDataException();
        return "--chdir "+TunFilter+" "+value;
    }

    public static string Exe(string root){return Path.Combine(root,"bin","winws2.exe");}
    static void Write(string file,string text)
    {
        File.WriteAllText(file,text,new UTF8Encoding(false));
    }
    public void Extract(string root,FlowOptions options,bool prepared=false,Action prepareLists=null)
    {
        options.Validate(this);
        if(prepared){
            if(!Directory.Exists(root)||Directory.EnumerateFileSystemEntries(root).Any()||
               (File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        }else{
            if(Directory.Exists(root)||File.Exists(root))throw new IOException();
            Directory.CreateDirectory(root);
        }
        if(prepareLists!=null)prepareLists();
        using(var zip=new ZipArchive(Open(),ZipArchiveMode.Read))
        {
            foreach(var entry in zip.Entries)
            {
                string key=CheckedName(entry);
                if(!Regex.IsMatch(key,@"^(bin|lists|lua)/[\w.\-]+$"))continue;
                string file=Path.Combine(root,key);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var input=entry.Open())using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
                    input.CopyTo(output);
            }
        }
        var lists=Path.Combine(root,"lists");
        var ips=Path.Combine(lists,"ipset-all.txt");
        if(options.Ips==1&&options.ListHash.Length>0)Write(ips,FlowNetwork.ReadCached(options.ListHash));
        else if(options.Ips==1)File.Copy(ips+".backup",ips,true);
        else if(options.Ips==2)Write(ips,"");
        Write(Path.Combine(lists,"list-general-user.txt"),options.Include.Length==0?"domain.example.abc\n":options.Include+"\n");
        Write(Path.Combine(lists,"list-exclude-user.txt"),options.Exclude.Length==0?"domain.example.abc\n":options.Exclude+"\n");
        Write(Path.Combine(lists,"ipset-exclude-user.txt"),options.ExcludeIP.Length==0?"203.0.113.113/32\n":options.ExcludeIP+"\n");
        if(options.Discord>0)File.Copy(Path.Combine(root,"bin",Payloads[options.Discord]),Path.Combine(root,"bin","ACTIVE_DISCORD_UDP.bin"),true);
        if(options.GameData>0)File.Copy(Path.Combine(root,"bin",Payloads[options.GameData]),Path.Combine(root,"bin","ACTIVE_GAME_UDP.bin"),true);
        if(!File.Exists(Exe(root))||!File.Exists(Path.Combine(root,"bin","WinDivert64.sys")))throw new FileNotFoundException();
        Write(Path.Combine(root,"LICENSE.txt"),License());
    }
    public static string License()
    {
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("FlowLicense.txt")))
            return reader.ReadToEnd();
    }
    public ProcessStartInfo Command(string root,FlowOptions options,bool dry)
    {
        var path=Exe(root);
        // A preflight does not start a filter. The running service may still
        // own the identical filter until the validated replacement is ready.
        var start=new ProcessStartInfo(path,(dry?"--dry-run --wf-dup-check=0 ":"")+Arguments(options)){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(path),
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        foreach(string k in start.EnvironmentVariables.Keys.Cast<string>().ToArray())
            if(k.StartsWith("LUA_",StringComparison.OrdinalIgnoreCase))start.EnvironmentVariables.Remove(k);
        return start;
    }
    public bool DryRun(string root,FlowOptions options)
    {
        using(var process=Process.Start(Command(root,options,true)))
        {
            process.BeginOutputReadLine();process.BeginErrorReadLine();
            if(!process.WaitForExit(9000)){process.Kill();process.WaitForExit(2000);return false;}
            return process.ExitCode==0;
        }
    }
}

public sealed class FlowOptions
{
    public int Strategy,Game,Youtube=2,Ips,Discord,GameData;
    public string Tcp="1024-65535",Udp="1024-65535",Include="",Exclude="",ExcludeIP="";
    public string ListHash="";
    public bool AutoStart;
    public FlowOptions Clone(){return (FlowOptions)MemberwiseClone();}
    public static string Ports(string value)
    {
        if(string.IsNullOrEmpty(value)||value.Length>180||!Regex.IsMatch(value,@"\A[0-9,-]+\z"))throw new FormatException();
        foreach(var part in value.Split(',')){
            int a,b;
            var bounds=part.Split('-');
            if(bounds.Length>2||!int.TryParse(bounds[0],out a)||!int.TryParse(bounds.Last(),out b)||a<1||b>65535||a>b)throw new FormatException();
        }
        return value;
    }
    public static string Hosts(string text,bool ip)
    {
        if(text==null||text.Length>3500)throw new FormatException();
        var rules=RouteRule.Parse(text);
        if(rules.Any(x=>x.Field!=(ip?"ip_cidr":"domain_suffix")))throw new FormatException();
        return string.Join("\n",rules.Select(x=>x.Value));
    }
    internal void Validate(FlowPackage p)
    {
        if(Strategy<0||Strategy>=p.Strategies.Length||Youtube<0||Youtube>=p.Youtube.Length||
           Game<0||Game>3||Ips<0||Ips>2||Discord<0||Discord>=p.Payloads.Length||GameData<0||GameData>=p.Payloads.Length)
            throw new FormatException();
        if(ListHash==null||ListHash.Length>0&&!Regex.IsMatch(ListHash,@"\A[A-F0-9]{64}\z"))throw new FormatException();
        Ports(Tcp);Ports(Udp);
        Include=Hosts(Include,false);Exclude=Hosts(Exclude,false);ExcludeIP=Hosts(ExcludeIP,true);
    }
}
