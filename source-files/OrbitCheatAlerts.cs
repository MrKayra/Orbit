using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private readonly CheatAlertLimiter cheatAlertLimiter=new();
    private readonly AlertSession alertSession=new();
    private readonly Dictionary<int,SeenPlayer> alertSeen=new();
    private readonly Queue<string> recentFindings=new();
    private static readonly HashSet<byte> nativeCalls=new(Enum.GetValues<RpcCalls>().Select(r=>(byte)r));
    private long levelMessages,checkedRules,alertSuppressed,customMessages,alertSkipped;
    private float cheatLastMeeting,nextLevelSample,alertPhaseStart,alertMeetingStart=-1;
    private bool trackingAlerts;
    private int alertLobby,alertHost;
    private bool CheatAlertsEnabled=>Opt(AdvancedFeature.CheatDetection)&&!featuresPaused;

    [HideFromIl2Cpp]
    private bool AlertScope(){
        var c=AmongUsClient.Instance;
        if(!CheatAlertsEnabled)priorEvidence.Clear();
        if(!CheatAlertsEnabled||!c||!c.AmConnected||c.NetworkMode==NetworkModes.FreePlay){
            if(trackingAlerts){
                alertSession.Clear();alertSeen.Clear();cheatAlertLimiter.Clear();recentFindings.Clear();
                trackingAlerts=false;alertMeetingStart=-1;
            }
            return false;
        }
        if(alertSession.Begin(c.GameId,c.HostId,c.IsGameStarted)){
            alertSeen.Clear();alertPhaseStart=Time.unscaledTime;nextLevelSample=0;alertMeetingStart=-1;
            cheatAlertLimiter.Clear();
            if(!trackingAlerts||alertLobby!=c.GameId||alertHost!=c.HostId){
                recentFindings.Clear();alertLobby=c.GameId;alertHost=c.HostId;
                cheatMessages=cheatSubjects=cheatGraceSkips=cheatDecodeErrors=cheatNotices=0;
                levelMessages=checkedRules=alertSuppressed=customMessages=alertSkipped=0;
                cheatLastPacket=cheatLastIssue="None";cheatLastTraffic=-1;
            }
            trackingAlerts=true;
            Plugin.Instance.Log.LogInfo("Cheat Alerts monitoring "+(c.IsGameStarted?"round":"lobby")+(c.AmHost?" as host":" as guest"));
        }
        return true;
    }
    [HideFromIl2Cpp]
    private void SampleAlertState(){
        if(!AlertScope())return;
        var now=Time.unscaledTime;
        if(MeetingHud.Instance&&MeetingHud.Instance.gameObject.activeInHierarchy){
            if(alertMeetingStart<0)alertMeetingStart=now;
            cheatLastMeeting=now;
        }else alertMeetingStart=-1;
        if(now<nextLevelSample)return;
        nextLevelSample=now+.5f;
        foreach(var p in StableHostRoster()){
            if(!p||p.AmOwner||p.Data==null||p.Data.Disconnected||p.OwnerId<0)continue;
            if(!alertSeen.TryGetValue(p.OwnerId,out var seen)||seen.Net!=p.NetId)
                alertSeen[p.OwnerId]=new SeenPlayer(p.NetId,now);
            CheatNotice(alertSession.Level(p.OwnerId,p.NetId,p.Data.PlayerLevel,now,false,false),p);
        }
        alertSession.Prune(now);
        SampleConnections(now);
    }
    [HideFromIl2Cpp]
    private bool CheatSubject(PlayerControl? player){
        if(!player||player!.AmOwner||player==PlayerControl.LocalPlayer||player.OwnerId<0||player.Data?.Disconnected==true)return false;
        var entry=AmongUsClient.Instance.FindClientById(player.OwnerId);
        if(entry?.Character&&entry!.Character!=player)return false;
        cheatSubjects++;
        if(!alertSeen.TryGetValue(player.OwnerId,out var seen)||seen.Net!=player.NetId)
            alertSeen[player.OwnerId]=new SeenPlayer(player.NetId,Time.unscaledTime);
        return true;
    }
    [HideFromIl2Cpp]
    private bool CheatMapReady(PlayerControl? player=null){
        var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
        var ready=c&&c.IsGameStarted&&ship&&!IntroCutscene.Instance&&alertMeetingStart<0&&!MeetingHud.Instance&&
            cheatRoundShip==ship.Pointer&&Time.unscaledTime-cheatRoundSince>=3&&Time.unscaledTime-cheatLastMeeting>2;
        if(player)ready=ready&&alertSeen.TryGetValue(player!.OwnerId,out var seen)&&seen.Net==player.NetId&&Time.unscaledTime-seen.Since>=2;
        if(!ready)cheatGraceSkips++;
        return ready;
    }
    [HideFromIl2Cpp]
    private void CheatNotice(CheatFinding? finding,PlayerControl? context=null){
        if(finding==null||!CheatAlertsEnabled)return;
        var c=AmongUsClient.Instance;if(!c)return;
        uint net=context?context!.NetId:0;
        // Merge level changes into one live card, but retain distinct values in the local history.
        var category=finding.Code=="level-change"?finding.Code+":"+finding.Message:finding.Code;
        if(!cheatAlertLimiter.Accept(c.GameId,net,category,Time.unscaledTime)){alertSuppressed++;return;}
        string label=context?(context!.Data==null?"Player "+context.PlayerId:Clean(context.Data.PlayerName,28)):"Shared object";
        var message=label+" · "+finding.Message;
        if(recentFindings.Count>=5)recentFindings.Dequeue();
        recentFindings.Enqueue(message);
        cheatNotices++;
        PublishOrbitNotice(message,OrbitNoticeKind.Warning,finding.Title,9,"observe:"+c.GameId+":"+net+":"+finding.Code,0);
        Plugin.Instance.Log.LogInfo("Cheat Alerts finding="+finding.Code+" object="+net+" "+finding.Message);
    }
    [HideFromIl2Cpp]
    internal void NoteCompatiblePeer(PlayerControl p){
        try{
            if(!AlertScope()||!CheatSubject(p))return;
            checkedRules++;customMessages++;
            RememberEvidence(p,"Orbit compatibility");
            CheatNotice(alertSession.Peer(p.OwnerId,p.NetId,Time.unscaledTime),p);
        }catch(Exception ex){CheatDecodeFailure("Peer observation",ex);}
    }
    [HideFromIl2Cpp]
    private void CheckReceivedTask(PlayerControl p,uint id){
        if(!CheatMapReady(p)||HideAndSeekMode()||!p.roleAssigned||p.Data?.Role==null)return;
        var tasks=p.Data.Tasks;
        if(!p.Data.Role.IsImpostor&&(tasks==null||tasks.Count==0)){alertSkipped++;return;}
        var task=tasks==null?null:p.Data.FindTaskById(id);
        checkedRules++;
        CheatNotice(alertSession.Task(p.OwnerId,p.NetId,Time.unscaledTime,id,p.Data.Role.IsImpostor,task!=null,task?.Complete==true,!p.Data.IsDead),p);
    }
    [HideFromIl2Cpp]
    internal void InspectReport(PlayerControl player,NetworkedPlayerInfo? body){
        try{
            if(!AlertScope()||!CheatSubject(player)||player.Data==null||!player.roleAssigned)return;
            var c=AmongUsClient.Instance;
            if(!c.AmHost||!c.IsGameStarted||!ShipStatus.Instance||IntroCutscene.Instance)return;
            bool meeting=alertMeetingStart>=0&&Time.unscaledTime-alertMeetingStart>5;
            if(!meeting&&!CheatMapReady(player))return;
            checkedRules++;
            var movement=AlertSession.State("ReportDeadBody",false,TransitBusy(player),player.shapeshifting,false,false);
            CheatNotice(movement??AlertSession.Report(HideAndSeekMode(),meeting,body!=null&&body.PlayerId==player.PlayerId,
                body!=null&&!body.Disconnected&&!body.IsDead,player.Data.IsDead,player.inVent,body==null,player.RemainingEmergencies<=0),player);
        }catch(Exception ex){CheatDecodeFailure("Report",ex);}
    }
    [HideFromIl2Cpp]
    private void CheckAuthority(string action,PlayerControl? p){
        var c=AmongUsClient.Instance;
        if(!c.AmHost||c.HostId<0)return;
        var sender=InnerNetClient.CurrentClient;
        if(sender<0||sender==c.HostId)return;
        var entry=c.FindClientById(sender);
        if(entry==null||!entry.Character||entry.Character.OwnerId!=sender)return;
        if(p&&p!.OwnerId!=sender)return;
        checkedRules++;CheatNotice(AlertSession.Authority(action,true),entry.Character);
    }
    [HideFromIl2Cpp]
    internal void ObserveSharedAction(byte call){
        try{
            if((RpcCalls)call==RpcCalls.AddVote||!AlertScope())return;
            var action=(RpcCalls)call;
            if(action is RpcCalls.CastVote or RpcCalls.ClearVote or RpcCalls.SendChatNote && ObserveLobbyShared(action))return;
            if(action is not (RpcCalls.CloseMeeting or RpcCalls.VotingComplete or RpcCalls.ExtendLobbyTimer or RpcCalls.SetTasks or RpcCalls.StartMeeting))return;
            ObserveCheatTraffic("Shared / "+action);
            CheckAuthority(action.ToString(),null);
        }catch(Exception ex){CheatDecodeFailure("Shared actions",ex);}
    }
    // Each observer is void and restores the game reader even if decoding fails.
    [HideFromIl2Cpp]
    internal void InspectPlayerRpc(PlayerControl? player,byte call,MessageReader reader,int surface){
        if(!CheatAlertsEnabled||reader==null||(RpcCalls)call==RpcCalls.AddVote)return;
        var start=reader.Position;var rpc=(RpcCalls)call;
        try{
            if(!AlertScope())return;
            ObserveCheatTraffic(rpc+" / surface "+surface);
            if(!CheatSubject(player)){alertSkipped++;return;}
            var p=player!;var c=AmongUsClient.Instance;var now=Time.unscaledTime;
            if(call==OrbitPeerRules.Rpc)return; // Validated separately by the compatibility handler.
            if(!nativeCalls.Contains(call)){
                checkedRules++;customMessages++;
                var match=ExtensionEvidence(p,call,reader);
                if(match!=null&&RemoteSender()==p&&match.Title=="MOD TRAFFIC")RememberEvidence(p,"matching mod");
                CheatNotice(match??new("extension","Unrecognized game message "+call+". This can be a mod extension.","CUSTOM TRAFFIC"),p);return;
            }
            checkedRules++;
            var wrong=CheatAlertRules.Surface(rpc.ToString(),surface);
            if(wrong!=null){CheatNotice(wrong,p);return;}
            if(rpc==RpcCalls.SetLevel){
                if(reader.BytesRemaining is <1 or >5){alertSkipped++;return;}
                var value=reader.ReadPackedUInt32();
                if(reader.BytesRemaining!=0){alertSkipped++;return;}
                levelMessages++;checkedRules++;
                var active=c.IsGameStarted&&ShipStatus.Instance&&!IntroCutscene.Instance&&now-alertPhaseStart>=3;
                CheatNotice(alertSession.Level(p.OwnerId,p.NetId,value,now,true,active),p);
                return;
            }
            if(rpc is RpcCalls.SetRole or RpcCalls.SyncSettings or RpcCalls.SetInfected or RpcCalls.RejectShapeshift or RpcCalls.BootFromVent or RpcCalls.SetTasks or RpcCalls.ExtendLobbyTimer or RpcCalls.StartMeeting or RpcCalls.Exiled or RpcCalls.CloseMeeting or RpcCalls.VotingComplete){
                if(c.IsGameStarted||!LobbyBehaviour.Instance||AlertSession.Lobby(rpc.ToString(),true)==null)
                    CheckAuthority(rpc.ToString(),p);
            }
            if(!c.IsGameStarted&&LobbyBehaviour.Instance&&!ShipStatus.Instance){
                var stable=now-alertPhaseStart>3&&alertSeen.TryGetValue(p.OwnerId,out var seen)&&now-seen.Since>2;
                CheatNotice(AlertSession.Lobby(rpc.ToString(),stable),p);
            }
            if(p.Data==null){
                if(rpc==RpcCalls.CheckName)InspectExtra(p,rpc,reader,now);
                else alertSkipped++;
                return;
            }
            if(InspectExtra(p,rpc,reader,now))return;
            if(rpc==RpcCalls.CompleteTask){
                if(reader.BytesRemaining is <1 or >5){alertSkipped++;return;}
                var task=reader.ReadPackedUInt32();
                if(reader.BytesRemaining==0)CheckReceivedTask(p,task);else alertSkipped++;
            }else if(rpc is RpcCalls.CheckMurder or RpcCalls.CheckProtect or RpcCalls.CheckShapeshift or RpcCalls.CheckVanish or RpcCalls.CheckAppear){
                if(!c.AmHost||!CheatMapReady(p)||HideAndSeekMode()||!p.roleAssigned||p.Data.Role==null)return;
                checkedRules++;
                InspectAbility(p,rpc,reader);
            }else if(rpc==RpcCalls.SetColor){
                if(reader.BytesRemaining!=5){alertSkipped++;return;}
                var target=reader.ReadUInt32();var color=reader.ReadByte();
                var bad=CheatAlertRules.Color(color,Palette.PlayerColors.Length);
                if(bad==null&&p.Data.NetId!=0&&target!=p.NetId&&target!=p.Data.NetId&&target!=0)
                    bad=new("color-target","Color update references a different network object.","COLOR CONFLICT");
                CheatNotice(bad,p);
            }else if(rpc is RpcCalls.EnterVent or RpcCalls.ExitVent){
                if(!CheatMapReady(p))return;
                if(p.roleAssigned&&p.Data.Role!=null&&!p.Data.IsDead&&(HideAndSeekMode()?p.Data.Role.IsImpostor:!p.Data.Role.CanVent))
                    CheatNotice(new("vent-without-role",rpc+" conflicts with the received role.","VENT CONFLICT"),p);
                if(reader.BytesRemaining is <1 or >5)return;
                var id=reader.ReadPackedInt32();if(reader.BytesRemaining!=0)return;
                var vents=ShipStatus.Instance.AllVents;
                if(vents!=null&&vents.Length>0)CheatNotice(CheatAlertRules.Vent(id,vents.Any(v=>v&&v.Id==id)),p);
            }else if(rpc is RpcCalls.CheckZipline or RpcCalls.CheckSpore or RpcCalls.ClimbLadder or RpcCalls.UsePlatform or RpcCalls.UseZipline or RpcCalls.TriggerSpores){
                if(CheatMapReady(p)){
                    var finding=CheatAlertRules.Transit(rpc.ToString(),GameOptionsManager.Instance.CurrentGameOptions.MapId);
                    if(finding==null&&(rpc==RpcCalls.ClimbLadder&&p.Data.IsDead||rpc==RpcCalls.UsePlatform&&HideAndSeekMode()))
                        finding=new("travel-"+rpc,rpc+" conflicts with the mode or death state.","MOVEMENT CONFLICT");
                    CheatNotice(finding,p);
                }
            }
        }catch(Exception ex){CheatDecodeFailure(rpc.ToString(),ex);}finally{reader.Position=start;}
    }
    [HideFromIl2Cpp]
    internal void InspectShipCheatRpc(byte call,MessageReader reader)
    {
        if(!CheatAlertsEnabled||reader==null||(RpcCalls)call==RpcCalls.AddVote)return;var position=reader.Position;
        try{
            if(!AlertScope())return;
            ObserveCheatTraffic("Ship / "+(RpcCalls)call);
            if(ObserveLobbyShared((RpcCalls)call))return;
            var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
            if((RpcCalls)call==RpcCalls.StartMeeting)CheckAuthority("StartMeeting",null);
            if(!ship||!c.IsGameStarted)return;
            if((RpcCalls)call==RpcCalls.CloseDoorsOfType&&reader.BytesRemaining==1&&CheatMapReady()){
                var room=(SystemTypes)reader.ReadByte();var doors=ship.AllDoors;
                checkedRules++;
                var owner=RemoteSender();
                if(HideAndSeekMode()||owner&&owner!.roleAssigned&&owner.Data?.Role?.IsImpostor==false)
                    CheatNotice(new("door-role","Door closure conflicts with game mode or role.","DOOR CONFLICT"),owner);
                else if(doors!=null&&doors.Length>0&&!doors.Any(door=>door&&door.Room==room))
                    CheatNotice(new("door-room","Door request for a room with no registered doors.","DOOR CONFLICT"));
                return;
            }
            if(!c||!c.AmConnected||c.NetworkMode==NetworkModes.FreePlay||!ship||!CheatMapReady()||(RpcCalls)call!=RpcCalls.UpdateSystem)return;
            if(reader.BytesRemaining<3){alertSkipped++;return;}
            var system=(SystemTypes)reader.ReadByte();var net=reader.ReadPackedUInt32();
            if(system==SystemTypes.Ventilation&&reader.BytesRemaining>=4){
                var guest=RemoteSender();
                reader.ReadByte();reader.ReadUInt16();
                if(reader.ReadByte()==(byte)VentilationSystem.Operation.BootImpostors&&guest&&guest!.NetId==net)
                    CheatNotice(new("vent-force","Guest sent a host ventilation operation.","SYSTEM CONFLICT"),guest);
                return;
            }
            if(reader.BytesRemaining!=1){alertSkipped++;return;}
            var operation=reader.ReadByte();checkedRules++;
            if(reader.Position!=reader.Length)return; // Extended/native variants are not guessed at.
            var finding=CheatAlertRules.System((byte)system,ship.Systems.ContainsKey(system));
            if(finding==null&&system==SystemTypes.Sabotage){
                var target=(SystemTypes)operation;
                var supported=target is SystemTypes.Reactor or SystemTypes.Laboratory or SystemTypes.LifeSupp or SystemTypes.Comms or SystemTypes.Electrical or SystemTypes.HeliSabotage or SystemTypes.MushroomMixupSabotage;
                finding=CheatAlertRules.Sabotage(operation,ship.Systems.ContainsKey(target),supported);
            }
            if(finding!=null)CheatNotice(finding);
            else InspectSystemAction(system,operation,net);
        }catch(Exception ex){CheatDecodeFailure("Ship / "+(RpcCalls)call,ex);}finally{reader.Position=position;}
    }
}
[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.HandleRpc))]
internal static class ObserveMeetingAction
{private static void Prefix(byte __0)=>OrbitOverlay.Current?.ObserveSharedAction(__0);}
[HarmonyPatch(typeof(NetworkedPlayerInfo),nameof(NetworkedPlayerInfo.HandleRpc))]
internal static class ObserveInfoAction
{private static void Prefix(byte __0)=>OrbitOverlay.Current?.ObserveSharedAction(__0);}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.ReportDeadBody))]
internal static class ObserveReportObject
{private static void Prefix(PlayerControl __instance,NetworkedPlayerInfo __0)=>OrbitOverlay.Current?.InspectReport(__instance,__0);}
[HarmonyPatch(typeof(ShipStatus),nameof(ShipStatus.HandleRpc))]
internal static class ObserveShipCheatRpc
{private static void Prefix(byte __0,MessageReader __1)=>OrbitOverlay.Current?.InspectShipCheatRpc(__0,__1);}
