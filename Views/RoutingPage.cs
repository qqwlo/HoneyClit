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
    static bool RulesInactive(State a){return a.Mode==3||a.Policy==0;}

    sealed class RouteSummary
    {
        public int Apps,Domains,Networks,Line;
        public bool Invalid;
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
        rulesEditor.AppendText(extra);rulesEditor.ScrollToEnd();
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

    void ApplyRoutes()
    {
        if(Busy||closing)return;
        var desired=Snapshot();
        desired.Mode=routeDraft.Mode;desired.Policy=routeDraft.Policy;desired.Rules=routeDraft.Rules;
        if(SameRoute(desired,s))return;
        if(Online&&desired.Mode==s.Mode&&RulesInactive(s)&&RulesInactive(desired)){
            // Editing an inactive list doesn't change the running core configuration.
            running.Rules=s.Rules=desired.Rules;
            running.Policy=s.Policy=desired.Policy;
            Save();RefreshPage();return;
        }
        Change(desired,s.Active,false);
    }

    PageView RoutingPage()
    {
        if(routeDraft==null){routeDraft=Snapshot();routeBase=Snapshot();}
        var body=Cols(-1.85,16,-1);body.ColumnDefinitions[2].MinWidth=248;
        var left=Rows(0,0,0,-1,0,0);
        At(body,Card(left,18,16));
        var right=V();right.VerticalAlignment=VerticalAlignment.Top;
        At(body,Card(Scroll(right),18,16),2);
        var apply=MainButton(T("apply"),ApplyRoutes);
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

        var modeSlot=new ContentControl{Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        right.Children.Add(Heading(T("modeDialog")));
        right.Children.Add(Gap(modeSlot,0,10,4,8));
        var modeHint=Detail("");
        right.Children.Add(modeHint);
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
        var revert=Btn(T("routeRevert"),()=>{
            routeDraft=Snapshot();routeBase=Snapshot();editor.Text=routeDraft.Rules;
            buildSelectors();refresh();
        });
        var summary=RouteSummary.Read(editor.Text);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(185)};
        bool pending=false;
        int generation=0;
        refresh=()=>{
            if(!SameRoute(routeBase,s)&&(SameRoute(routeDraft,s)||SameRoute(routeDraft,routeBase))){
                routeDraft=Snapshot();routeBase=Snapshot();
                if(editor.Text!=s.Rules)editor.Text=s.Rules;
                buildSelectors();
            }
            bool dirty=!SameRoute(routeDraft,s),conflict=!SameRoute(routeBase,s);
            body.IsEnabled=!Busy;
            bool empty=summary.Apps+summary.Domains+summary.Networks==0;
            bool needTun=summary.Apps>0&&!RulesInactive(routeDraft)&&routeDraft.Mode!=2;
            string warning=conflict?"routeConflict":pending?null:summary.Invalid?"routeInvalid":
                routeDraft.Policy==1&&empty?"routeEmpty":needTun?"badMode":null;
            apply.IsEnabled=dirty&&!Busy&&!pending&&warning==null;
            mark.Text=T(dirty?"routePending":"routeSaved");
            mark.Foreground=Ink(dirty?"AccentInk":"Muted");
            editor.Tag=summary.Line;
            ShowIf(problem,!pending&&summary.Invalid);
            if(summary.Invalid){
                Relabel(problem,T("routeErrorLine",summary.Line));
                problem.Foreground=Ink("Danger");
                problem.ToolTip=T("routeInvalid");
            }
            modeHint.Text=T("modeHelp"+routeDraft.Mode,LocalAddress);
            scope.Text=T(routeDraft.Mode==3?"routeDirect":"routeScope"+routeDraft.Policy);
            policy.IsEnabled=routeDraft.Mode!=3;
            var numbers=new[]{summary.Apps,summary.Domains,summary.Networks};
            for(int i=0;i<3;i++)totals[i].Text=pending||summary.Invalid?"—":numbers[i].ToString();
            bool restart=Online&&dirty&&!(routeDraft.Mode==s.Mode&&RulesInactive(s)&&RulesInactive(routeDraft));
            notice.Text=warning!=null?T(warning):restart?T("routeRestart"):"";
            notice.Foreground=Ink(warning==null?"Muted":summary.Invalid?"Danger":"Warning");
            ShowIf(notice,notice.Text!="");ShowIf(revert,dirty);
            revert.IsEnabled=!Busy;
        };
        buildSelectors=()=>{
            policy.Content=Segments(Enumerable.Range(0,3).Select(i=>T("policy"+i)).ToArray(),routeDraft.Policy,i=>{
                routeDraft.Policy=i;refresh();
            },true);
            var modes=Enumerable.Range(0,4).Select(i=>T("mode"+i)).ToArray();
            modeSlot.Content=Choice(modes[routeDraft.Mode],T("modeDialog"),()=>SelectDialog(T("modeDialog"),modes,routeDraft.Mode,i=>{
                routeDraft.Mode=i;buildSelectors();refresh();
            },Enumerable.Range(0,4).Select(i=>T("modeHelp"+i,LocalAddress)).ToArray()));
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
            routeDraft.Rules=editor.Text;
            generation++;pending=true;timer.Stop();timer.Start();refresh();
        };
        editor.Unloaded+=(o,e)=>timer.Stop();
        editor.Loaded+=(o,e)=>{if(pending)timer.Start();};
        buildSelectors();
        return new PageView(body,H(Gap(revert,0,0,9),apply),refresh);
    }
}
