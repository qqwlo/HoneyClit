using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Updates are data only. The elevated worker accepts only a previously reviewed
// canonical list of IP prefixes, never a command, URL, script or file name.
static class FlowNetwork
{
    const string Service="https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/";
    const string VersionFile="https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/main/.service/version.txt";
    const int MaxBytes=3500000;
    internal static async Task<string> Read(string kind,CancellationToken cancel)
    {
        for(int attempt=0;;attempt++){
            cancel.ThrowIfCancellationRequested();
            try{return await Request(kind,cancel).ConfigureAwait(false);}
            catch(OperationCanceledException){
                cancel.ThrowIfCancellationRequested();
                if(attempt>0)throw new TimeoutException();
            }
            catch(HttpRequestException){if(attempt>0)throw;}
            await Task.Delay(750,cancel).ConfigureAwait(false);
        }
    }
    static async Task<string> Request(string kind,CancellationToken cancel)
    {
        if(kind!="hosts"&&kind!="ipset"&&kind!="version")throw new FormatException();
        string url=kind=="version"?VersionFile:Service+(kind=="hosts"?"hosts":"ipset-service.txt");
        using(var handler=new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate})
        using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(18),MaxResponseContentBufferSize=kind=="ipset"?MaxBytes:256000})
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("HoneyClit/0.3");
            using(var response=await client.GetAsync(url,cancel).ConfigureAwait(false))
            {
                if((int)response.StatusCode>=500)throw new HttpRequestException();
                if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("HTTP "+(int)response.StatusCode);
                var text=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if(kind=="version"){
                    var version=text.Trim();
                    if(version==null||!Regex.IsMatch(version,@"\A[vV]?\d{1,5}\.\d{1,5}\.\d{1,5}\z"))throw new FormatException();
                    return version.TrimStart('v','V');
                }
                if(kind=="ipset")return Canonical(text);
                if(string.IsNullOrWhiteSpace(text)||text.Any(c=>c>126||c<32&&c!='\n'&&c!='\r'&&c!='\t'))throw new FormatException();
                return text;
            }
        }
    }
    internal static string Canonical(string source)
    {
        if(string.IsNullOrWhiteSpace(source)||source.Length>MaxBytes)throw new FormatException();
        var output=new StringBuilder();
        var seen=new HashSet<string>();
        using(var reader=new StringReader(source))
        {
            string line;
            while((line=reader.ReadLine())!=null)
            {
                if(line==""||line.StartsWith("#",StringComparison.Ordinal))continue;
                if(line.Length>58||!Regex.IsMatch(line,@"\A[0-9a-fA-F.:]+(?:/[0-9]{1,3})?\z"))throw new FormatException();
                string[] parts=line.Split('/');
                IPAddress address;
                if(!IPAddress.TryParse(parts[0],out address))throw new FormatException();
                int max=address.AddressFamily==AddressFamily.InterNetwork?32:128;
                if(max==32&&address.ToString()!=parts[0])throw new FormatException();
                int prefix=parts.Length==2?int.Parse(parts[1]):max;
                if(prefix<1||prefix>max)throw new FormatException();
                var value=address.ToString()+"/"+prefix;
                if(seen.Add(value))output.Append(value).Append('\n');
                if(seen.Count>150000||output.Length>MaxBytes)throw new FormatException();
            }
        }
        if(seen.Count==0)throw new FormatException();
        return output.ToString();
    }
    internal static string Hash(string text)
    {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(text))).Replace("-","");
    }
    internal static string ReadCached(string hash)
    {
        if(!Regex.IsMatch(hash??"",@"\A[A-F0-9]{64}\z"))throw new InvalidDataException();
        var file=Path.Combine(Store.Dir,"flow-ipset-"+hash+".txt");
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(stream.Length>MaxBytes)throw new InvalidDataException();
            string value;
            using(var reader=new StreamReader(stream,Encoding.ASCII,false))value=Canonical(reader.ReadToEnd());
            if(Hash(value)!=hash)throw new InvalidDataException();
            return value;
        }
    }
    internal static string Cache(string text)
    {
        var hash=Hash(text);
        Directory.CreateDirectory(Store.Dir);
        var file=Path.Combine(Store.Dir,"flow-ipset-"+hash+".txt");
        if(File.Exists(file)){
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            try{if(ReadCached(hash)==text)return hash;}
            catch(FormatException){}catch(InvalidDataException){}
        }
        var tmp=Path.Combine(Store.Dir,Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
            using(var writer=new StreamWriter(stream,Encoding.ASCII))writer.Write(text);
            if(File.Exists(file))File.Replace(tmp,file,null);
            else File.Move(tmp,file);
            return hash;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
