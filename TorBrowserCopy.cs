using System;
using System.IO;
using System.Linq;
using System.Threading;

// An ALE application filter covers *every* process with that image path.
// A second profile alone therefore cannot isolate an already running Firefox.
// Only stage known machine-wide installations, never a user's profile or an
// arbitrary folder containing a file named zen.exe.
static class TorBrowserCopy
{
    internal static bool CanStage(string path){
        if(!TorPrograms.Mozilla(path)||!TorPrograms.Supported(path))return false;
        foreach(var special in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
            string root=Environment.GetFolderPath(special);
            if(string.IsNullOrEmpty(root))continue;
            foreach(string relative in new[]{@"Zen Browser\zen.exe",@"Zen\zen.exe",@"Mozilla Firefox\firefox.exe",@"LibreWolf\librewolf.exe"})
                if(string.Equals(Path.Combine(root,relative),path,StringComparison.OrdinalIgnoreCase))
                    return File.Exists(Path.Combine(Path.GetDirectoryName(path),"xul.dll"));
        }
        return false;
    }
    internal static string Stage(string path,string folder,CancellationToken cancel){
        if(!CanStage(path))throw new InvalidOperationException("torInUse");
        try{
            string runtime=Path.Combine(folder,"runtime");
            long budget=900L*1024*1024;
            int remaining=2500;
            Copy(new DirectoryInfo(Path.GetDirectoryName(path)),runtime,0,ref budget,ref remaining,cancel);
            string image=Path.Combine(runtime,Path.GetFileName(path));
            if(!TorPrograms.Supported(image))throw new IOException();
            return image;
        }catch(IOException){throw new InvalidOperationException("torCopyFailed");}
        catch(UnauthorizedAccessException){throw new InvalidOperationException("torCopyFailed");}
    }
    static void Copy(DirectoryInfo source,string target,int depth,ref long budget,ref int remaining,CancellationToken cancel){
        if(depth>10||(source.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
        TorBundle.PrivateDirectory(target);
        foreach(var entry in source.EnumerateFileSystemInfos()){
            cancel.ThrowIfCancellationRequested();
            if(--remaining<0||(entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
            string output=Path.Combine(target,entry.Name);
            var sub=entry as DirectoryInfo;
            if(sub!=null){
                if(depth==0&&!new[]{"browser","defaults","fonts","gmp-clearkey","distribution"}.Contains(sub.Name,StringComparer.OrdinalIgnoreCase))continue;
                Copy(sub,output,depth+1,ref budget,ref remaining,cancel);
            }else{
                var file=(FileInfo)entry;
                if(depth==0&&file.Extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)&&
                   !TorPrograms.Mozilla(file.Name)&&!file.Name.Equals("plugin-container.exe",StringComparison.OrdinalIgnoreCase))continue;
                if((budget-=file.Length)<0)throw new IOException();
                file.CopyTo(output,false);
                File.SetAttributes(output,FileAttributes.Normal);
            }
        }
    }
}
