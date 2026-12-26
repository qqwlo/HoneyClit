using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Shell
{
    readonly DispatcherTimer feedTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
    bool updating;
    Feed inFlight;
    Button addFeed,refreshAll;
    StackPanel feedRows,historyRows;
    System.Windows.Controls.Primitives.ToggleButton updateToggle;
    TextBlock nextCheck,interval;
    ScrollViewer feedScroll;
    Func<Feed,CancellationToken,Task<string>> downloadFeed=Store.Download;

    static string ServerCount(int n)
    {
        bool one=Words.Russian?n%10==1&&n%100!=11:n==1;
        bool few=Words.Russian&&n%10>=2&&n%10<=4&&(n%100<12||n%100>14);
        return T(one?"serverOne":few?"serverFew":"serverMany",n);
    }
    string FeedName(Feed f){return SafeLabel(f.Title,SafeLabel(f.Name,T("subscriptions")));}
    static string FeedError(string code)
    {
        bool ru=Words.Russian;
        switch(code){
            case "redirect":return ru?"Небезопасное перенаправление или цикл":"Unsafe redirect or redirect loop";
            case "charset":return ru?"Неизвестная кодировка ответа":"Unknown response charset";
            case "html":return ru?"Получена страница HTML. Проверьте ссылку подписки.":"Received HTML. Check the subscription link.";
            case "denied":return ru?"Провайдер отклонил Honey Clit. Запросите ссылку для сторонних клиентов.":"The provider rejected Honey Clit. Ask for a third-party client link.";
            case "HTTP 401":return ru?"HTTP 401. Требуется авторизация":"HTTP 401. Authorization required";
            case "HTTP 403":return ru?"HTTP 403. Провайдер запретил доступ":"HTTP 403. Provider denied access";
            case "HTTP 406":return ru?"HTTP 406. Формат недоступен":"HTTP 406. Format unavailable";
            case "HTTP 429":return ru?"HTTP 429. Превышен лимит запросов":"HTTP 429. Rate limit reached";
        }
        if(code!=null&&code.StartsWith("HTTP "))return code;
        return code=="timeout" ||code=="badFormat"?T(code):T("sourceError");
    }
    DateTime Due(Feed f)
    {
        if(s.Hours<=0)return DateTime.MaxValue;
        // A 0.2 profile retained just a display string. Fetch the provider counters once if automatic updates are enabled.
        if(f.Attempt==DateTime.MinValue&&f.Updated!=DateTime.MinValue)return DateTime.MinValue;
        return f.Attempt>f.Updated?f.Attempt.AddMinutes(Math.Min(60*s.Hours,30)):f.Updated.AddHours(s.Hours);
    }
    void SetInterval(int hours)
    {
        if(hours>0)s.PreferredHours=hours;
        s.Hours=hours;Save();RefreshPage();
    }
    void IntervalDialog()
    {
        int[] hours={1,3,6,12,24,48,72,168};
        var options=hours.Select(h=>T("every",h)).Concat(new[]{T("custom")}).ToArray();
        SelectDialog(T("interval"),options,Array.IndexOf(hours,s.Hours),i=>{
            if(i<hours.Length)SetInterval(hours[i]);
            else EditName(T("hoursHint"),s.PreferredHours.ToString(),v=>{
                int n;if(!int.TryParse(v,out n)||n<1||n>720)return false;
                SetInterval(n);return true;
            });
        });
    }
    PageView SubscriptionsPage()
    {
        addFeed=MainButton("+ "+T("addSubscription"),ImportDialog);
        var left=Rows(0,-1);
        refreshAll=Small(T("updateAll"),async()=>await UpdateFeeds(s.Feeds.ToArray(),true));
        refreshAll.MinWidth=133;
        At(left,Between(Heading(T("myFeeds")),refreshAll));
        feedRows=V();feedRows.VerticalAlignment=VerticalAlignment.Top;
        feedScroll=At(left,Gap(Scroll(feedRows),0,13),0,1);
        var auto=Rows(0,-1,1,-1,0);
        updateToggle=Switch(s.Hours>0,T("autoUpdate"),on=>SetInterval(on?Math.Max(1,s.PreferredHours):0));
        At(auto,Between(Txt(T("autoUpdate"),15.5,"Text",true),updateToggle,4));
        interval=Txt("",13,"AccentInk",true);
        var choose=ButtonBox(Between(Txt(T("interval"),13,"Muted"),interval,6),IntervalDialog,"Flat",T("interval"));
        choose.HorizontalContentAlignment=HorizontalAlignment.Stretch;choose.Padding=new Thickness(0);
        At(auto,choose,0,1);At(auto,Line(),0,2);
        nextCheck=Txt("",15,"Text",true);
        At(auto,V(Txt(T("nextCheck"),12,"Muted"),Gap(nextCheck,0,3)),0,3);
        At(auto,Txt(T("keep"),11.5,"Muted",false,true),0,4);
        var right=Rows(0,-1);
        At(right,Heading(T("history")));
        historyRows=V();historyRows.VerticalAlignment=VerticalAlignment.Top;
        At(right,Gap(Scroll(historyRows),0,12),0,1);
        return new PageView(Twin(Card(left,22,13),Card(auto,16,15),Card(right,16,15)),addFeed,RenderFeeds);
    }

    void RenderFeeds()
    {
        if(page!=Subscriptions||feedRows==null)return;
        refreshAll.IsEnabled=!updating&&!Busy&&!Testing&&s.Feeds.Count>0;
        addFeed.IsEnabled=!updating&&!Busy&&!Testing;
        Relabel(refreshAll,T(updating?"updating":"updateAll"));
        updateToggle.IsChecked=s.Hours>0;
        interval.Text=(s.Hours==0?T("off"):T("every",s.Hours))+" ›";
        nextCheck.Text=!s.Feeds.Any(f=>!f.Hidden)||s.Hours==0?"—":updating?T("updating"):When(s.Feeds.Where(f=>!f.Hidden).Min(f=>Due(f)));
        feedRows.Children.Clear();
        if(s.Feeds.Count==0)feedRows.Children.Add(EmptyBox("subscriptions",T("noneFeeds"),T("pasteHint")));
        int index=0;
        foreach(var f in s.Feeds)feedRows.Children.Add(Gap(FeedCard(f,++index),0,0,1,15));
        feedRows.Children.Add(Gap(Txt(T("hidden"),12,"Muted",false,true),3,9));
        historyRows.Children.Clear();
        var eventsToShow=s.FeedEvents.Count>0?s.FeedEvents:s.Feeds.OrderByDescending(f=>f.Updated).Select(f=>new FeedEvent{Name=f.Name,At=f.Updated,Error=f.Failure});
        foreach(var item in eventsToShow){
            bool failed=!string.IsNullOrEmpty(item.Error);
            if(historyRows.Children.Count!=0)historyRows.Children.Add(Line(11));
            string label=SourceName(item.Name)+" · "+(failed?FeedError(item.Error):T("updated"));
            var dot=new Border{Background=Ink(failed?"Warning":"Muted"),Width=8,Height=8,CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Top};
            historyRows.Children.Add(After(Gap(dot,0,5),V(Txt(label,12.5,"Text",true,true),Gap(Txt(When(item.At),12,"Muted"),0,3)),9));
        }
        if(historyRows.Children.Count==0)historyRows.Children.Add(Detail(T("emptyHistory")));
    }

    static string QuotaText(Feed f)
    {
        if(f.Limit==0)return T("noQuota");
        if(!f.HasUsage())return T("limit",Words.Size(f.Limit));
        var details=T("used",Words.Size(f.Used),Words.Size(f.Limit))+" · "+T("remaining",Words.Size(f.Remaining()));
        if(!f.HasUpload||!f.HasDownload)details+="\n"+T(f.HasDownload?"onlyDown":"onlyUp");
        return details;
    }
    FrameworkElement FeedCard(Feed feed,int index)
    {
        bool busy=inFlight==feed,failed=!string.IsNullOrEmpty(feed.Failure);
        bool expired=feed.Expires>0&&feed.Expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var id=Surface(Txt(index.ToString("00"),14,index==1?"OnAccent":"Muted",true),0,11,index==1?"Accent":"Surface",index==1?null:"Line");
        id.Width=id.Height=39;id.VerticalAlignment=VerticalAlignment.Center;
        id.Child.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        var name=Txt(FeedName(feed),16,"Text",true);name.ToolTip=name.Text;
        var entries=s.Nodes.Where(n=>n.InGroup(feed.Name)).ToArray();
        var last=Txt(ServerCount(entries.Length)+" · "+When(feed.Updated),12,"Muted");
        var best=entries.Where(n=>n.Good+n.Bad>0).OrderBy(n=>n.Last==0?int.MaxValue:n.Last).FirstOrDefault();
        if(best!=null&&best.Last==0&&entries.Any(n=>n.Good+n.Bad==0))best=null;
        var ping=Txt(Latency(best),12,PingTone(best),true);
        ping.ToolTip=T("feedPing")+"\n"+T("pingScale");
        var metadata=Cols(0,12,0,-1);
        At(metadata,last);At(metadata,ping,2);
        metadata.SizeChanged+=(o,e)=>{
            last.MaxWidth=Math.Max(20,metadata.ActualWidth);
            ShowIf(ping,best!=null&&!feed.Hidden&&metadata.ActualWidth>last.DesiredSize.Width+ping.DesiredSize.Width+22&&metadata.ActualWidth>245);
        };
        last.ToolTip=T("lastUpdate")+" · "+When(feed.Updated);
        var badge=Chip(T(busy?"updating":failed?"failed":feed.Hidden?"hiddenState":expired?"expired":"active"),
            busy?"Muted":failed?"Warning":feed.Hidden?"Muted":expired?"Warning":"Muted");
        var more=IconBtn("more",T("feedActions"),()=>FeedMenu(feed),26,17);
        var update=IconBtn("refresh",T("refresh"),async()=>await UpdateFeeds(new[]{feed},true),26,15);
        update.IsEnabled=more.IsEnabled=!updating&&!Busy;
        ShowIf(update,!failed);
        var visibility=Small(T(feed.Hidden?"unhideFeed":"hideFeed"),()=>ToggleHidden(feed));
        visibility.IsEnabled=!Busy&&!updating&&!Testing;visibility.Padding=Pad(7,0);
        var first=Between(After(id,V(name,Gap(metadata,0,4)),11),H(badge,Gap(visibility,6),Gap(update,6),more),3);
        first.ToolTip=QuotaText(feed);
        first.SizeChanged+=(o,e)=>{
            ShowIf(update,!failed&&first.ActualWidth>=540);
            ShowIf(badge,first.ActualWidth>455||failed&&!feed.Hidden);
            ShowIf(visibility,first.ActualWidth>415||!failed||feed.Hidden);
        };
        var detail=H();
        if(failed){detail.Children.Add(Txt(T("kept"),12,"Muted"));detail.ToolTip=QuotaText(feed);}
        else if(feed.Limit>0&&feed.HasUsage()){
            string info=T("used",Words.Size(feed.Used),Words.Size(feed.Limit));
            var meter=Surface(null,0,6,"Surface","Line");meter.Width=82;meter.Height=9;meter.VerticalAlignment=VerticalAlignment.Center;
            meter.Child=new Border{Background=Ink("Down"),Height=7,Width=80*Math.Min(1,feed.Used/(double)feed.Limit),HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(5)};
            detail.Children.Add(Txt(info,12,"Muted"));detail.Children.Add(Gap(meter,10));
            detail.Children.Add(Gap(Txt(T("remaining",Words.Size(feed.Remaining())),12,"AccentInk",true),10));detail.ToolTip=QuotaText(feed);
        }else if(feed.Limit>0)detail.Children.Add(Detail(QuotaText(feed)));
        else if(feed.Expires>0)detail.Children.Add(Detail(T("expires",When(DateTimeOffset.FromUnixTimeSeconds(feed.Expires).LocalDateTime))));
        else detail.Children.Add(Detail(T(feed.Attempt==DateTime.MinValue?"refreshQuota":"noQuota")));
        var action=Link(T(failed?"retry":feed.Hidden?"hiddenFeed":"openServers"),async()=>{
            if(failed)await UpdateFeeds(new[]{feed},true);else OpenServers(feed.Name);
        });
        action.IsEnabled=(!feed.Hidden||failed)&&!busy&&(!failed||!updating);
        var lower=Cols(-1,0);
        lower.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        lower.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var summary=At(lower,new Viewbox{Child=detail,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
        At(lower,action,1);
        lower.SizeChanged+=(o,e)=>{
            bool stack=detail.DesiredSize.Width+action.DesiredSize.Width+10>lower.ActualWidth;
            Grid.SetColumnSpan(summary,stack?2:1);Grid.SetRow(action,stack?1:0);
            summary.Margin=new Thickness(0,0,stack?0:6,stack?4:0);
        };
        var panel=Surface(V(first,Line(12),lower),15,15,"Field","Line");
        panel.MinHeight=131;return panel;
    }
    void ToggleHidden(Feed feed)
    {
        if(Busy||updating||Testing)return;
        feed.Hidden=!feed.Hidden;
        if(filter==feed.Name)filter=null;
        s.EnsureVisible();Save();RefreshPage();
        if(feed.Hidden&&Online&&current!=null&&!s.Visible(current))Notify(T("keepActive"));
    }
    static string[] FeedFormats(){return new[]{Words.Russian?"Авто":"Auto",Words.Russian?"Ссылки / Base64":"Links / Base64","JSON","YAML"};}
    static string FormatTitle(){return Words.Russian?"Формат подписки":"Subscription format";}
    void FeedMenu(Feed feed)
    {
        var list=V(Option(T("refresh"),"refresh",async()=>{Dismiss();await UpdateFeeds(new[]{feed},true);}),
            Option(T(feed.Hidden?"unhideFeed":"hideFeed"),"servers",()=>{Dismiss();ToggleHidden(feed);}),
            Option(T("rename"),"edit",()=>EditName(T("feedName"),FeedName(feed),v=>{
                if(SafeLabel(v,"")=="")return false;
                feed.Title=v;feed.Named=true;return true;
            })),
            Option(T("delete"),"delete",()=>Confirm(T("feedDelete"),T("feedDeleteInfo"),T("delete"),()=>{
                if(Busy||updating||current!=null&&current.InGroup(feed.Name)){Notify(T("badSelection"),true);return;}
                var old=s.Active;s.Feeds.Remove(feed);s.Nodes.RemoveAll(n=>n.Detach(feed.Name));
                s.FeedEvents.RemoveAll(h=>h.Name==feed.Name);
                s.Selected=Math.Max(0,s.Nodes.IndexOf(old));s.EnsureVisible();Save();RefreshPage();
            },true),null,false,true));
        var formats=FeedFormats();
        int profile=feed.Profile>=0&&feed.Profile<formats.Length?feed.Profile:0;
        list.Children.Add(Option(FormatTitle()+" · "+formats[profile],"settings",()=>SelectDialog(FormatTitle(),formats,profile,i=>{feed.Profile=i;Save();RefreshPage();})));
        if(!feed.Hidden)list.Children.Insert(1,Option(T("test"),"signal",async()=>{Dismiss();await TestGroup(feed.Name);},T("feedPing")));
        list.Children.Add(Gap(Detail(QuotaText(feed)),0,10,0,6));
        if(feed.Expires>0)list.Children.Add(Detail(T("expires",When(DateTimeOffset.FromUnixTimeSeconds(feed.Expires).LocalDateTime))));
        OpenDialog(FeedName(feed),Scroll(list),430);
    }

    void ImportDialog()
    {
        if(Busy||updating||Testing){Notify(T("busy"));return;}
        var url=Field("",T("pasteHint"));
        url.MaxLength=1500000;url.AcceptsReturn=true;url.Height=94;url.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        url.TextWrapping=TextWrapping.Wrap;url.VerticalContentAlignment=VerticalAlignment.Top;url.SpellCheck.IsEnabled=false;
        url.IsUndoEnabled=false;
        var name=Field("",T("feedName"));name.MaxLength=72;
        var paste=Btn(T("paste"),()=>{
            try{if(!Clipboard.ContainsText())throw new FormatException();url.Text=Clipboard.GetText();}
            catch{Notify(T("pasteError"),true);}
        },"clip","Flat");
        int profile=0;
        var formats=FeedFormats();
        Button format=null;
        format=Small(FormatTitle()+" · "+formats[0],()=>{profile=(profile+1)%formats.Length;format.Content=FormatTitle()+" · "+formats[profile];});
        var submit=Btn(T("add"),async()=>{
            string raw=url.Text.Trim();
            if(raw.Length==0){Notify(T("invalid"),true);return;}
            if(IsAmneziaInput(raw)){Dismiss();AddWarp(raw,"",false);return;}
            string group=name.Text.Trim();
            Feed source=null;
            if(Store.IsSubscription(raw)||raw.StartsWith("https://",StringComparison.OrdinalIgnoreCase)&&group!=""&&Uri.IsWellFormedUriString(raw,UriKind.Absolute)){
                source=s.Feeds.FirstOrDefault(f=>f.Url==raw);
                if(source==null){
                    if(group==""||SafeLabel(group,"")=="")group=T("subscriptions")+" "+(s.Feeds.Count+1);
                    if(s.Feeds.Any(f=>f.Name==group)){Notify(T("duplicateName"),true);return;}
                    source=new Feed{Name=group,Url=raw,Profile=profile,Named=name.Text.Trim()!=""};
                }
            }
            if(source!=null&&profile!=0)source.Profile=profile;
            Dismiss();
            await ImportOne(raw,source,true);
        },null,"Primary");
        OpenDialog(T("addDialog"),V(Detail(T("pasteHint")),Gap(url,0,12),Gap(HintBox(name,T("optionalName")),0,10),Gap(format,0,10)),515,url,Between(paste,Actions(submit)),()=>url.Clear());
    }

    async Task PendingFeed()
    {
        string path=Path.Combine(Store.Dir,"pending-feed");
        if(!File.Exists(path))return;
        try{
            var pending=Store.Read<Feed>("pending-feed");
            if(Store.IsSubscription(pending.Url)&&!s.Feeds.Any(f=>f.Url==pending.Url)){
                pending.Name=T("subscriptions")+" "+(s.Feeds.Count+1);
                if(!await ImportOne("",pending,true))return;
            }
            File.Delete(path);
        }catch{Notify(T("incompatible"),true);}
    }

    async Task RefreshDue()
    {
        if(closing||Busy||Testing||updating||s.Hours==0)return;
        var due=s.Feeds.Where(f=>!f.Hidden&&Due(f)<=DateTime.Now).ToArray();
        if(due.Length>0)await UpdateFeeds(due,false);
    }
    async Task UpdateFeeds(Feed[] feeds,bool manual)
    {
        if(updating||Busy||Testing){if(manual)Notify(T("busy"));return;}
        int ok=0;
        foreach(var feed in feeds){
            if(closing)return;
            if(s.Feeds.Contains(feed)&&await ImportOne(null,feed,false))ok++;
        }
        if(manual&&!closing)Notify(T("refreshAllResult",ok,feeds.Length),ok!=feeds.Length);
    }

    async Task<bool> ImportOne(string raw,Feed source,bool manual,CancellationToken? recovery=null,IWebProxy recoveryProxy=null)
    {
        if(updating||closing||Busy&&!recovery.HasValue)return false;
        updating=true;inFlight=source;RefreshPage();
        string error=null;
        try{
            Feed feed=null;
            if(source!=null){
                feed=new Feed{Name=source.Name,Url=source.Url,Hidden=source.Hidden,Profile=source.Profile,Named=source.Named};
                raw=recovery.HasValue&&!isolated?await Store.Fetch(feed,recovery.Value,true,recoveryProxy):
                    await downloadFeed(feed,recovery??lifetime.Token);
                if(source.Named||string.IsNullOrWhiteSpace(feed.Title))feed.Title=source.Title;
            }
            int skipped=0;
            var data=await Task.Run(()=>{
                var list=Import.Parse(raw,feed!=null,out skipped);
                Engine.Validate(list);return list;
            });
            if(closing||recovery.HasValue&&recovery.Value.IsCancellationRequested)return false;
            if(feed!=null&&string.IsNullOrWhiteSpace(feed.Title)&&!feed.Named){
                string tag=Countries.WithoutFlags(Convert.ToString(data[0]["tag"]));
                var prefix=System.Text.RegularExpressions.Regex.Match(tag,@"^([^·|:]{2,36}?)\s*(?:[·|:]|\s[-–—]\s)\s*");
                if(data.Count>=2&&prefix.Success&&data.All(x=>Countries.WithoutFlags(Convert.ToString(x["tag"])).StartsWith(prefix.Groups[1].Value,StringComparison.OrdinalIgnoreCase)))
                    feed.Title=SafeLabel(prefix.Groups[1].Value,"");
            }
            int added=s.Merge(data,feed==null?"":feed.Name);
            if(feed!=null){
                feed.Updated=feed.Attempt=DateTime.Now;feed.Skipped=skipped;
                int index=s.Feeds.IndexOf(source);
                if(index<0)s.Feeds.Add(feed);else s.Feeds[index]=feed;
            }
            if(manual){
                if(!dialogOpen){if(feed==null)OpenServers(null);else Navigate(Subscriptions);}
                Notify(added==0&&feed==null?T("duplicates"):T("accepted",data.Count,skipped));
            }
        }
        catch(FeedException ex){error=ex.Message;}
        catch(OperationCanceledException){error="timeout";}
        catch(FormatException){error="badFormat";}
        catch{error="sourceError";}
        finally{
            updating=false;inFlight=null;
            if(!closing){
                if(source!=null&&(!recovery.HasValue||!recovery.Value.IsCancellationRequested)){
                    if(error!=null){source.Attempt=DateTime.Now;source.Failure=error;}
                    s.FeedEvents.Insert(0,new FeedEvent{Name=source.Name,At=DateTime.Now,Error=error});
                    if(s.FeedEvents.Count>30)s.FeedEvents.RemoveRange(30,s.FeedEvents.Count-30);
                }
                if(error!=null&&manual)Notify(FeedError(error),true);
                SaveNow();RefreshPage();
            }
        }
        return error==null;
    }
}
