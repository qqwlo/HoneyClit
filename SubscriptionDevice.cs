using System;
using System.Net.Http;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

// Only an explicit per-subscription grant permits an HWID request. The grant
// is an HTTPS origin, never an identifier, a URL path, or a redirect wildcard.
static class SubscriptionDevice
{
    internal static string Origin(Uri uri){
        if(!uri.IsAbsoluteUri||uri.Scheme!=Uri.UriSchemeHttps||uri.UserInfo.Length!=0)
            throw new FeedException("redirect");
        return new UriBuilder(Uri.UriSchemeHttps,uri.IdnHost,uri.Port).Uri.GetLeftPart(UriPartial.Authority);
    }

    // Use the Windows device API without shipping an extra WinRT dependency.
    // The raw system identifier is never persisted or sent to the provider.
    static byte[] WindowsDevice(){
        var type=Type.GetType("Windows.System.Profile.SystemIdentification, Windows.System.Profile, ContentType=WindowsRuntime",true);
        object info=type.GetMethod("GetSystemIdForPublisher").Invoke(null,null);
        if(Convert.ToInt32(info.GetType().GetProperty("Source").GetValue(info))==0)
            throw new InvalidOperationException();
        object buffer=info.GetType().GetProperty("Id").GetValue(info);
        var stream=Type.GetType("Windows.Storage.Streams.IBuffer, Windows.Storage.Streams, ContentType=WindowsRuntime",true);
        int length=Convert.ToInt32(stream.GetProperty("Length").GetValue(buffer));
        if(length<=0||length>4096)throw new InvalidOperationException();
        var reader=Type.GetType("Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType=WindowsRuntime",true);
        var instance=reader.GetMethod("FromBuffer").Invoke(null,new object[]{buffer});
        using((IDisposable)instance){
            var raw=new byte[length];
            reader.GetMethod("ReadBytes").Invoke(instance,new object[]{raw});
            return raw;
        }
    }
    internal static string Identifier(string origin){
        byte[] raw=null;
        try{
            raw=WindowsDevice();
            var scope=Encoding.UTF8.GetBytes("HoneyClit/Device/1\n"+origin+"\n");
            using(var sha=SHA256.Create()){
                sha.TransformBlock(scope,0,scope.Length,scope,0);
                sha.TransformBlock(raw,0,raw.Length,null,0);
                sha.TransformFinalBlock(new byte[0],0,0);
                return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
            }
        }catch(Exception){throw new FeedException("deviceUnavailable");}
        finally{if(raw!=null)Array.Clear(raw,0,raw.Length);}
    }
    static bool Flag(HttpResponseMessage response,string key){
        IEnumerable<string> values;
        if(!response.Headers.TryGetValues(key,out values)&&
           (response.Content==null||!response.Content.Headers.TryGetValues(key,out values)))return false;
        foreach(var value in values)
            if(string.Equals(value.Trim(),"true",StringComparison.OrdinalIgnoreCase)||value.Trim()=="1")return true;
        return false;
    }
    internal static bool Active(HttpResponseMessage response){return Flag(response,"x-hwid-active");}
    internal static void Check(HttpResponseMessage response,string origin,bool sent){
        if(Flag(response,"x-hwid-max-devices-reached"))
            throw new FeedException("deviceLimit");
        // Some panels set the legacy limit flag on a missing-ID response too.
        // Prefer the specific reason and leave device consent to the caller.
        if(Flag(response,"x-hwid-not-supported"))
            throw new FeedException(sent?"deviceRejected":"deviceRequired",origin);
        if(Flag(response,"x-hwid-limit"))throw new FeedException("deviceLimit");
    }
}
