using HarmonyLib;
using Hazel;
using InnerNet;
using AmongUs.GameOptions;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool shareHostTools;
    private int peerGame,peerHost=-1;
    private string peerNonce="",remoteHostNonce="",lastPeerPreferences="";
    private float nextPeerHello,remoteGrantUntil,nextPeerSend;
    private uint peerSequence;
    private sealed class OrbitPeer
    {internal uint Net,LastSequence;internal int Flags;internal string Start="Crewmate",Death="CrewmateGhost";internal float LastSeen,NextRequest;internal bool DeathConsumed;}
    private readonly Dictionary<int,OrbitPeer> orbitPeers=new();
    private readonly List<int> stalePeers=new();
    internal bool HasSharedHostPermission()
    {var c=AmongUsClient.Instance;return c&&c.AmConnected&&!c.AmHost&&c.GameId==peerGame&&c.HostId==peerHost&&remoteHostNonce.Length==32&&Time.unscaledTime<remoteGrantUntil;}
    internal bool RegisterModdedHosting()=>featuresPaused?Plugin.Instance.ShareHostTools.Value:shareHostTools;
    private float SharingSettings()
    {
        shareHostTools=Toggle(0,"Share Host Controls","When hosting, allow compatible Orbit users to request kicks, prematch roles, personal protection/cooldown options and self-death through your host. Vote editing remains exclusive to the actual host. Enable before creating a lobby; disable to revoke grants. The game retains one actual host.",shareHostTools);
        GUI.Label(new Rect(4,46,contentWidth-8,40),HasSharedHostPermission()?"Host-granted Orbit tools are available.":AmongUsClient.Instance&&AmongUsClient.Instance.AmHost?"Compatible Orbit peers detected: "+orbitPeers.Count:"Permissions arrive only from a compatible host who enables sharing.",small);
        return 90;
    }
    private void UpdateOrbitPeers()
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
        if(!c||c.NetworkMode!=NetworkModes.OnlineGame||!c.AmConnected||!p){orbitPeers.Clear();remoteGrantUntil=0;peerGame=0;peerHost=-1;return;}
        if(peerGame!=c.GameId||peerHost!=c.HostId)
        {peerGame=c.GameId;peerHost=c.HostId;peerNonce=Guid.NewGuid().ToString("N");remoteHostNonce="";remoteGrantUntil=0;orbitPeers.Clear();peerSequence=0;nextPeerHello=0;lastPeerPreferences="";}
        stalePeers.Clear();foreach(var item in orbitPeers)
        {var actor=FindPeerPlayer(item.Key);if(actor&&actor!.Data?.IsDead==false)item.Value.DeathConsumed=false;if(!actor||actor!.NetId!=item.Value.Net||Time.unscaledTime-item.Value.LastSeen>16)stalePeers.Add(item.Key);}
        foreach(var id in stalePeers)orbitPeers.Remove(id);
        if(c.AmHost)
        {
            if(Time.unscaledTime<nextPeerHello||!c.AmModdedHost)return;nextPeerHello=Time.unscaledTime+5;
            if(!shareHostTools)
            {
                // No peer discovery is needed while sharing is disabled.
                // Only previously registered peers receive a revocation.
                foreach(var peer in orbitPeers)SendPeerPacket(0,peer.Key,0,0,0,0,peerNonce);
                orbitPeers.Clear();return;
            }
            SendPeerPacket(0,-1,0,0,0,1,peerNonce);
        }
        else if(HasSharedHostPermission())
        {
            var flags=(noKillCooldown?1:0)|(noSabotageCooldown?2:0)|(overlapSabotages?4:0)|(immortality?8:0)|(assignRoleAtStart?16:0)|(assignDeathRole?32:0);
            var state=flags+"|"+startRoleName+"|"+deathRoleName;
            if(state!=lastPeerPreferences&&Time.unscaledTime>=nextPeerSend)
            {if(RequestPeerAction(1,null,flags,startRoleName+"|"+deathRoleName))lastPeerPreferences=state;}
        }
    }
    [HideFromIl2Cpp]
    private static PlayerControl? FindPeerPlayer(int owner)
    {foreach(var p in StableHostRoster())if(p.OwnerId==owner)return p;return null;}
    [HideFromIl2Cpp]
    private void SendPeerPacket(byte kind,int recipient,byte action,uint target,byte player,int amount,string text)
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;if(!c||!p||!c.AmConnected)return;
        var w=c.StartRpcImmediately(p.NetId,OrbitPeerRules.Rpc,SendOption.Reliable,recipient);
        try{w.Write(OrbitPeerRules.Magic);w.Write(OrbitPeerRules.Protocol);w.Write(c.GameId);w.Write(kind);w.Write(++peerSequence);w.Write(action);w.Write(target);w.Write(player);w.Write(amount);w.Write(text);c.FinishRpcImmediately(w);}
        catch{w.Recycle();throw;}
    }
    [HideFromIl2Cpp]
    private bool RequestPeerAction(byte action,PlayerControl? target,int amount=0,string text="")
    {
        if(!HasSharedHostPermission()){ExplainAction("Host tools: this host has not granted compatible Orbit permissions.");return false;}
        if(Time.unscaledTime<nextPeerSend){ExplainAction("Host tools: wait briefly for the previous request.");return false;}
        nextPeerSend=Time.unscaledTime+.35f;
        try{SendPeerPacket(3,peerHost,action,target?target!.NetId:0,target?target!.PlayerId:PlayerVoteArea.SkippedVote,amount,remoteHostNonce+"|"+text);ExplainAction("Orbit request sent to the host; waiting for confirmation.");return true;}
        catch(Exception ex){FeatureError("Orbit host request",ex);return false;}
    }
    [HideFromIl2Cpp]
    internal bool HandleOrbitRpc(PlayerControl source,byte call,Hazel.MessageReader reader)
    {
        if(call!=OrbitPeerRules.Rpc)return false;
        try
        {
            var c=AmongUsClient.Instance;
            if(!c||!source||reader.BytesRemaining<25||reader.BytesRemaining>512)return true;
            if(reader.ReadUInt32()!=OrbitPeerRules.Magic||reader.ReadByte()!=OrbitPeerRules.Protocol)return true;
            var game=reader.ReadInt32();var kind=reader.ReadByte();var sequence=reader.ReadUInt32();var action=reader.ReadByte();var net=reader.ReadUInt32();var id=reader.ReadByte();var amount=reader.ReadInt32();
            // Reject oversized strings before the native parser allocates them.
            var length=reader.ReadPackedInt32();if(length<0||length>400||length!=reader.BytesRemaining)return true;var text=System.Text.Encoding.UTF8.GetString(reader.ReadBytes(length).ToArray());if(text.Length>200||reader.BytesRemaining!=0)return true;
            var sender=InnerNetClient.CurrentClient;
            if(game!=c.GameId||sender>=0&&sender!=source.OwnerId)return true;
            // Retired 3.44 camera leases. Cameras now use host-targeted native state.
            if(kind==5||kind==6)return true;
            if(kind==0)
            {
                if(source.OwnerId!=c.HostId||c.AmHost||text.Length!=32)return true;
                if(amount==1)NoteCompatiblePeer(source);
                peerGame=game;peerHost=c.HostId;
                if(amount!=1||remoteHostNonce!=text||Time.unscaledTime>=remoteGrantUntil)lastPeerPreferences="";remoteHostNonce=text;
                remoteGrantUntil=amount==1?Time.unscaledTime+12:0;
                if(amount==1)SendPeerPacket(1,c.HostId,0,0,0,0,text);
                return true;
            }
            if(kind==1)
            {
                if(!c.AmHost||!shareHostTools||text!=peerNonce||source.OwnerId==c.HostId)return true;
                if(!orbitPeers.TryGetValue(source.OwnerId,out var peer)||peer.Net!=source.NetId)orbitPeers[source.OwnerId]=peer=new OrbitPeer{Net=source.NetId};
                peer.LastSeen=Time.unscaledTime;NoteCompatiblePeer(source);return true;
            }
            if(kind==4)
            {if(source.OwnerId==c.HostId&&!c.AmHost)ExplainAction("Host: "+text);return true;}
            if(kind!=3||!c.AmHost||!shareHostTools)return true;
            var split=text.IndexOf('|');if(split!=32)return true;
            var known=orbitPeers.TryGetValue(source.OwnerId,out var entry)&&entry!.Net==source.NetId&&Time.unscaledTime-entry.LastSeen<16;
            if(!OrbitPeerRules.Accept(game,c.GameId,source.OwnerId,sender,c.HostId,true,shareHostTools,known,text[..split]==peerNonce,sequence,entry?.LastSequence??0))return true;
            if(Time.unscaledTime<entry!.NextRequest)return true;
            entry.LastSequence=sequence;entry.NextRequest=Time.unscaledTime+.25f;entry.LastSeen=Time.unscaledTime;
            var target=id==PlayerVoteArea.SkippedVote?null:FindHostPlayer(id);
            if(id!=PlayerVoteArea.SkippedVote&&(!target||target!.NetId!=net)||id==PlayerVoteArea.SkippedVote&&net!=0){SendPeerPacket(4,source.OwnerId,action,0,0,0,"Target changed; request cancelled.");return true;}
            var result=ExecutePeerAction(source,target,entry,action,amount,text[(split+1)..]);
            SendPeerPacket(4,source.OwnerId,action,0,0,0,Clean(result,160));
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Orbit peer packet ignored: "+ex.Message);}
        return true;
    }
    [HideFromIl2Cpp]
    private string ExecutePeerAction(PlayerControl source,PlayerControl? target,OrbitPeer peer,byte action,int amount,string text)
    {
        var c=AmongUsClient.Instance;
        switch(action)
        {
            case 1:
                var names=text.Split('|');if(names.Length!=2||!InsightRules.LivingRoles.Contains(names[0])||!InsightRules.GhostRoles.Contains(names[1]))return "Unknown role choice.";
                peer.Flags=amount&63;peer.Start=names[0];peer.Death=names[1];return "Personal settings and role choices accepted.";
            case 2:
                if(!target||target==source||target!.OwnerId==c.HostId||!c.CanKick())return "Kick requires an eligible non-host target in this lobby.";
                return TryNativeKick(target,target!.OwnerId,target.NetId,target.PlayerId,c.GameId,out var kickStatus,true)?"Kick sent through the actual host.":kickStatus;
            case 3:
            case 4:
                return "Vote editing is exclusive to the actual lobby host.";
            case 5:
                if(c.IsGameStarted||!NormalRoleMode()||!target||text!="Automatic"&&!InsightRules.LivingRoles.Contains(text))return "Role choice needs an eligible player before a normal round.";
                if(text=="Automatic")rosterRoles.Remove(target!.OwnerId);else rosterRoles[target!.OwnerId]=new RoleChoice(target!.PlayerId,target!.OwnerId,target.NetId,text);
                assignRosterRoles=true;return "Prematch role choice accepted.";
            case 6:
                if(!c.IsGameStarted||source.Data.IsDead||MeetingHud.Instance||IntroCutscene.Instance||source.inVent||source.onLadder||source.inMovingPlat||source.walkingToVent||source.isKilling||source.shapeshifting||source.petting)return "Self-death is unavailable in the current state.";
                source.RpcMurderPlayer(source,true);
                return "Self-death requested by the host.";
            default:return "This shared action is not supported.";
        }
    }
    [HideFromIl2Cpp]
    private bool PeerHasFlag(PlayerControl player,int flag)
    {var c=AmongUsClient.Instance;return c&&c.AmHost&&shareHostTools&&player&&orbitPeers.TryGetValue(player.OwnerId,out var peer)&&peer.Net==player.NetId&&Time.unscaledTime-peer.LastSeen<16&&(peer.Flags&flag)!=0;}
    private bool HasPeerStartRoles()=>shareHostTools&&orbitPeers.Values.Any(p=>(p.Flags&16)!=0);
    [HideFromIl2Cpp]
    private void AddPeerStartRoles(NativeRoleBatch batch)
    {foreach(var item in orbitPeers){var p=FindPeerPlayer(item.Key);if(p&&PeerHasFlag(p!,16)&&batch.Teams.ContainsKey(item.Value.Start))batch.Requested[p!.PlayerId]=item.Value.Start;}}
    [HideFromIl2Cpp]
    private bool ApplyPeerDeathRole(PlayerControl player)
    {
        if(!PeerHasFlag(player,32)||player.Data?.IsDead!=true||!NormalRoleMode())return false;
        var peer=orbitPeers[player.OwnerId];if(peer.DeathConsumed)return false;var name=peer.Death;
        if(!Enum.TryParse<RoleTypes>(name,out var role)||!RoleManager.IsGhostRole(role))return false;
        peer.DeathConsumed=true;player.RpcSetRole(role,false);return true;
    }
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.HandleRpc))]
internal static class OrbitSharedRpc
{private static bool Prefix(PlayerControl __instance,byte __0,Hazel.MessageReader __1)=>OrbitOverlay.Current?.HandleOrbitRpc(__instance,__0,__1)!=true;}
