using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private enum ActionKey {Menu,VentEject,KillSelf,CloseMeeting,Invisibility,PauseFeatures,FreeCamera,FollowCamera,ReturnCamera,PictureInPicture,UseVent,WhisperMode}
    internal static readonly string[] BindingNames={"OpenMenu","VentEject","KillSelf","CloseMeeting","Invisibility","PauseFeatures","FreeCamera","FollowCamera","ReturnCamera","PictureInPicture","UseVent","WhisperMode"};
    internal static readonly string[] DefaultBindings={"F1","None","None","None","None","None","None","None","None","None","V","None"};
    private readonly string[] bindingLabels={"Toggle Menu","Eject Vent Occupants","Kill Yourself","Toggle Meeting View","Invisibility","Pause Features","Free Camera","Follow Camera","Return Camera","Picture-in-Picture","Enter/Exit Vent","Toggle Whisper Mode"};
    private readonly KeyCode[] bindingKeys=new KeyCode[BindingNames.Length];
    private readonly int[] bindingMods=new int[BindingNames.Length];
    private int recordingKey=-1;
    private static int InputModifiers()=>
        ((Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))?1:0)|
        ((Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt))?2:0)|
        ((Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))?4:0);
    private void LoadBindings()
    {
        for(int i=0;i<bindingKeys.Length;i++)
        {
            var parts=Plugin.Instance.Keys[i].Value.Split('+');var mods=0;
            foreach(var part in parts.Take(parts.Length-1))
            {if(part.Equals("Ctrl",StringComparison.OrdinalIgnoreCase))mods|=1;else if(part.Equals("Alt",StringComparison.OrdinalIgnoreCase))mods|=2;else if(part.Equals("Shift",StringComparison.OrdinalIgnoreCase))mods|=4;}
            if(!Enum.TryParse<KeyCode>(parts[^1],true,out var key) || key==KeyCode.Escape)
            {Enum.TryParse(DefaultBindings[i],out key);mods=0;}
            bindingKeys[i]=key;bindingMods[i]=mods;
        }
    }
    [HideFromIl2Cpp]
    private bool Shortcut(ActionKey action)
    {
        var i=(int)action;
        return recordingKey<0 && !(Open && focusedInput>=0) && (action==ActionKey.Menu||!NativeChatTyping()) && bindingKeys[i]!=KeyCode.None &&
            InputModifiers()==bindingMods[i] && Input.GetKeyDown(bindingKeys[i]);
    }
    private string KeyText(int i)=>bindingKeys[i]==KeyCode.None?"Unbound":
        ((bindingMods[i]&1)!=0?"Ctrl+":"")+((bindingMods[i]&2)!=0?"Alt+":"")+((bindingMods[i]&4)!=0?"Shift+":"")+bindingKeys[i];
    private void HandleShortcuts()
    {
        // Recovery is always available even if a saved shortcut becomes inconvenient.
        if(Input.GetKeyDown(KeyCode.F1) && InputModifiers()==5)
        {ResetBindings();Open=true;focusedInput=-1;notice="Default keys restored. Menu opened.";return;}
        if(recordingKey>=0)
        {return;}
        if(Shortcut(ActionKey.Menu)){Open=!Open;if(Open)DefocusNativeChat();DismissInfo();dragging=false;resizeEdges=0;focusedInput=-1;}
        if(Open&&updateOpen){if(Input.GetKeyDown(KeyCode.Escape))updateOpen=false;return;}
        if(Open&&editingNav&&Input.GetKeyDown(KeyCode.Escape)){editingNav=false;navScroll=Vector2.zero;return;}
        if(Shortcut(ActionKey.PauseFeatures))ToggleFeaturePause();
        if(featuresPaused){if(Open&&Input.GetKeyDown(KeyCode.Escape)){Open=false;dragging=false;resizeEdges=0;focusedInput=-1;}return;}
        if(Shortcut(ActionKey.FreeCamera))SetFreeCamera(!freeCamera);
        if(Shortcut(ActionKey.FollowCamera))ToggleFollowCamera();
        if(Shortcut(ActionKey.ReturnCamera))ReturnCameraToSelf();
        if(Shortcut(ActionKey.PictureInPicture))TogglePictureInPicture();
        if(Shortcut(ActionKey.UseVent))UseVentByKey();
        if(Shortcut(ActionKey.WhisperMode))SetWhisperMode(!whisperEnabled);
        if(Shortcut(ActionKey.VentEject))EjectNearbyVentByKey();
        if(Shortcut(ActionKey.KillSelf))KillSelf();
        if(Shortcut(ActionKey.Invisibility))ToggleInvisibility();
        if(Shortcut(ActionKey.CloseMeeting))
        {if(MeetingHud.Instance){meetingRoam=!meetingRoam;ExplainAction(meetingRoam?"Meeting hidden locally; roam enabled.":"Meeting restored locally.");}else ExplainAction("Close meeting: no active meeting.");}
        if(Open && Input.GetKeyDown(KeyCode.Escape)){if(DismissInfo())return;Open=false;dragging=false;resizeEdges=0;focusedInput=-1;}
    }
    private void RecordShortcut()
    {
        if(recordingKey<0)return;
        var e=Event.current;
        if(e.type!=EventType.KeyDown)return;
        var key=e.keyCode;
        if(key is KeyCode.None or KeyCode.LeftControl or KeyCode.RightControl or KeyCode.LeftAlt or KeyCode.RightAlt or KeyCode.LeftShift or KeyCode.RightShift)return;
        if(key==KeyCode.Escape||key==KeyCode.Backspace){SaveRecordedShortcut(KeyCode.None,0);e.Use();return;}
        var mods=(e.control?1:0)|(e.alt?2:0)|(e.shift?4:0);
        if(key==KeyCode.Backspace){key=KeyCode.None;mods=0;}
        if((key==KeyCode.F1 && mods==5))
        {notice="Ctrl+Shift+F1 is reserved for recovery.";e.Use();return;}
        for(int i=0;i<bindingKeys.Length;i++)if(i!=recordingKey && key!=KeyCode.None && bindingKeys[i]==key && bindingMods[i]==mods)
        {notice="Already assigned to "+bindingLabels[i]+". Choose a different shortcut.";e.Use();return;}
        SaveRecordedShortcut(key,mods);e.Use();
    }
    private void SaveRecordedShortcut(KeyCode key,int mods)
    {
        bindingKeys[recordingKey]=key;bindingMods[recordingKey]=mods;
        Plugin.Instance.Keys[recordingKey].Value=key==KeyCode.None?"None":KeyText(recordingKey);
        Plugin.Instance.Config.Save();notice=bindingLabels[recordingKey]+" shortcut saved.";recordingKey=-1;
    }
    private void ResetBindings()
    {
        recordingKey=-1;
        for(int i=0;i<DefaultBindings.Length;i++)Plugin.Instance.Keys[i].Value=DefaultBindings[i];
        LoadBindings();Plugin.Instance.Config.Save();
    }
    private void BindingPanel(float start)
    {
        for(var i=0;i<bindingLabels.Length;i++)
        {
            var y=start+i*46;var w=Mathf.Min(115,contentWidth*.38f);
            GUI.Label(new Rect(2,y+7,contentWidth-w-34,31),bindingLabels[i],text);
            if(Button(contentWidth-w-26,y+5,w,recordingKey==i?"Press a key…":KeyText(i),recordingKey==i)){recordingKey=i;focusedInput=-1;notice="Press a key or modifier combination. Escape or Backspace clears the shortcut.";}
            InfoButton(new Rect(contentWidth-20,y+8,20,20),bindingLabels[i],"Press a key or Ctrl/Alt/Shift combination. Escape or Backspace clears any shortcut, including the menu. Ctrl+Shift+F1 restores defaults. Actions retain their native role, proximity and host checks.");
        }
    }
    private float ShortcutPreferences(){BindingPanel(0);return bindingLabels.Length*46;}
}
