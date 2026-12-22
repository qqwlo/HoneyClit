using System;
using System.Threading.Tasks;
partial class Shell {
 bool checkingRelease;
 string updateStatus;
 async void CheckRelease(bool manual){
  if(isolated||closing||checkingRelease)return;
  checkingRelease=true;
  if(manual&&page==Settings)RefreshPage();
  try{
   bool ready=await Task.Run(()=>Updates.Download(lifetime.Token));
   if(closing)return;
   if(!manual&&!s.AppUpdates){Updates.Discard();return;}
   updateStatus=ready?"updateReady":"updateCurrent";
   if(manual||ready)Notify(T(updateStatus));
  }catch(Exception){updateStatus="updateFailed";if(manual&&!closing)Notify(T(updateStatus),true);}
  finally{checkingRelease=false;if(!closing&&page==Settings&&(manual||Updates.Ready))RefreshPage();}
 }
 async void UpdateLoop(){
  if(isolated)return;
  try{
   if(Updates.Failed)Notify(T("updateFailed"),true);
   await Task.Delay(15000,lifetime.Token);
   while(!closing){
    if(s.AppUpdates&&!Updates.Ready)CheckRelease(false);
    await Task.Delay(TimeSpan.FromHours(6),lifetime.Token);
   }
  }catch(OperationCanceledException){}
 }
}
