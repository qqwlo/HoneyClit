using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Windows Filtering Platform, x64 FWPM_SESSION0 and FWPM_FILTER0 (Windows SDK).
// Block rules are scoped to one executable and expire with the dynamic session.
// No persistent firewall rules, routes, drivers or adapter changes.
sealed class TorFirewall:IDisposable
{
    const string Library="fwpuclnt.dll";
    const uint Dynamic=1,Block=0x1001,NotEqual=10,UInt8=1,UInt16=2,UInt32=3,Blob=12;
    static readonly Guid V4=new Guid("c38d57d1-05a7-4c33-904f-7fbceee60e82");
    static readonly Guid V6=new Guid("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");
    static readonly Guid Universal=new Guid("eebecc03-ced4-4380-819a-2734397b2b74");
    static readonly Guid AppId=new Guid("d78e1e87-8644-4ea5-9437-d809ecefc971");
    static readonly Guid Address=new Guid("b235ae9a-1d64-49b8-a44c-5ff3d9095045");
    static readonly Guid Port=new Guid("c35a604d-d22b-4e1a-91b4-68f674ee674b");
    static readonly Guid Protocol=new Guid("3971ef2b-623e-4f9a-8cb1-6e79b806b9a7");

    [StructLayout(LayoutKind.Sequential)] struct Session {
        internal Guid key;
        internal IntPtr name,description;
        internal uint flags,timeout,pid;
        internal IntPtr sid,user;
        internal int kernel;
    }
    [StructLayout(LayoutKind.Sequential)] struct Value {
        internal uint type;
        internal IntPtr value;
    }
    [StructLayout(LayoutKind.Sequential)] struct Condition {
        internal Guid key;
        internal uint match;
        internal Value value;
        internal Condition(Guid field,uint matchType,uint type,IntPtr data){
            key=field;match=matchType;value=new Value{type=type,value=data};
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct Filter {
        internal Guid key;
        internal IntPtr name,description;
        internal uint flags;
        internal IntPtr provider;
        internal uint size;
        internal IntPtr data;
        internal Guid layer,sublayer;
        internal Value weight;
        internal uint count;
        internal IntPtr conditions;
        internal uint action;
        internal Guid actionKey;
        internal ulong context1,context2;
        internal IntPtr reserved;
        internal ulong id;
        internal Value effective;
    }

    [DllImport(Library)]static extern uint FwpmEngineOpen0(IntPtr server,uint auth,IntPtr identity,ref Session session,out IntPtr engine);
    [DllImport(Library)]static extern uint FwpmEngineClose0(IntPtr engine);
    [DllImport(Library)]static extern uint FwpmTransactionBegin0(IntPtr engine,uint flags);
    [DllImport(Library)]static extern uint FwpmTransactionCommit0(IntPtr engine);
    [DllImport(Library)]static extern uint FwpmTransactionAbort0(IntPtr engine);
    [DllImport(Library)]static extern uint FwpmGetAppIdFromFileName0([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr blob);
    [DllImport(Library)]static extern void FwpmFreeMemory0(ref IntPtr buffer);
    [DllImport(Library)]static extern uint FwpmFilterAdd0(IntPtr engine,ref Filter filter,IntPtr security,out ulong id);
    IntPtr engine;
    static void Check(uint status){if(status!=0)throw new Win32Exception(unchecked((int)status));}
    void Add(IntPtr name,Guid layer,params Condition[] conditions){
        var pinned=GCHandle.Alloc(conditions,GCHandleType.Pinned);
        try{
            var filter=new Filter{key=Guid.NewGuid(),name=name,layer=layer,sublayer=Universal,action=Block,
                count=(uint)conditions.Length,conditions=pinned.AddrOfPinnedObject()};
            ulong id;
            Check(FwpmFilterAdd0(engine,ref filter,IntPtr.Zero,out id));
        }finally{pinned.Free();}
    }

    internal TorFirewall(string executable,int port){
        if(IntPtr.Size!=8||port<1||port>65535)throw new ArgumentException();
        var name=Marshal.StringToHGlobalUni("Honey Clit · Tor");
        var session=new Session{flags=Dynamic,name=name,timeout=3000};
        IntPtr blob=IntPtr.Zero;
        try{
            Check(FwpmGetAppIdFromFileName0(executable,out blob));
            Check(FwpmEngineOpen0(IntPtr.Zero,10,IntPtr.Zero,ref session,out engine));
            Check(FwpmTransactionBegin0(engine,0));
            try{
                var app=new Condition(AppId,0,Blob,blob);
                // The only permitted socket is TCP to the reserved IPv4 loopback port.
                Add(name,V6,app);
                Add(name,V4,app,new Condition(Address,NotEqual,UInt32,new IntPtr(0x7f000001)));
                Add(name,V4,app,new Condition(Port,NotEqual,UInt16,new IntPtr(port)));
                Add(name,V4,app,new Condition(Protocol,NotEqual,UInt8,new IntPtr(6)));
                Check(FwpmTransactionCommit0(engine));
            }catch{FwpmTransactionAbort0(engine);throw;}
        }catch{Dispose();throw;}
        finally{
            if(blob!=IntPtr.Zero)FwpmFreeMemory0(ref blob);
            Marshal.FreeHGlobal(name);
        }
    }
    public void Dispose(){
        if(engine==IntPtr.Zero)return;
        FwpmEngineClose0(engine);engine=IntPtr.Zero;
    }
}
