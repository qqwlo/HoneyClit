using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

// Subscription links and client configurations can contain several lines.
// Keep paste support without putting their contents into the UI Automation value.
sealed class PrivateInput : TextBox
{
    sealed class InputPeer : FrameworkElementAutomationPeer
    {
        internal InputPeer(PrivateInput box):base(box){}
        protected override bool IsPasswordCore(){return true;}
        protected override AutomationControlType GetAutomationControlTypeCore(){return AutomationControlType.Edit;}
        protected override string GetClassNameCore(){return "PrivateInput";}
    }
    protected override AutomationPeer OnCreateAutomationPeer(){return new InputPeer(this);}
    internal bool Revealed{get;private set;}
    internal Action Changed;
    internal void Reveal(bool show){
        if(Revealed==show)return;
        Revealed=show;
        if(!show)Select(Text.Length,0);
        if(Changed!=null)Changed();
    }
    internal void Conceal(){Reveal(false);}
    internal PrivateInput(){
        Style=(Style)Application.Current.FindResource(typeof(TextBox));
        MaxLength=1500000;AcceptsReturn=true;Height=94;FontFamily=Design.Face;FontSize=14;
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto;VerticalContentAlignment=VerticalAlignment.Top;
        Padding=new Thickness(12,9,82,9);TextWrapping=TextWrapping.Wrap;
        IsUndoEnabled=false;SpellCheck.IsEnabled=false;AllowDrop=false;
        DataObject.AddCopyingHandler(this,(o,e)=>{if(!Revealed)e.CancelCommand();});
        CommandManager.AddPreviewExecutedHandler(this,(o,e)=>{
            if(!Revealed&&(e.Command==ApplicationCommands.Copy||e.Command==ApplicationCommands.Cut))e.Handled=true;
        });
        TextChanged+=(o,e)=>{
            if(Text.Length==0)Revealed=false;
            if(Changed!=null)Changed();
        };
    }
}

partial class Shell
{
    Grid PrivateInputField(PrivateInput box){
        var host=new Grid();
        AutomationProperties.SetName(box,T("pasteHint"));
        At(host,box);
        var hint=After(Icons.Make("lock",17,"Muted"),Txt(T("inputHidden"),13,"Muted"),8);
        hint.HorizontalAlignment=HorizontalAlignment.Left;
        var mask=At(host,Surface(hint,15,12,"Field","Line"));
        mask.IsHitTestVisible=false;
        var reveal=IconBtn("eye",T("showInput"),()=>{box.Reveal(!box.Revealed);box.Focus();},30,17);
        var clear=IconBtn("close",T("clear"),()=>{box.Clear();box.Focus();},30,15);
        var tools=At(host,Gap(H(reveal,clear),0,6,14));
        tools.HorizontalAlignment=HorizontalAlignment.Right;tools.VerticalAlignment=VerticalAlignment.Top;
        bool? shown=null;
        box.Changed=()=>{
            bool filled=box.Text.Length>0,hidden=filled&&!box.Revealed;
            box.Opacity=hidden?0:1;
            ShowIf(mask,hidden);ShowIf(tools,filled);
            if(shown==box.Revealed)return;
            shown=box.Revealed;
            string label=T(box.Revealed?"hideInput":"showInput");
            AutomationProperties.SetName(reveal,label);reveal.ToolTip=label;
            reveal.Content=Icons.Make(box.Revealed?"eyeOff":"eye",17);
        };
        box.IsKeyboardFocusedChanged+=(o,e)=>mask.BorderBrush=Ink(box.IsKeyboardFocused?"Accent":"Line");
        box.Changed();
        return host;
    }
}
