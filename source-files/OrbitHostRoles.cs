using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

internal sealed class NativeRoleBatch
{
    internal readonly List<BufferedRole> Assignments=new();
    internal readonly Dictionary<byte,string> Requested=new();
    internal readonly Dictionary<string,bool> Teams=new(StringComparer.Ordinal);
    internal bool Completed,AllowExtraImpostors,HideAndSeek;
    internal int GameId;
    internal string CrewDefault="Automatic";
    internal readonly record struct BufferedRole(PlayerControl Player,RoleTypes Role,bool NativeOverride);
    internal void Capture(PlayerControl player,RoleTypes role,bool nativeOverride)
    {
        var index=Assignments.FindIndex(x=>x.Player.Pointer==player.Pointer);
        var item=new BufferedRole(player,role,nativeOverride);
        if(index<0)Assignments.Add(item);else Assignments[index]=item;
    }
}

public sealed partial class OrbitOverlay
{
    private int nativeSelectedGameId;
    private float nativeSelectedAt=-100;
    private RoleTypes nativeSelectedRole;
    private bool nativeSelectionConfirmed;
    [HideFromIl2Cpp]
    internal NativeRoleBatch? BeginHostRoleSelection()
    {
        var client=AmongUsClient.Instance;var player=PlayerControl.LocalPlayer;
        if(failed||!(assignRoleAtStart||assignRosterRoles||HasPeerStartRoles())||!client||!client.AmConnected||!client.AmHost||
            client.NetworkMode==NetworkModes.FreePlay||!(NormalRoleMode()||HideAndSeekMode())||!player||player.Data==null)return null;
        var manager=RoleManager.Instance;if(!manager)return null;
        var hns=HideAndSeekMode();
        var batch=new NativeRoleBatch{GameId=client.GameId,HideAndSeek=hns,AllowExtraImpostors=!hns&&allowExtraImpostors,CrewDefault=!hns&&assignRosterRoles?otherCrewRole:"Automatic"};
        foreach(var name in InsightRules.LivingRoles)
        {
            if(hns&&name is not "Crewmate" and not "Impostor")continue;
            if(!Enum.TryParse<RoleTypes>(name,out var role))continue;
            var native=manager.GetRole(role);
            if(native&&!native.IsDead)batch.Teams[name]=native.IsImpostor;
        }
        if(assignRosterRoles&&roleRosterGameId==client.GameId)
        {
            foreach(var pick in rosterRoles.Values)
            {
                var target=FindHostPlayer(pick.PlayerId);
                if(MatchesRoleChoice(target,pick)&&batch.Teams.ContainsKey(pick.Role))batch.Requested[pick.PlayerId]=pick.Role;
            }
        }
        if(assignRoleAtStart&&batch.Teams.ContainsKey(startRoleName))batch.Requested[player.PlayerId]=startRoleName;
        if(!hns)AddPeerStartRoles(batch);
        if(hns&&assignRoleAtStart&&startRoleName is not "Crewmate" and not "Impostor")ExplainAction("Hide and Seek supports Crewmate or Impostor / seeker only. Native assignment retained.");
        if(batch.Requested.Count==0&&batch.CrewDefault=="Automatic")return null;
        startRoleGate.Cancel();return batch;
    }
    [HideFromIl2Cpp]
    internal void CompleteHostRoleSelection(NativeRoleBatch batch,bool nativeFailed)
    {
        if(batch.Completed)return;batch.Completed=true;
        var assignments=batch.Assignments.ToArray();if(assignments.Length==0)return;
        var client=AmongUsClient.Instance;var local=PlayerControl.LocalPlayer;
        var selected=new Dictionary<byte,string>();var error="Native selection interrupted / retaining original assignments.";
        var balanced=false;
        try
        {
            if(!nativeFailed&&client&&client.AmHost&&client.AmConnected&&client.GameId==batch.GameId)
            {
                var slots=assignments.Select(x=>new NativeRoleSlot(x.Player.PlayerId,x.Role.ToString(),batch.Teams[x.Role.ToString()])).ToArray();
                balanced=RoleAllocationRules.TryBuild(slots,batch.Requested,batch.Teams,out selected,out error,batch.AllowExtraImpostors);
                if(balanced&&local)RoleAllocationRules.ApplyCrewDefault(selected,local.PlayerId,batch.CrewDefault,batch.Requested,batch.Teams);
            }
        }
        catch(Exception ex){error="Role plan unavailable / native roles retained.";Plugin.Instance.Log.LogWarning("Role plan: "+ex.Message);}
        var failures=0;
        var previousReplay=NativeHostRoleSelection.Replaying;NativeHostRoleSelection.Replaying=true;
        try{foreach(var item in assignments)
        {
            if(!item.Player||item.Player.Data==null||item.Player.Data.Disconnected)continue;
            var role=balanced&&selected.TryGetValue(item.Player.PlayerId,out var name)&&Enum.TryParse<RoleTypes>(name,out var chosen)?chosen:item.Role;
            if(item.Player==local)
            {
                nativeSelectedGameId=batch.GameId;nativeSelectedAt=Time.unscaledTime;nativeSelectedRole=role;nativeSelectionConfirmed=false;
            }
            try{item.Player.RpcSetRole(role,item.NativeOverride);}
            catch(Exception ex){failures++;Plugin.Instance.Log.LogError("Initial role RPC: "+ex.Message);}
        }}finally{NativeHostRoleSelection.Replaying=previousReplay;}
        startRoleGate.Cancel();
        roleAssignmentStatus=failures>0?"A native role assignment failed / see the loader log.":balanced?
            batch.AllowExtraImpostors?"Custom role plan sent / "+selected.Count(x=>batch.Teams[x.Value])+" impostors.":"Balanced role plan sent / native impostor count preserved.":error;
        notice=roleAssignmentStatus;
    }
    private bool NativeStartupRoleHandled()
    {
        var client=AmongUsClient.Instance;
        return client&&client.GameId==nativeSelectedGameId&&Time.unscaledTime-nativeSelectedAt<20;
    }
    private void ConfirmNativeStartupRole()
    {
        var client=AmongUsClient.Instance;
        if(!client||client.GameId!=nativeSelectedGameId)return;
        if(nativeSelectedAt>=0&&!nativeSelectionConfirmed&&Time.unscaledTime-nativeSelectedAt>=20)
        {nativeSelectedAt=-100;roleAssignmentStatus="Startup role was not confirmed. Check the loader log.";return;}
        if(!NativeStartupRoleHandled())return;
        var player=PlayerControl.LocalPlayer;
        if(!nativeSelectionConfirmed&&player&&player.roleAssigned&&player.Data?.Role?.Role==nativeSelectedRole)
        {nativeSelectionConfirmed=true;roleAssignmentStatus+=" / your role: "+Pretty(nativeSelectedRole.ToString());}
    }
}

