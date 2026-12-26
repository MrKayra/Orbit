using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool infinitePhantom,instantShapeshift;
    private PhantomRole? heldPhantom;
    private float heldPhantomDuration,heldPhantomAt;

    [HideFromIl2Cpp]
    internal void BeforePhantomDuration(PhantomRole role)
    {
        try
        {
            if(!infinitePhantom){RestorePhantomDuration();return;}
            var player=PlayerControl.LocalPlayer;
            if(!role||role.Player!=player)return; // Remote Phantom updates must not release our held timer.
            var client=AmongUsClient.Instance;
            if(!infinitePhantom||failed||!ShipStatus.Instance||IntroCutscene.Instance||MeetingHud.Instance||
                !client||!client.IsGameStarted||!player||!player.roleAssigned||player.Data?.IsDead!=false||
                !role||role.Player!=player||player.Data.Role?.Pointer!=role.Pointer||!role.IsInvisible)
            {RestorePhantomDuration();return;}
            if(role.IsFading)return;
            if(heldPhantom!=role)
            {
                RestorePhantomDuration();heldPhantom=role;
                heldPhantomDuration=Mathf.Max(.05f,role.durationSecondsRemaining);heldPhantomAt=Time.unscaledTime;
            }
            role.durationSecondsRemaining=Mathf.Max(.5f,heldPhantomDuration);
        }
        catch(Exception ex){infinitePhantom=false;heldPhantom=null;FeatureError("Phantom duration",ex);}
    }

    private void RestorePhantomDuration()
    {
        var role=heldPhantom;heldPhantom=null;
        if(!role)return;
        var player=PlayerControl.LocalPlayer;
        if(player&&player.Data?.IsDead==false&&player.Data.Role?.Pointer==role!.Pointer&&role.IsInvisible)
            // Zero is the native inactive-timer sentinel. Use a positive expiry
            // so the next normal FixedUpdate can run its appearance sequence.
            role.durationSecondsRemaining=PhantomKillRules.ResumeDuration(heldPhantomDuration,Time.unscaledTime-heldPhantomAt);
    }

    [HideFromIl2Cpp]
    internal bool SkipOwnShiftAnimation(PlayerControl player)
    {
        if(!instantShapeshift||failed)return false;
        var client=AmongUsClient.Instance;
        return instantShapeshift&&!failed&&ShipStatus.Instance&&!IntroCutscene.Instance&&!MeetingHud.Instance&&
            client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay)&&player&&player==PlayerControl.LocalPlayer&&
            player.Data?.IsDead==false&&player.Data.Role?.TryCast<ShapeshifterRole>()!=null;
    }
}

[HarmonyPatch(typeof(PhantomRole),nameof(PhantomRole.FixedUpdate))]
internal static class OrbitHoldPhantomDuration
{
    private static void Prefix(PhantomRole __instance)=>OrbitOverlay.Current?.BeforePhantomDuration(__instance);
}

[HarmonyPatch]
internal static class OrbitOwnShiftWithoutAnimation
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        // Audited separate native entry points; normal role and host validation
        // still run. No coroutine bodies, loading methods or authority patches.
        foreach(var name in new[]{nameof(PlayerControl.CmdCheckShapeshift),nameof(PlayerControl.RpcShapeshift),nameof(PlayerControl.Shapeshift)})
        {var method=AccessTools.Method(typeof(PlayerControl),name);if(method!=null)yield return method;}
    }
    private static void Prefix(PlayerControl __instance,ref bool __1)
    {if(OrbitOverlay.Current?.SkipOwnShiftAnimation(__instance)==true)__1=false;}
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CmdCheckRevertShapeshift))]
internal static class OrbitOwnRevertWithoutAnimation
{private static void Prefix(PlayerControl __instance,ref bool __0){if(OrbitOverlay.Current?.SkipOwnShiftAnimation(__instance)==true)__0=false;}}
