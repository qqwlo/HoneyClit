using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class Shell
{
    string query="",filter=null;
    bool stars=false;
    TextBox serverSearch;
    Border currentFlag;
    TextBlock serverFound,selectedTitle,selectedDetail,selectedPing,selectedMode,policyName;
    Button sortButton,pingTest,allButton,favButton,groupButton;
    ItemList<Node> nodeList;
    ContentControl serverEmpty,serverStatus;
    System.Windows.Controls.Primitives.ToggleButton serverAuto,serverLte;
    static string SafeLabel(string name,string fallback)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Contains("://")||name.Contains("@")||name.Contains("?")||
           Regex.IsMatch(name,@"[a-zA-Z0-9_\-]{30,}"))return fallback;
        return name.Trim();
    }
    static string DisplayTitle(Node n)
    {
        if(n==null)return T("serverEmpty");
        return SafeLabel(Countries.WithoutFlags(n.Name),Protocol(n));
    }
    static string Protocol(Node n){return n.Config["type"].ToString().ToUpperInvariant();}
    static string Code(Node n){return Countries.Code(n);}
    static string Region(Node n){var value=Countries.Name(Code(n));return value==""?Protocol(n):value;}
    string SourceName(string group){
        var f=s.Feeds.FirstOrDefault(x=>x.Name==group);
        return f==null?SafeLabel(group,string.IsNullOrEmpty(group)?T("manual"):T("subscriptions")):FeedName(f);
    }
    string SourceOf(Node n){
        if(n.IsWarp)return "Amnezia";
        string group=s.VisibleSource(n);
        return group==null?T("hiddenFeed"):SourceName(group);
    }
    // Keep only display text. A dropped node must not be kept alive by the search index.
    sealed class SearchEntry{
        string name,tag,kind,feed,text;
        public bool Matches(Node n,string source,string term){
            var raw=Convert.ToString(n.Config["tag"]);
            var type=Convert.ToString(n.Config["type"]);
            if(name!=n.Name||tag!=raw||kind!=type||feed!=source||text==null){
                name=n.Name;tag=raw;kind=type;feed=source;
                text=DisplayTitle(n)+" "+Countries.Search(Code(n))+" "+Protocol(n)+" "+source;
            }
            return text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    readonly ConditionalWeakTable<Node,SearchEntry> searchIndex=new ConditionalWeakTable<Node,SearchEntry>();
    static string PingTone(Node n){
        if(n==null||n.Good+n.Bad==0)return "Hint";
        return DelayTone(n.Last);
    }
    static string DelayTone(int ms){return ms<=0||ms>=300?"Danger":ms<80?"Good":ms<150?"Yellow":"Orange";}
    void FocusSearch()
    {
        if(serverSearch!=null)Dispatcher.BeginInvoke(new Action(()=>{serverSearch.Focus();serverSearch.SelectAll();}));
    }
    void OpenServers(string group)
    {
        filter=group;stars=false;query="";
        if(serverSearch!=null)serverSearch.Text="";
        Navigate(Servers);
    }
    PageView ServerPage()
    {
        pingTest=MainButton(T("test"),TestRequest);
        var list=Rows(0,0,0,0,-1);
        serverFound=Txt("",12,"Muted");
        At(list,Between(Heading(T("serverList")),serverFound));
        serverSearch=Field(query,T("findServer"));serverSearch.Height=40;serverSearch.MaxLength=160;
        var search=HintBox(serverSearch,T("findServer"),"search");
        var reset=At(search,Gap(IconBtn("close",T("clear"),()=>serverSearch.Clear(),28,15),0,0,6));
        reset.HorizontalAlignment=HorizontalAlignment.Right;ShowIf(reset,query!="");
        serverSearch.TextChanged+=(o,e)=>{query=serverSearch.Text;ShowIf(reset,query!="");RenderList();};
        At(list,Gap(search,0,11,0,12),0,1);
        allButton=Small(T("all"),()=>{stars=false;RenderList();});
        favButton=Small(T("favorites"),()=>{stars=true;RenderList();});
        groupButton=Small("",()=>{filter=null;RenderList();});
        sortButton=Small("",()=>SelectDialog(T("sortName"),new[]{T("sort0"),T("sort1"),T("sort2")},s.Sort,i=>{s.Sort=i;Save();RenderList();}));
        var filters=H(allButton,Gap(favButton,7),Gap(groupButton,7));
        At(list,Between(filters,sortButton,5),0,2);
        var header=ServerGrid();
        var heading=At(header,Txt(T("headerServer"),9.5,"Muted",true));
        var sources=At(header,Btn(T("headerFeed")+"  ▾",FilterSources,null,"Flat"),1);
        sources.FontSize=9.5;sources.Padding=new Thickness(0);sources.Height=25;
        sources.HorizontalContentAlignment=HorizontalAlignment.Left;sources.ToolTip=T("allFeeds");
        var pingHeading=At(header,Txt(T("headerPing"),9.5,"Muted",true),2);
        header.SizeChanged+=(o,e)=>{
            bool small=header.ActualWidth<433;
            heading.Text=T(small?"serverColumn":"headerServer");
            pingHeading.Text=T(small?"pingColumn":"headerPing");
            Relabel(sources,T(small?"feedColumn":"headerFeed")+"  ▾");
        };
        At(list,Gap(header,11,6,11,2),0,3);
        nodeList=new ItemList<Node>(ServerRow,T("serverList")){Activate=ChooseNode};
        nodeList.MouseRightButtonUp+=(o,e)=>{if(nodeList.SelectedItem!=null)NodeMenu((Node)nodeList.SelectedItem);};
        nodeList.PreviewKeyDown+=(o,e)=>{
            if(e.Key==Key.Space&&nodeList.SelectedItem!=null){e.Handled=true;Star((Node)nodeList.SelectedItem);}
        };
        At(list,nodeList,0,4);
        serverEmpty=At(list,new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center},0,4);

        var auto=Rows(0,-1,0,1,0);
        serverAuto=Switch(s.Auto,T("auto"),SetAuto);
        At(auto,Between(Heading(T("auto")),serverAuto));
        var explain=Gap(Detail(T("policyExplain")),0,5);
        var scope=Txt(T("scope"),13,"Text",true);
        At(auto,V(scope,explain),0,1);
        serverLte=Switch(s.ExcludeLte,T("noLTE"),SetLteFilter);
        serverLte.ToolTip=T("lteHelp");
        At(auto,Gap(Between(Txt(T("noLTEshort"),13,"Muted"),serverLte),0,0,0,7),0,2);
        At(auto,Line(),0,3);
        auto.SizeChanged+=(o,e)=>{ShowIf(explain,auto.ActualHeight>=184);ShowIf(scope,auto.ActualHeight>=144);};
        policyName=Txt("",12.5,"AccentInk",true);
        var policy=ButtonBox(Between(Txt(T("selectionPolicy"),12,"Muted",false,true),policyName,5),()=>{
            var keys=new[]{"policyStable","policyFast","policyFav"};
            SelectDialog(T("selectionPolicy"),keys.Select(k=>T(k)).ToArray(),s.SelectionPolicy,
                i=>{s.SelectionPolicy=i;Save();RefreshPage();},keys.Select(k=>T(k+"Hint")).ToArray());
        },"Flat",T("selectionPolicy"));
        policy.Padding=new Thickness(0);policy.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        At(auto,Gap(policy,0,4),0,4);
        var now=Rows(0,-1,1,0);
        At(now,Heading(T("nowConnection")));
        serverStatus=new ContentControl();
        selectedTitle=Txt("",17,"Text",true);selectedDetail=Txt("",12,"Muted");
        currentFlag=new Border();
        At(now,V(serverStatus,Gap(After(currentFlag,V(selectedTitle,Gap(selectedDetail,0,3)),9),0,9)),0,1);
        At(now,Line(),0,2);
        selectedMode=Txt("",13,"Muted");selectedPing=Txt("",13,"AccentInk",true);
        At(now,Gap(Between(selectedMode,selectedPing),0,14,0,7),0,3);
        var body=Twin(Card(list),Card(auto,16,15),Card(now,16,15));
        list.SizeChanged+=(o,e)=>{
            sortButton.Padding=Pad(list.ActualWidth<500?5:12,0);
            sortButton.FontSize=list.ActualWidth<500?11:12;
            foreach(var b in new[]{allButton,favButton,groupButton})b.Padding=Pad(list.ActualWidth<500?7:13,0);
            groupButton.MaxWidth=Math.Max(54,list.ActualWidth-355);
        };
        return new PageView(body,pingTest,RenderList);
    }

    static Grid ServerGrid(){return Cols(-1.72,-.9,93);}
    FrameworkElement ServerRow(Node n)
    {
        var row=ServerGrid();row.Height=49;row.Margin=Pad(10,0);
        bool selected=n==DisplayNode;
        var code=Code(n);
        var badge=Surface(Countries.FlagImage(code,24),0,8,"Surface",selected?"Accent":"Line");
        badge.Width=34;badge.Height=31;badge.VerticalAlignment=VerticalAlignment.Center;
        var name=Txt(DisplayTitle(n),13.5,"Text",selected);
        name.ToolTip=DisplayTitle(n)+" · "+Region(n)+" · "+Protocol(n);
        var meta=Txt(Region(n)+" · "+Protocol(n),11,"Muted");
        var head=After(badge,V(name,meta),10);
        if(selected){
            var chip=Chip(T(Online?"connected":"selected"),Online?"Good":"Muted");
            At(row,Gap(Between(head,chip,3),0,0,8));
            row.SizeChanged+=(o,e)=>ShowIf(chip,row.ActualWidth>552);
        }else At(row,Gap(head,0,0,6));
        var source=Txt(filter==null?SourceOf(n):SourceName(filter),12.5,"Muted");
        source.ToolTip=source.Text;
        At(row,Gap(source,0,0,8),1);
        var more=IconBtn("more",T("manageNode"),()=>NodeMenu(n),24,15);
        var label=Txt(Latency(n),n.Last==0?11:12.5,PingTone(n),true);
        if(linkFailed&&n==current)label.Foreground=Ink("Danger");
        At(row,Between(label,more,0),2);
        if(n.Star)more.Content=Icons.Make("star",15,"AccentInk",true);
        var border=new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ink("Line")};
        if(selected){
            border.BorderThickness=new Thickness(1);border.CornerRadius=new CornerRadius(10);border.Background=Ink("Soft");
        }
        return border;
    }
    void Star(Node n){n.Star=!n.Star;Save();RenderList();}
    void NodeMenu(Node n)
    {
        OpenDialog(T("manageNode"),V(Gap(Heading(DisplayTitle(n)),10,0,0,8),
            Option(T("choose"),"check",()=>{Dismiss();ChooseNode(n);}),
            n.IsWarp?Option(T("warpEdit"),"settings",()=>{Dismiss();WarpEdit(n);}):Option(T("test"),"signal",async()=>{Dismiss();await ProbeSingle(n);},Latency(n)),
            Option(T(n.Star?"favoriteRemove":"favoriteAdd"),"star",()=>{Dismiss();Star(n);}),
            Option(T("rename"),"edit",()=>EditName(T("rename"),DisplayTitle(n),v=>{if(SafeLabel(v,"")=="")return false;n.Alias=v;return true;})),
            Option(T("delete"),"delete",()=>{
                if(Busy||updating||n==current){Notify(T("badSelection"),true);return;}
                Confirm(T("deleteNode"),T("deleteNodeHint"),T("delete"),()=>{
                    if(n==current||Busy||updating)return;
                    var old=s.Active;s.Nodes.Remove(n);s.Selected=Math.Max(0,s.Nodes.IndexOf(old));s.EnsureVisible();Save();RefreshPage();
                },true);
            },null,false,true)),390);
    }
    void FilterSources()
    {
        var groups=new List<string>{null};
        groups.AddRange(s.Feeds.Where(f=>!f.Hidden).Select(f=>f.Name));
        if(s.Nodes.Any(n=>n.InGroup("")))groups.Add("");
        SelectDialog(T("subscriptions"),groups.Select(g=>g==null?T("allFeeds"):SourceName(g)).ToArray(),
            groups.IndexOf(filter),i=>{filter=groups[i];RenderList();});
    }
    void UpdateProbe(Node n)
    {
        nodeList.RefreshRow(n);
        Relabel(pingTest,completed+" / "+count+"   ×");
    }
    void RenderList()
    {
        if(page!=Servers||nodeList==null)return;
        if(filter!=""&&filter!=null&&!s.Feeds.Any(f=>!f.Hidden&&f.Name==filter))filter=null;
        Relabel(pingTest,Testing?completed+" / "+count+"   ×":T("test"));
        pingTest.IsEnabled=!Busy&&s.Nodes.Any(s.Eligible)&&!updating;
        foreach(var b in new[]{allButton,favButton}){
            bool on=(b==favButton)==stars;
            b.Background=Ink(on?"Accent":"Soft");b.Foreground=Ink(on?"OnAccent":"Muted");
        }
        ShowIf(groupButton,filter!=null);
        groupButton.Content=Txt(filter==null?"":SourceName(filter)+" ×",12,"AccentInk",true);
        groupButton.ToolTip=T("clearFilter");
        Relabel(sortButton,T("sort"+s.Sort));
        var term=query.Trim();
        var sources=term.Length==0?null:new Dictionary<string,string>(StringComparer.Ordinal);
        var found=new List<Node>(s.Nodes.Count);
        bool hiddenLte=false;
        foreach(var n in s.Nodes){
            if((stars&&!n.Star)||(filter!=null&&!n.InGroup(filter)))continue;
            string group=s.VisibleSource(n);
            if(group==null)continue;
            if(sources!=null){
                string label;
                if(n.IsWarp)label="Amnezia";
                else if(!sources.TryGetValue(group,out label))sources[group]=label=SourceName(group);
                if(!searchIndex.GetOrCreateValue(n).Matches(n,label,term))continue;
            }
            if(s.FilteredLte(n)){hiddenLte=true;continue;}
            found.Add(n);
        }
        var data=(s.Sort==1?found.OrderBy(n=>DisplayTitle(n)):s.Sort==2?found.OrderBy(n=>n.Score):
            found.OrderBy(n=>n.Last>0?n.Last:int.MaxValue)).ToArray();
        serverFound.Text=T("found",data.Length);
        nodeList.ItemsSource=data;
        var n0=DisplayNode;
        if(n0!=null&&data.Contains(n0))nodeList.SelectedItem=n0;
        ShowIf(serverEmpty,data.Length==0);
        if(data.Length==0){
            bool empty=s.Nodes.Count==0;
            bool hidden=!empty&&!s.Nodes.Any(s.Visible);
            if(hiddenLte)
                serverEmpty.Content=EmptyBox("servers",T("lteHidden"),T("lteHelp"),Btn(T("showLte"),()=>SetLteFilter(false),null,"Primary"));
            else serverEmpty.Content=EmptyBox("servers",T(empty?"emptyServers":hidden?"hiddenSources":"nothing"),T(empty?"welcomeHint":hidden?"noVisible":"adjustSearch"),
                Btn(T(empty?"addSubscription":hidden?"subscriptions":"reset"),()=>{if(empty)ImportDialog();else if(hidden)Navigate(Subscriptions);else OpenServers(null);},null,"Primary"));
        }
        serverAuto.IsChecked=s.Auto&&s.Mode!=3;
        serverAuto.IsEnabled=!Busy&&s.Mode!=3;
        serverLte.IsEnabled=!Busy;
        serverLte.IsChecked=s.ExcludeLte;
        policyName.Text=T(new[]{"policyStable","policyFast","policyFav"}[s.SelectionPolicy])+" ›";
        UpdateChip(serverStatus);
        selectedTitle.Text=n0==null?T(s.Mode==3?"directTitle":"serverEmpty"):DisplayTitle(n0);
        selectedTitle.ToolTip=selectedTitle.Text;
        currentFlag.Child=n0==null?null:Countries.FlagImage(Code(n0),28);
        selectedDetail.Text=n0==null?"—":Region(n0)+" · "+SourceOf(n0);
        selectedMode.Text=T("mode")+" "+T("mode"+s.Mode);
        selectedPing.Text=Latency(n0);selectedPing.Foreground=Ink(linkFailed?"Danger":PingTone(n0));
    }
}
