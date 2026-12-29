namespace OrbitMenu;

// Pure decisions only. No game, moderation, network or persistence dependencies.
internal sealed partial class AlertSession
{
    private sealed class Track {
        public uint? Received,Sample;
        public float SampleSince,LastSeen;
        public bool ModSeen;
        public int Messages;
        public float LastTask=-100,LastDeadAttempt=-100;
        public int RepeatedKills;
        public bool NameRequested,NameSet,PlatformChecked;
        public readonly HashSet<uint> Tasks=new();
    }
    private readonly Dictionary<(int Owner,uint Net),Track> entries=new();
    private int game,host;
    private bool playing,started;
    public bool Begin(int lobby,int hostId,bool inRound){
        bool reset=!started||game!=lobby||host!=hostId||playing!=inRound;
        if(reset){entries.Clear();pending.Clear();inactive.Clear();}
        game=lobby;host=hostId;playing=inRound;started=true;
        return reset;
    }
    public void Clear(){entries.Clear();pending.Clear();inactive.Clear();started=false;}
    private Track Get(int owner,uint net,float now){
        if(!entries.TryGetValue((owner,net),out var state)){
            if(entries.Count>=128)entries.Clear();
            state=new Track();entries[(owner,net)]=state;
        }
        state.LastSeen=now;
        return state;
    }
    public void Prune(float now){
        foreach(var pair in entries.Where(e=>now-e.Value.LastSeen>6).Select(e=>e.Key).ToArray())entries.Remove(pair);
    }
    private static string Display(uint n)=>((ulong)n+1).ToString();
    public CheatFinding? Level(int owner,uint net,uint value,float now,bool received,bool stablePlay){
        var state=Get(owner,net,now);
        if(value==uint.MaxValue)return null;
        var sample=state.Sample;
        var settled=sample.HasValue&&now-state.SampleSince>=4;
        if(received){
            var last=state.Received;
            state.Received=value;state.Messages++;
            state.Sample=value;state.SampleSince=now;
            if(last.HasValue&&last.Value!=value)
                return new("level-change",$"Received levels {Display(last.Value)} then {Display(value)} in the same session.","LEVEL CHANGED");
            if(last.HasValue)
                return new("level-repeat",$"Received another level announcement for level {Display(value)} (message {state.Messages}).","REPEATED LEVEL");
            if(stablePlay)return new("level-round",$"Received level {Display(value)} during active play.","MID-ROUND LEVEL");
            if(settled&&sample!=value)
                return new("level-change",$"Level changed from {Display(sample!.Value)} to {Display(value)}.","LEVEL CHANGED");
            return null;
        }
        if(sample==value)return null;
        // A snapshot is only fallback evidence when the network event was not seen.
        state.Sample=value;state.SampleSince=now;
        if(!settled||playing)return null;
        return new("level-change",$"Lobby level changed from {Display(sample!.Value)} to {Display(value)}.","LEVEL CHANGED");
    }
    public CheatFinding? Peer(int owner,uint net,float now){
        var state=Get(owner,net,now);if(state.ModSeen)return null;
        state.ModSeen=true;
        return new("orbit-peer","Received a valid Orbit compatibility message.","ORBIT COMMUNICATION");
    }
    public CheatFinding? Task(int owner,uint net,float now,uint id,bool impostor,bool assigned,bool complete,bool living=true){
        if(impostor)return new("task-team","Task completion received for an impostor role.","TASK CONFLICT");
        if(!assigned)return new("unassigned-task",$"Task {id} was absent from the received assignments.","TASK CONFLICT");
        var state=Get(owner,net,now);
        if(!state.Tasks.Add(id)||complete)
            return new("repeat-task",$"Repeated completion for task {id}.","REPEATED TASK");
        if(!living)return null;
        var elapsed=now-state.LastTask;
        state.LastTask=now;
        return elapsed>=0&&elapsed<1.25f?new("task-pace",$"Distinct task completions arrived {elapsed:0.00}s apart. Network batching is possible.","TASK TIMING"):null;
    }
    public static CheatFinding? Ability(string action,string role,bool dead,bool impostor){
        bool mismatch=action switch{
            "CheckMurder"=>dead||!impostor,
            "CheckProtect"=>!dead||role!="GuardianAngel",
            "CheckShapeshift"=>dead||role!="Shapeshifter",
            "CheckVanish" or "CheckAppear"=>dead||role!="Phantom",
            _=>false
        };
        return mismatch?new("ability-"+action,$"{action} conflicts with the received {(dead?"dead":"living")} {role} role.","ROLE CONFLICT"):null;
    }
    public static CheatFinding? Report(bool hideSeek,bool meeting,bool self,bool living,bool deadCaller,bool inVent,bool emergency,bool exhausted){
        var reason=hideSeek?"Report during Hide and Seek.":meeting?"Report while a meeting was already underway.":
            self?"Report referenced the caller’s own body.":living?"Report referenced a player still shown alive.":
            deadCaller?"Report from a player shown dead.":inVent?"Report while the caller was shown in a vent.":
            emergency&&exhausted?"Emergency request with no calls remaining.":null;
        return reason==null?null:new("report",reason,"REPORT CONFLICT");
    }
    public static CheatFinding? Authority(string action,bool verifiedGuest){
        if(!verifiedGuest)return null;
        return action is "SetTasks" or "ExtendLobbyTimer" or "CloseMeeting" or "StartMeeting" or "Exiled" or "VotingComplete" or "SetRole" or "SetInfected" or "SyncSettings" or "RejectShapeshift" or "BootFromVent"
            ?new("authority-"+action,$"Received a host action ({action}) from a non-host connection.","HOST ACTION"):null;
    }
    public static CheatFinding? Lobby(string action,bool stable){
        if(!stable)return null;
        return action switch{
            "SnapTo"=>new("lobby-position","Received an instant position update in the lobby.","LOBBY MOVEMENT"),
            "SendChatNote" or "StartMeeting" or "CloseMeeting" or "Exiled" or "CastVote" or "ClearVote" or "SetRole" or "BootFromVent" or "CloseDoorsOfType" or "RejectShapeshift" or "StartAppear" or "ClimbLadder" or "UsePlatform" or "CheckSpore" or "CheckZipline" or "UseZipline" or "TriggerSpores" or "PlayAnimation" or "MurderPlayer" or "ProtectPlayer" or "StartVanish" or "Shapeshift" or "CompleteTask" or "ReportDeadBody" or "EnterVent" or "ExitVent" or "CheckMurder" or "CheckProtect" or "CheckVanish" or "CheckShapeshift" or "CheckAppear"
                =>new("lobby-"+action,$"Received {action} in a settled lobby.","LOBBY ACTION"),
            _=>null
        };
    }
}
