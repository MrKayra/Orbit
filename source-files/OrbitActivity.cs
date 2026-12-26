using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private readonly KillLedger killLedger=new();
    private readonly List<KillEvent> kills=new();
    private sealed record KillEvent(string Killer,string Victim,Color KillerColor,Color VictimColor,float Time,string Role,string Location);
    [HideFromIl2Cpp]
    internal void ObserveKill(PlayerControl killer,PlayerControl victim,bool aliveBefore)
    {
        try
        {
            if(!SessionScope() || !killer || !victim || victim.Data==null ||
                !killLedger.Confirm(victim.PlayerId,aliveBefore,victim.Data.IsDead))return;
            var name=killer.Data==null?"Unknown":Clean(killer.Data.PlayerName,24);
            var role=killer.Data?.Role==null?"Unavailable":Pretty(killer.Data.Role.Role.ToString());
            var location=KillLocation(victim);
            kills.Insert(0,new KillEvent(name,Clean(victim.Data.PlayerName,24),ReadableColor(killer.Data?.Color??Color.white),ReadableColor(victim.Data.Color),Time.unscaledTime,role,location));
            if(kills.Count>40)kills.RemoveAt(kills.Count-1);
            if(killNotifications)PublishOrbitNotice(name+" killed "+Clean(victim.Data.PlayerName,32)+" in "+location+".",OrbitNoticeKind.Kill,"ELIMINATION OBSERVED",8,"kill:"+victim.NetId,.5f);
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Kill notification: "+ex.Message);}
    }
    [HideFromIl2Cpp]
    private static string KillLocation(PlayerControl victim)
    {
        try
        {
            var ship=ShipStatus.Instance;if(!ship||ship.FastRooms==null)return "Unknown area";
            var position=victim.GetTruePosition();
            foreach(var room in ship.FastRooms)
                if(room.Value&&room.Value.roomArea&&room.Value.roomArea.OverlapPoint(position))return Pretty(room.Key.ToString());
        }
        catch{}
        return "Unknown area";
    }
    private string RoleFor(byte id)
    {
        foreach(var entry in crew)if(entry.Id==id)return entry.Role;
        return "Unavailable";
    }

}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.MurderPlayer))]
internal static class ObserveSuccessfulKill
{
    private static void Prefix(PlayerControl target,out bool __state)=>__state=target && target.Data!=null && !target.Data.IsDead;
    private static void Postfix(PlayerControl __instance,PlayerControl target,bool __state)=>OrbitOverlay.Current?.ObserveKill(__instance,target,__state);
}
