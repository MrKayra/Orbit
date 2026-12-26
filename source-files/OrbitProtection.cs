using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool immortality;
    [HideFromIl2Cpp]
    internal bool OwnImmortality(PlayerControl target,bool validKill)
    {
        var client=AmongUsClient.Instance;
        return !failed&&SessionScope()&&target&&target.Data!=null&&ProtectionRules.BlockKill(immortality&&target==PlayerControl.LocalPlayer||PeerHasFlag(target,8),
            client&&client.AmHost,client&&client.IsGameStarted,NormalRoleMode(),target==PlayerControl.LocalPlayer||PeerHasFlag(target,8),
            !target.Data.IsDead&&!target.Data.Disconnected,target.Data.Role!=null,(bool)IntroCutscene.Instance,validKill);
    }
    [HideFromIl2Cpp]
    internal bool RevealProtectionFor(PlayerControl target)
        =>showProtections&&SessionScope()||OwnImmortality(target,true);
}

// CheckMurder is the native host request entry point. Mirror its eligibility
// checks before returning a protected result; retain RpcMurderPlayer as a
// fallback for other native host decision paths.
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CheckMurder))]
internal static class NativeOwnProtectionRequest
{
    private static bool Prefix(PlayerControl __instance,PlayerControl __0)
    {
        if(OrbitOverlay.Current?.OwnImmortality(__0,true)!=true)return true;
        var client=AmongUsClient.Instance;
        var killer=__instance.Data;
        var physics=__0.MyPhysics;
        if(!ProtectionRules.ValidRequest(client&&!client.IsGameOver,killer!=null&&!killer.IsDead&&!killer.Disconnected,
            killer?.Role?.IsImpostor==true,!MeetingHud.Instance,!__0.inVent&&!__0.onLadder&&!__0.inMovingPlat,
            physics&&physics.Animations&&!physics.Animations.IsPlayingEnterVentAnimation()&&!physics.Animations.IsPlayingAnyLadderAnimation()))return true;
        __instance.isKilling=false;
        NativeOwnImmortality.SendProtected(__instance,__0);
        return false;
    }
}

// Only replace a successful host decision after the original CheckMurder has
// validated it. Failed requests, other victims and non-host clients pass through.
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.RpcMurderPlayer))]
internal static class NativeOwnImmortality
{
    private static bool Prefix(PlayerControl __instance,PlayerControl __0,bool __1)
    {
        if(OrbitOverlay.Current?.OwnImmortality(__0,__1)!=true)return true;
        SendProtected(__instance,__0);
        return false;
    }
    internal static void SendProtected(PlayerControl killer,PlayerControl target)
    {
        var client=AmongUsClient.Instance;
        var flags=MurderResultFlags.FailedProtected|MurderResultFlags.DecisionByHost;
        // Same local-first order and reliable payload as the native method.
        // Explicit FailedProtected does not require a guardian ID or timer.
        if(client.AmClient)killer.MurderPlayer(target,flags);
        var writer=client.StartRpcImmediately(killer.NetId,(byte)RpcCalls.MurderPlayer,SendOption.Reliable,-1);
        writer.WriteNetObject(target);writer.Write((int)flags);client.FinishRpcImmediately(writer);
    }
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.MurderPlayer))]
internal static class RevealReceivedProtectionBreak
{
    private static void Prefix(PlayerControl __instance,PlayerControl __0,MurderResultFlags __1,out bool __state)
    {
        var local=PlayerControl.LocalPlayer;
        __state=__0&&ProtectionRules.NeedsLocalEffect(OrbitOverlay.Current?.RevealProtectionFor(__0)==true,
            ProtectionRules.ProtectedResult((int)__1,__0.protectedByGuardianId),__instance.AmOwner,
            local&&local.Data?.Role?.Role==RoleTypes.GuardianAngel);
    }
    private static void Postfix(PlayerControl __0,bool __state)
    {
        // The native protected branch plays the effect only for the killer and
        // guardian viewer. Fill that presentation gap without changing its result.
        if(__state&&__0&&__0.Data?.IsDead==false)__0.ShowFailedMurder();
    }
}

[HarmonyPatch(typeof(RoleEffectAnimation),nameof(RoleEffectAnimation.Play))]
internal static class RevealStartedGuardianEffect
{
    private static void Postfix(RoleEffectAnimation __instance,PlayerControl __0,float __4)
    {
        var overlay=OrbitOverlay.Current;
        if(overlay==null||!__instance||!__0)return;
        if(__instance.effectType==RoleEffectAnimation.EffectType.ProtectLoop)
            overlay.RecordShield(__0,__4);
        overlay.RevealNativeProtection(__instance,__0);
    }
}
