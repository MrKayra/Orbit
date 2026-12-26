using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool noKillCooldown,noSabotageCooldown,overlapSabotages,restoringCooldowns;
    private PlayerControl? cooldownPlayer;
    private float killRestoreDue=-1;
    internal bool KillCooldownOverride(PlayerControl player)
    {
        if(!noKillCooldown||failed||restoringCooldowns||!player)return false;
        var client=AmongUsClient.Instance;
        if(!client||(!client.AmHost&&client.NetworkMode!=NetworkModes.FreePlay))return false;
        return GameplayOverrideRules.Kill(noKillCooldown,player&&player==PlayerControl.LocalPlayer,SessionScope(),
            client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay),player&&player.Data?.Role!=null,player&&player.Data!=null&&!player.Data.IsDead,
            player&&player.Data?.Role!=null&&player.Data.Role.CanUseKillButton,(bool)IntroCutscene.Instance,restoringCooldowns);
    }
    [HideFromIl2Cpp]
    private float LobbyKillReduction()
    {
        var client=AmongUsClient.Instance;
        if(!noKillCooldown||failed||!client||!client.AmConnected||client.AmHost||
            client.NetworkMode==NetworkModes.FreePlay)return 0;
        var seconds=GameManager.Instance?.LogicOptions?.GetKillCooldown()??0;
        return float.IsFinite(seconds)&&seconds>0?seconds*.30f:0;
    }
    private bool ReducedKillCooldownReady(PlayerControl player)
    {
        var client=AmongUsClient.Instance;
        return noKillCooldown&&!KillCooldownOverride(player)&&client&&client.AmConnected&&!client.AmHost&&
            client.NetworkMode!=NetworkModes.FreePlay&&player&&player==PlayerControl.LocalPlayer&&player.killTimer<=LobbyKillReduction();
    }
    private SabotageSystemType? CurrentSabotageSystem()
    {
        var ship=ShipStatus.Instance;
        return ship&&ship.Systems!=null&&ship.Systems.ContainsKey(SystemTypes.Sabotage)?ship.Systems[SystemTypes.Sabotage].TryCast<SabotageSystemType>():null;
    }
    internal bool SabotageOverride()
    {
        if(failed||!(noSabotageCooldown||overlapSabotages))return false;
        var client=AmongUsClient.Instance;var player=PlayerControl.LocalPlayer;
        if(!player||player.Data==null||player.Data.IsDead)return false;
        return GameplayOverrideRules.Sabotage(noSabotageCooldown||overlapSabotages,SessionScope(),client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay),
            player&&player.Data?.Role!=null,(bool)IntroCutscene.Instance,(bool)MeetingHud.Instance);
    }
    [HideFromIl2Cpp]
    internal void CaptureKillCooldown(PlayerControl player,float requested)
    {cooldownPlayer=player;killRestoreDue=GameplayOverrideRules.CaptureDue(Time.unscaledTime,requested,killRestoreDue);}
    [HideFromIl2Cpp]
    internal bool BeginOwnSabotageRequest(SabotageSystemType system,PlayerControl player,out float originalTimer,out bool changed)
    {
        originalTimer=system.Timer;changed=false;
        var client=AmongUsClient.Instance;
        var delegated=PeerHasFlag(player,2);
        if(!delegated&&!HostToolsRules.BypassOwnSabotage(SabotageOverride(),player==PlayerControl.LocalPlayer,client&&client.AmHost))return true;
        if(system.AnyActive&&!(delegated?PeerHasFlag(player,4):overlapSabotages))return false;
        changed=true;system.Timer=0;return true;
    }
    internal bool OwnSabotageButton(InfectedOverlay overlay)
    {
        var player=PlayerControl.LocalPlayer;var system=overlay.sabSystem;
        return system is not null&&HostToolsRules.SabotageButton(SabotageOverride(),player&&player.Data?.IsDead==false,
            noSabotageCooldown,overlapSabotages,system.Timer,system.AnyActive,overlay.DoorsPreventingSabotage);
    }
    internal bool OwnSabotageShade()=>SabotageOverride()&&noSabotageCooldown&&
        (overlapSabotages||CurrentSabotageSystem()?.AnyActive==false);
    private void MaintainGameplayOverrides()
    {
        try{MaintainGameplayOverridesCore();}
        catch(Exception ex)
        {
            noKillCooldown=noSabotageCooldown=overlapSabotages=false;
            try{RestoreGameplayOverrides();}catch(Exception restore){Plugin.Instance.Log.LogWarning("Cooldown restore: "+restore.Message);}
            FeatureError("Cooldown controls",ex);
        }
    }
    private void MaintainGameplayOverridesCore()
    {
        var player=PlayerControl.LocalPlayer;
        if(KillCooldownOverride(player))
        {if(cooldownPlayer!=player)CaptureKillCooldown(player,player.killTimer);player.SetKillTimer(0);}
        else RestoreKillCooldown();
    }
    private void RestoreKillCooldown()
    {
        restoringCooldowns=true;
        try{if(cooldownPlayer&&killRestoreDue>=0)cooldownPlayer!.SetKillTimer(GameplayOverrideRules.RestoreTimer(cooldownPlayer.killTimer,killRestoreDue,Time.unscaledTime));}
        finally{restoringCooldowns=false;cooldownPlayer=null;killRestoreDue=-1;}
    }
    private void RestoreGameplayOverrides()=>RestoreKillCooldown();
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.SetKillTimer))]
internal static class NativeKillCooldownOverride
{
    private static void Prefix(PlayerControl __instance,ref float __0)
    {var orbit=OrbitOverlay.Current;if(orbit?.KillCooldownOverride(__instance)==true){orbit.CaptureKillCooldown(__instance,__0);__0=0;}}
}
[HarmonyPatch(typeof(SabotageSystemType),nameof(SabotageSystemType.UpdateSystem))]
internal static class NativeSabotageCooldownOverride
{
    internal readonly record struct State(float Timer,bool Changed);
    private static bool Prefix(SabotageSystemType __instance,PlayerControl __0,out State __state)
    {
        var prior=__instance.Timer;var changed=false;
        var allowed=OrbitOverlay.Current?.BeginOwnSabotageRequest(__instance,__0,out prior,out changed)??true;
        __state=new State(prior,changed);return allowed;
    }
    private static Exception? Finalizer(SabotageSystemType __instance,Exception? __exception,State __state)
    {
        // Successful activation leaves the native 30-second cooldown for all
        // other players. A rejected/failed own request restores the prior timer.
        if(__state.Changed)__instance.Timer=GameplayOverrideRules.RestoreTimer(__instance.Timer,__state.Timer,0);
        return __exception;
    }
}
[HarmonyPatch(typeof(InfectedOverlay),"get_CanUseSabotage")]
internal static class NativeOwnSabotageButton
{
    private static void Postfix(InfectedOverlay __instance,ref bool __result)
    {var current=OrbitOverlay.Current;if(current==null)return;if(current.SabotageOverride())__result=current.OwnSabotageButton(__instance);}
}
[HarmonyPatch(typeof(InfectedOverlay),nameof(InfectedOverlay.FixedUpdate))]
internal static class NativeOwnSabotageDisplay
{
    [ThreadStatic] internal static bool Active;
    private static void Prefix(out bool __state){__state=Active;Active=true;}
    private static Exception? Finalizer(Exception? __exception,bool __state){Active=__state;return __exception;}
}
[HarmonyPatch(typeof(SabotageSystemType),"get_PercentCool")]
internal static class NativeOwnSabotageShade
{
    private static void Postfix(ref float __result)
    {if(NativeOwnSabotageDisplay.Active&&OrbitOverlay.Current?.OwnSabotageShade()==true)__result=0;}
}
