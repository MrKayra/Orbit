using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    // Scalar identities only: never retain native door objects for restoration.
    private sealed record HeldDoor(int Index,int Id,SystemTypes Room,float Cooldown,float Since);
    private sealed record SystemLease(bool WasActive,int Owners,bool Requested);
    private readonly Dictionary<int,HeldDoor> heldShipDoors=new();
    private readonly Dictionary<SystemTypes,SystemLease> controlledSystems=new();
    private IntPtr controlledDoorShip,controlledSystemShip;
    private int controlledDoorGame,controlledSystemGame;
    private uint controlledDoorPlayer,controlledSystemPlayer;
    private float nextDoorHold,nextDisabledVentScan,nextShipControlError;
    private bool observedBatch;
    private bool ShipControlAuthority()
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
        return c&&p&&p.Data!=null&&!p.Data.Disconnected&&SessionScope()&&ShipControlRules.RequestAuthority(c.AmConnected,c.NetworkMode==NetworkModes.FreePlay,(bool)ShipStatus.Instance,c.IsGameStarted,(bool)IntroCutscene.Instance,(bool)MeetingHud.Instance);
    }
    private static bool ActualShipAuthority()=>AmongUsClient.Instance&&(AmongUsClient.Instance.AmHost||AmongUsClient.Instance.NetworkMode==NetworkModes.FreePlay);
    [HideFromIl2Cpp]
    internal bool DoorsHeld()=>Opt(AdvancedFeature.LockDoors)&&ActualShipAuthority()&&SessionScope()&&!IntroCutscene.Instance;
    [HideFromIl2Cpp]
    internal bool VentsDisabled()=>Opt(AdvancedFeature.DisableVents)&&ShipControlAuthority();
    [HideFromIl2Cpp]
    internal bool AllowDisabledVentUse()=>!VentsDisabled()||PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.inVent;
    private void MaintainShipControls()
    {
        try
        {
            var ship=ShipStatus.Instance;var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
            if(!SessionScope()||!ship||!c||!p){DiscardShipControlState();return;}
            if(controlledDoorShip!=IntPtr.Zero&&!DoorScopeMatches())ClearHeldDoorState();
            if(controlledSystemShip!=IntPtr.Zero&&!SystemScopeMatches()){controlledSystems.Clear();controlledSystemShip=IntPtr.Zero;observedBatch=false;}
            var batch=Opt(AdvancedFeature.SabotageAll);
            if(!Opt(AdvancedFeature.LockDoors)&&!batch)RestoreHeldDoors();
            if(DoorsHeld()&&DoorScopeMatches())EnforceNativeDoorClosure();
            if(Opt(AdvancedFeature.LockDoors)&&(ShipControlAuthority()||heldShipDoors.Count>0&&DoorsHeld())&&Time.unscaledTime>=nextDoorHold)HoldNativeDoors();
            if(VentsDisabled()&&Time.unscaledTime>=nextDisabledVentScan)BootDisabledVentOccupants();
            if(!batch&&observedBatch){ReleaseSystems(1);observedBatch=false;}
            if(batch&&!observedBatch&&ShipControlAuthority()){AcquireSabotageBatch();observedBatch=true;}

        }
        catch(Exception ex){if(Time.unscaledTime>=nextShipControlError){nextShipControlError=Time.unscaledTime+5;FeatureError("Ship Controls",ex);}}
    }
    private bool DoorScopeMatches()=>ShipStatus.Instance&&AmongUsClient.Instance&&PlayerControl.LocalPlayer&&ShipStatus.Instance.Pointer==controlledDoorShip&&AmongUsClient.Instance.GameId==controlledDoorGame&&PlayerControl.LocalPlayer.NetId==controlledDoorPlayer;
    private bool SystemScopeMatches()=>SessionScope()&&ShipStatus.Instance&&AmongUsClient.Instance&&PlayerControl.LocalPlayer&&
        (AmongUsClient.Instance.IsGameStarted||AmongUsClient.Instance.NetworkMode==NetworkModes.FreePlay)&&ShipStatus.Instance.Pointer==controlledSystemShip&&AmongUsClient.Instance.GameId==controlledSystemGame&&PlayerControl.LocalPlayer.NetId==controlledSystemPlayer;
    [HideFromIl2Cpp]
    private static bool SupportedShipDoor(OpenableDoor door)=>door&&(door.TryCast<PlainDoor>()!=null||door.TryCast<ManualDoor>()!=null||door.TryCast<MushroomWallDoor>()!=null);
    [HideFromIl2Cpp]
    private static void SetNativeDoor(OpenableDoor door,bool open)
    {
        var auto=door.TryCast<AutoOpenDoor>();if(auto!=null){auto.SetDoorway(open);return;}
        var manual=door.TryCast<ManualDoor>();if(manual!=null){manual.SetDoorway(open);return;}
        var mushroom=door.TryCast<MushroomWallDoor>();if(mushroom!=null){mushroom.SetDoorway(open);return;}
        door.TryCast<PlainDoor>()?.SetDoorway(open);
    }
    private void HoldNativeDoors()
    {
        var ship=ShipStatus.Instance;nextDoorHold=Time.unscaledTime+5;if(ship.AllDoors==null)return;
        controlledDoorShip=ship.Pointer;controlledDoorGame=AmongUsClient.Instance.GameId;controlledDoorPlayer=PlayerControl.LocalPlayer.NetId;
        var rooms=new HashSet<SystemTypes>();
        for(var i=0;i<ship.AllDoors.Length;i++)
        {
            var door=ship.AllDoors[i];if(!SupportedShipDoor(door))continue;rooms.Add(door.Room);var auto=door.TryCast<AutoOpenDoor>();
            if(!heldShipDoors.ContainsKey(i))heldShipDoors[i]=new HeldDoor(i,door.Id,door.Room,auto?.CooldownTimer??0,Time.unscaledTime);
            if(ActualShipAuthority()){if(door.IsOpen)SetNativeDoor(door,false);if(auto!=null)auto.ClosedTimer=10;}
        }
        foreach(var room in rooms)ship.RpcCloseDoorsOfType(room);
        if(ActualShipAuthority())MarkHeldDoorsDirty(ship);
    }
    private void MarkHeldDoorsDirty(ShipStatus ship)
    {
        if(!ActualShipAuthority()||!ship||!ship.Systems.ContainsKey(SystemTypes.Doors))return;
        var normal=ship.Systems[SystemTypes.Doors].TryCast<DoorsSystemType>();if(normal!=null)normal.IsDirty=true;
        var auto=ship.Systems[SystemTypes.Doors].TryCast<AutoDoorsSystemType>();if(auto!=null)foreach(var index in heldShipDoors.Keys)if(index>=0&&index<32)auto.dirtyBits|=1u<<index;
    }
    private void EnforceNativeDoorClosure()
    {
        var ship=ShipStatus.Instance;if(ship.AllDoors==null)return;var changed=false;
        foreach(var saved in heldShipDoors.Values)
        {
            if(saved.Index<0||saved.Index>=ship.AllDoors.Length)continue;var door=ship.AllDoors[saved.Index];
            if(!door||door.Id!=saved.Id||door.Room!=saved.Room)continue;
            if(door.IsOpen){SetNativeDoor(door,false);changed=true;}
            var auto=door.TryCast<AutoOpenDoor>();if(auto!=null)auto.ClosedTimer=Mathf.Max(10,auto.ClosedTimer);
        }
        if(changed)MarkHeldDoorsDirty(ship);
    }
    private void RestoreHeldDoors()
    {
        if(heldShipDoors.Count==0)return;
        // Restore on Update, not during GUI rendering. Re-resolve live objects.
        if(DoorScopeMatches()&&ShipStatus.Instance.AllDoors!=null)
        {
            var ship=ShipStatus.Instance;var live=ship.AllDoors;
            foreach(var saved in heldShipDoors.Values)
            {
                if(saved.Index<0||saved.Index>=live.Length)continue;
                var door=live[saved.Index];if(!door||door.Id!=saved.Id||door.Room!=saved.Room)continue;
                if(ActualShipAuthority())
                {
                    SetNativeDoor(door,true);var auto=door.TryCast<AutoOpenDoor>();
                    if(auto!=null){auto.ClosedTimer=0;auto.CooldownTimer=0;}
                }
                else if(door.Id>=0&&door.Id<=DoorsSystemType.IdMask)
                    ship.RpcUpdateSystem(SystemTypes.Doors,(byte)(DoorsSystemType.OpenDoor|door.Id));
            }
            if(ActualShipAuthority())
            {
                var normal=ship.Systems[SystemTypes.Doors].TryCast<DoorsSystemType>();
                if(normal?.timers!=null)foreach(var room in heldShipDoors.Values.Select(d=>d.Room).Distinct().ToArray())if(normal.timers.ContainsKey(room))normal.timers[room]=0;
                MarkHeldDoorsDirty(ship);
            }
            ExplainAction(ActualShipAuthority()?"Door lock released; native door state reopened and synchronized.":"Native door-open requests sent; the host controls whether they are accepted.");
        }
        ClearHeldDoorState();
    }
    private void ClearHeldDoorState(){heldShipDoors.Clear();controlledDoorShip=IntPtr.Zero;nextDoorHold=0;}
    [HideFromIl2Cpp]
    internal bool AllowHeldDoorUpdate(MessageReader reader)
    {
        if(!DoorsHeld()||reader==null)return true;var position=reader.Position;
        try{return !ShipControlRules.OpeningDoor(reader.ReadByte(),DoorsSystemType.ActionMask,DoorsSystemType.OpenDoor);}
        catch{return true;}finally{reader.Position=position;}
    }
    private void BootDisabledVentOccupants()
    {
        nextDisabledVentScan=Time.unscaledTime+.5f;var ship=ShipStatus.Instance;var system=VentSystem();if(system?.PlayersInsideVents==null||ship.AllVents==null)return;
        if(ActualShipAuthority())
        {
            var ids=ship.AllVents.Where(v=>v).Select(v=>v.Id).ToArray();
            foreach(var p in StableHostRoster())if(p&&p.Data!=null&&!p.Data.IsDead&&!p.Data.Disconnected&&p.MyPhysics&&system.PlayersInsideVents.TryGetValue(p.PlayerId,out var vent)&&ShipControlRules.CanBoot(true,true,true,p.inVent,vent,ids))p.MyPhysics.RpcBootFromVent(vent);
            return;
        }
        // Own ordinary cleaning requests only; never impersonate vent occupants.
        if(cleaningVent>=0)return;var prior=cleanVentsOnClick;cleanVentsOnClick=true;
        try{foreach(var vent in ship.AllVents)if(vent&&CleaningVentUsable(vent,out _)&&TryCleanClickedVent(vent,true)){shortcutVentCleaning=cleaningVent>=0;break;}}
        finally{cleanVentsOnClick=prior;}
    }
    [HideFromIl2Cpp]
    internal static bool IsCameraWindow(Minigame? window)=>window&&(window!.TryCast<SurveillanceMinigame>()!=null||window.TryCast<PlanetSurveillanceMinigame>()!=null||window.TryCast<FungleSurveillanceMinigame>()!=null);
    private bool CameraMapSupported()=>Resources.FindObjectsOfTypeAll<SystemConsole>().Any(c=>c&&c.gameObject.scene==ShipStatus.Instance.gameObject.scene&&IsCameraWindow(c.MinigamePrefab));
    private bool SystemActive(SystemTypes type)=>HasSystem(type)&&ShipStatus.Instance.Systems[type].TryCast<IActivatable>()?.IsActive==true;
    private void AcquireSystem(SystemTypes type,int owner)
    {
        if(!HasSystem(type))return;
        if(controlledSystemShip==IntPtr.Zero){controlledSystemShip=ShipStatus.Instance.Pointer;controlledSystemGame=AmongUsClient.Instance.GameId;controlledSystemPlayer=PlayerControl.LocalPlayer.NetId;}
        if(controlledSystems.TryGetValue(type,out var prior)){controlledSystems[type]=prior with{Owners=prior.Owners|owner};return;}
        var active=SystemActive(type);controlledSystems[type]=new SystemLease(active,owner,!active);if(!active)RequestSystemActivation(type);
    }
    private void RequestSystemActivation(SystemTypes type)
    {
        byte amount=128;
        if(type==SystemTypes.Electrical){var switches=ShipStatus.Instance.Systems[type].TryCast<SwitchSystem>();if(switches==null)return;amount=ShipControlRules.LightDamage(switches.ActualSwitches,switches.ExpectedSwitches);}
        else if(type==SystemTypes.MushroomMixupSabotage)amount=(byte)MushroomMixupSabotageSystem.Operation.TriggerSabotage;
        ShipStatus.Instance.RpcUpdateSystem(type,amount);
    }
    private void AcquireSabotageBatch()
    {
        foreach(var type in sabotageSystems)if(HasSystem(type)&&ShipStatus.Instance.Systems[type].TryCast<IActivatable>()!=null)AcquireSystem(type,1);
        if(heldShipDoors.Count==0)HoldNativeDoors();
        ExplainAction("Sabotage batch requested. Turning it off repairs systems that were inactive before this toggle. Remote hosts may reject requests.");
    }
    private void ReleaseSystems(int owner)
    {
        if(!SystemScopeMatches()){controlledSystems.Clear();return;}
        foreach(var entry in controlledSystems.ToArray())
        {
            var remaining=entry.Value.Owners&~owner;
            if(remaining!=0){controlledSystems[entry.Key]=entry.Value with{Owners=remaining};continue;}
            controlledSystems.Remove(entry.Key);
            if(ShipControlRules.ShouldRepair(entry.Value.WasActive,entry.Value.Requested,remaining,SystemActive(entry.Key)))RepairControlledSystem(entry.Key);
        }
        if(controlledSystems.Count==0)controlledSystemShip=IntPtr.Zero;
    }
    private void RepairControlledSystem(SystemTypes type)
    {
        var ship=ShipStatus.Instance;var system=ship.Systems[type];
        if(system.TryCast<SwitchSystem>() is { } switches){var mismatch=switches.ActualSwitches^switches.ExpectedSwitches;for(byte i=0;i<5;i++)if((mismatch&(1<<i))!=0)ship.RpcUpdateSystem(type,i);}
        else if(system.TryCast<ReactorSystemType>()!=null)ship.RpcUpdateSystem(type,ReactorSystemType.ClearCountdown);
        else if(system.TryCast<LifeSuppSystemType>()!=null)ship.RpcUpdateSystem(type,LifeSuppSystemType.ClearCountdown);
        else if(system.TryCast<HudOverrideSystemType>()!=null)ship.RpcUpdateSystem(type,0);
        else if(system.TryCast<HqHudSystemType>()!=null){ship.RpcUpdateSystem(type,16);ship.RpcUpdateSystem(type,17);}
        else if(system.TryCast<HeliSabotageSystem>()!=null){ship.RpcUpdateSystem(type,16);ship.RpcUpdateSystem(type,17);}
        else if(system.TryCast<MushroomMixupSabotageSystem>() is { } mushroom){if(ActualShipAuthority()){mushroom.currentSecondsUntilHeal=0;mushroom.IsDirty=true;}else ExplainAction("Mushroom sabotage has no native client clear request; recovery remains controlled by the host.");}
    }
    private void DiscardShipControlState(){ClearHeldDoorState();controlledSystems.Clear();controlledSystemShip=IntPtr.Zero;observedBatch=false;}
    private void ResetShipControls(){RestoreHeldDoors();if(SystemScopeMatches())ReleaseSystems(1);DiscardShipControlState();nextDisabledVentScan=nextShipControlError=0;}
    private float ShipControlPanel()
    {
        var y=0f;
        y=Option(y,"Keep Doors Closed","Request native door closure. Disable to reopen current live doors on the next game frame. Remote hosts can reject global changes, especially automatic-door reopening.",AdvancedFeature.LockDoors);
        y=Option(y,"Disable Vents","Host/Practice ejects known real vent occupants. Non-host uses your own nearby, wall-checked vent-cleaning requests; server eligibility remains. Your own entry is blocked while enabled.",AdvancedFeature.DisableVents);
        y=Option(y,"Disable Cameras","Host sends a temporary communications-outage state only to remote camera viewers, including vanilla clients. Global communications remains unchanged. Their state is restored on exit or disabling; existing real communications sabotage is preserved. Host and local player are excluded. Unsupported on The Fungle.",AdvancedFeature.DisableCams);
        y=Option(y,"Activate All Sabotages","Request all supported map sabotages and close doors once on enable. Disable to repair those that were inactive before enabling. Existing sabotages are preserved; an active door lock retains its effect. Critical countdowns still run.",AdvancedFeature.SabotageAll);
        return y;
    }
}
[HarmonyPatch(typeof(DoorsSystemType),nameof(DoorsSystemType.UpdateSystem))]
internal static class KeepLockedShipDoors{private static bool Prefix(MessageReader __1)=>OrbitOverlay.Current?.AllowHeldDoorUpdate(__1)!=false;}
[HarmonyPatch(typeof(Vent),nameof(Vent.CanUse))]
internal static class DisabledShipVentEligibility{[HarmonyPriority(Priority.Last)]private static void Postfix(ref bool __1,ref bool __2,ref float __result){if(OrbitOverlay.Current?.AllowDisabledVentUse()==false){__1=__2=false;__result=float.MaxValue;}}}
[HarmonyPatch(typeof(Vent),nameof(Vent.Use))]
internal static class DisabledShipVentUse{[HarmonyPriority(Priority.First)]private static bool Prefix()=>OrbitOverlay.Current?.AllowDisabledVentUse()!=false;}
[HarmonyPatch(typeof(VentButton),nameof(VentButton.DoClick))]
internal static class DisabledShipVentButton{[HarmonyPriority(Priority.First)]private static bool Prefix()=>OrbitOverlay.Current?.AllowDisabledVentUse()!=false;}
