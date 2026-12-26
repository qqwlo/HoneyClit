using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.ComponentModel;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Shell
{
    bool serviceBusy,flowTesting,flowDownloading;
    FlowPackage flow;
    FlowOptions options;
    bool LoadFlow()
    {
        if(flow!=null&&options!=null)return true;
        try{
            flow=new FlowPackage();
            options=string.IsNullOrEmpty(s.FlowSettings)?new FlowOptions():Store.Parse<FlowOptions>(s.FlowSettings);
            options.Validate(flow);return true;
        }catch{options=null;return false;}
    }
    void SaveFlow(bool refresh=true)
    {
        options.Validate(flow);
        s.FlowSettings=Store.Json(options);
        Save();if(refresh)RefreshPage();
    }
    string ServiceState()
    {
        if(engine.FlowPaused)return T("tunPaused");
        var status=FlowService.Status();
        if(status==null)return T("flowReady");
        if(status==ServiceControllerStatus.Running)return T("serviceOn");
        if(status==ServiceControllerStatus.Stopped)return T("serviceOff");
        return T("wait");
    }
    void FlowConfirm(string action,string button)
    {
        if(serviceBusy||flowDownloading||closing||isolated||Busy||(engine.FlowPaused&&action!="apply"))return;
        if(action=="test"&&(Online||Busy||FlowService.Status()==ServiceControllerStatus.Running)){
            Notify(T("flowNeedStop"),true);return;
        }
        var detail=action=="test"?T("flowAskTest",flow.Strategies.Length):
            action=="apply"?T("flowAskStart",flow.Strategies[options.Strategy]):
            action=="remove"?T("flowAskDelete"):T("flowAskStop");
        Confirm("Zapret · "+button,detail,button,()=>RunFlow(action),action=="remove");
    }
    async void RunFlow(string action)
    {
        if(isolated||closing||serviceBusy||flowDownloading||Busy||(engine.FlowPaused&&action!="apply"))return;
        if(action=="test"&&(Online||Busy)){Notify(T("flowNeedStop"),true);return;}
        serviceBusy=true;flowTesting=action=="test";RefreshPage();
        try{
            var input=action=="apply"||action=="test"?options.Clone():new FlowOptions();
            input.Validate(flow);
            string arguments="--flow "+action+" "+FlowService.Encode(input)+" "+s.Lang+" "+s.Theme;
            var info=new ProcessStartInfo(App.Executable,arguments){UseShellExecute=true,Verb="runas",
                WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
            int result;
            using(var p=Process.Start(info)){
                await Task.Run((Action)p.WaitForExit);result=p.ExitCode;
            }
            if(action=="apply"&&result==0)engine.FlowApplied();
            if(closing)return;
            if(action=="test"&&result>=FlowService.BestBase&&result-FlowService.BestBase<flow.Strategies.Length){
                options.Strategy=result-FlowService.BestBase;SaveFlow(false);
                Notify(T("flowChosen",flow.Strategies[options.Strategy]));return;
            }
            string message;
            switch(result){
                case 0:message=action=="remove"?"ok":action=="apply"?"serviceOn":"serviceOff";break;
                case FlowService.Conflict:message="flowLocked";break;
                case FlowService.Invalid:message="flowInvalid";break;
                case FlowService.Restored:message="flowRestored";break;
                case FlowService.NeedAdmin:message="flowNeedAdmin";break;
                case FlowService.Canceled:message="flowCanceled";break;
                case FlowService.NoMatch:message="flowNoMatch";break;
                case FlowService.Active:message="flowActive";break;
                case FlowService.ProviderMissing:message="flowBFE";break;
                case FlowService.Timeout:message="flowTimeout";break;
                case FlowService.FilesInUse:message="flowInUse";break;
                case FlowService.Incomplete:message="flowIncomplete";break;
                case FlowService.Missing:message="flowMissing";break;
                case FlowService.Blocked:message="flowBlocked";break;
                case FlowService.Disabled:message="flowDisabled";break;
                case FlowService.PendingDelete:message="flowPendingDelete";break;
                default:message="flowFailed";break;
            }
            Notify(T(message),result!=0&&result!=FlowService.Canceled);
        }catch(Win32Exception ex){Notify(T(ex.NativeErrorCode==1223?"flowCanceled":"flowNeedAdmin"),ex.NativeErrorCode!=1223);}
        catch(FormatException){Notify(T("flowSize"),true);}
        catch{Notify(T("serviceFail"),true);}
        finally{serviceBusy=flowTesting=false;if(!closing)RefreshPage();}
    }

    void EditGamePorts()
    {
        var tcp=Field(options.Tcp,"TCP");var udp=Field(options.Udp,"UDP");
        tcp.MaxLength=udp.MaxLength=180;
        var panel=V(Detail(T("flowPortsHelp")),Gap(Txt("TCP"),0,15,0,6),tcp,Gap(Txt("UDP"),0,15,0,6),udp);
        var apply=Btn(T("save"),()=>{
            try{
                var a=FlowOptions.Ports(tcp.Text.Trim());var b=FlowOptions.Ports(udp.Text.Trim());
                options.Tcp=a;options.Udp=b;Dismiss();SaveFlow();
            }catch(FormatException){Notify(T("flowPortError"),true);}
        },null,"Primary");
        OpenDialog(T("flowPorts"),panel,450,tcp,Actions(apply));
    }
    void FlowRules()
    {
        var panel=V(Detail(T("flowRulesHelp")));
        Func<string,string,TextBox> add=(key,value)=>{
            var box=Field(value,T(key));
            box.MaxLength=3500;box.AcceptsReturn=true;box.Height=86;
            box.TextWrapping=TextWrapping.Wrap;box.VerticalContentAlignment=VerticalAlignment.Top;
            box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            panel.Children.Add(Gap(Txt(T(key),14,"Text",true),0,13,0,7));panel.Children.Add(box);
            return box;
        };
        var first=add("flowInclude",options.Include);
        var second=add("flowExclude",options.Exclude);
        var ips=add("flowExcludeIP",options.ExcludeIP);
        var save=Btn(T("save"),()=>{
            try{
                var copy=options.Clone();
                copy.Include=first.Text;copy.Exclude=second.Text;copy.ExcludeIP=ips.Text;
                copy.Validate(flow);FlowService.Encode(copy);
                options=copy;Dismiss();SaveFlow();
            }catch(FormatException){Notify(T("ruleError"),true);}
        },null,"Primary");
        OpenDialog(T("flowCustom"),Scroll(panel),540,first,Actions(save));
    }
    void FlowText(string key,string text,bool hosts=false)
    {
        var box=Field(text,T(key));
        box.IsReadOnly=true;box.AcceptsReturn=true;box.Height=268;box.MaxLength=0;
        box.TextWrapping=TextWrapping.Wrap;box.VerticalContentAlignment=VerticalAlignment.Top;
        box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        OpenDialog(T(key),Scroll(V(hosts?Gap(Detail(T("flowHostsHelp")),0,0,0,12):null,box)),578,box,
            hosts?Actions(Btn(T("exportFile"),()=>WriteFile("Flowseal-hosts",text))):null);
    }
    void ExportFlow(bool load)
    {
        try{
            if(load){
                var open=new OpenFileDialog{Filter="JSON|*.json"};
                if(open.ShowDialog(this)!=true)return;
                if(new FileInfo(open.FileName).Length>65000)throw new FormatException();
                var imported=Store.Parse<FlowOptions>(File.ReadAllText(open.FileName));
                imported.Validate(flow);FlowService.Encode(imported);
                if(imported.ListHash.Length>0)FlowNetwork.ReadCached(imported.ListHash);
                options=imported;SaveFlow();Notify(T("flowSaved"));
            }else{
                var file=new SaveFileDialog{Filter="JSON|*.json",FileName="Honey-Clit-Zapret.json"};
                if(file.ShowDialog(this)==true){
                    var copy=options.Clone();copy.ListHash="";
                    File.WriteAllText(file.FileName,Store.Json(copy));Notify(T("ok"));
                }
            }
        }catch{Notify(T(load?"flowInvalid":"writeError"),true);}
    }
    async void FlowDownload(string kind,bool silent=false)
    {
        if(flowDownloading||serviceBusy||isolated||closing)return;
        flowDownloading=true;if(page==Zapret)RefreshPage();
        try{
            var value=await FlowNetwork.Read(kind,lifetime.Token);
            if(closing)return;
            if(kind=="version"){
                bool newer=new Version(value)>new Version(FlowPackage.Version);
                if(newer||!silent)Notify(newer?T("flowNew",value,FlowPackage.Version):T("flowUpToDate",FlowPackage.Version));
            }else if(page==Zapret&&!dialogOpen&&kind=="hosts")FlowText("flowHosts",value,true);
            else if(page==Zapret&&!dialogOpen&&kind=="ipset"){
                Confirm(T("flowUpdateIp"),T("flowUseIp",value.Count(c=>c=='\n')),T("apply"),()=>{
                    try{
                        options.ListHash=FlowNetwork.Cache(value);options.Ips=1;SaveFlow();Notify(T("flowPending"));
                    }catch{Notify(T("flowListError"),true);}
                });
            }
        }catch(System.TimeoutException){if(!closing&&!silent)Notify(T("flowNetworkTimeout"),true);}
        catch{if(!closing&&!silent)Notify(T("flowListError"),true);}
        finally{flowDownloading=false;if(!closing&&page==Zapret)RefreshPage();}
    }
    Button FlowChoice(string key,string[] labels,int current,Action<int> change,double width=double.NaN)
    {
        return Choice(labels[current],T(key),()=>SelectDialog(T(key),labels,current,i=>{change(i);SaveFlow();}),width);
    }
    void ResetFlow()
    {
        Confirm(T("flowDefaults"),T("flowReset"),T("reset"),()=>{
            options=new FlowOptions();s.FlowUpdates=false;
            SaveFlow();BuildShell(Zapret);
        });
    }
    PageView ZapretPage()
    {
        if(!LoadFlow())return new PageView(Card(EmptyBox("warning",T("absent"),T("flowInvalid"),
            flow!=null?Btn(T("reset"),ResetFlow):null)));
        var layout=Cols(-1.85,20,-1);layout.ColumnDefinitions[2].MinWidth=236;
        var left=V();var right=V();left.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Top;
        var scroll=Scroll(left);var tools=Scroll(right);
        At(layout,Card(scroll,19,17));At(layout,Card(tools,17,17),2);
        var start=MainButton("",null);
        string label="";
        start.Click+=(o,e)=>FlowConfirm("apply",label);
        var refresh=IconBtn("refresh",T("refresh"),RefreshPage,37);
        return new PageView(layout,H(Gap(refresh,0,0,9),start),()=>{
            left.Children.Clear();right.Children.Clear();
            var state=FlowService.Status();
            string registered=null;
            bool foreign=false;
            try{
                registered=FlowService.InstalledName();
                foreign=(state!=null||FlowService.Image!=null)&&registered==null;
            }catch{foreign=true;}
            bool runningNow=state==ServiceControllerStatus.Running;
            bool busy=serviceBusy||flowDownloading;
            bool bfe=FlowService.Status("BFE")==ServiceControllerStatus.Running;
            bool other=!runningNow&&!serviceBusy&&FlowService.AnotherEngine();
            bool canRun=!foreign&&!busy&&!isolated&&bfe&&!other&&!Busy;
            bool changed=registered!=null&&!FlowService.Current(options);
            label=registered==null?T("flowStart"):runningNow?T(changed?"flowApplyNow":"restart"):T(changed?"flowApply":"run");
            Relabel(start,busy?T("wait"):label);start.IsEnabled=canRun;
            left.IsEnabled=right.IsEnabled=!busy;
            left.Children.Add(Between(After(Token("zapret","AccentInk","BlueTint",36),
                Heading(T("flowHeading",FlowPackage.Version)),9),
                Chip(foreign?T("flowExternal"):ServiceState(),foreign?"Warning":runningNow?"Good":"Muted"),6));
            left.Children.Add(Gap(Detail(T("flowInfo")),0,12,4,0));
            string warning=foreign?T("flowLocked"):!bfe?T("flowBFE"):other?T("flowActive"):
                engine.FlowPaused?T("tunPauseError"):registered!=null&&!FlowService.SupportsTun(FlowService.Image)?T("tunResumeInfo"):null;
            if(warning!=null)left.Children.Add(Gap(Txt(warning,13,"Warning",true,true),0,10));
            if(registered!=null){
                var stop=Small(T("stop"),()=>FlowConfirm("stop",T("stop")));stop.IsEnabled=runningNow&&!isolated;
                var remove=Link(T("flowRemove"),()=>FlowConfirm("remove",T("flowRemove")));
                remove.Foreground=Ink("Danger");remove.IsEnabled=!isolated&&!engine.FlowPaused;
                left.Children.Add(Gap(Between(Txt(registered,13,"AccentInk",true),H(stop,Gap(remove,13))),0,10));
            }
            left.Children.Add(Line(14));
            var trial=Link(T("flowAutomatic")+"  ›",()=>FlowConfirm("test",T("flowTrial")));
            trial.IsEnabled=canRun;
            left.Children.Add(Between(Heading(T("flowStrategy")),trial));
            left.Children.Add(Gap(FlowChoice("flowStrategy",flow.Strategies,options.Strategy,i=>options.Strategy=i),0,8,7));
            left.Children.Add(Gap(Detail(changed?T("flowPending"):Online||runningNow?T("flowNeedStop"):T("flowDraft")),0,8));
            left.Children.Add(Gap(Between(Txt(T("flowAutoStart"),14,"Text",true,true),
                Switch(options.AutoStart,T("flowAutoStart"),v=>{options.AutoStart=v;SaveFlow();})),0,15,7));
            left.Children.Add(Line(16));
            left.Children.Add(Heading(T("flowFilters")));
            Action<string,string[],int,Action<int>,string> row=(key,choices,selected,change,note)=>{
                left.Children.Add(Gap(Between(Txt(T(key),14,"Text",true,true),FlowChoice(key,choices,selected,change,187)),0,14,7));
                if(note!=null)left.Children.Add(Gap(Detail(T(note)),0,4,8));
            };
            var youtube=flow.Youtube.ToArray();youtube[0]=T("off");
            row("flowWS",youtube,options.Youtube,i=>options.Youtube=i,"flowWsHelp");
            row("flowGame",new[]{T("off"),"TCP + UDP","TCP","UDP"},options.Game,i=>options.Game=i,"flowGameHelp");
            var ports=Link(T("flowPorts")+"  ›",EditGamePorts);ports.HorizontalAlignment=HorizontalAlignment.Left;
            left.Children.Add(ports);
            row("flowIp",new[]{T("off"),T("flowIpBuilt"),T("flowIpAll")}.Concat(options.ListHash.Length>0?new[]{T("flowIpUser")}:new string[0]).ToArray(),
                options.Ips==1&&options.ListHash.Length>0?3:options.Ips,i=>{options.Ips=i==3?1:i;if(i==1)options.ListHash="";},"flowIpHelp");
            left.Children.Add(Gap(Between(Heading(T("flowData")),Link(T("flowCustom")+"  ›",FlowRules)),0,19));
            var payloads=flow.Payloads.ToArray();payloads[0]=T("flowOriginal");
            row("flowDiscord",payloads,options.Discord,i=>options.Discord=i,null);
            row("flowGameData",payloads,options.GameData,i=>options.GameData=i,null);
            left.Children.Add(Gap(Between(Link(T("flowLicense"),()=>FlowText("flowLicense",FlowPackage.License())),Link(T("reset"),ResetFlow)),0,16,6));

            right.Children.Add(Txt(T("flowPreflight"),16,"Text",true,true));
            Action<bool,string> check=(valid,text)=>right.Children.Add(Gap(After(Icons.Make(valid?"checkCircle":"warning",17,valid?"Muted":"Warning"),Detail(text),8),0,11,4));
            check(true,T("flowPackage",flow.Strategies.Length));check(true,T("flowDriver"));check(bfe,T("flowSystem"));
            var compatibility=Link(T("flowCompatibility")+"  ›",Compatibility);
            compatibility.HorizontalAlignment=HorizontalAlignment.Left;
            right.Children.Add(Gap(compatibility,0,6));
            right.Children.Add(Line(12));
            right.Children.Add(Txt(T("flowTools"),16,"Text",true,true));
            Action<string,Action,bool> tool=(key,click,network)=>{
                var b=Btn(T(key),click);b.FontSize=13;b.Height=35;b.Padding=Pad(6,0);
                b.IsEnabled=!network||!isolated;
                right.Children.Add(Gap(b,1,11,6));
            };
            tool("flowUpdateIp",()=>FlowDownload("ipset"),true);
            tool("flowHosts",()=>FlowDownload("hosts"),true);
            tool("flowLatest",()=>FlowDownload("version"),true);
            right.Children.Add(Gap(Between(Detail(T("flowUpdates")),Switch(s.FlowUpdates,T("flowUpdates"),v=>{s.FlowUpdates=v;Save();})),2,16,5));
            right.Children.Add(Line(13));
            tool("flowBackup",()=>ExportFlow(false),false);
            tool("flowImport",()=>ExportFlow(true),false);
        });
    }
}
