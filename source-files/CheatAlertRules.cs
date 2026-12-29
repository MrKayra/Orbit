namespace OrbitMenu;

// Notification-only protocol validation. No profile, identity, rate or cached-role inference.
internal sealed record CheatFinding(string Code,string Message,string Title="GAME EVENT");
internal static class CheatAlertRules
{
    internal static int ExpectedSurface(string rpc)=>rpc switch {
        "EnterVent" or "ExitVent" or "ClimbLadder" or "Pet" or "CancelPet" or "BootFromVent"=>1,
        "SnapTo"=>2,
        "MurderPlayer" or "ProtectPlayer" or "CheckColor" or "SendChat" or "CheckMurder" or "CheckProtect" or "CheckShapeshift" or "CheckVanish" or "CheckAppear" or "CheckName" or "SetName" or "SetColor" or "SetLevel" or "CompleteTask" or "PlayAnimation" or "ReportDeadBody" or "SetScanner" or "SetStartCounter" or "Exiled" or "UsePlatform" or "UseZipline" or "TriggerSpores" or "StartMeeting" or "StartVanish" or "StartAppear" or "Shapeshift" or "SendQuickChat"=>0,
        _=>-1
    };
    internal static CheatFinding? Surface(string rpc,int actual)
    {
        var expected=ExpectedSurface(rpc);
        return expected>=0&&actual!=expected?new("surface:"+rpc,"Received "+rpc+" on network object type "+actual+"; this message requires type "+expected+"."):null;
    }
    internal static CheatFinding? Color(int value,int paletteLength)
        =>value>=paletteLength?new("invalid-color","Received color ID "+value+"; the installed palette has "+paletteLength+" colors."):null;
    internal static CheatFinding? Vent(int id,bool exists)
        =>!exists?new("invalid-vent","Received vent ID "+id+", which does not exist in the loaded map."):null;
    internal static CheatFinding? Transit(string rpc,byte map)
    {
        if(map>5)return null; // Unknown/custom map support is not inferred.
        var wrong=rpc switch {"ClimbLadder"=>map is not (4 or 5),"UsePlatform"=>map!=4,"CheckZipline" or "CheckSpore" or "UseZipline" or "TriggerSpores"=>map!=5,_=>false};
        return wrong?new("wrong-map:"+rpc,"Received "+rpc+" on map ID "+map+", which has no native support for that action."):null;
    }
    internal static CheatFinding? System(byte id,bool exists)
        =>!exists?new("invalid-system","Received an update for system ID "+id+", which is absent from the loaded map."):null;
    internal static CheatFinding? Sabotage(byte id,bool exists,bool supported)
        =>!exists||!supported?new("invalid-sabotage","Received sabotage target ID "+id+", which is not a supported sabotage target on the loaded map."):null;
}

internal sealed class CheatAlertLimiter
{
    private readonly Dictionary<(int,uint,string),float> seen=new();
    internal bool Accept(int game,uint player,string check,float now)
    {
        var key=(game,player,check);
        if(seen.TryGetValue(key,out var last)&&now-last<10)return false;
        if(seen.Count>=512){
            foreach(var entry in seen.Where(x=>now-x.Value>=10).ToArray())seen.Remove(entry.Key);
            if(seen.Count>=512)return false;
        }
        seen[key]=now;return true;
    }
    internal void Clear()=>seen.Clear();
}
