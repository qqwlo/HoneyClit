using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

partial class Shell
{
    // Read local status only. Do not copy addresses, adapter names or proxy
    // credentials to the UI, and never change other services or global settings.
    static bool? TcpTimestamps()
    {
        try{
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"),"interface tcp show global"){
                WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var child=Process.Start(info)){
                var output=child.StandardOutput.ReadToEndAsync();
                child.BeginErrorReadLine();
                if(!child.WaitForExit(4000)){child.Kill();return null;}
                if(child.ExitCode!=0||!output.Wait(500))return null;
                var m=Regex.Match(output.Result,@"(?im)^[^\r\n:]*(?:timestamps|1323)[^\r\n:]*:\s*([^\r\n]+)");
                if(!m.Success)return null;
                var value=m.Groups[1].Value.Trim().ToLowerInvariant();
                if(value=="enabled"||value.StartsWith("вкл"))return true;
                if(value=="disabled"||value.StartsWith("откл"))return false;
            }
        }catch{}
        return null;
    }
    static bool? ProxyConfigured()
    {
        try{
            const string key=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            return Convert.ToInt32(Registry.GetValue(key,"ProxyEnable",0))!=0||
                !string.IsNullOrEmpty(Registry.GetValue(key,"AutoConfigURL",null) as string);
        }catch{return null;}
    }
    static bool? DnsConfigured()
    {
        try{return NetworkInterface.GetAllNetworkInterfaces().Any(a=>a.OperationalStatus==OperationalStatus.Up&&
            a.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&a.GetIPProperties().DnsAddresses.Count>0);}
        catch{return null;}
    }
    async void Compatibility()
    {
        var list=V(Detail(T("wait")));list.VerticalAlignment=VerticalAlignment.Top;
        OpenDialog(T("flowCompatibility"),Scroll(list),510);
        try{
            var result=await Task.Run(()=>new{
                dns=DnsConfigured(),proxy=ProxyConfigured(),timestamps=TcpTimestamps(),
                bfe=FlowService.Status("BFE")==ServiceControllerStatus.Running,
                engineOn=FlowService.AnotherEngine(),owned=FlowService.InstalledName()!=null,
                driver=FlowService.Status("WinDivert")==ServiceControllerStatus.Running
            });
            if(!list.IsLoaded||closing)return;
            list.Children.Clear();
            Action<string,bool?,string> row=(label,value,warning)=>{
                string status=!value.HasValue?T("unknown"):value.Value?T("on"):T("off");
                bool warn=value.HasValue&&warning!=null;
                list.Children.Add(Between(Txt(label,14,"Text",true),Chip(status,warn?"Warning":value==true?"Good":"Muted")));
                if(warn)list.Children.Add(Gap(Detail(T(warning)),0,5,4));
                list.Children.Add(Line(10));
            };
            row(T("flowSystem"),result.bfe,!result.bfe?"flowBFE":null);
            row("TCP Timestamps",result.timestamps,result.timestamps==false?"flowTimestampHint":null);
            row(T("flowDNS"),result.dns,result.dns==false?"flowDNSHint":null);
            row(T("flowProxy"),result.proxy,result.proxy==true?"flowProxyHint":null);
            bool tun=Online&&running.Mode==2;
            row("TUN · Honey Clit",tun,tun?"conflict":null);
            row("WinDivert",result.driver,null);
            row("winws / winws2",result.engineOn,result.engineOn&&!result.owned?"flowActive":null);
            list.Children.Add(Detail(T("flowNoChange")));
        }catch{if(list.IsLoaded){list.Children.Clear();list.Children.Add(Detail(T("readError")));}}
    }
}
