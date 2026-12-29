using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private PhantomRole? extendedPhantomRole;
    private float phantomRestoreDue=-1,nextInvisibilityKey;

    [HideFromIl2Cpp]
    internal void CaptureOwnPhantomCooldown(PhantomRole role)
    {
        if(!OwnExtendedRole(role,AdvancedFeature.PhantomCooldown))return;
        extendedPhantomRole=role;
        phantomRestoreDue=Time.unscaledTime+Mathf.Max(0,role.cooldownSecondsRemaining);
        role.cooldownSecondsRemaining=0;
    }
    private void MaintainPhantomCooldown()
    {
        var role=PlayerControl.LocalPlayer?.Data?.Role?.TryCast<PhantomRole>();
        if(role&&OwnExtendedRole(role!,AdvancedFeature.PhantomCooldown))
        {
            if(extendedPhantomRole!=role||role!.cooldownSecondsRemaining>0)CaptureOwnPhantomCooldown(role!);
            role!.cooldownSecondsRemaining=0;
        }
        else RestorePhantomCooldown();
    }
    private void RestorePhantomCooldown()
    {
        var role=extendedPhantomRole;extendedPhantomRole=null;
        if(role&&PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.Data?.Role?.Pointer==role!.Pointer&&phantomRestoreDue>=0)
            role.cooldownSecondsRemaining=Mathf.Max(role.cooldownSecondsRemaining,Mathf.Max(0,phantomRestoreDue-Time.unscaledTime));
        phantomRestoreDue=-1;
    }
    [HideFromIl2Cpp]
    internal bool SkipOwnPhantomAnimation(PlayerControl player)
        =>Opt(AdvancedFeature.NoPhantomAnimation)&&HostConcealmentAuthority()&&OwnRound(player)&&player.Data?.IsDead==false&&
          player.Data.Role?.TryCast<PhantomRole>()!=null&&!MeetingHud.Instance;

    [HideFromIl2Cpp]
    internal bool CompleteOwnVanish(PlayerControl player)
    {
        if(!SkipOwnPhantomAnimation(player))return false;
        // ContinueVanish is called by native host/server approval. Use the
        // native nonanimated visibility path, then complete the two animation
        // callbacks' state transitions without creating the charge/poof.
        player.SetRoleInvisibility(true,false,false);
        return true;
    }
    [HideFromIl2Cpp]
    internal void CompleteOwnPhantomState(PlayerControl player,bool invisible,bool animated)
    {
        if(animated||!SkipOwnPhantomAnimation(player))return;
        var role=player.Data.Role.TryCast<PhantomRole>();if(!role)return;
        role!.SetFading(false);role.SetServerApproval(false);
        if(invisible)role.StartDuration();
    }

}

[HarmonyPatch(typeof(PhantomRole),nameof(PhantomRole.SetCooldown))]
internal static class OrbitOwnPhantomCooldown
{private static void Postfix(PhantomRole __instance)=>OrbitOverlay.Current?.CaptureOwnPhantomCooldown(__instance);}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.SetRoleInvisibility))]
internal static class OrbitOwnPhantomAnimation
{
    private static void Prefix(PlayerControl __instance,ref bool __1,ref bool __2)
    {if(OrbitOverlay.Current?.SkipOwnPhantomAnimation(__instance)==true){__1=false;__2=false;}}
    private static void Postfix(PlayerControl __instance,bool __0,bool __1)
        =>OrbitOverlay.Current?.CompleteOwnPhantomState(__instance,__0,__1);
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.ContinueVanish))]
internal static class OrbitOwnAcceptedVanish
{private static bool Prefix(PlayerControl __instance)=>OrbitOverlay.Current?.CompleteOwnVanish(__instance)!=true;}
[HarmonyPatch(typeof(PhantomRole),nameof(PhantomRole.MakePlayerVisible))]
internal static class OrbitOwnPhantomAppear
{private static void Prefix(PhantomRole __instance,ref bool __0){if(OrbitOverlay.Current?.SkipOwnPhantomAnimation(__instance.Player)==true)__0=false;}}
