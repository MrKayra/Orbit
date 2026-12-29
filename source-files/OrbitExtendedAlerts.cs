using AmongUs.InnerNet.GameDataMessages;
using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private static readonly SystemTypes[] monitoredRepairs={SystemTypes.Reactor,SystemTypes.Laboratory,SystemTypes.Comms,SystemTypes.Electrical,SystemTypes.HeliSabotage,SystemTypes.LifeSupp};
    private readonly HashSet<int> currentRoster=new();
    // Volatile, per-process hashes. No profile database or network lookup.
    private readonly Dictionary<(int,int),(int Game,int Id,uint Net,string Kind)> priorEvidence=new();
    [HideFromIl2Cpp]
    private void RememberEvidence(PlayerControl p,string kind){
        var c=AmongUsClient.Instance;
        var id=c.FindClientById(p.OwnerId);
        if(id==null||string.IsNullOrWhiteSpace(id.ProductUserId)||string.IsNullOrWhiteSpace(id.FriendCode))return;
        if(priorEvidence.Count>=128)priorEvidence.Clear();
        priorEvidence[(id.ProductUserId.GetHashCode(),id.FriendCode.GetHashCode())]=(c.GameId,p.OwnerId,p.NetId,kind);
    }
    [HideFromIl2Cpp]
    private bool ObserveLobbyShared(RpcCalls action){
        if(AmongUsClient.Instance.IsGameStarted||!LobbyBehaviour.Instance||ShipStatus.Instance)return false;
        var f=AlertSession.Lobby(action.ToString(),Time.unscaledTime-alertPhaseStart>3);
        if(f==null)return false;
        CheatNotice(f,RemoteSender());return true;
    }

    [HideFromIl2Cpp]
    private void SampleConnections(float now){
        var c=AmongUsClient.Instance;
        var ship=ShipStatus.Instance;
        if(c.IsGameStarted){
            if(!ship||ship.Systems==null)return;
            foreach(var key in monitoredRepairs){
                if(!ship.Systems.ContainsKey(key))continue;
                var s=ship.Systems[key]?.TryCast<IActivatable>();
                if(s!=null)alertSession.ObserveSystem(key.ToString(),s.IsActive,now);
            }
            return;
        }
        if(!LobbyBehaviour.Instance||c.allClients==null||c.NetworkMode!=NetworkModes.OnlineGame)return;
        currentRoster.Clear();
        foreach(var entry in c.allClients){
            if(entry==null||entry.Id<0||entry.Id==c.ClientId)continue;
            currentRoster.Add(entry.Id);
            var p=entry.Character;
            bool loaded=p&&p.Data!=null&&!p.Data.IsIncomplete;
            if(c.AmHost&&alertSession.Loading(entry.Id,now,loaded))
                CheatNotice(new("load-"+entry.Id,"Client "+entry.Id+" has not finished loading after 25s. Connection delay is possible.","LOADING DELAY"));
            if(!loaded||p.AmOwner||p.Data!.Disconnected||p.OwnerId!=entry.Id)continue;
            if(!alertSeen.TryGetValue(p.OwnerId,out var seen)||seen.Net!=p.NetId){
                alertSeen[p.OwnerId]=new SeenPlayer(p.NetId,now);continue;
            }
            if(priorEvidence.Count>0&&!string.IsNullOrWhiteSpace(entry.ProductUserId)&&!string.IsNullOrWhiteSpace(entry.FriendCode)){
                var key=(entry.ProductUserId.GetHashCode(),entry.FriendCode.GetHashCode());
                if(priorEvidence.TryGetValue(key,out var prior)&&(prior.Game!=c.GameId||prior.Id!=entry.Id||prior.Net!=p.NetId)){
                    priorEvidence[key]=(c.GameId,entry.Id,p.NetId,prior.Kind);
                    CheatNotice(new("rejoin","Previously observed "+prior.Kind+" traffic this session. Current client unknown.","PRIOR OBSERVATION"),p);
                }
            }
            if(now-seen.Since<3||alertSession.AlreadyCheckedPlatform(p.OwnerId,p.NetId))continue;
            var data=entry.PlatformData;
            if(data==null)continue;
            CheatNotice(alertSession.Platform(p.OwnerId,p.NetId,now,(int)data.Platform,data.PlatformName,data.XboxPlatformId,data.PsnPlatformId),p);
        }
        alertSession.DropMissing(currentRoster);
        if(alertSeen.Count>currentRoster.Count)
            foreach(var id in alertSeen.Keys.ToArray())if(!currentRoster.Contains(id))alertSeen.Remove(id);
    }

    [HideFromIl2Cpp]
    private PlayerControl? RemoteSender(){
        var c=AmongUsClient.Instance;int sender=InnerNetClient.CurrentClient;
        if(!c.AmHost||c.HostId<0||sender<0||sender==c.HostId)return null;
        var p=c.FindClientById(sender)?.Character;
        return p&&p!.OwnerId==sender&&CheatSubject(p)?p:null;
    }
    [HideFromIl2Cpp]
    private static PlayerControl? SubjectByNet(uint id){
        var c=AmongUsClient.Instance;
        if(c.allClients!=null)foreach(var client in c.allClients){
            var p=client?.Character;
            if(p&&p!.NetId==id&&p.Data!=null&&!p.Data.Disconnected)return p;
        }
        return null;
    }
    [HideFromIl2Cpp]
    private static bool TransitBusy(PlayerControl p)=>p.onLadder||p.inMovingPlat||p.MyPhysics?.Animations?.IsPlayingAnyLadderAnimation()==true;

    // Check length before allocating, including for untrusted extension payloads.
    [HideFromIl2Cpp]
    private static string? ReadAlertText(MessageReader r,int max){
        if(r.BytesRemaining<=0)return null;
        uint n=0;
        for(int i=0;i<3;i++){
            if(r.BytesRemaining<=0)return null;
            var b=r.ReadByte();n|=(uint)(b&127)<<(7*i);
            if(b>=128)continue;
            if(n>max||n>r.BytesRemaining)return null;
            var bytes=new byte[n];
            for(int j=0;j<n;j++)bytes[j]=r.ReadByte();
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        return null;
    }
    [HideFromIl2Cpp]
    private static CheatFinding? ExtensionEvidence(PlayerControl p,byte id,MessageReader r){
        if(r.BytesRemaining>1024)return null;
        string? family=null;
        switch(id){
            case 164:if(r.BytesRemaining==0)family="SickoMenu";break;
            case 85:if(r.BytesRemaining>0&&r.ReadByte()==p.PlayerId)family="AUM";break;
            case 101:
                if(!string.IsNullOrEmpty(ReadAlertText(r,80))&&ReadAlertText(r,512)!=null&&r.BytesRemaining==4&&r.ReadUInt32()<Palette.PlayerColors.Length)family="AUM chat";
                break;
            case 201:
                if(r.BytesRemaining<13)break;
                r.ReadByte();
                if(r.ReadPackedInt32()==p.PlayerId&&ReadAlertText(r,80)!=null&&ReadAlertText(r,512)!=null&&r.BytesRemaining==9)family="ModMenuCrew chat";
                break;
            case 202:
                if(!string.IsNullOrEmpty(ReadAlertText(r,64))&&r.BytesRemaining>=2&&r.ReadByte()==p.PlayerId&&!string.IsNullOrEmpty(ReadAlertText(r,48)))family="ModMenuCrew";
                break;
            case 250:case 119:
                return new("channel-"+id,"Received a message on a channel also used by KillNetwork. Client unknown.","CUSTOM TRAFFIC");
        }
        return family==null?null:new("format-"+id,"Received a "+family+" compatible message. Client identity unconfirmed.","MOD TRAFFIC");
    }

    [HideFromIl2Cpp]
    private bool InspectExtra(PlayerControl p,RpcCalls rpc,MessageReader r,float now){
        var c=AmongUsClient.Instance;
        var data=p.Data;
        bool lobby=!c.IsGameStarted&&LobbyBehaviour.Instance&&!ShipStatus.Instance;
        switch(rpc){
            case RpcCalls.SetName:case RpcCalls.CheckName:{
                bool request=rpc==RpcCalls.CheckName;
                if(request&&!c.AmHost||r.BytesRemaining<1||r.BytesRemaining>512)return true;
                if(!request&&r.BytesRemaining<5)return true;
                uint target=request?p.NetId:r.ReadUInt32();
                var name=ReadAlertText(r,500);
                if(name!=null&&r.BytesRemaining==0)
                    CheatNotice(alertSession.Identity(p.OwnerId,p.NetId,now,name,c.FindClientById(p.OwnerId)?.PlayerName,request,c.NetworkMode==NetworkModes.OnlineGame,!request&&target!=p.NetId&&target!=data.NetId),p);
                return true;
            }
            case RpcCalls.SetStartCounter:
                if(r.BytesRemaining is >=2 and <=6){
                    r.ReadPackedInt32();
                    if(r.BytesRemaining==1){
                        var count=(sbyte)r.ReadByte();
                        if(count < -1||count!=-1&&(p.OwnerId!=c.HostId||c.IsGameStarted))
                            CheatNotice(new("counter","Countdown update conflicts with host or lobby state.","COUNTDOWN CONFLICT"),p);
                    }
                }
                return true;
            case RpcCalls.CheckColor:
                if(r.BytesRemaining==1)CheatNotice(CheatAlertRules.Color(r.ReadByte(),Palette.PlayerColors.Length),p);
                return true;
            case RpcCalls.SetHatStr:case RpcCalls.SetSkinStr:case RpcCalls.SetVisorStr:case RpcCalls.SetNamePlateStr:case RpcCalls.SetPetStr:
            case RpcCalls.SetHat_Deprecated:case RpcCalls.SetSkin_Deprecated:case RpcCalls.SetVisor_Deprecated:case RpcCalls.SetNamePlate_Deprecated:case RpcCalls.SetPet_Deprecated:
            case RpcCalls.SetColor:
                if(CheatMapReady(p)&&p.CurrentOutfitType==PlayerOutfitType.Default&&!p.shapeshifting&&p.roleAssigned&&!data.IsDead)
                    CheatNotice(new("cosmetic","Received a "+rpc+" change during play.","OUTFIT CHANGE"),p);
                return rpc!=RpcCalls.SetColor;
            case RpcCalls.Pet:
                if((lobby&&now-alertPhaseStart>4||CheatMapReady(p))&&p.CurrentOutfit!=null&&p.CurrentOutfit.PetId==PetData.EmptyId)
                    CheatNotice(new("pet","Pet interaction without an equipped pet.","OUTFIT CONFLICT"),p);
                return true;
            case RpcCalls.SendChat:case RpcCalls.SendQuickChat:{
                bool quick=rpc==RpcCalls.SendQuickChat;
                if(quick&&r.BytesRemaining==0)CheatNotice(new("empty-quick","Empty Quick Chat message.","CHAT CONFLICT"),p);
                else if(!quick&&c.AmHost&&c.LastServerChatMode==(byte)QuickChatModes.QuickChatOnly)
                    CheatNotice(new("free-chat","Free Chat received in a Quick Chat only lobby.","CHAT CONFLICT"),p);
                else if(!data.IsDead&&p.roleAssigned&&CheatMapReady(p)&&!ExileController.Instance&&now-cheatLastMeeting>5)
                    CheatNotice(new("round-chat","Living player chat during active play outside a meeting.","CHAT CONFLICT"),p);
                var terms=Plugin.Instance.AlertChatTerms?.Value;
                if(!quick&&!string.IsNullOrWhiteSpace(terms)&&r.BytesRemaining is >0 and <=1024){
                    var body=ReadAlertText(r,1024);
                    if(body!=null)foreach(var word in terms.Split('|',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){
                        if(!body.Contains(word,StringComparison.OrdinalIgnoreCase))continue;
                        CheatNotice(new("chat-rule","Chat matched a local watch phrase.","CHAT WATCH"),p);break;
                    }
                }
                return true;
            }
            case RpcCalls.SetScanner:case RpcCalls.PlayAnimation:{
                bool scan=rpc==RpcCalls.SetScanner;
                if(scan&&(r.BytesRemaining is <1 or >2||r.ReadByte()!=1))return true;
                if(lobby&&scan&&now-alertPhaseStart>3)CheatNotice(new("lobby-scan","Scanner turned on in the lobby.","TASK CONFLICT"),p);
                if(!CheatMapReady(p)||HideAndSeekMode()||!p.roleAssigned||data.Role==null)return true;
                string? reason=scan&&!ShipStatus.Instance.MedScanner?"Map has no scanner.":
                    data.Role.IsImpostor?"Visual task for an impostor.":
                    GameManager.Instance&&GameManager.Instance.LogicOptions?.GetVisualTasks()==false?"Task animation with visual tasks disabled.":null;
                if(reason==null&&scan&&data.Tasks!=null&&data.Tasks.Count>0){
                    bool found=false;
                    foreach(var t in data.Tasks)if(t==null||t.TypeId==(byte)TaskTypes.SubmitScan){found=true;break;}
                    if(!found)reason="Scanner activated without an assigned scan.";
                }
                if(reason!=null)CheatNotice(new("visual-"+rpc,reason,"TASK CONFLICT"),p);
                return true;
            }
            case RpcCalls.ProtectPlayer:case RpcCalls.StartVanish:case RpcCalls.StartAppear:case RpcCalls.Shapeshift:
                if(CheatMapReady(p)&&p.roleAssigned&&data.Role!=null&&!HideAndSeekMode())InspectAbility(p,rpc,r);
                return true;
            case RpcCalls.SnapTo:
                if(MeetingSettled()&&!data.IsDead)CheatNotice(new("meeting-move","Position snap during an active meeting.","MEETING MOVEMENT"),p);
                return true;
            default:return false;
        }
    }

    [HideFromIl2Cpp]
    private void InspectAbility(PlayerControl p,RpcCalls rpc,MessageReader r){
        var key=rpc switch{RpcCalls.ProtectPlayer=>"CheckProtect",RpcCalls.StartVanish=>"CheckVanish",RpcCalls.StartAppear=>"CheckAppear",RpcCalls.Shapeshift=>"CheckShapeshift",_=>rpc.ToString()};
        var role=p.Data.Role;
        bool skip=false;
        PlayerControl? target=null;
        if(key is "CheckMurder" or "CheckProtect" or "CheckShapeshift" && r.BytesRemaining is >0 and <=12)
            target=SubjectByNet(r.ReadPackedUInt32());
        if(key is "CheckAppear" or "CheckShapeshift" && r.BytesRemaining==1)skip=r.ReadByte()==0;
        if(rpc==RpcCalls.Shapeshift&&target==p||rpc==RpcCalls.StartAppear&&p.Data.IsDead)return;
        var finding=AlertSession.Ability(key,role.Role.ToString(),p.Data.IsDead,role.IsImpostor);
        if(finding==null&&((key=="CheckProtect"&&role.IsImpostor)||(key is "CheckShapeshift" or "CheckAppear" or "CheckVanish" && !role.IsImpostor)))
            finding=new("team-"+key,key+" conflicts with the observed team.","ROLE CONFLICT");
        finding??=AlertSession.State(key,p.inVent,TransitBusy(p),p.shapeshifting,role.TryCast<PhantomRole>()?.IsInvisible==true,skip);
        if(finding==null&&target&&target!.roleAssigned&&target.Data.Role!=null&&rpc is RpcCalls.CheckMurder or RpcCalls.CheckProtect)
            finding=TargetConflict(p,target,key);
        CheatNotice(finding,p);
    }
    [HideFromIl2Cpp]
    private CheatFinding? TargetConflict(PlayerControl p,PlayerControl t,string key){
        if(t.Data.IsDead&&key!="CheckProtect"){
            var burst=alertSession.DeadTarget(t.NetId,Time.unscaledTime);
            if(burst!=null)return burst;
        }
        return AlertSession.Combat(key,p==t,t.Data.IsDead,t.Data.Role.IsImpostor,t.inVent||TransitBusy(t),
            Vector2.Distance(t.GetTruePosition(),p.GetTruePosition()),AmongUsClient.Instance.Ping);
    }
    [HideFromIl2Cpp]
    internal void ObserveMurderResult(PlayerControl p,PlayerControl t,MurderResultFlags flags){
        try{
            if((flags&MurderResultFlags.Succeeded)==0||!AlertScope()||!CheatSubject(p)||!t||!CheatMapReady(p)||HideAndSeekMode()||
               !p.roleAssigned||!t.roleAssigned||p.Data?.Role==null||t.Data?.Role==null||t.Data.Disconnected)return;
            checkedRules++;
            var role=p.Data.Role;
            var finding=AlertSession.Ability("CheckMurder",role.Role.ToString(),p.Data.IsDead,role.IsImpostor)
                ??AlertSession.State("MurderPlayer",p.inVent,TransitBusy(p),p.shapeshifting,role.TryCast<PhantomRole>()?.IsInvisible==true,false)
                ??TargetConflict(p,t,"MurderPlayer");
            CheatNotice(finding,p);
        }catch(Exception ex){CheatDecodeFailure("Combat result",ex);}
    }

    [HideFromIl2Cpp]
    private bool MeetingSettled()=>MeetingHud.Instance&&MeetingHud.Instance.gameObject.activeInHierarchy&&!ExileController.Instance&&alertMeetingStart>=0&&Time.unscaledTime-alertMeetingStart>5;
    [HideFromIl2Cpp]
    internal void ObserveMovement(PlayerControl p,bool initial){
        try{
            if(initial||!CheatAlertsEnabled||!MeetingSettled()||!AlertScope()||!CheatSubject(p)||p.Data==null||p.Data.IsDead)return;
            CheatNotice(new("meeting-move","Position data received during an active meeting.","MEETING MOVEMENT"),p);
        }catch(Exception ex){CheatDecodeFailure("Position",ex);}
    }
    [HideFromIl2Cpp]
    internal void InspectLifecycle(MessageReader r){
        if(!CheatAlertsEnabled||r==null)return;
        var pos=r.Position;
        try{
            var tag=(GameDataTypes)r.Tag;
            if(tag is not (GameDataTypes.ReadyFlag or GameDataTypes.SceneChangeFlag or GameDataTypes.DespawnFlag)||!AlertScope()||r.BytesRemaining<=0)return;
            var c=AmongUsClient.Instance;
            if(tag==GameDataTypes.DespawnFlag){
                if(r.BytesRemaining>5||!CheatMapReady()||ExileController.Instance)return;
                var id=r.ReadPackedUInt32();
                if(r.BytesRemaining!=0)return;
                var obj=c.FindObjectByNetId<InnerNetObject>(id);
                if(!obj||obj.TryCast<NetworkedPlayerInfo>()!=null||obj.TryCast<LobbyBehaviour>()!=null)return;
                var player=SubjectByNet(id);
                if(c.AmHost||obj.AmOwner||player)
                    CheatNotice(new("despawn","Received removal of an active network object during play. A disconnect is possible.","OBJECT REMOVAL"),player);
                return;
            }
            if(!c.AmHost||r.BytesRemaining>260)return;
            var owner=r.ReadPackedInt32();
            if(owner<0||owner==c.ClientId)return;
            var entry=c.FindClientById(owner);
            if(tag==GameDataTypes.ReadyFlag&&r.BytesRemaining!=0)return;
            if(entry==null){
                if(Time.unscaledTime-alertPhaseStart>3)CheatNotice(new("unknown-"+tag,"Received "+tag+" for a client absent from the roster.","CLIENT STATE"));
                return;
            }
            if(tag==GameDataTypes.ReadyFlag&&entry.IsReady)
                CheatNotice(new("repeat-ready","Ready message received for an already ready client.","CLIENT STATE"),entry.Character);
            if(tag==GameDataTypes.SceneChangeFlag&&ReadAlertText(r,240)=="Tutorial"&&c.NetworkMode==NetworkModes.OnlineGame)
                CheatNotice(new("scene","Tutorial scene requested during an online session.","SCENE CONFLICT"),entry.Character);
        }catch(Exception ex){CheatDecodeFailure("Client state",ex);}finally{r.Position=pos;}
    }

    [HideFromIl2Cpp]
    private static bool FarFromRepair(PlayerControl p,SystemTypes system){
        var c=AmongUsClient.Instance;
        if(!c.AmHost||c.Ping>300||p.Data.IsDead||p.inVent||TransitBusy(p))return false;
        TaskTypes task=system switch{
            SystemTypes.Electrical=>TaskTypes.FixLights,SystemTypes.Comms=>TaskTypes.FixComms,
            SystemTypes.Reactor=>TaskTypes.ResetReactor,SystemTypes.Laboratory=>TaskTypes.ResetSeismic,
            SystemTypes.HeliSabotage=>TaskTypes.StopCharles,SystemTypes.LifeSupp=>TaskTypes.RestoreOxy,_=>TaskTypes.None
        };
        var consoles=ShipStatus.Instance.AllConsoles;
        if(task==TaskTypes.None||consoles==null)return false;
        bool found=false;
        var at=p.GetTruePosition();
        foreach(var panel in consoles){
            if(!panel||panel.TaskTypes==null)continue;
            foreach(var kind in panel.TaskTypes){
                if(kind!=task)continue;
                found=true;
                if(Vector2.Distance(at,panel.transform.position)<=4f+c.Ping*.006f)return false;
            }
        }
        return found;
    }
    [HideFromIl2Cpp]
    private void InspectSystemAction(SystemTypes type,byte operation,uint net){
        var c=AmongUsClient.Instance;
        var ship=ShipStatus.Instance;
        var system=ship.Systems[type];
        var p=SubjectByNet(net);
        if(!p||!CheatSubject(p)||!p!.roleAssigned||p.Data?.Role==null||system==null)return;
        var sender=RemoteSender();
        if(sender&&sender!=p){
            CheatNotice(new("system-owner","System action referenced another player's object.","SYSTEM CONFLICT"),sender);
            return;
        }
        bool guest=sender&&sender==p;
        if(type==SystemTypes.Sabotage){
            string? why=HideAndSeekMode()?"Sabotage during Hide and Seek.":
                !p.Data.Role.IsImpostor?"Sabotage for a non-impostor role.":
                p.inVent?"Sabotage while shown inside a vent.":
                c.AmHost&&system.TryCast<SabotageSystemType>()?.Timer>1.5f?"Sabotage received during cooldown.":null;
            if(why!=null)CheatNotice(new("sabotage-state",why,"SABOTAGE CONFLICT"),p);
            return;
        }
        // Operation 128 can also be an ordinary unlock for door ID zero.
        if(type==SystemTypes.Doors&&operation==128&&(ship.AllDoors==null||ship.AllDoors.Length==0||ship.AllDoors.Any(d=>d&&d.Id==0)))return;
        var active=system.TryCast<IActivatable>()?.IsActive;
        bool hq=type==SystemTypes.Comms&&system.TryCast<HqHudSystemType>()!=null;
        bool far=active==true&&FarFromRepair(p,type);
        var key=type.ToString();
        var finding=AlertSession.Repair(key,operation,guest,hq,p.Data.IsDead,
            c.AmHost&&active==false&&alertSession.SettledInactive(key,Time.unscaledTime),far,active==true);
        if(finding==null&&c.AmHost&&active==true&&type is SystemTypes.Reactor or SystemTypes.Laboratory &&(operation&64)!=0){
            var pairs=system.TryCast<ReactorSystemType>()?.UserConsolePairs;
            if(pairs!=null)foreach(var pair in pairs)if(pair.Item1==p.PlayerId&&pair.Item2!=(operation&3)){
                finding=new("duplicate-console","Same player activated two reactor consoles.","SYSTEM CONFLICT");break;
            }
        }
        CheatNotice(finding,p);
    }
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.MurderPlayer))]
internal static class ObserveCombatResult
{private static void Prefix(PlayerControl __instance,PlayerControl __0,MurderResultFlags __1)=>OrbitOverlay.Current?.ObserveMurderResult(__instance,__0,__1);}
[HarmonyPatch(typeof(CustomNetworkTransform),nameof(CustomNetworkTransform.Deserialize))]
internal static class ObserveMeetingMovement
{private static void Prefix(CustomNetworkTransform __instance,bool __1){
    if(MeetingHud.Instance&&!__1)OrbitOverlay.Current?.ObserveMovement(__instance.myPlayer,__1);
}}
[HarmonyPatch(typeof(InnerNetClient),"HandleGameDataInner")]
internal static class ObserveLifecycle
{private static void Prefix(MessageReader __0)=>OrbitOverlay.Current?.InspectLifecycle(__0);}
