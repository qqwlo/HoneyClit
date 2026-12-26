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
    sealed class AppEntry
    {
        public string Name,Path,Product;
        public readonly System.Collections.Generic.HashSet<string> Children=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string Caption {get{return string.IsNullOrWhiteSpace(Product)||string.Equals(Product+".exe",Name,StringComparison.OrdinalIgnoreCase)?
            Name:Product+"  ·  "+Name;}}
        public System.Windows.Media.ImageSource Icon;
    }
    static AppEntry[] RunningApps()
    {
        var result=new System.Collections.Generic.List<AppEntry>();
        var entries=new System.Collections.Generic.Dictionary<string,AppEntry>(StringComparer.OrdinalIgnoreCase);
        var owners=new System.Collections.Generic.Dictionary<int,AppEntry>();
        var times=new System.Collections.Generic.Dictionary<int,DateTime>();
        var parents=ProcessTree.Parents();
        foreach(var p in Process.GetProcesses())using(p){
            try{
                string name=p.ProcessName+".exe",path=null;
                try{path=p.MainModule.FileName;}catch{}
                AppEntry entry;
                bool known=entries.TryGetValue(path??name,out entry);
                if(!known)entries.Add(path??name,entry=new AppEntry{Name=name,Path=path});
                try{times[p.Id]=p.StartTime;owners[p.Id]=entry;}catch{}
                if(known)continue;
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
        foreach(var pair in owners){
            string child=pair.Value.Path;
            if(child==null||!child.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||child.StartsWith(@"\\"))continue;
            int id=pair.Key,parent;
            for(int depth=0;depth<32&&parents.TryGetValue(id,out parent)&&owners.ContainsKey(parent)&&parent!=id&&times[parent]<=times[id];depth++){
                if(owners[parent]!=pair.Value)owners[parent].Children.Add(child);
                id=parent;
            }
        }
        // Packaged desktop apps may split network traffic between a launcher,
        // sibling processes and workers. Limit expansion to the same package.
        foreach(var package in result.Where(x=>!String.IsNullOrEmpty(x.Path))
            .GroupBy(x=>PackageRoot(x.Path),StringComparer.OrdinalIgnoreCase)){
            if(package.Key==null)continue;
            foreach(var app in package)foreach(var other in package)
                if(app!=other)app.Children.Add(other.Path);
        }
        return result.OrderByDescending(x=>x.Icon!=null).ThenBy(x=>x.Caption).ToArray();
    }
    static string PackageRoot(string path){
        const string marker=@"\Program Files\WindowsApps\";
        if(path.Length<4||path[1]!=':'||path.IndexOf(marker,StringComparison.OrdinalIgnoreCase)!=2||
           !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
        int end=path.IndexOf('\\',2+marker.Length);
        return end>2+marker.Length?path.Substring(0,end):null;
    }
    async void PickProcess(){await ShowProcessPicker();}
    async Task ShowProcessPicker()
    {
        var panel=Rows(0,-1);
        var search=Field("",T("search"));
        At(panel,Gap(HintBox(search,T("search"),"search"),0,0,0,9));
        string childLabel=Words.Russian?"Добавить дочерние процессы и запущенные EXE пакета":"Include child processes and running EXEs from this package";
        var include=Switch(false,childLabel,v=>{});
        var list=new ItemList<AppEntry>(app=>{
            var icon=app.Icon==null?(FrameworkElement)Icons.Make("app",22,"Muted"):new Image{Source=app.Icon,Width=24,Height=24};
            var row=Gap(After(icon,V(Txt(app.Caption,14,"Text",true),Txt(app.Path??T("unknown"),11,"Muted"))),10,6,10,6);
            row.ToolTip=app.Path;return row;
        },T("processes")){Height=346};
        list.Activate=app=>{
            Dismiss();
            var value=app.Path;
            if(string.IsNullOrEmpty(value)||!value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||value.StartsWith(@"\\"))
                value=app.Name;
            AppendRules(new[]{value}.Concat(include.IsChecked==true?app.Children.OrderBy(p=>p):Enumerable.Empty<string>()));
        };
        At(panel,list,0,1);
        var loading=At(panel,Detail(T("wait")),0,1);
        OpenDialog(T("processes"),panel,550,search,Between(Detail(childLabel),include));
        AppEntry[] apps;
        try{apps=await Task.Run((Func<AppEntry[]>)RunningApps);}
        catch{loading.Text=T("readError");return;}
        if(!panel.IsLoaded)return;
        Action filterApps=()=>{
            var query=search.Text.Trim();
            var found=apps.Where(x=>x.Caption.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                (x.Path??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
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
