using HarmonyLib;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    internal bool OwnDoorCooldown()=>noSabotageCooldown&&SabotageOverride();
    internal bool OwnDoorReady()=>OwnDoorCooldown()&&(overlapSabotages||CurrentSabotageSystem()?.AnyActive==false);
    internal bool RequestOwnDoor(MapRoom room)
    {
        if(!OwnDoorCooldown())return false;
        if(!OwnDoorReady()||!room||!ShipStatus.Instance)return true;
        try{
            var ship=ShipStatus.Instance;
            ship.RpcCloseDoorsOfType(room.room);
            if(overlapSabotages&&ActualShipAuthority()&&CurrentSabotageSystem()?.AnyActive==true&&ship.AllDoors!=null&&ship.Systems.ContainsKey(SystemTypes.Doors)){
                var changed=false;
                var auto=ship.Systems[SystemTypes.Doors].TryCast<AutoDoorsSystemType>();
                for(int index=0;index<ship.AllDoors.Length;index++){
                    var door=ship.AllDoors[index];
                    if(!door||door.Room!=room.room||!door.IsOpen||!SupportedShipDoor(door))continue;
                    SetNativeDoor(door,false);
                    var timed=door.TryCast<AutoOpenDoor>();
                    if(timed!=null)timed.ClosedTimer=10;
                    if(auto!=null&&index<32)auto.dirtyBits|=1u<<index;
                    changed=true;
                }
                if(changed)MarkHeldDoorsDirty(ship);
            }
        }
        catch(Exception ex){FeatureError("Door closure",ex);}
        return true;
    }
}
[HarmonyPatch(typeof(MapRoom),nameof(MapRoom.SabotageDoors))]
internal static class OwnDoorRequest
{private static bool Prefix(MapRoom __instance)=>OrbitOverlay.Current?.RequestOwnDoor(__instance)!=true;}
[HarmonyPatch(typeof(MapRoom),nameof(MapRoom.DoorsUpdate))]
internal static class OwnDoorPresentation
{
    [ThreadStatic] internal static bool Active;
    private static void Prefix(out bool __state){__state=Active;Active=true;}
    private static Exception? Finalizer(Exception? __exception,bool __state){Active=__state;return __exception;}
}
[HarmonyPatch(typeof(DoorsSystemType),nameof(DoorsSystemType.GetTimer))]
internal static class OwnDoorTimerDisplay
{private static void Postfix(ref float __result){if(OwnDoorPresentation.Active&&OrbitOverlay.Current?.OwnDoorCooldown()==true)__result=0;}}
[HarmonyPatch(typeof(InfectedOverlay),"get_CanUseDoors")]
internal static class OwnDoorEligibility
{private static void Postfix(ref bool __result){if(OrbitOverlay.Current?.OwnDoorCooldown()==true)__result=OrbitOverlay.Current.OwnDoorReady();}}
