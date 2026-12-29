using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private ShapeshifterRole? extendedShiftRole;
    private float shiftRestoreDue=-1;
    [HideFromIl2Cpp]
    internal bool OwnExtendedRole(RoleBehaviour role,AdvancedFeature feature)
    {var p=PlayerControl.LocalPlayer;var c=AmongUsClient.Instance;return Opt(feature)&&role&&OwnRound(p)&&c&&(c.AmHost||c.NetworkMode==NetworkModes.FreePlay)&&role.Player==p&&p.Data?.IsDead==false&&p.Data.Role?.Pointer==role.Pointer;}
    [HideFromIl2Cpp]
    internal void CaptureOwnShiftCooldown(ShapeshifterRole role)
    {
        if(!OwnExtendedRole(role,AdvancedFeature.ShiftCooldown))return;
        extendedShiftRole=role;
        // Keep a copy of the native expiry for a clean disable/role-change
        // restore, while leaving 70% of its remaining time in the game timer.
        shiftRestoreDue=Time.unscaledTime+Mathf.Max(0,role.cooldownSecondsRemaining);
        role.cooldownSecondsRemaining=Mathf.Max(0,role.cooldownSecondsRemaining)*.70f;
    }
    private void MaintainShiftCooldown()
    {
        var role=PlayerControl.LocalPlayer?.Data?.Role?.TryCast<ShapeshifterRole>();
        if(role&&OwnExtendedRole(role!,AdvancedFeature.ShiftCooldown))
        {
            if(extendedShiftRole!=role)CaptureOwnShiftCooldown(role!);
        }else if(extendedShiftRole)
        {
            var prior=extendedShiftRole!;extendedShiftRole=null;
            var p=PlayerControl.LocalPlayer;
            if(prior&&p&&p!.Data?.Role?.Pointer==prior!.Pointer&&shiftRestoreDue>=0)prior!.cooldownSecondsRemaining=Mathf.Max(0,shiftRestoreDue-Time.unscaledTime);
            shiftRestoreDue=-1;
        }
    }
    [HideFromIl2Cpp]
    internal PlayerControl? GuardianCrewTarget(GuardianAngelRole role,PlayerControl? native)
    {
        if(!Opt(AdvancedFeature.AngelCrewOnly)||!role||role.Player!=PlayerControl.LocalPlayer||!ShipStatus.Instance||IntroCutscene.Instance)return native;
        if(native&&native!.Data?.Role?.IsImpostor==false)return native;
        foreach(var target in role.GetPlayersInAbilityRangeSorted(PlayerControl.AllPlayerControls))
            if(target&&target.Data!=null&&!target.Data.IsDead&&!target.Data.Disconnected&&target.Data.Role?.IsImpostor==false&&role.IsValidTarget(target.Data))return target;
        return null;
    }
    private void ResetAdvancedRuntime()
    {
        ResetNetworkConcealment();RestoreSharedViperTiming();
        RestoreTransitTimers(true);RestorePhantomCooldown();nextInvisibilityKey=0;
        RestoreFrameRate();RestoreNoGameEnd();RestoreEmergencyQuota();RestoreVirtualProtection();ClearModerationState();ResetShipControls();RestoreChatBox();
        var role=extendedShiftRole;extendedShiftRole=null;
        if(role&&PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.Data?.Role?.Pointer==role!.Pointer&&shiftRestoreDue>=0)
            role.cooldownSecondsRemaining=Mathf.Max(0,shiftRestoreDue-Time.unscaledTime);
        shiftRestoreDue=-1;
    }
}
[HarmonyPatch(typeof(ShapeshifterRole),nameof(ShapeshifterRole.SetCooldown))]
internal static class OwnShiftCooldown
{private static void Postfix(ShapeshifterRole __instance)=>OrbitOverlay.Current?.CaptureOwnShiftCooldown(__instance);}
[HarmonyPatch(typeof(ShapeshifterRole),nameof(ShapeshifterRole.ShouldUpdateUnshiftTimer))]
internal static class OwnShiftDuration
{private static void Postfix(ShapeshifterRole __instance,ref bool __result){if(OrbitOverlay.Current?.OwnExtendedRole(__instance,AdvancedFeature.ShiftDuration)==true)__result=false;}}
[HarmonyPatch(typeof(GuardianAngelRole),nameof(GuardianAngelRole.FindClosestTarget))]
internal static class GuardianCrewOnly
{private static void Postfix(GuardianAngelRole __instance,ref PlayerControl __result){if(OrbitOverlay.Current is { } current)__result=current.GuardianCrewTarget(__instance,__result)!;}}
