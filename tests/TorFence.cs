using System;
using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Security.Principal;

class TorFence
{
    static int Port(TcpListener server){return ((IPEndPoint)server.LocalEndpoint).Port;}
    static bool Connect(TcpListener server){
        var addr=(IPEndPoint)server.LocalEndpoint;
        try{
            using(var socket=new TcpClient(addr.AddressFamily)){
                socket.Connect(addr);
                using(var accepted=server.AcceptTcpClient())return true;
            }
        }catch(SocketException ex){if(ex.SocketErrorCode!=SocketError.AccessDenied)throw;return false;}
    }
    static bool Datagram(UdpClient receiver){
        try{
            using(var socket=new UdpClient(AddressFamily.InterNetwork)){
                socket.Send(new byte[]{1},1,(IPEndPoint)receiver.Client.LocalEndPoint);
                if(!receiver.Client.Poll(500000,SelectMode.SelectRead))return false;
                IPEndPoint source=null;
                return receiver.Receive(ref source).Length==1;
            }
        }catch(SocketException ex){if(ex.SocketErrorCode!=SocketError.AccessDenied)throw;return false;}
    }
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException(name);
        Console.WriteLine("OK "+name);
    }
    static int Main(){
        using(var user=WindowsIdentity.GetCurrent())
            if(!new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator)){Console.WriteLine("SKIP WFP requires elevation");return 0;}
        var allowed=new TcpListener(IPAddress.Loopback,0);
        var other=new TcpListener(IPAddress.Loopback,0);
        var ipv6=new TcpListener(IPAddress.IPv6Loopback,0);
        TcpListener alternate=null;
        try{
            allowed.Start();other.Start();ipv6.Start();
            alternate=new TcpListener(IPAddress.Parse("127.0.0.2"),Port(allowed));alternate.Start();
            using(var udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,Port(allowed)))){
                Check(Connect(allowed)&&Connect(other)&&Connect(alternate)&&Connect(ipv6)&&Datagram(udp),"fixtures reachable");
                using(var rules=new TorFirewall(App.Executable,Port(allowed))){
                    Check(Connect(allowed),"reserved endpoint reachable");
                    Check(!Connect(other),"alternate TCP blocked");
                    Check(!Connect(alternate),"same port at another address blocked");
                    Check(!Connect(ipv6),"IPv6 blocked");
                    Check(!Datagram(udp),"UDP on same port blocked");
                }
                Check(Connect(other)&&Connect(alternate)&&Connect(ipv6)&&Datagram(udp),"dynamic filters released");
            }
            return 0;
        }catch(Win32Exception error){Console.WriteLine("WFP "+error.NativeErrorCode.ToString("X8"));return 1;}
        catch(Exception error){Console.WriteLine(error.GetType().Name+" "+error.Message);return 1;}
        finally{allowed.Stop();other.Stop();ipv6.Stop();if(alternate!=null)alternate.Stop();}
    }
}
