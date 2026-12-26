using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool abilitiesDuringComms;
    [HideFromIl2Cpp]
    internal bool IgnoreOwnAbilityComms(RoleBehaviour role)
    {
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        return role&&player&&player.Data!=null&&PersonalActionRules.Comms(abilitiesDuringComms,SessionScope(),
            client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay),role.Player==player&&player.AmOwner,
            player.Data.Role&&player.Data.Role.Pointer==role.Pointer,(bool)IntroCutscene.Instance,(bool)MeetingHud.Instance,failed);
    }
    [HideFromIl2Cpp]
    internal void RevealOwnScientistVitals(VitalsMinigame menu)
    {
        try
        {
            var role=PlayerControl.LocalPlayer?.Data?.Role?.TryCast<ScientistRole>();
            if(!role||!menu||role!.minigame!=menu||!IgnoreOwnAbilityComms(role)||!menu.SabText||!menu.SabText.gameObject.activeSelf)return;
            // Native Update still refreshes the player states while masking the
            // panels. Reveal only the Scientist's own ability instance; do not
            // alter shared Comms tasks or ordinary ship consoles.
            menu.SabText.gameObject.SetActive(false);
            if(menu.vitals!=null)foreach(var panel in menu.vitals)if(panel)panel.gameObject.SetActive(true);
        }
        catch(Exception ex){InsightError("Scientist Comms display",ex);}
    }
    private void KillSelf()
    {
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        if(!player){ExplainAction("Your player is not available yet.");return;}
        try
        {
            StopVisualEffects();
            if(!client||client.NetworkMode==NetworkModes.FreePlay)player.MurderPlayer(player,MurderResultFlags.Succeeded);
            else player.RpcMurderPlayer(player,true);
            notice="Self-death requested.";
        }
        catch(Exception ex){FeatureError("Self-death",ex);}
    }
}

[HarmonyPatch(typeof(RoleBehaviour),"get_CommsSabotaged")]
internal static class OwnAbilityCommsStatus
{
    private static void Postfix(RoleBehaviour __instance,ref bool __result)
    {if(__result&&OrbitOverlay.Current?.IgnoreOwnAbilityComms(__instance)==true)__result=false;}
}

// Cover native callers which inline the CommsSabotaged getter. Guardian and
// SpiritGuide share the same native override address, so patch it only once.
[HarmonyPatch(typeof(RoleBehaviour),"get_IsAffectedByComms")]
internal static class OwnRoleCommsEligibility
{
    private static void Postfix(RoleBehaviour __instance,ref bool __result)
    {if(__result&&OrbitOverlay.Current?.IgnoreOwnAbilityComms(__instance)==true)__result=false;}
}
[HarmonyPatch(typeof(GuardianAngelRole),"get_IsAffectedByComms")]
internal static class OwnGhostCommsEligibility
{
    private static void Postfix(RoleBehaviour __instance,ref bool __result)
    {if(__result&&OrbitOverlay.Current?.IgnoreOwnAbilityComms(__instance)==true)__result=false;}
}

[HarmonyPatch(typeof(VitalsMinigame),nameof(VitalsMinigame.Update))]
internal static class OwnScientistCommsDisplay
{
    private static void Postfix(VitalsMinigame __instance)=>OrbitOverlay.Current?.RevealOwnScientistVitals(__instance);
}
