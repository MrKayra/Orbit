using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool DeadHostVoteInput()
    {
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;var hud=ExistingHud();
        return MeetingControlInputRules.DeadHostInput(player&&player.Data?.IsDead==true,client&&(client.AmHost||client.NetworkMode==NetworkModes.FreePlay),
            CanChooseHostOutcome()&&!hostOutcomeSent,meetingVoteControls,OrbitOwnsPointer(),hud&&hud.Chat&&hud.Chat.IsOpenOrOpening);
    }
    [HideFromIl2Cpp]
    private void ToggleVoteLead(NativeVoteControls item)
    {
        if(!CanChooseHostOutcome()||hostOutcomeSent)return;
        var selected=hostLeadTarget==item.Id&&hostLeadNetId==item.Net;
        hostLeadTarget=selected?null:item.Id;hostLeadNetId=selected?0:item.Net;
        ExplainAction(selected?"Automatic winner cleared.":"Win if needed selected. Native voting still ends at its normal time.");
    }
    private void UpdateDeadHostVoteInput()
    {
        try
        {
            var mouse=Input.mousePosition;
            DispatchDeadHostVoteInput(new Vector2(mouse.x,Screen.height-mouse.y),Input.GetMouseButtonDown(0));
        }
        catch(Exception ex)
        {
            // Native rows can be destroyed during meeting transitions.
            ClearNativeMeetingControls();voteWidgetRetry=Time.unscaledTime+3;
            Plugin.Instance.Log.LogWarning("Dead meeting input: "+ex.Message);
        }
    }
    [HideFromIl2Cpp]
    private void DispatchDeadHostVoteInput(Vector2 pointer,bool pressed)
    {
        if(!DeadHostVoteInput()||MeetingRoaming()||ActiveNativeMenuCamera()||NotificationBlocksPointer())return;
        foreach(var item in nativeVoteControls.Values)
        {
            if(!item.Root||!item.Root.activeInHierarchy)continue;
            var target=item.Id==PlayerVoteArea.SkippedVote?null:FindHostPlayer(item.Id);
            if(item.Id!=PlayerVoteArea.SkippedVote&&(!target||target!.Data==null||target.Data.IsDead||target.Data.Disconnected||item.Row.AmDead))continue;
            for(var index=0;index<3;index++)
            {
                var image=index==0?item.MinusImage:index==1?item.PlusImage:item.LeadImage;
                if(!image||!image.enabled)continue;
                // Meeting rows can be rendered by the world camera or the UI
                // camera. The unrendered world projection is valid for math.
                var view=RenderingCamera(image.transform);if(!view)continue;
                var bounds=image.bounds;var lo=view!.WorldToScreenPoint(bounds.min);var hi=view.WorldToScreenPoint(bounds.max);
                if(lo.z<=0||hi.z<=0)continue;
                var center=(lo+hi)*.5f;
                var width=Mathf.Max(22,Mathf.Abs(hi.x-lo.x));var height=Mathf.Max(22,Mathf.Abs(hi.y-lo.y));
                var rect=new Rect(center.x-width*.5f,Screen.height-center.y-height*.5f,width,height);
                item.Hover[index]=rect.Contains(pointer);
                // Native ghost input can consume IMGUI events. Read one mouse
                // edge in Update; our PassiveButtons are disabled in this mode.
                if(!item.Hover[index]||!pressed)continue;
                item.PressedUntil[index]=Time.unscaledTime+.12f;
                if(index==2)ToggleVoteLead(item);else QueueMeetingVote(item.Id,item.Net,index==0?-1:1);
                return;
            }
        }
    }
}
