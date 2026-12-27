using System;
using System.Diagnostics;
using System.Windows;
using System.Threading.Tasks;
partial class Shell {
 bool checkingRelease;
 bool updatePending;
 internal bool RestartForUpdate {get;private set;}
 void ShowPendingUpdate(){
  if(!updatePending||closing||dialogOpen||historyPending||!IsVisible||WindowState==WindowState.Minimized)return;
  updatePending=false;
  if(Updates.Ready&&Updates.VerifiedTag!=null)ShowUpdateDialog(Updates.VerifiedTag);
 }
 void ShowUpdateDialog(string tag){
  var url=Updates.ReleaseUrl(tag);
  string version=tag.Substring(1).Replace("-beta"," beta");
  var link=Link(T("updateGithub"),()=>{
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch{Notify(T("updateLinkError"),true);}
  });
  link.ToolTip=url;
  link.HorizontalAlignment=HorizontalAlignment.Left;
  var ok=Btn(T("updateOK"),()=>Dismiss());
  var restartButton=Btn(T("updateRestart"),()=>{
   if(isolated||closing||RestartForUpdate)return;
   if(Busy||serviceBusy||flowTesting||updating||registering||Testing){Notify(T("busy"),true);return;}
   if(!Updates.Ready||tag!=Updates.VerifiedTag){Dismiss();Notify(T("updateFailed"),true);return;}
   RestartForUpdate=true;
   Dismiss(false);
   Quit();
  },null,"Primary");
  var buttons=H(Gap(ok,0,0,10),restartButton);
  buttons.HorizontalAlignment=HorizontalAlignment.Center;
  OpenDialog(T("updateAvailable",version),V(Detail(T("updateLater",Environment.NewLine)),Gap(link,0,9)),560,ok,buttons,()=>{
   workspace.Effect=null;historyBlur=null;historyClosing=false;
  });
  BlurWorkspace();
 }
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
   if(ready){updatePending=true;ShowPendingUpdate();}
   else if(manual)Notify(T(updateStatus));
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
