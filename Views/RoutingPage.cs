using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Shell
{
    TextBox rulesEditor;
    State routeDraft,routeBase;
    static bool SameRoute(State a,State b){return a.Mode==b.Mode&&a.Policy==b.Policy&&a.Rules==b.Rules;}
    int routeRevision;
    bool routeSaving,routeFailed;
    Action<int> selectRoute;
    void SelectRoutePolicy(int index){if(selectRoute!=null)selectRoute(index);}

    sealed class RouteSummary
    {
        public int Apps,Domains,Networks,Line;
        public bool Invalid;
        public bool Empty {get{return Apps+Domains+Networks==0;}}
        internal static RouteSummary Read(string text){
            var info=new RouteSummary();
            try{
                foreach(var rule in RouteRule.Parse(text,out info.Line)){
                    if(rule.IsProgram)info.Apps++;
                    else if(rule.Field=="ip_cidr")info.Networks++;
                    else info.Domains++;
                }
            }catch(FormatException){info.Invalid=true;}
            return info;
        }
    }

    void AppendRules(IEnumerable<string> values)
    {
        var before=rulesEditor.Text;
        var seen=new HashSet<string>(before.Split('\n','\r').Select(x=>x.Trim().Replace('/','\\')),StringComparer.OrdinalIgnoreCase);
        var extra=String.Join(Environment.NewLine,values.Where(v=>seen.Add(v.Replace('/','\\'))));
        if(extra.Length==0){Notify(T("routeDuplicate"));return;}
        if(before.Length>0&&!before.EndsWith("\n")&&!before.EndsWith("\r"))extra=Environment.NewLine+extra;
        if(before.Length+extra.Length>rulesEditor.MaxLength){Notify(T("routeSize"),true);return;}
        rulesEditor.AppendText(extra);rulesEditor.ScrollToEnd();ScheduleRoutes(true);
    }

    void ImportRoutes()
    {
        var file=new OpenFileDialog{Filter="TXT|*.txt"};
        if(file.ShowDialog(this)!=true)return;
        try{
            string text;
            using(var input=File.OpenRead(file.FileName)){
                if(input.Length>640004){Notify(T("routeSize"),true);return;}
                using(var reader=new StreamReader(input,new System.Text.UTF8Encoding(false,true)))text=reader.ReadToEnd();
            }
            if(text.Length>rulesEditor.MaxLength){Notify(T("routeSize"),true);return;}
            if(rulesEditor.Text.Length==0)rulesEditor.Text=text;
            else Confirm(T("routeReplace"),T("routeReplaceHint"),T("importFile"),()=>rulesEditor.Text=text);
        }catch{Notify(T("readError"),true);}
    }

    // The edit belongs to the shell. Navigating away or changing theme must
    // not lose the last keystroke or apply an older, slower validation result.
    async void ScheduleRoutes(bool immediate)
    {
        int revision=++routeRevision;
        routeFailed=false;
        try{
            await Task.Delay(immediate?80:850,lifetime.Token);
            if(revision!=routeRevision||closing||SameRoute(routeDraft,s))return;
            string input=routeDraft.Rules;
            var info=input.Length<2048?RouteSummary.Read(input):await Task.Run(()=>RouteSummary.Read(input));
            if(revision!=routeRevision||closing||info.Invalid||info.Empty&&routeDraft.Policy==1)return;
            while(Busy||Testing||serviceBusy||flowTesting||updating||routeSaving){
                if(revision!=routeRevision||closing)return;
                await Task.Delay(250,lifetime.Token);
            }
            if(revision!=routeRevision||closing||!SameRoute(routeBase,s)||SameRoute(routeDraft,s))return;
            var desired=Snapshot();
            desired.Mode=2;desired.Policy=routeDraft.Policy;desired.Rules=input;
            routeSaving=true;
            try{
                await ChangeAsync(desired,Online?current??s.Active:s.Active,false);
                if(SameRoute(desired,s))routeBase=Snapshot();
                else if(revision==routeRevision)routeFailed=true;
            }finally{routeSaving=false;if(!closing&&page==Routes)RefreshPage();}
        }catch(OperationCanceledException){}
        catch{if(!closing){routeFailed=true;Notify(T("routeNotSaved"),true);RefreshPage();}}
    }
    void EditRoute(int policy,string input,bool immediate)
    {
        if(policy<1||policy>2)return;
        routeDraft.Mode=2;routeDraft.Policy=policy;routeDraft.Rules=input;
        ScheduleRoutes(immediate);
    }
    void ResetRouteDraft(){
        routeRevision++;
        routeFailed=false;
        routeDraft=Snapshot();routeBase=Snapshot();
        if(rulesEditor!=null&&rulesEditor.Text!=s.Rules){
            resettingRules=true;
            try{rulesEditor.Text=s.Rules;}finally{resettingRules=false;}
        }
    }
    bool resettingRules;

    PageView RoutingPage()
    {
        if(routeDraft==null){routeDraft=Snapshot();routeBase=Snapshot();}
        var body=Cols(-1.85,16,-1);body.ColumnDefinitions[2].MinWidth=248;
        var left=Rows(0,0,0,-1,0,0);
        At(body,Card(left,18,16));
        var right=V();right.VerticalAlignment=VerticalAlignment.Top;
        At(body,Card(Scroll(right),18,16),2);
        var retry=Small(T("retry"),()=>ScheduleRoutes(true));
        var policy=new ContentControl{Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        At(left,policy);
        var mark=Txt("",12,"Muted",true);
        At(left,Gap(Between(Heading(T("routeRules")),mark),0,15,0,5),0,1);
        At(left,Gap(Detail(T("routeHelp")),0,0,0,10),0,2);
        var editor=rulesEditor=Field(routeDraft.Rules,T("routeRules"));
        editor.MaxLength=160000;editor.AcceptsReturn=true;editor.VerticalContentAlignment=VerticalAlignment.Top;
        editor.VerticalScrollBarVisibility=editor.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
        editor.UndoLimit=60;
        At(left,HintBox(editor,"example.org\n192.0.2.0/24\nbrowser.exe"),0,3);
        var problem=Small("",()=>{
            int index=(int)editor.Tag-1;
            if(index<0||index>=editor.LineCount)return;
            editor.Focus();editor.ScrollToLine(index);editor.Select(editor.GetCharacterIndexFromLineIndex(index),editor.GetLineLength(index));
        });
        problem.HorizontalAlignment=HorizontalAlignment.Left;
        At(left,Gap(problem,0,6),0,4);
        var tools=H(Small(T("pickExe"),()=>{
            var picker=new OpenFileDialog{Filter="EXE|*.exe"};
            if(picker.ShowDialog(this)==true)AppendRules(new[]{picker.FileName});
        }),Gap(Small(T("processes"),PickProcess),6));
        var files=H(IconBtn("folder",T("importFile"),ImportRoutes),IconBtn("external",T("exportFile"),()=>WriteFile("Rules",editor.Text)));
        At(left,Gap(Between(tools,files,4),0,10),0,5);

        right.Children.Add(Heading(T("mode2")));
        right.Children.Add(Gap(Detail(T("routeAutomatic")),0,8,4,0));
        right.Children.Add(Line(14));
        right.Children.Add(Heading(T("routeScope")));
        var scope=Detail("");
        right.Children.Add(Gap(scope,0,8,4,9));
        string[] labels={"routeApps","routeDomains","routeAddresses"};
        string[] icons={"app","globe","ip"};
        var totals=new TextBlock[3];
        for(int i=0;i<3;i++){
            totals[i]=Txt("",14,"Text",true);
            right.Children.Add(Gap(Between(After(MiniIcon(icons[i]),Txt(T(labels[i]),13,"Text",true),8),totals[i]),0,5,6,5));
        }
        var notice=Detail("");
        right.Children.Add(Gap(notice,0,9,4,7));
        Action refresh=null,buildSelectors=null;
        var summary=RouteSummary.Read(editor.Text);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(185)};
        bool pending=false;
        int generation=0;
        Action reload=()=>{
            generation++;pending=false;timer.Stop();ResetRouteDraft();
            summary=RouteSummary.Read(editor.Text);buildSelectors();
        };
        var revert=Btn(T("routeRevert"),()=>{reload();refresh();});
        refresh=()=>{
            if(!SameRoute(routeBase,s)&&(SameRoute(routeDraft,s)||SameRoute(routeDraft,routeBase))){
                reload();
            }
            bool dirty=!SameRoute(routeDraft,s),conflict=!SameRoute(routeBase,s);
            body.IsEnabled=!Busy;
            string warning=conflict?"routeConflict":routeFailed?"routeNotSaved":pending?null:summary.Invalid?"routeInvalid":
                routeDraft.Policy==1&&summary.Empty?"routeEmpty":null;
            mark.Text=T(routeSaving?"routeSaving":dirty?"routePending":"routeSaved");
            mark.Foreground=Ink(dirty?"AccentInk":"Muted");
            editor.Tag=summary.Line;
            ShowIf(problem,!pending&&summary.Invalid);
            if(summary.Invalid){
                Relabel(problem,T("routeErrorLine",summary.Line));
                problem.Foreground=Ink("Danger");
                problem.ToolTip=T("routeInvalid");
            }
            scope.Text=T(routeDraft.Mode==State.SmartMode?"smartRouteHint":routeDraft.Mode==3?"routeDirect":"routeScope"+routeDraft.Policy);
            var numbers=new[]{summary.Apps,summary.Domains,summary.Networks};
            for(int i=0;i<3;i++)totals[i].Text=pending||summary.Invalid?"—":numbers[i].ToString();
            notice.Text=warning!=null?T(warning):Online&&dirty?T("routeRestart"):"";
            notice.Foreground=Ink(warning==null?"Muted":summary.Invalid?"Danger":"Warning");
            ShowIf(notice,notice.Text!="");ShowIf(revert,dirty);
            revert.IsEnabled=!Busy;
            ShowIf(retry,dirty&&routeFailed&&!conflict&&!Busy);
        };
        selectRoute=i=>{EditRoute(i,editor.Text,true);buildSelectors();refresh();};
        buildSelectors=()=>{
            policy.Content=Segments(new[]{T("policy1"),T("policy2")},routeDraft.Policy-1,i=>SelectRoutePolicy(i+1),true);
        };
        timer.Tick+=async(o,e)=>{
            timer.Stop();
            int id=generation;
            string input=editor.Text;
            var result=input.Length<2048?RouteSummary.Read(input):await Task.Run(()=>RouteSummary.Read(input));
            if(id!=generation||closing||rulesEditor!=editor)return;
            pending=false;summary=result;refresh();
        };
        editor.TextChanged+=(o,e)=>{
            if(resettingRules||editor!=rulesEditor)return;
            bool first=routeDraft.Policy==0;
            EditRoute(first?1:routeDraft.Policy,editor.Text,!editor.IsKeyboardFocused&&editor.Text.Length<2048);
            if(first)buildSelectors();
            generation++;pending=true;timer.Stop();timer.Start();refresh();
        };
        editor.Unloaded+=(o,e)=>timer.Stop();
        editor.Loaded+=(o,e)=>{if(pending)timer.Start();};
        buildSelectors();
        return new PageView(body,H(Gap(revert,0,0,9),retry),refresh);
    }
}
