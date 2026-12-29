using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
class FeedHttp:HttpMessageHandler {
 int step;
 string mode;
 string firstId;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){
  step++;
  if(!req.Headers.UserAgent.ToString().StartsWith("HoneyClit/")||req.Headers.Authorization!=null)throw new Exception("client");
  bool expected=(mode=="device"&&step<3)||mode=="rejectDevice"||mode=="deviceAgain"||mode=="secondOrigin"||mode=="mixedReject";
  if(req.Headers.Contains("x-hwid")!=expected||req.Headers.Contains("x-device-os")!=expected)throw new Exception("device consent");
  if(expected){
   var id=string.Join("",req.Headers.GetValues("x-hwid"));
   if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[a-f0-9]{64}$"))throw new Exception("device format");
   if(firstId!=null&&((firstId==id)==(mode=="secondOrigin")))throw new Exception("device scope");
   firstId=id;
  }
  var res=new HttpResponseMessage(HttpStatusCode.OK);
  if(mode=="activeEmpty"){
   res.Headers.Add("x-hwid-active","true");
   res.Content=new StringContent("");
  }else if(mode=="metadata"){
   res.Content=new StringContent("#profile-title: Demo\n#subscription-userinfo: total=12; download=1\n"+
    Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("socks5://example.org:8080#Demo")).TrimEnd('='));
  }else if(mode=="notice"){
   res.Content=new StringContent("{\"notice\":\"Unsupported client versions: 0.1\",\"outbounds\":[{\"type\":\"http\",\"server\":\"example.org\",\"server_port\":443}]}");
  }else if(mode=="mixedMissing"||mode=="mixedReject"||mode=="explicitMax"){
   res.Headers.Add("X-Hwid-Active","true");
   res.Headers.Add("X-Hwid-Limit","true");
   res.Headers.Add("X-Hwid-Not-Supported","true");
   if(mode=="explicitMax")res.Headers.Add("X-Hwid-Max-Devices-Reached","true");
   res.Content=new StringContent(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("socks5://example.invalid:8080#Unsupported client")));
  }else if(mode=="needDevice"||mode=="rejectDevice"){
   res.Headers.Add("x-hwid-not-supported","true");
   res.Content=new StringContent("Приложение не поддерживается");
  }else if(mode=="limit"||mode=="legacyLimit"){
   res.StatusCode=HttpStatusCode.Forbidden;
   res.Headers.Add(mode=="limit"?"x-hwid-max-devices-reached":"x-hwid-limit","true");
   res.Content=new StringContent("unsupported client");
  }else if(mode=="device"&&step<3){
   res.StatusCode=HttpStatusCode.Found;
   res.Headers.Location=new Uri(step==1?"/feed":"https://other.invalid/list",UriKind.RelativeOrAbsolute);
  }else if(mode=="html"&&step==1)res.Content=new StringContent("<html>Subscription page</html>");
  else if(mode=="alternate"&&step==1)res.StatusCode=HttpStatusCode.UnsupportedMediaType;
  else if(mode=="html"||mode=="alternate"||mode=="device"||mode=="deviceAgain"||mode=="secondOrigin"){
   res.Headers.Add("x-hwid-active","true");
   res.Headers.Add("x-hwid-limit","false");
   res.Content=new StringContent("socks5://example.org:8080#Test");
  }else if(mode=="base64")res.Content=new StringContent(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Этот клиент не поддерживается")));
  else if(mode=="forbid"){res.StatusCode=HttpStatusCode.Forbidden;res.Content=new StringContent("unsupported client");}
  else if(mode=="unsafe"||step==1&&mode=="auto"){res.StatusCode=HttpStatusCode.Found;res.Headers.Location=new Uri(mode=="unsafe"?"http://example.invalid/insecure":"/v2",UriKind.RelativeOrAbsolute);}
  else if(mode=="auto"&&step==2)res.StatusCode=HttpStatusCode.NotAcceptable;
  else if(mode=="auto"&&step==3)res.Content=new StringContent("invalid content");
  else{
   if(req.Headers.Accept.ToString()!="application/json"||mode=="auto"&&req.RequestUri.AbsolutePath!="/v2")throw new Exception("format");
   res.Headers.Add("subscription-userinfo","upload=3; download=4; total=100");
   res.Content=new StringContent("{\"outbounds\":[{\"type\":\"http\",\"tag\":\"Тест\",\"server\":\"example.org\",\"server_port\":443}]}",System.Text.Encoding.Unicode,"application/json");
  }
  return Task.FromResult(res);
 }
 static void Main(){
  DeviceCases();
  foreach(string mode in new[]{"auto","manual","unsafe","forbid","base64"}){
   var f=new Feed{Url="https://example.invalid/fixture",Profile=mode=="manual"?2:0};
   using(var h=new FeedHttp{mode=mode}){
    try{
     var body=Store.FetchResponse(f,CancellationToken.None,h).GetAwaiter().GetResult();
     if(mode!="auto"&&mode!="manual"||Import.Parse(body).Count!=1||!body.Contains("Тест")||f.Remaining()!=93||h.step!=(mode=="auto"?4:1))throw new Exception("response");
    }catch(FeedException e){if(h.step!=1||!(mode=="unsafe"&&e.Message=="redirect"||(mode=="forbid"||mode=="base64")&&e.Message=="denied"))throw;}
    Console.WriteLine(mode+" OK");
   }
  }
 }
 static void DeviceCases(){
  string last=null;
  foreach(var mode in new[]{"mixedMissing","mixedReject","explicitMax","needDevice","activeEmpty","rejectDevice","limit","legacyLimit","html","alternate","metadata","notice","device","deviceAgain","secondOrigin"}){
   string origin=mode=="secondOrigin"?"https://other.invalid":"https://example.invalid";
   var f=new Feed{Url=origin+"/fixture"};
   if(mode=="device"||mode=="rejectDevice"||mode=="deviceAgain"||mode=="secondOrigin"||mode=="mixedReject")f.DeviceOrigin=origin;
   using(var h=new FeedHttp{mode=mode,firstId=last}){
    try{
     var text=Store.FetchResponse(f,CancellationToken.None,h).GetAwaiter().GetResult();
     if(Import.Parse(text).Count!=1||h.step!=(mode=="device"?3:mode=="html"||mode=="alternate"?2:1)||
        mode=="mixedMissing"||mode=="mixedReject"||mode=="explicitMax"||mode=="needDevice"||mode=="activeEmpty"||mode=="rejectDevice"||mode=="limit"||mode=="legacyLimit")throw new Exception("bad result");
     if(mode=="metadata"&&(f.Title!="Demo"||f.Remaining()!=11))throw new Exception("metadata handling");
     if(mode=="device"||mode=="deviceAgain")last=h.firstId;
    }catch(FeedException error){
     string reason=mode=="needDevice"||mode=="activeEmpty"||mode=="mixedMissing"?"deviceRequired":mode=="rejectDevice"||mode=="mixedReject"?"deviceRejected":
                   mode=="limit"||mode=="legacyLimit"||mode=="explicitMax"?"deviceLimit":"";
     if(h.step!=1||error.Message!=reason||reason=="deviceRequired"&&error.Origin!=origin)throw;
    }
    Console.WriteLine(mode+" OK");
   }
  }
 }
}
