using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool hideOtherGhosts,noAngelCooldown,noSpiritCooldown;
    private RoleBehaviour? ghostCooldownRole;
    private float ghostRestoreRemaining=-1;
    private sealed record NameTint(TextMeshPro Source,Color Original,Color Applied);
    private readonly Dictionary<IntPtr,NameTint> impostorNames=new();
    private readonly List<IntPtr> staleNames=new(64);

    [HideFromIl2Cpp]
    private bool HideOtherGhost(PlayerControl player)
    {
        var local=PlayerControl.LocalPlayer;
        return player&&local&&GhostToolsRules.Hide(hideOtherGhosts,local.Data?.IsDead==true,
            player!=local,player.Data?.IsDead==true);
    }
    [HideFromIl2Cpp]
    internal bool GhostAbilityOverride(RoleBehaviour role)
    {
        if(failed||!role)return false;
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        var enabled=role.TryCast<GuardianAngelRole>()?noAngelCooldown:role.TryCast<SpiritGuideRole>()?noSpiritCooldown:false;
        return player&&player.Data!=null&&client&&(client.AmHost||client.NetworkMode==NetworkModes.FreePlay)&&GhostToolsRules.Ability(enabled,SessionScope(),
            client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay),role.Player==player&&player.AmOwner,
            player.Data.Role&&player.Data.Role.Pointer==role.Pointer,player.Data.IsDead,player.Data.Role!=null,
            (bool)IntroCutscene.Instance,(bool)MeetingHud.Instance);
    }
    [HideFromIl2Cpp]
    private static float GhostTimer(RoleBehaviour role)
    {
        var angel=role.TryCast<GuardianAngelRole>();if(angel)return angel!.cooldownSecondsRemaining;
        var spirit=role.TryCast<SpiritGuideRole>();return spirit?spirit!.cooldownSecondsRemaining:0;
    }
    [HideFromIl2Cpp]
    private static void WriteGhostTimer(RoleBehaviour role,float value)
    {
        var angel=role.TryCast<GuardianAngelRole>();if(angel)angel!.cooldownSecondsRemaining=value;
        else {var spirit=role.TryCast<SpiritGuideRole>();if(spirit)spirit!.cooldownSecondsRemaining=value;}
    }
    [HideFromIl2Cpp]
    internal void ClearOwnGhostCooldown(RoleBehaviour role,bool nativeReset=false)
    {
        try
        {
            if(!GhostAbilityOverride(role))return;
            if(ghostCooldownRole!=role)
            {RestoreGhostCooldown();ghostCooldownRole=role;ghostRestoreRemaining=GhostTimer(role);}
            else if(nativeReset||GhostTimer(role)>0)ghostRestoreRemaining=GhostTimer(role);
            WriteGhostTimer(role,0);
        }
        catch(Exception ex){InsightError("Ghost ability cooldown",ex);}
    }
    private void MaintainGhostCooldowns()
    {
        var role=PlayerControl.LocalPlayer?.Data?.Role;
        if(role&&GhostAbilityOverride(role!))
        {
            ClearOwnGhostCooldown(role!);
            if(ghostRestoreRemaining>=0)ghostRestoreRemaining=IntelligenceRules.Advance(ghostRestoreRemaining,Time.deltaTime,false);
        }
        else if(ghostCooldownRole)
        {
            // Preserve the pending native timer while temporarily in a meeting.
            var own=PlayerControl.LocalPlayer;
            var stillSelected=own&&own!.Data?.Role&&own.Data!.Role!.Pointer==ghostCooldownRole!.Pointer&&own.Data!.IsDead&&
                (ghostCooldownRole.TryCast<GuardianAngelRole>()?noAngelCooldown:noSpiritCooldown);
            if(!stillSelected)RestoreGhostCooldown();
        }
    }
    private void RestoreGhostCooldown()
    {
        var role=ghostCooldownRole;var player=PlayerControl.LocalPlayer;
        ghostCooldownRole=null;
        if(role&&player&&player.Data?.IsDead==true&&player.Data.Role&&player.Data.Role.Pointer==role!.Pointer&&ghostRestoreRemaining>=0)
            WriteGhostTimer(role,GameplayOverrideRules.RestoreTimer(GhostTimer(role),ghostRestoreRemaining,0));
        ghostRestoreRemaining=-1;
    }
    private void MaintainImpostorNames()
    {
        try
        {
            if(!rolesAboveHeads||!SessionScope()||MeetingBlocksFeatures()){RestoreImpostorNames();return;}
            staleNames.Clear();staleNames.AddRange(impostorNames.Keys);
            var players=PlayerControl.AllPlayerControls;
            for(var i=0;i<players.Count&&i<64;i++)
            {
                var player=players[i];var source=player&&player.cosmetics?player.cosmetics.nameText:null;
                if(!source||player!.Data?.Role?.IsImpostor!=true||player.Data.Disconnected)continue;
                var key=source!.Pointer;staleNames.Remove(key);var color=source.color;
                if(!impostorNames.TryGetValue(key,out var tint))tint=new NameTint(source,color,Palette.ImpostorRed);
                else if(!SameRgb(color,tint.Applied))tint=tint with {Original=color};
                var red=Palette.ImpostorRed;red.a=color.a;source.color=red;
                impostorNames[key]=tint with {Applied=red};
            }
            foreach(var key in staleNames){RestoreNameTint(impostorNames[key]);impostorNames.Remove(key);}
        }
        catch(Exception ex){RestoreImpostorNames();InsightError("Impostor name colors",ex);}
    }
    [HideFromIl2Cpp]
    private static bool SameRgb(Color a,Color b)
        =>Mathf.Abs(a.r-b.r)<.001f&&Mathf.Abs(a.g-b.g)<.001f&&Mathf.Abs(a.b-b.b)<.001f;
    [HideFromIl2Cpp]
    private static void RestoreNameTint(NameTint tint)
    {
        if(!tint.Source)return;
        var current=tint.Source.color;
        if(!SameRgb(current,tint.Applied))return;
        var restored=tint.Original;restored.a=current.a;tint.Source.color=restored;
    }
    private void RestoreImpostorNames()
    {foreach(var tint in impostorNames.Values)RestoreNameTint(tint);impostorNames.Clear();}
    private void RestoreGhostTools(){RestoreGhostCooldown();RestoreImpostorNames();}
}

