using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;

partial class Shell
{
    TextBox rulesEditor;
    string draft;
    int? draftPolicy;
    PageView RoutingPage()
    {
        if(draft==null){draft=s.Rules;draftPolicy=s.Policy;}
        var body=Rows(0,0,-1,0,0);
        At(body,Segments(Enumerable.Range(0,3).Select(i=>T("policy"+i)).ToArray(),draftPolicy.Value,i=>draftPolicy=i,true));
        At(body,Gap(Detail(T("ruleText")),0,14,0,10),0,1);
        rulesEditor=At(body,Field(draft,T("routes")),0,2);
        rulesEditor.MaxLength=160000;rulesEditor.AcceptsReturn=true;rulesEditor.VerticalContentAlignment=VerticalAlignment.Top;
        rulesEditor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        rulesEditor.TextChanged+=(o,e)=>draft=rulesEditor.Text;
        var tools=H(Btn(T("pickExe"),()=>{
            var picker=new OpenFileDialog{Filter="EXE|*.exe"};
            if(picker.ShowDialog(this)==true)AppendRule(picker.FileName);
        },"plus"),Gap(Btn(T("processes"),PickProcess),8),
        Gap(Btn(T("importFile"),()=>{
            var f=new OpenFileDialog{Filter="TXT|*.txt"};
            if(f.ShowDialog(this)==true)try{
                if(new FileInfo(f.FileName).Length>160000)throw new IOException();
                rulesEditor.Text=File.ReadAllText(f.FileName);
            }catch{Notify(T("readError"),true);}
        }),8),Gap(Btn(T("exportFile"),()=>WriteFile("Rules",rulesEditor.Text)),8));
        At(body,Gap(tools,0,14),0,3);
        At(body,Gap(Detail(T("ruleWarning")),0,13),0,4);
        return new PageView(Card(body),MainButton(T("apply"),()=>{
            try{
                var list=RouteRule.Parse(draft);
                if(draftPolicy==1&&list.Count==0)throw new FormatException();
                if(Busy){Notify(T("busy"));return;}
                var d=Snapshot();d.Rules=draft;d.Policy=draftPolicy.Value;
                Change(d,s.Active,false);
                if(!Online&&s.Policy==d.Policy&&s.Rules==draft)Notify(T("ok"));
            }catch{Notify(T("ruleError"),true);}
        }));
    }
    void AppendRule(string value){rulesEditor.AppendText((rulesEditor.Text.Length==0?"":Environment.NewLine)+value);rulesEditor.ScrollToEnd();}
    sealed class AppEntry
    {
        public string Name,Path,Product;
        public string Caption {get{return string.IsNullOrWhiteSpace(Product)||string.Equals(Product+".exe",Name,StringComparison.OrdinalIgnoreCase)?
            Name:Product+"  ·  "+Name;}}
        public System.Windows.Media.ImageSource Icon;
    }
    static AppEntry[] RunningApps()
    {
        var result=new System.Collections.Generic.List<AppEntry>();
        foreach(var p in Process.GetProcesses())using(p){
            try{
                string name=p.ProcessName+".exe",path=null;
                try{path=p.MainModule.FileName;}catch{}
                if(result.Any(item=>item.Name==name&&item.Path==path))continue;
                var entry=new AppEntry{Name=name,Path=path};
                result.Add(entry);
                if(path==null||path.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)continue;
                try{
                    string product=FileVersionInfo.GetVersionInfo(path).ProductName;
                    if(!string.IsNullOrWhiteSpace(product)&&product.Length<80&&!product.Any(char.IsControl))entry.Product=product.Trim();
                }catch{}
                using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(path)){
                    if(ico==null)continue;
                    var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(24,24));
                    image.Freeze();entry.Icon=image;
                }
            }catch{}
        }
        return result.OrderByDescending(x=>x.Icon!=null).ThenBy(x=>x.Caption).ToArray();
    }
    async void PickProcess(){await ShowProcessPicker();}
    async Task ShowProcessPicker()
    {
        var panel=Rows(0,-1);
        var search=Field("",T("search"));
        At(panel,Gap(HintBox(search,T("search"),"search"),0,0,0,9));
        var list=new ItemList<AppEntry>(app=>{
            var icon=app.Icon==null?(FrameworkElement)Icons.Make("app",22,"Muted"):new Image{Source=app.Icon,Width=24,Height=24};
            var row=Gap(After(icon,V(Txt(app.Caption,14,"Text",true),Txt(app.Path??T("unknown"),11,"Muted"))),10,6,10,6);
            row.ToolTip=app.Path;return row;
        },T("processes")){Height=346};
        list.Activate=app=>{Dismiss();AppendRule(app.Name);};
        At(panel,list,0,1);
        var loading=At(panel,Detail(T("wait")),0,1);
        OpenDialog(T("processes"),panel,550,search);
        AppEntry[] apps;
        try{apps=await Task.Run((Func<AppEntry[]>)RunningApps);}
        catch{loading.Text=T("readError");return;}
        if(!panel.IsLoaded)return;
        Action filterApps=()=>{
            var found=apps.Where(x=>x.Caption.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            list.ItemsSource=found;loading.Text=T("nothing");ShowIf(loading,found.Length==0);
        };
        search.TextChanged+=(o,e)=>filterApps();filterApps();
    }
    void WriteFile(string name,string text)
    {
        var file=new SaveFileDialog{Filter="TXT|*.txt",FileName=name+".txt"};
        if(file.ShowDialog(this)==true)try{File.WriteAllText(file.FileName,text);}catch{Notify(T("writeError"),true);}
    }

}
