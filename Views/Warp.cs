using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Shell
{
    bool registering;
    PageView WarpPage()
    {
        var grid=Cols(-1.5,20,-1);
        grid.ColumnDefinitions[2].MinWidth=275;
        var entries=V();entries.VerticalAlignment=VerticalAlignment.Top;
        var left=Rows(0,-1);
        At(left,After(Icons.Make("warp",30,"Muted"),Heading(T("warpProfiles"))));
        At(left,Gap(Scroll(entries),0,16),0,1);
        At(grid,Card(left));
        var paste=Btn(Words.Russian?"Вставить ключ vpn://":"Paste vpn:// key",()=>{
            try{
                var raw=Clipboard.GetText().Trim();
                if(!IsAmneziaInput(raw))throw new FormatException();
                AddWarp(raw,"",false);
            }catch{Notify(T("warpInvalid"),true);}
        },"clip","Primary");
        var import=Btn(T("warpImport"),()=>{
            var open=new OpenFileDialog{Filter="Amnezia VPN (*.vpn, *.json, *.conf)|*.vpn;*.json;*.conf",CheckFileExists=true};
            if(open.ShowDialog(this)!=true)return;
            try{
                using(var f=new FileStream(open.FileName,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(f.Length<1||f.Length>262144)throw new FormatException();
                    using(var r=new StreamReader(f))AddWarp(r.ReadToEnd(),"",false);
                }
            }catch{Notify(T("warpInvalid"),true);}
        });
        var modeButton=Small(T("mode")+" · "+T("mode"+s.Mode),ModeDialog);
        var panel=V(Heading(T("warpNew")),Gap(Txt("WireGuard / AmneziaWG",13,"Muted"),0,17,0,8),
            paste,Gap(import,0,9),Gap(modeButton,0,9),Gap(Detail(T("warpHint")),0,14),
            Gap(Detail(Words.Russian?"После добавления выберите сервер на главной или в трее. Режим и маршрутизация общие для всех подключений.":"Select the server on Home or in the tray. Connection mode and routing apply to all servers."),0,12));
        panel.VerticalAlignment=VerticalAlignment.Top;
        At(grid,Card(Scroll(panel),18,18),2);
        return new PageView(grid,null,()=>{
            modeButton.Content=T("mode")+" · "+T("mode"+s.Mode);
            modeButton.IsEnabled=paste.IsEnabled=import.IsEnabled=!registering&&!Busy;

            entries.Children.Clear();
            var nodes=s.Nodes.Where(x=>x.IsWarp).Reverse().ToArray();
            if(nodes.Length==0){
                entries.Children.Add(Gap(V(Icons.Make("warp",50,"Muted"),Gap(Heading(T("warpEmpty")),0,14),
                    Gap(Detail(T("warpStart")),0,8)),5,35,5));
            }
            foreach(var n in nodes){
                bool live=current==n&&Online;
                var connect=Small(T(live?"disconnect":"connect"),async()=>{
                    if(Busy||registering)return;
                    if(current==n&&Online){await Toggle();return;}
                    var desired=Snapshot();desired.Auto=false;
                    if(desired.Mode==3)desired.Mode=s.LastProxyMode;
                    await StartSession(desired,n,false);
                    if(current==n&&Online)Navigate(Home);
                },!live);
                connect.IsEnabled=!Busy&&!registering;
                var edit=IconBtn("settings",T("warpEdit"),()=>WarpEdit(n),32);
                edit.IsEnabled=!Busy&&!live&&!registering;
                var info=V(Txt(n.Name,15,"Text",true),Gap(Detail((n.WarpIPv6?"IPv4 + IPv6":"IPv4")+"  ·  "+(live?Latency(n):T("warpSaved"))),0,3));
                entries.Children.Add(Gap(Between(info,H(connect,edit,Gap(IconBtn("more",T("manageNode"),()=>NodeMenu(n)),5)),6),0,10,0,10));
                entries.Children.Add(Line());
            }
        });
    }
    void WarpEdit(Node n)
    {
        if(Busy||current==n||registering)return;
        var original=n.WarpConfig;
        string version=n.WarpVersion??"";
        var versions=new[]{"2.0","3.0","3.1"};
        var endpoint=Field(WarpOptions.Read(original,"Endpoint",""),T("warpAddress"));
        var dns=Field(WarpOptions.Read(original,"DNS","1.1.1.1, 1.0.0.1"),"DNS");
        var mtu=Field(WarpOptions.Read(original,"MTU","1280"),"MTU");
        var fallback=Switch(n.WarpFallback,T("warpFallback"),v=>{});
        var vbox=version==""?null:Segments(versions,Math.Max(0,Array.IndexOf(versions,version)),i=>version=versions[i],true);
        var body=V(vbox,Gap(Detail(T("warpAddress")),0,10,0,4),endpoint,
            version==""&&!n.WarpFallback?null:V(Gap(Between(Txt(T("warpFallback"),13,"Text",true),fallback),0,8),Detail("UDP · 2408, 4500, 1701, 500")),
            Gap(Detail("DNS"),0,10,0,4),dns,Gap(Detail("MTU · 1280–1500"),0,10,0,4),mtu);
        var save=Btn(T("save"),async()=>{
            if(Busy||registering||current==n)return;
            registering=true;
            try{
                var ep=endpoint.Text.Trim();var servers=dns.Text.Trim();var size=mtu.Text.Trim();
                if(!System.Text.RegularExpressions.Regex.IsMatch(ep,@"^[a-zA-Z0-9.:\[\]-]+$")||
                   !System.Text.RegularExpressions.Regex.IsMatch(servers,@"^[0-9a-fA-F.:, ]+$")||
                   !System.Text.RegularExpressions.Regex.IsMatch(size,@"^\d{4}$"))throw new FormatException();
                string edited=WarpOptions.Change(original,ep,servers,size,version);
                Engine.WarpReply result;
                using(var helper=new Engine.WarpProcess())
                    result=await helper.Run(new{Action="import",Config=edited},lifetime.Token);
                if(!dialogOpen||closing||current==n||Busy||!s.Nodes.Contains(n)||!endpoint.IsLoaded)return;
                if(result.Error!="")throw new FormatException();
                if(version!=n.WarpVersion&&version!="")n.Config["tag"]=n.Config["tag"].ToString().Replace("AWG "+n.WarpVersion,"AWG "+version);
                n.WarpVersion=version;n.WarpConfig=edited;n.WarpFallback=fallback.IsChecked==true;
                n.Config["server"]=result.Host;n.SetTag(n.Group,n.Config["tag"].ToString());
                n.Last=n.Good=n.Bad=0;
                SaveNow();Dismiss();
            }catch{if(!closing)Notify(T("warpInvalid"),true);}
            finally{registering=false;if(!closing)RefreshPage();}
        },null,"Primary");
        OpenDialog(T("warpEdit"),Scroll(body),475,endpoint,Actions(save));
    }
    static bool IsAmneziaInput(string raw){
        return raw.StartsWith("vpn://",StringComparison.Ordinal)||raw.StartsWith("[Interface]",StringComparison.OrdinalIgnoreCase)||
            (raw.StartsWith("{")&&raw.Contains("\"containers\""));
    }
    async void AddWarp(string config,string version,bool ipv6)
    {
        if(registering||Busy||closing||config==null)return;
        if(config.Length>262144||System.Text.Encoding.UTF8.GetByteCount(Store.Json(config))>490000){Notify(T("warpInvalid"),true);return;}
        registering=true;RefreshPage();
        try{
            Engine.WarpReply reply;
            using(var helper=new Engine.WarpProcess())
                reply=await helper.Run(new{Action="import",Config=config},lifetime.Token);
            if(closing)return;
            if(!string.IsNullOrEmpty(reply.Error)){
                if(reply.Error=="unsupportedKey"){Notify(Words.Russian?"Нужен клиентский ключ AmneziaWG или WireGuard. Доступ администратора и ключи сервисов не поддерживаются.":"Use an AmneziaWG or WireGuard client key. Admin and service keys are unsupported.",true);return;}
                Notify(reply.Error=="routes"?(Words.Russian?"В AllowedIPs нужен полный маршрут 0.0.0.0/0.":"AllowedIPs must include the full route 0.0.0.0/0."):T("warpInvalid"),true);return;
            }
            if(string.IsNullOrEmpty(reply.Config))throw new InvalidDataException();
            if(s.Nodes.Any(n=>n.WarpConfig==reply.Config)){Notify(T("warpDuplicate"));return;}
            bool awg=System.Text.RegularExpressions.Regex.IsMatch(reply.Config,@"(?im)^\s*(Jc|H[1-4]|S[1-4]|I[1-5])\s*=");
            var name=(awg?"AmneziaWG":"WireGuard")+" · "+reply.Host;
            var node=new Node{WarpConfig=reply.Config,WarpIPv6=reply.IPv6,WarpVersion=version,WarpFallback=false,Config=new Map{
                {"type",awg?"awg":"wireguard"},{"tag",name},{"server",reply.Host},{"id",Guid.NewGuid().ToString("N")}}};
            s.Nodes.Add(node);
            int previous=s.Selected;bool auto=s.Auto;int mode=s.Mode;
            if(!Online&&!Busy){s.Selected=s.Nodes.IndexOf(node);s.Auto=false;if(s.Mode==3)s.Mode=s.LastProxyMode;}
            try{Store.Save(s);}catch{s.Selected=previous;s.Auto=auto;s.Mode=mode;s.Nodes.Remove(node);Notify(T("saveError"),true);return;}
            if(page==Subscriptions)Navigate(Warp);
            Notify(T("warpReady"));
        }catch(OperationCanceledException){}
        catch{if(!closing)Notify(T("warpFailed"),true);}
        finally{registering=false;if(!closing)RefreshPage();}
    }
}