[HarmonyPatch(typeof(GuardianAngelRole),nameof(GuardianAngelRole.SetCooldown))]
internal static class OwnGuardianCooldownReset
{
    private static void Postfix(GuardianAngelRole __instance)=>OrbitOverlay.Current?.ClearOwnGhostCooldown(__instance,true);
}
[HarmonyPatch(typeof(GuardianAngelRole),nameof(GuardianAngelRole.UpdateCooldown))]
internal static class OwnGuardianCooldownDisplay
{
    private static void Prefix(GuardianAngelRole __instance)=>OrbitOverlay.Current?.ClearOwnGhostCooldown(__instance);
}
[HarmonyPatch]
internal static class OwnSpiritCooldownReset
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach(var name in new[]{nameof(SpiritGuideRole.SetCooldown),nameof(SpiritGuideRole.SetInitialCooldown),nameof(SpiritGuideRole.SetRefreshCooldown)})
            yield return AccessTools.Method(typeof(SpiritGuideRole),name,Type.EmptyTypes)
                ??throw new MissingMethodException(typeof(SpiritGuideRole).FullName,name);
    }
    private static void Postfix(SpiritGuideRole __instance)=>OrbitOverlay.Current?.ClearOwnGhostCooldown(__instance,true);
}
[HarmonyPatch(typeof(SpiritGuideRole),nameof(SpiritGuideRole.FixedUpdate))]
internal static class OwnSpiritCooldownDisplay
{
    private static bool Prefix(SpiritGuideRole __instance)
    {
        // Native FixedUpdate dereferences the camera animator and player's
        // cosmetics before its ownership checks. Wait for Initialize/teardown
        // to finish; do not suppress errors in the initialized ability.
        if(!__instance||!__instance.Player||!__instance.Player.cosmetics||!__instance.spiritGuideCamera||!__instance.spiritGuideCamera.animator)return false;
        OrbitOverlay.Current?.ClearOwnGhostCooldown(__instance);return true;
    }
}
