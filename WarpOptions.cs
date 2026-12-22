using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static class WarpOptions
{
    static string Pattern(string key){return @"(?im)^[ \t]*"+key+@"[ \t]*=[ \t]*([^\r\n#]*)";}
    public static string Read(string config,string key,string fallback){
        var m=Regex.Match(config,Pattern(key));
        return m.Success?m.Groups[1].Value.Trim():fallback;
    }
    static string Put(string config,string key,string value){
        string line=key+" = "+value;
        if(Regex.IsMatch(config,Pattern(key)))return Regex.Replace(config,Pattern(key),m=>line);
        return Regex.Replace(config,@"(?im)^[ \t]*\[Interface\]",m=>m.Value+"\n"+line);
    }
    public static string Change(string config,string endpoint,string dns,string mtu,string version){
        config=Put(config,"Endpoint",endpoint);
        config=Put(config,"DNS",dns);
        config=Put(config,"MTU",mtu);
        if(string.IsNullOrEmpty(version))return config;
        foreach(var k in new[]{"ContentPaddingAddition","RekeyAfterTime","RekeyTimeout","RejectAfterTime","KeepaliveTimeout","MaxHandshakeAttempts"})
            config=Regex.Replace(config,Pattern(k)+@"\r?\n?","");
        config=Put(config,"PersistentKeepalive",version=="2.0"?"25":"25-35");
        if(version!="2.0"){
            config=Put(config,"RekeyAfterTime","100-120");
            config=Put(config,"RekeyTimeout","3-7");
            config=Put(config,"RejectAfterTime","150-180");
            config=Put(config,"KeepaliveTimeout","5-15");
            config=Put(config,"MaxHandshakeAttempts","15-20");
        }
        if(version!="2.0")config=Put(config,"ContentPaddingAddition","10-100");
        return config;
    }
    public static string Upgrade(string config,string version){
        if(string.IsNullOrEmpty(version))return config;
        if(Read(config,"Jc","")=="3"&&Read(config,"Jmin","")=="48"&&Read(config,"Jmax","")=="128"){
            config=Put(config,"Jc","19");config=Put(config,"Jmin","584");config=Put(config,"Jmax","983");
        }
        if(version=="3.0"&&Read(config,"ContentPaddingAddition","")=="")config=Put(config,"ContentPaddingAddition","10-100");
        return config;
    }
    public static IEnumerable<string> Candidates(Node n){
        string config=Upgrade(n.WarpConfig,n.WarpVersion);
        yield return config;
        if(!n.WarpFallback)yield break;
        var ep=Read(n.WarpConfig,"Endpoint","");
        int i=ep.LastIndexOf(':');if(i<1)yield break;
        foreach(string port in new[]{"2408","4500","1701","500"})
            if(ep.Substring(i+1)!=port)yield return Put(config,"Endpoint",ep.Substring(0,i+1)+port);
    }
}
