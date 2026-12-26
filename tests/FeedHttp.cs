using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
class FeedHttp:HttpMessageHandler {
 int step;
 string mode;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){
  step++;
  if(!req.Headers.UserAgent.ToString().StartsWith("HoneyClit/")||req.Headers.Authorization!=null)throw new Exception("client");
  var res=new HttpResponseMessage(HttpStatusCode.OK);
  if(mode=="base64")res.Content=new StringContent(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Этот клиент не поддерживается")));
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
}
