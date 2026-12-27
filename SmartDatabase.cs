using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class SmartRecord
{
    public int Version,Domains,Addresses,Networks;
    public long Checked,Changed;
    public string Hash,SourceHash;
    public bool Dated(DateTime now){
        return Checked>0&&Checked<=now.AddMinutes(5).Ticks&&Changed>0&&Changed<=Checked;
    }
    public bool Due(DateTime now){return !Dated(now)||now.Ticks-Checked>=SmartDatabase.Interval.Ticks;}
}

static class SmartDatabase
{
    internal static readonly TimeSpan Interval=TimeSpan.FromHours(5);
    const int Format=1;
    static readonly object CacheLock=new object();
    const string Marker="smart-record";
    static readonly UTF8Encoding Strict=new UTF8Encoding(false,true);
    static string Backup{get{return SmartRules.Targets+".old";}}
    static readonly string[][] Feeds={
        new[]{"https://raw.githubusercontent.com/1andrevich/Re-filter-lists/main/domains_all.lst",
              "https://api.github.com/repos/1andrevich/Re-filter-lists/contents/domains_all.lst"},
        new[]{"https://raw.githubusercontent.com/itdoginfo/allow-domains/main/Russia/inside-raw.lst",
              "https://api.github.com/repos/itdoginfo/allow-domains/contents/Russia/inside-raw.lst"},
        new[]{"https://antifilter.download/list/ip.lst"},
        new[]{"https://antifilter.download/list/subnet.lst"}
    };
    static readonly int[] Limits={8*1024*1024,1024*1024,4*1024*1024,256*1024};
    static readonly int[] Minimum={5000,150,1000,10};
    static readonly int[] Maximum={240000,24000,160000,4096};
    static readonly string[] Invalid={"smartDomainsError","smartSitesError","smartAddressError","smartNetworkError"};

