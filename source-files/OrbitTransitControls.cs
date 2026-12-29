using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed record TransitTimer(Component Target,float Due);
    private readonly Dictionary<IntPtr,TransitTimer> transitTimers=new();
    private bool restoringTransit;

    [HideFromIl2Cpp]
    internal bool OwnTransit(AdvancedFeature feature)
        => !restoringTransit&&Opt(feature)&&OwnRound()&&PlayerControl.LocalPlayer.Data.IsDead==false&&!MeetingHud.Instance;

    [HideFromIl2Cpp]
    internal void ClearTransitTimer(Component target,AdvancedFeature feature,ref float requested)
    {
        if(!OwnTransit(feature)||!target)return;
        if(!transitTimers.ContainsKey(target.Pointer)||requested>0)
            transitTimers[target.Pointer]=new TransitTimer(target,Time.unscaledTime+Mathf.Max(0,requested));
        requested=0;
    }

    [HideFromIl2Cpp]
    internal void PrepareTransit(Component target,AdvancedFeature feature)
    {
        if(!OwnTransit(feature)||!target)return;
        var ladder=target.TryCast<Ladder>();
        if(ladder)ladder!.CoolDown=ladder.CoolDown;
        else if(target.TryCast<ZiplineConsole>() is { } zipline)zipline.CoolDown=zipline.CoolDown;
    }

    private void RestoreTransitTimers(bool all=false)
    {
        restoringTransit=true;
        try
        {
            foreach(var pair in transitTimers.ToArray())
            {
                var target=pair.Value.Target;
                var ladder=target?target.TryCast<Ladder>():null;
                var feature=ladder?AdvancedFeature.NoLadderCooldown:AdvancedFeature.NoZiplineCooldown;
                if(!all&&target&&Opt(feature)&&OwnRound()&&PlayerControl.LocalPlayer.Data.IsDead==false&&!MeetingHud.Instance)continue;
                transitTimers.Remove(pair.Key);
                if(!target||!ShipStatus.Instance||target.gameObject.scene!=ShipStatus.Instance.gameObject.scene)continue;
                var remaining=Mathf.Max(0,pair.Value.Due-Time.unscaledTime);
                if(ladder)ladder!.CoolDown=Mathf.Max(ladder.CoolDown,remaining);
                else if(target.TryCast<ZiplineConsole>() is { } zipline)zipline.CoolDown=Mathf.Max(zipline.CoolDown,remaining);
            }
        }
        finally{restoringTransit=false;}
    }

    [HideFromIl2Cpp]
    internal bool OpenDoorInstantly(DoorConsole console)
    {
        if(!Opt(AdvancedFeature.InstantDoors)||!OwnRound()||MeetingHud.Instance)return false;
        var player=PlayerControl.LocalPlayer;var door=console?console.MyDoor:null;
        if(!console||!door||door!.IsOpen||player.Data.IsDead||!player.CanMove||BlocksGameClick())return false;
        console.CanUse(player.Data,out var usable,out _);
        if(!usable||door.Id<0||door.Id>DoorsSystemType.IdMask)return false;
        try
        {
            if(DoorsHeld()){ExplainAction("Release Lock all doors before opening a door.");return true;}
            // Use the same map door ID and operation as the completed native
            // Polus switches/Airship card panel. The host distributes the state.
            ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Doors,(byte)(DoorsSystemType.OpenDoor|door.Id));
            return true;
        }
        catch(Exception ex){FeatureError("Instant door opening",ex);return false;}
    }
}

[HarmonyPatch(typeof(DoorConsole),nameof(DoorConsole.Use))]
internal static class OrbitInstantDoorUse
{private static bool Prefix(DoorConsole __instance)=>OrbitOverlay.Current?.OpenDoorInstantly(__instance)!=true;}

[HarmonyPatch(typeof(Ladder),"set_CoolDown")]
internal static class OrbitLadderTimer
{private static void Prefix(Ladder __instance,ref float __0)=>OrbitOverlay.Current?.ClearTransitTimer(__instance,AdvancedFeature.NoLadderCooldown,ref __0);}
[HarmonyPatch(typeof(ZiplineConsole),"set_CoolDown")]
internal static class OrbitZiplineTimer
{private static void Prefix(ZiplineConsole __instance,ref float __0)=>OrbitOverlay.Current?.ClearTransitTimer(__instance,AdvancedFeature.NoZiplineCooldown,ref __0);}
[HarmonyPatch]
internal static class OrbitPrepareTransit
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach(var type in new[]{typeof(Ladder),typeof(ZiplineConsole)})
            foreach(var name in new[]{"CanUse","Use","IsCoolingDown","get_PercentCool"})
                yield return AccessTools.Method(type,name);
    }
    private static void Prefix(Component __instance)
        =>OrbitOverlay.Current?.PrepareTransit(__instance,__instance.TryCast<Ladder>()?AdvancedFeature.NoLadderCooldown:AdvancedFeature.NoZiplineCooldown);
}
