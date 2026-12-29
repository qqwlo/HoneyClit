using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

sealed class TorBundle:IDisposable
{
    internal const string Version="16.0.4";
    const string TorHash="67A4E82AF0FF88E04D0CDA06D185CE9F140001F182D485295F6E0442925ABF43";
    const string BirdHash="A4DB7E0D98079297231B804DEE9F530FACE815BC1127B19636A158EEF77A417C";
    const string ConfigHash="3F11D303C30191B3B1D382B9BADD882D87FD87550D061F7D25A1B31226FC9B75";
    internal readonly string Folder;
    internal readonly Dictionary<string,string[]> Defaults;
    readonly List<FileStream> locks=new List<FileStream>();
    sealed class Transports {public Dictionary<string,string[]> bridges{get;set;}}

    static string Hash(Stream stream){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    internal static void PrivateDirectory(string path){
        if(!Directory.Exists(path)){
            var security=new DirectorySecurity();
            security.SetAccessRuleProtection(true,false);
            using(var owner=WindowsIdentity.GetCurrent())
                security.AddAccessRule(new FileSystemAccessRule(owner.User,FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
            Directory.CreateDirectory(path,security);
        }
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
    }
    internal TorBundle(CancellationToken token){
        token.ThrowIfCancellationRequested();
        string root=Path.Combine(Store.Dir,"Tor");
        PrivateDirectory(root);
        Folder=Path.Combine(root,Version);
        PrivateDirectory(Folder);
        PrivateDirectory(Path.Combine(root,"state"));
        try{
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("TorExpert.zip"))
            using(var zip=new ZipArchive(source,ZipArchiveMode.Read)){
                using(var stream=zip.GetEntry("pt_config.json").Open())
                using(var memory=new MemoryStream()){
                    stream.CopyTo(memory);memory.Position=0;
                    if(memory.Length>65536||Hash(memory)!=ConfigHash)throw new InvalidDataException();
                    Defaults=Store.Parse<Transports>(Encoding.UTF8.GetString(memory.ToArray())).bridges;
                }
                Prepare(zip,"tor.exe",TorHash,token);
                Prepare(zip,"lyrebird.exe",BirdHash,token);
                var docs=Path.Combine(Folder,"licenses");
                PrivateDirectory(docs);
                foreach(var type in new[]{"tor","lyrebird","libevent","openssl","zlib"}){
                    var name=type+".txt";
                    string path=Path.Combine(docs,name);
                    if(!File.Exists(path))Write(zip.GetEntry("licenses/"+name),path,null);
                }
            }
        }catch{Dispose();throw;}
    }
    static void Write(ZipArchiveEntry entry,string path,string hash){
        if(entry==null||entry.Length<=0||entry.Length>32*1024*1024)throw new InvalidDataException();
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".new";
        try{
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            using(var input=entry.Open()){
                input.CopyTo(output);
                output.Position=0;
                if(hash!=null&&Hash(output)!=hash)throw new InvalidDataException();
            }
            if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    void Prepare(ZipArchive zip,string name,string expected,CancellationToken cancel){
        string path=Path.Combine(Folder,name);
        for(int i=0;i<2;i++){
            cancel.ThrowIfCancellationRequested();
            if(File.Exists(path)){
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                var input=File.OpenRead(path);
                try{
                    if(input.Length<32*1024*1024&&Hash(input)==expected){
                        locks.Add(input);input=null;return;
                    }
                }finally{if(input!=null)input.Dispose();}
            }
            if(i==0)Write(zip.GetEntry(name),path,expected);
        }
        throw new InvalidDataException();
    }
    internal ProcessStartInfo StartInfo(bool check=false){
        return new ProcessStartInfo(Path.Combine(Folder,"tor.exe"),check?"--verify-config -f -":"-f -"){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Folder,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
    }
    internal static string Config(TorRoute route,int port,bool numeric=false,System.Net.IWebProxy entry=null){
        if(port<1||port>65535)throw new ArgumentOutOfRangeException();
        var text=new StringBuilder();
        text.AppendLine("ClientOnly 1").AppendLine("DataDirectory ../state").AppendLine("Log notice stdout")
            .AppendLine("SafeLogging 1").AppendLine("AvoidDiskWrites 1").AppendLine(numeric?"SafeSocks 0":"SafeSocks 1")
            .AppendLine("DormantCanceledByStartup 1").AppendLine("SocksPort 127.0.0.1:"+port+" IsolateSOCKSAuth")
            .AppendLine("SocksPolicy accept 127.0.0.1").AppendLine("SocksPolicy reject *");
        if(entry!=null){
            var proxy=entry as System.Net.WebProxy;
            var auth=entry.Credentials as System.Net.NetworkCredential;
            Guid password;
            if(proxy==null||proxy.Address==null||proxy.Address.Host!="127.0.0.1"||
                auth==null||auth.UserName!="refresh"||!Guid.TryParseExact(auth.Password,"N",out password))
                throw new FormatException();
            text.AppendLine("Socks5Proxy 127.0.0.1:"+proxy.Address.Port)
                .AppendLine("Socks5ProxyUsername refresh").AppendLine("Socks5ProxyPassword "+password.ToString("N"));
        }
        if(route.Transport!="direct"){
            if((route.Transport!="obfs4"&&route.Transport!="webtunnel"&&route.Transport!="snowflake")||route.Bridges.Length==0)
                throw new FormatException();
            text.AppendLine("UseBridges 1").AppendLine("ClientTransportPlugin "+route.Transport+" exec ./lyrebird.exe");
            foreach(string raw in route.Bridges){
                string line=TorBridges.ParseLine(raw);
                if(!line.StartsWith(route.Transport+" ",StringComparison.Ordinal))throw new FormatException();
                text.AppendLine("Bridge "+line);
            }
        }
        return text.ToString();
    }
    public void Dispose(){
        foreach(var stream in locks)stream.Dispose();
        locks.Clear();
    }
}
