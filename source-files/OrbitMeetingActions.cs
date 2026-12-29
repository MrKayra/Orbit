using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private KillButton? roamingKillButton;
    private bool killButtonWasActive;
    private float nextMeetingKillRequest;
    [HideFromIl2Cpp]
    internal bool MeetingKillEligible(PlayerControl actor,PlayerControl target,bool checkCooldown)
    {
        if(!actor||!target||actor.Data==null||target.Data==null)return false;
        var gm=GameManager.Instance;var options=gm?gm.LogicOptions:null;
        if(options==null)return false;
        var role=actor.Data.Role;var victimRole=target.Data.Role;
        var from=actor.GetTruePosition();var to=target.GetTruePosition();
        var targetEligible=target!=actor&&!target.Data.Disconnected&&victimRole?.CanBeKilled==true&&
            !(role?.IsImpostor==true&&victimRole.IsImpostor);
        var controlsBlocked=Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpenStopped;
        var hud=ExistingHud();
        controlsBlocked|=hud&&(hud.Chat&&hud.Chat.IsOpenOrOpening||hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy);
        return MeetingActionRules.CanKill(MeetingRoaming(),actor==PlayerControl.LocalPlayer,!actor.Data.IsDead,role?.CanUseKillButton==true,
            !target.Data.IsDead,targetEligible,
            actor.inVent||actor.walkingToVent||actor.onLadder||actor.inMovingPlat||actor.shapeshifting||actor.isKilling||actor.petting||actor.MyPhysics.DoingCustomAnimation,
            target.inVent||target.walkingToVent||target.onLadder||target.inMovingPlat||target.isKilling,controlsBlocked,
            checkCooldown?actor.killTimer:0,Vector2.Distance(from,to),OwnKillDistance(options),
            PhysicsHelpers.AnythingBetween(actor.Collider,from,to,Constants.ShipOnlyMask,false));
    }
    private void UpdateMeetingKillButton()
    {
        try
        {
            var player=PlayerControl.LocalPlayer;var hud=ExistingHud();
            if(!MeetingRoaming()||!player||!hud||!hud.KillButton||player.Data?.IsDead!=false||player.Data.Role?.CanUseKillButton!=true)
            {RestoreMeetingKillButton();return;}
            var button=hud.KillButton;
            if(roamingKillButton!=button){RestoreMeetingKillButton();roamingKillButton=button;killButtonWasActive=button.gameObject.activeSelf;}
            button.gameObject.SetActive(true);PlayerControl? nearest=null;var distance=float.MaxValue;
            var players=PlayerControl.AllPlayerControls;
            for(var i=0;i<players.Count&&i<64;i++)
            {
                var target=players[i];if(!target||!MeetingKillEligible(player,target,false))continue;
                var candidate=Vector2.Distance(player.GetTruePosition(),target.GetTruePosition());if(candidate<distance){nearest=target;distance=candidate;}
            }
            button.SetTarget(nearest);
        }
        catch(Exception ex){RestoreMeetingKillButton();FeatureError("Meeting kill controls",ex);}
    }
    private void RestoreMeetingKillButton()
    {
        if(roamingKillButton)
        {
            var player=PlayerControl.LocalPlayer;
            roamingKillButton!.SetTarget(null);
            roamingKillButton.gameObject.SetActive(killButtonWasActive||!MeetingHud.Instance&&SessionAllowed()&&player.Data?.Role?.CanUseKillButton==true);
        }
        roamingKillButton=null;nextMeetingKillRequest=0;
    }
    [HideFromIl2Cpp]
    internal bool TryMeetingKill(PlayerControl? target)
    {
        if(!MeetingRoaming())return false;
        if(BlocksGameClick())return true;
        try
        {
            var player=PlayerControl.LocalPlayer;
            if(!target||!player||!MeetingKillEligible(player,target!,true))
            {notice="Meeting kills need a ready killing role and an eligible nearby target.";return true;}
            if(Time.unscaledTime<nextMeetingKillRequest)return true;
            nextMeetingKillRequest=Time.unscaledTime+.8f;
            player.CmdCheckMurder(target!);
            notice=AmongUsClient.Instance.AmHost?"Meeting kill submitted to native host validation.":"Meeting kill requested. The remote host may reject it while voting is active.";
        }
        catch(Exception ex){FeatureError("Meeting kill",ex);}
        return true;
    }
    [HideFromIl2Cpp]
    internal static void BeginMeetingMurderCheck(PlayerControl actor,PlayerControl target,bool requireHost,out MeetingHud? meeting)
    {
        meeting=null;var current=Current;
        if(current==null||requireHost&&(!AmongUsClient.Instance||!AmongUsClient.Instance.AmHost)||!current.MeetingKillEligible(actor,target,true))return;
        // The local meeting presentation is already dismissed. Remove only the
        // synchronous local presence guard during this one native validation call.
        // Native role, protection, range, cooldown and host validation still run.
        meeting=MeetingHud.Instance;MeetingHud.Instance=null;
    }
    [HideFromIl2Cpp]
    internal static void EndMeetingMurderCheck(MeetingHud? meeting)
    {if(meeting&&!MeetingHud.Instance)MeetingHud.Instance=meeting!;}
}

[HarmonyPatch(typeof(KillButton),nameof(KillButton.DoClick))]
internal static class RoamingKillClick
{
    private static bool Prefix(KillButton __instance)=>OrbitOverlay.Current?.TryMeetingKill(__instance.currentTarget)!=true;
}
[HarmonyPatch(typeof(KillButton),nameof(KillButton.CheckClick))]
internal static class RoamingKillCheckClick
{
    private static bool Prefix(PlayerControl __0)=>OrbitOverlay.Current?.TryMeetingKill(__0)!=true;
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CmdCheckMurder))]
internal static class LocalRoamingKillRequest
{
    private static void Prefix(PlayerControl __instance,PlayerControl __0,out MeetingHud? __state)
        =>OrbitOverlay.BeginMeetingMurderCheck(__instance,__0,false,out __state);
    private static Exception? Finalizer(Exception? __exception,MeetingHud? __state)
    {OrbitOverlay.EndMeetingMurderCheck(__state);return __exception;}
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CheckMurder))]
internal static class HostRoamingKillValidation
{
    private static void Prefix(PlayerControl __instance,PlayerControl __0,out MeetingHud? __state)
        =>OrbitOverlay.BeginMeetingMurderCheck(__instance,__0,true,out __state);
    private static Exception? Finalizer(Exception? __exception,MeetingHud? __state)
    {OrbitOverlay.EndMeetingMurderCheck(__state);return __exception;}
}
