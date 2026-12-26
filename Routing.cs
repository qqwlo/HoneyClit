using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Globalization;
using System.Text.RegularExpressions;

sealed class RouteRule
{
    public string Field,Value;
    // sing-box compares literal paths case-sensitively. Quote for Go RE2,
    // preserving the full path boundary even for executables with the same name.
    public string MatchField {get{return IsProgram?"process_path_regex":Field;}}
    public string MatchValue {
        get {
            if(!IsProgram)return Value;
            string literal=Regex.Replace(Value,@"[\\.+*?()|\[\]{}^$]",m=>"\\"+m.Value);
            return (Field=="process_name"?@"(?i)(?:^|\\)":"(?i)^")+literal+"$";
        }
    }
    public bool IsProgram {get{return Field=="process_name"||Field=="process_path";}}
    public string Icon {get{return IsProgram?"app":Field=="ip_cidr"?"ip":"globe";}}

    public static List<RouteRule> Parse(string text)
    {
        int line;
        return Parse(text,out line);
    }
    public static List<RouteRule> Parse(string text,out int line)
    {
        line=0;
        var list=new List<RouteRule>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(text==null||text.Length>160000)throw new FormatException();
        using(var reader=new StringReader(text))
        {
            string raw;
            while((raw=reader.ReadLine())!=null){
                line++;
                var item=raw.Trim();
                if(item==""||item.StartsWith("#",StringComparison.Ordinal))continue;
                if(item.Length>1024||item.Any(char.IsControl))throw new FormatException();
                var rule=One(item);
                if(seen.Add(rule.Value))list.Add(rule);
                if(list.Count>2048)throw new FormatException();
            }
        }
        line=0;
        return list;
    }
    static RouteRule One(string input)
    {
        if(input.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
        {
            if(input.IndexOfAny(Path.GetInvalidPathChars())>=0||input.IndexOfAny(new[]{'?','*'})>=0)throw new FormatException();
            if(input.IndexOfAny(new[]{'/','\\',':'})<0){
                if(input.Length==4)throw new FormatException();
                return new RouteRule{Field="process_name",Value=input};
            }
            if(!Regex.IsMatch(input,@"^[a-zA-Z]:[\\/]")||input.Substring(2).Contains(":")||input.Contains(".."))throw new FormatException();
            return new RouteRule{Field="process_path",Value=input.Replace('/','\\')};
        }
        var pieces=input.Split('/');
        IPAddress ip;
        bool literal=IPAddress.TryParse(pieces[0],out ip);
        if(literal||pieces.Length>1)
        {
            if(!literal||pieces.Length>2||pieces[0].Contains("%"))throw new FormatException();
            int max=ip.AddressFamily==AddressFamily.InterNetwork?32:128;
            if(max==32&&!string.Equals(ip.ToString(),pieces[0],StringComparison.Ordinal))throw new FormatException();
            int prefix=max;
            if(pieces.Length==2&&(!int.TryParse(pieces[1],NumberStyles.None,CultureInfo.InvariantCulture,out prefix)||prefix>max))
                throw new FormatException();
            return new RouteRule{Field="ip_cidr",Value=ip+"/"+prefix};
        }
        string host=input.StartsWith("*.",StringComparison.Ordinal)?input.Substring(2):input;
        host=host.TrimEnd('.');
        if(host.Length==0||host.Any(char.IsWhiteSpace)||host.Contains("..")||host.Contains("*"))throw new FormatException();
        try{host=new IdnMapping{UseStd3AsciiRules=true}.GetAscii(host).ToLowerInvariant();}
        catch(ArgumentException){throw new FormatException();}
        if(Uri.CheckHostName(host)!=UriHostNameType.Dns||host.All(c=>char.IsDigit(c)||c=='.'))throw new FormatException();
        return new RouteRule{Field="domain_suffix",Value=host};
    }
}
