using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool allowExtraImpostors,assignRosterRoles,assignDeathRole,deathAssignmentConsumed;
    private string otherCrewRole="Automatic",deathRoleName="CrewmateGhost";
    private string hostToolStatus="Player removal is available to the lobby host in the lobby or during a match.";
    private int roleRosterGameId,kickLobbyId;
    private uint kickNetId;
    private int kickClientId=-1;
    private byte kickPlayerId;
    private float kickConfirmUntil;
    private bool practiceKickPending;
    private IntPtr kickPracticeShip;
    private byte? editingRolePlayer;
    private sealed record RoleChoice(byte PlayerId,int Owner,uint NetId,string Role);
    private readonly Dictionary<int,RoleChoice> rosterRoles=new();
    private readonly List<int> staleRoleChoices=new();
    [HideFromIl2Cpp]
    private static PlayerControl? FindHostPlayer(byte id)
    {
        foreach(var player in StableHostRoster())if(player.PlayerId==id)return player;
        return null;
    }
    [HideFromIl2Cpp]
    private static bool MatchesRoleChoice(PlayerControl? player,RoleChoice choice)
        =>player&&player!.PlayerId==choice.PlayerId&&player.OwnerId==choice.Owner&&player.NetId==choice.NetId;
    private bool CanEditRoleRoster()
    {
        var client=AmongUsClient.Instance;
        return PeopleActionRules.RoleChoice(client&&client.AmConnected,NormalRoleMode()||HideAndSeekMode(),client&&client.IsGameStarted);
    }
    private void UpdateHostTools()
    {
        var client=AmongUsClient.Instance;var player=PlayerControl.LocalPlayer;
        MaintainHostMeetingChoice();MaintainKickAll();
        if(!client||!client.AmConnected||client.GameId!=roleRosterGameId)
        {rosterRoles.Clear();editingRolePlayer=null;roleRosterGameId=client&&client.AmConnected?client.GameId:0;}
        staleRoleChoices.Clear();
        foreach(var item in rosterRoles)if(!MatchesRoleChoice(FindHostPlayer(item.Value.PlayerId),item.Value))staleRoleChoices.Add(item.Key);
        foreach(var key in staleRoleChoices)rosterRoles.Remove(key);
        if(!client||!client.AmConnected&&!practiceKickPending||client.GameId!=kickLobbyId||Time.unscaledTime>=kickConfirmUntil)CancelKick();
        if(player&&player.Data!=null&&!player.Data.IsDead)deathAssignmentConsumed=false;
    }
    private void ResetHostTools()
    {ClearHostMeetingChoice();CancelKick();CancelKickAll();movementTarget=null;editingRolePlayer=null;deathAssignmentConsumed=false;}
    private void CancelKick(){kickClientId=-1;kickNetId=0;kickConfirmUntil=0;practiceKickPending=false;kickPracticeShip=IntPtr.Zero;}
    [HideFromIl2Cpp]
    private void ChooseRosterRole(PlayerControl player,string name)
    {
        if(!player||player==PlayerControl.LocalPlayer)return;
        if(!CanEditRoleRoster()){ExplainAction(HostToolReason("Role choice",true));return;}
        if(HideAndSeekMode()&&name is not "Automatic" and not "Crewmate" and not "Impostor"){ExplainAction("Hide and Seek supports Crewmate or Impostor / seeker only.");return;}
        if(name=="Automatic")rosterRoles.Remove(player.OwnerId);
        else rosterRoles[player.OwnerId]=new RoleChoice(player.PlayerId,player.OwnerId,player.NetId,name);
        if(!AmongUsClient.Instance.AmHost&&HasSharedHostPermission())RequestPeerAction(5,player,0,name);
        else ExplainAction("Prematch role choice saved. Applying roles uses the game's round-start authority.");
        editingRolePlayer=null;
    }
    [HideFromIl2Cpp]
    private void PrepareKick(PlayerControl target)
    {
        CancelKickAll();
        var client=AmongUsClient.Instance;
        if(client&&client.NetworkMode==NetworkModes.FreePlay){PreparePracticeKick(target);return;}
        if(!client||!client.AmConnected||!PlayerControl.LocalPlayer||PlayerControl.LocalPlayer.Data==null){ExplainAction("Kick: join a lobby with an active player first.");return;}
        if(!target||target.Data==null||target.Data.Disconnected){ExplainAction("Kick: this player has already left.");return;}
        if(target==PlayerControl.LocalPlayer){ExplainAction("Kick: you cannot remove your own character.");return;}
        var id=client.GetClientIdFromCharacter(target);
        if(id<0||id!=target.OwnerId||id==client.ClientId||id==client.HostId){hostToolStatus="This target has no removable connected client, or is you/the lobby host.";ExplainAction(hostToolStatus);return;}
        kickClientId=id;kickNetId=target.NetId;kickPlayerId=target.PlayerId;kickLobbyId=client.GameId;kickConfirmUntil=Time.unscaledTime+10;
        hostToolStatus="Confirm removal of "+Clean(target.Data.PlayerName,30)+". They will leave and be banned from this lobby.";
    }
    private void ConfirmKick()
    {
        var target=FindHostPlayer(kickPlayerId);var client=AmongUsClient.Instance;
        if(practiceKickPending){ConfirmPracticeKick(target);return;}
        var identity=target&&target!.NetId==kickNetId&&target.OwnerId==kickClientId&&client&&client.GetClientIdFromCharacter(target)==kickClientId&&target.OwnerId!=client.HostId;
        var valid=target&&target!.Data!=null&&!target.Data.Disconnected&&Time.unscaledTime<kickConfirmUntil;
        // Use the host's existing opt-in permission during rounds as well as in the lobby.
        if(client&&!client.AmHost&&client.AmConnected&&client.GameId==kickLobbyId&&HasSharedHostPermission()&&identity&&valid)
        {if(RequestPeerAction(2,target))CancelKick();return;}
        if(!PeopleActionRules.KickRequest(client&&client.AmConnected,PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.Data!=null,
            client&&client.GameId==kickLobbyId,identity,target==PlayerControl.LocalPlayer,target&&client&&target!.OwnerId==client.HostId,valid))
        {CancelKick();hostToolStatus="Removal cancelled / the lobby or target changed.";ExplainAction(hostToolStatus);return;}
        var id=kickClientId;var net=kickNetId;var player=kickPlayerId;var lobby=kickLobbyId;CancelKick();
        TryNativeKick(target,id,net,player,lobby,out hostToolStatus,true);ExplainAction(hostToolStatus);
    }
    [HideFromIl2Cpp]
    internal bool ApplyChosenDeathRole(PlayerControl player)
    {
        if(failed)return false;
        if(player!=PlayerControl.LocalPlayer&&ApplyPeerDeathRole(player))return true;
        var client=AmongUsClient.Instance;
        if(!HostToolsRules.CanChooseDeath(assignDeathRole,client&&client.AmConnected,client&&client.AmHost,NormalRoleMode(),
            player==PlayerControl.LocalPlayer,client&&client.IsGameStarted,player&&player.Data?.IsDead==true,
            !player||player.Data==null||player.Data.Disconnected,false))return false;
        // Duplicate native death callbacks must not replace the chosen ghost
        // while its first native role coroutine is still initializing.
        if(deathAssignmentConsumed)return true;
        if(!Enum.TryParse<RoleTypes>(deathRoleName,out var role))return false;
        // Keep team-aligned ghost roles when a host-selected impostor dies,
        // even if the configured fallback is a crew ghost.
        if(player.Data?.Role?.IsImpostor==true&&role==RoleTypes.CrewmateGhost)role=RoleTypes.ImpostorGhost;
        var manager=RoleManager.Instance;var native=manager?manager.GetRole(role):null;
        if(native is null||!native||!native.IsDead||!RoleManager.IsGhostRole(role))return false;
        deathAssignmentConsumed=true;
        try{player.RpcSetRole(role,false);hostToolStatus="Your death role sent / "+Pretty(role.ToString());return true;}
        catch(Exception ex){FeatureError("Death role",ex);return false;}
    }



    [HideFromIl2Cpp]
    private float RoleGrid(float y,IReadOnlyList<string> names,string chosen,Action<string> choose)
    {
        var columns=Mathf.Clamp(Mathf.FloorToInt(contentWidth/180),1,4);var width=(contentWidth-(columns-1)*8)/columns;
        for(var i=0;i<names.Count;i++)if(HostButton(i%columns*(width+8),y+i/columns*35,width,Pretty(names[i]),chosen==names[i]))choose(names[i]);
        return y+((names.Count+columns-1)/columns)*35;
    }
    [HideFromIl2Cpp]
    private static PlayerControl[] StableHostRoster()
    {
        var players=new List<PlayerControl>();var seen=new HashSet<byte>();
        void Add(PlayerControl? player)
        {if(player&&player!.Data!=null&&!player.Data.Disconnected&&seen.Add(player.PlayerId))players.Add(player);}
        // Connected clients and replicated player records survive world/ghost
        // list transitions. Prefer their current character before world fallback.
        var client=AmongUsClient.Instance;
        if(client&&client.allClients!=null)foreach(var entry in client.allClients)if(entry!=null)Add(entry.Character);
        var data=GameData.Instance;
        if(data&&data.AllPlayers!=null)foreach(var entry in data.AllPlayers)if(entry!=null&&!entry.Disconnected)Add(entry.Object);
        var all=PlayerControl.AllPlayerControls;
        if(all!=null)foreach(var player in all)Add(player);
        players.Sort((left,right)=>left.PlayerId!=right.PlayerId?
            left.PlayerId.CompareTo(right.PlayerId):left.OwnerId.CompareTo(right.OwnerId));
        return players.ToArray();
    }


}

[HarmonyPatch(typeof(RoleManager),nameof(RoleManager.AssignRoleOnDeath))]
internal static class NativeOwnDeathRole
{
    private static bool Prefix(PlayerControl __0)=>OrbitOverlay.Current?.ApplyChosenDeathRole(__0)!=true;
}
