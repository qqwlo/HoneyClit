using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Resolve only provider labels. No server IP/URL is sent to a geolocation service.
static class Countries
{
    static readonly Dictionary<string,string[]> Names=new Dictionary<string,string[]>();
    static readonly Dictionary<string,string> Aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    // The archive is an embedded resource. Index it once and decode only visible flags.
    static readonly Lazy<ZipArchive> Flags=new Lazy<ZipArchive>(()=>
        new ZipArchive(typeof(Countries).Assembly.GetManifestResourceStream("Flags.zip"),ZipArchiveMode.Read));
    static readonly Dictionary<string,ImageBrush> Images=new Dictionary<string,ImageBrush>();
    static readonly SolidColorBrush Rim=new SolidColorBrush(Color.FromArgb(48,0,0,0));
    static readonly Regex WordsInName=new Regex(@"[\p{L}]+");
    static readonly Regex TaggedCode=new Regex(@"(?:^|[\s\[\(\-·|/])([A-Z]{2})(?=$|[\s\]\)\-\d·|/])");
    static readonly Regex Flag=new Regex(@"(\uD83C[\uDDE6-\uDDFF]){2}");
    static Countries()
    {
        Rim.Freeze();
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Countries.txt"),Encoding.UTF8)){
            string line;
            while((line=reader.ReadLine())!=null){
                var p=line.Split('|');Names[p[0]]=p;Aliases[p[1]]=p[0];Aliases[p[2]]=p[0];
            }
        }
        foreach(var pair in new[]{"RU|Россия|Российская Федерация|Москва|Санкт Петербург|Moscow","GB|Великобритания|Англия|England|Britain|London|Лондон|UK",
            "DE|Германия|Франкфурт|Frankfurt|Берлин","SE|Швеция|Стокгольм|Stockholm","PL|Польша|Варшава|Warsaw",
            "FI|Финляндия|Хельсинки|Helsinki","US|США|USA|United States of America","NL|Нидерланды|Голландия|Амстердам|Amsterdam",
            "TR|Турция|Стамбул|Turkey","FR|Франция|Париж|Paris","KR|Южная Корея","JP|Япония|Токио|Tokyo","CZ|Чехия",
            "AE|ОАЭ|Дубай|Dubai","HK|Гонконг","TW|Тайвань","UA|Украина","CH|Швейцария","KZ|Казахстан","CA|Канада"}){
            var p=pair.Split('|');
            for(int i=1;i<p.Length;i++)Aliases[p[i]]=p[0];
            if(p[0]!="AE"&&p[0]!="KR")Names[p[0]][1]=p[1];
        }
    }

    public static string WithoutFlags(string tag){return Flag.Replace(tag,"").Trim(' ','·','|');}
    public static string Detect(string label)
    {
        var flag=Flag.Match(label);
        if(flag.Success){
            string code=""+(char)('A'+flag.Value[1]-0xDDE6)+(char)('A'+flag.Value[3]-0xDDE6);
            if(Names.ContainsKey(code))return code;
        }
        var words=WordsInName.Matches(label);
        for(int i=0;i<words.Count;i++){
            string phrase="",found=null;
            for(int j=i;j<Math.Min(i+5,words.Count);j++){
                phrase+=(j==i?"":" ")+words[j].Value;
                string result;
                if(Aliases.TryGetValue(phrase,out result))found=result;
            }
            if(found!=null)return found;
        }
        foreach(Match m in TaggedCode.Matches(label)){
            string code=m.Groups[1].Value;
            if(Names.ContainsKey(code))return code;
        }
        return "";
    }
    public static string Code(Node n){var tag=Convert.ToString(n.Config["tag"]);
        if(n.CachedTag!=tag||n.CachedCountry==null){
            n.CachedCountry=Detect(tag);n.CachedTag=tag;
        }
        return n.CachedCountry;}
    public static string Name(string code){return Names.ContainsKey(code)?Names[code][Words.Russian?1:2]:"";}
    public static string Search(string code){return Names.ContainsKey(code)?string.Join(" ",Names[code]):"";}
    internal static ImageBrush FlagBrush(string code)
    {
        if(string.IsNullOrEmpty(code)||!Names.ContainsKey(code))return null;
        ImageBrush brush;
        if(Images.TryGetValue(code,out brush))return brush;
        var entry=Flags.Value.GetEntry(code.ToLowerInvariant()+".png");
        if(entry==null)return null;
        using(var stream=entry.Open())
        using(var bytes=new MemoryStream((int)entry.Length)){
            stream.CopyTo(bytes,4096);bytes.Position=0;
            var image=new BitmapImage();
            image.BeginInit();image.StreamSource=bytes;image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();
            image.Freeze();
            brush=new ImageBrush(image){Stretch=Stretch.Fill};
            brush.Freeze();
            return Images[code]=brush;
        }
    }
    public static FrameworkElement FlagImage(string code,double width)
    {
        var brush=FlagBrush(code);
        if(brush==null)return Icons.Make("globe",width*.8,"Muted");
        var b=new Border{Width=width,Height=Math.Round(width*.68),CornerRadius=new CornerRadius(width*.13),
            BorderThickness=new Thickness(Design.Dark?0:.65),BorderBrush=Rim,
            Background=brush,VerticalAlignment=VerticalAlignment.Center,ToolTip=Name(code)};
        System.Windows.Automation.AutomationProperties.SetName(b,Name(code));
        RenderOptions.SetBitmapScalingMode(b,BitmapScalingMode.HighQuality);
        return b;
    }
}
