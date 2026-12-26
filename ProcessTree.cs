using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class ProcessTree {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Entry {
  public uint Size,Usage,Id;
  public UIntPtr Heap;
  public uint Module,Threads,Parent;
  public int Priority;
  public uint Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
 }
 [DllImport("kernel32.dll")] static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags,uint id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(SafeFileHandle h,ref Entry e);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(SafeFileHandle h,ref Entry e);
 internal static Dictionary<int,int> Parents(){
  var map=new Dictionary<int,int>();
  using(var h=CreateToolhelp32Snapshot(2,0)){
   var e=new Entry{Size=(uint)Marshal.SizeOf(typeof(Entry))};
   if(!h.IsInvalid&&Process32First(h,ref e))do{map[(int)e.Id]=(int)e.Parent;}while(Process32Next(h,ref e));
  }
  return map;
 }
}