[HarmonyPatch(typeof(RoleManager),nameof(RoleManager.SelectRoles))]
internal static class NativeHostRoleSelection
{
    [ThreadStatic] internal static NativeRoleBatch? Batch;
    [ThreadStatic] internal static bool Replaying;
    internal static bool Active=>Batch is not null;
    internal readonly record struct State(NativeRoleBatch? Previous,NativeRoleBatch? Current);
    private static void Prefix(out State __state)
    {
        var prior=Batch;Batch=null;NativeRoleBatch? next=null;
        try{next=OrbitOverlay.Current?.BeginHostRoleSelection();}
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Host role selection: "+ex.Message);}
        Batch=next;__state=new State(prior,next);
    }
    private static void Postfix(State __state)
    {
        Batch=__state.Previous;
        if(__state.Current is not null)OrbitOverlay.Current?.CompleteHostRoleSelection(__state.Current,false);
    }
    private static Exception? Finalizer(Exception? __exception,State __state)
    {
        Batch=__state.Previous;
        if(__state.Current is not null)OrbitOverlay.Current?.CompleteHostRoleSelection(__state.Current,__exception is not null);
        return __exception;
    }
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.RpcSetRole))]
internal static class NativeHostStartupRole
{
    private static bool Prefix(PlayerControl __instance,RoleTypes __0,bool __1)
    {
        var batch=NativeHostRoleSelection.Batch;
        if(batch is null||NativeHostRoleSelection.Replaying||!__instance||__instance.Data==null||__instance.Data.Disconnected)return true;
        // Record the original flag by value; replay exactly one initial native
        // assignment after balancing. Never force canOverrideRole=true.
        batch.Capture(__instance,__0,__1);return false;
    }
}
