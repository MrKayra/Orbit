namespace OrbitMenu;

// All history is bounded and scoped to the current lobby, host and game phase.
internal sealed partial class AlertSession
{
    private readonly Dictionary<int,float> pending=new();
    private readonly Dictionary<string,float> inactive=new();
    internal bool Loading(int id,float now,bool ready){
        if(ready){pending.Remove(id);return false;}
        if(!pending.TryGetValue(id,out var start)){
            if(pending.Count<128)pending[id]=now;
            return false;
        }
        if(now-start<25)return false;
        pending[id]=float.PositiveInfinity;
        return true;
    }
    internal void DropMissing(HashSet<int> roster){
        foreach(var key in pending.Keys.Where(id=>!roster.Contains(id)).ToArray())pending.Remove(key);
    }
    internal void ObserveSystem(string system,bool active,float now){
        if(active)inactive.Remove(system);
        else inactive.TryAdd(system,now);
    }
    internal bool SettledInactive(string system,float now)=>inactive.TryGetValue(system,out var since)&&now-since>2;
    internal CheatFinding? Identity(int id,uint net,float now,string name,string? login,bool request,bool online,bool badObject){
        if(badObject)return new("name-target","Name update referenced a different object.","NAME CONFLICT");
        if(string.IsNullOrWhiteSpace(name)||name.Contains('<')||name.Any(char.IsControl)||name.Length>(request?10:12))
            return new("name-format","Received a blank, oversized or formatted name.","NAME CONFLICT");
        if(!online)return null;
        var t=Get(id,net,now);
        bool repeat=request?t.NameRequested:t.NameSet;
        if(request)t.NameRequested=true;else t.NameSet=true;
        if(request&&!string.IsNullOrWhiteSpace(login)&&!string.Equals(login,name,StringComparison.Ordinal))
            return new("name-login","Requested name differs from the login name.","NAME CONFLICT");
        return repeat?new("name-repeat","Received another "+(request?"name request.":"name assignment."),"REPEATED NAME"):null;
    }
    internal bool AlreadyCheckedPlatform(int owner,uint net)=>entries.TryGetValue((owner,net),out var t)&&t.PlatformChecked;
    internal CheatFinding? Platform(int id,uint net,float now,int platform,string? label,ulong xbox,ulong psn){
        var t=Get(id,net,now);
        if(t.PlatformChecked)return null;
        t.PlatformChecked=true;
        bool generic=label=="TESTNAME", named=!string.IsNullOrWhiteSpace(label)&&!generic;
        bool valid=platform switch{
            1 or 2 or 3 or 5 or 6 or 7 or 112=>xbox==0&&psn==0&&!named,
            4=>xbox.ToString().Length is >=10 and <=16&&psn==0&&!named,
            9=>xbox.ToString().Length is >=10 and <=16&&psn==0&&named&&label!.Length is >=3 and <=16,
            10=>xbox==0&&psn.ToString().Length is >=14 and <=20&&named,
            8=>named&&xbox==0&&psn==0,
            _=>false
        };
        return valid?null:new("platform","Platform fields are missing, unknown or inconsistent.","PLATFORM DATA");
    }
    internal CheatFinding? DeadTarget(uint target,float now){
        var t=Get(-1,target,now);
        t.RepeatedKills=now-t.LastDeadAttempt<=3?t.RepeatedKills+1:1;t.LastDeadAttempt=now;
        return t.RepeatedKills>=10?new("repeated-kill","Repeated kill events targeted the same dead player.","COMBAT BURST"):null;
    }
    internal static CheatFinding? Combat(string action,bool self,bool targetDead,bool targetImp,bool targetBusy,float distance,int ping){
        bool protect=action=="CheckProtect";
        string? why=self?"targeted the same player":targetDead?"target already shown dead":
            !protect&&targetImp?"target on the impostor team":!protect&&targetBusy?"target in a vent or on a ladder or platform":
            action!="MurderPlayer"&&ping is >=0 and <=300&&distance>3.5f+ping*.006f?$"observed distance {distance:0.0}":null;
        return why==null?null:new("target-"+action,action+" - "+why+".","TARGET CONFLICT");
    }
    internal static CheatFinding? State(string action,bool vent,bool transit,bool shifting,bool vanished,bool skip){
        bool busy=transit||shifting;
        bool conflict=action switch{
            "CheckMurder" or "MurderPlayer"=>vent||busy||vanished,
            "CheckProtect"=>false,
            "ReportDeadBody"=>busy,
            "CheckVanish" or "StartVanish"=>vent||transit,
            "CheckShapeshift" or "Shapeshift"=>busy||(!vent&&skip),
            "CheckAppear" or "StartAppear"=>!vent&&skip,
            _=>false
        };
        return conflict?new("state-"+action,action+" conflicts with the observed movement, visibility or animation state.","ACTION CONFLICT"):null;
    }
    internal static CheatFinding? Repair(string system,byte op,bool guest,bool hq,bool dead,bool inactive,bool far,bool active){
        var local=system is "Electrical" or "Comms" or "Reactor" or "Laboratory" or "HeliSabotage" or "LifeSupp";
        bool direct=system switch{
            "Electrical"=>op>=128,
            "Comms"=>hq?op>=128:op==128,
            "Reactor" or "Laboratory" or "LifeSupp"=>(op&144)!=0,
            "HeliSabotage" or "Doors"=>op==128,
            "MushroomMixupSabotage"=>op==1,
            _=>false
        };
        // Releasing a console is legal after resolving a sabotage or walking away.
        bool release=system is "Reactor" or "Laboratory" or "HeliSabotage" or "Comms" && (op&32)!=0;
        string? reason=direct?(guest?"direct host operation received from a guest":null):
            system=="Electrical"&&op>4?"invalid switch index":
            release?null:
            dead&&system is not ("MedBay" or "Sabotage" or "Security" or "Ventilation")?"operation for a dead player":
            local&&inactive?"repair while inactive":
            local&&active&&far?"repair far from registered consoles":
            system=="MushroomMixupSabotage"&&active&&guest?"unexpected update during mixup":null;
        return reason==null?null:new("repair-"+system,system+" - "+reason+".","SYSTEM CONFLICT");
    }
}
