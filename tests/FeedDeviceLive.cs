using System;
using System.Threading;

// One explicit request. Read a subscription from stdin, report only the
// classified result and counts. Do not write to the application profile.
class FeedDeviceLive {
    static int Main(string[] args){
        try{
            var f=new Feed{Url=Console.ReadLine()};
            var origin=SubscriptionDevice.Origin(new Uri(f.Url));
            bool consent=args.Length==1&&args[0]=="--send-device";
            if(consent)f.DeviceOrigin=origin;
            var result=new FeedPayload();
            var text=Store.Fetch(f,CancellationToken.None,false,null,result).GetAwaiter().GetResult();
            if(result.Entries==null)result.Parse(text,true);
            Engine.Validate(result.Entries);
            Console.WriteLine("Validated "+result.Entries.Count+" skipped "+result.Skipped);
            return 0;
        }catch(FeedException e){
            Console.WriteLine("Feed status "+(e.Message.StartsWith("device")?e.Message:"refused"));
            return 2;
        }catch(Exception e){Console.WriteLine(e.GetType().Name);return 1;}
    }
}