    static string Digest(string path){
        using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))return Convert.ToBase64String(sha.ComputeHash(stream));
    }
    static bool ValidFile(string path,string hash){
        return File.Exists(path)&&new FileInfo(path).Length<=12*1024*1024&&Digest(path)==hash;
    }
    public static SmartRecord Read(){
        lock(CacheLock)return ReadLocked();
    }
    static SmartRecord ReadLocked(){
        try{
            var entry=Store.Read<SmartRecord>(Marker);
            if(entry.Version!=Format||String.IsNullOrEmpty(entry.Hash))return null;
            if(!ValidFile(SmartRules.Targets,entry.Hash)){
                // An interrupted replacement may have left the old metadata in place.
                if(!ValidFile(Backup,entry.Hash))return null;
                SmartRules.Replace(Backup,SmartRules.Targets,null);
            }
            return entry;
        }catch{return null;}
    }
    static async Task<byte[]> Fetch(int index,CancellationToken cancel,IWebProxy proxy){
        foreach(var url in Feeds[index]){
            cancel.ThrowIfCancellationRequested();
            bool api=url.StartsWith("https://api.github.com/",StringComparison.Ordinal);
            int seconds=Feeds[index].Length==1?18:api?19:9;
            using(var handler=new HttpClientHandler{
                UseProxy=proxy!=null,Proxy=proxy,UseCookies=false,AllowAutoRedirect=false,
                AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate
            })
            using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(seconds),MaxResponseContentBufferSize=Limits[index]}){
                client.DefaultRequestHeaders.UserAgent.ParseAdd("HoneyClit/"+App.Version);
                if(api)
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github.raw+json");
                try{
                    using(var response=await client.GetAsync(url,cancel).ConfigureAwait(false)){
                        if(response.StatusCode!=HttpStatusCode.OK)continue;
                        var data=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        if(data.Length>0&&data.Length<=Limits[index]&&data[0]!='<'&&data[0]!='{')return data;
                    }
                }catch(HttpRequestException){}
                catch(OperationCanceledException){cancel.ThrowIfCancellationRequested();}
                catch(IOException){}
            }
        }
        throw new IOException(Invalid[index]);
    }
    internal static async Task<SmartRecord> Download(SmartRecord old,CancellationToken cancel,IWebProxy proxy=null){
        var tasks=Enumerable.Range(0,Feeds.Length).Select(i=>Fetch(i,cancel,proxy)).ToArray();
        byte[][] data=await Task.WhenAll(tasks).ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        return Install(data,old,cancel);
    }
    static HashSet<string> Parse(int index,byte[] data,CancellationToken cancel){
        if(data==null||data.Length>Limits[index])throw new IOException(Invalid[index]);
        var result=new HashSet<string>(StringComparer.Ordinal);
        int bad=0,total=0;
        try{
            using(var stream=new StreamReader(new MemoryStream(data,false),Strict,false)){
                string line;
                while((line=stream.ReadLine())!=null){
                    if((total&1023)==0)cancel.ThrowIfCancellationRequested();
                    if(line.Length>512||++total>Maximum[index])throw new IOException(Invalid[index]);
                    line=line.Trim().TrimStart('\ufeff');
                    if(line.Length==0||line[0]=='#')continue;
                    string item=index<2?SmartRules.Domain(line):SmartRules.Address(line,index==3);
                    if(item!=null)result.Add(item);else bad++;
                }
            }
        }catch(DecoderFallbackException){throw new IOException(Invalid[index]);}
        if(result.Count<Minimum[index]||bad>Math.Max(2,total/50))throw new IOException(Invalid[index]);
        return result;
    }
    internal static SmartRecord Install(byte[][] data,SmartRecord old,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        string sourceHash;
        using(var sha=SHA256.Create())sourceHash=String.Join(".",data.Select(x=>Convert.ToBase64String(sha.ComputeHash(x))));
        var now=DateTime.UtcNow.Ticks;
        if(old!=null&&old.SourceHash==sourceHash&&ValidFile(SmartRules.Targets,old.Hash)){
            var same=new SmartRecord{Version=Format,Domains=old.Domains,Addresses=old.Addresses,Networks=old.Networks,
                SourceHash=sourceHash,Hash=old.Hash,Checked=now,Changed=Math.Min(old.Changed,now)};
            Store.Save(same,Marker);
            return same;
        }
        var domains=Parse(0,data[0],cancel);
        domains.UnionWith(Parse(1,data[1],cancel));
        var ips=Parse(2,data[2],cancel);
        var subnets=Parse(3,data[3],cancel);
        if(old!=null&&(domains.Count<old.Domains/2||ips.Count<old.Addresses/2||subnets.Count<old.Networks/2))
            throw new IOException("smartTruncated");
        string folder=SmartRules.DirectoryPath;
        Directory.CreateDirectory(folder);
        var next=Path.Combine(folder,"next.srs");
        var json=Path.Combine(folder,"targets.json");
        try{
            cancel.ThrowIfCancellationRequested();
            SmartRules.WriteSource(json,domains,ips,subnets);
            Engine.CompileSmart(folder,cancel);
            cancel.ThrowIfCancellationRequested();
            var fresh=new SmartRecord{Version=Format,Domains=domains.Count,Addresses=ips.Count,Networks=subnets.Count,
                Checked=now,Changed=now,Hash=Digest(next),SourceHash=sourceHash};
            bool previous=File.Exists(SmartRules.Targets);
            lock(CacheLock){
                SmartRules.Replace(next,SmartRules.Targets,Backup);
                try{Store.Save(fresh,Marker);}
                catch{
                    if(previous)SmartRules.Replace(Backup,SmartRules.Targets,null);
                    else File.Delete(SmartRules.Targets);
                    throw;
                }
                Cleanup(Backup);
            }
            return fresh;
        }finally{Cleanup(json);Cleanup(next);}
    }
    static void Cleanup(string path){
        try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
