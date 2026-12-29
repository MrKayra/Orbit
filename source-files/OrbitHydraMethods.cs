using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool sendingVirtualVent;
    private PlayerControl? virtualVentPlayer,emergencyQuotaPlayer;
    private IntPtr virtualVentShip,virtualVentMeeting;
    private bool ventMeetingObserved;
    private int emergencyQuota;
    private const int VirtualProtectionVent=50;
    [HideFromIl2Cpp]
    internal bool DirectSabotage(ShipStatus ship,SystemTypes requested,byte target)
    {
        if(requested!=SystemTypes.Sabotage||!noSabotageCooldown||!SabotageOverride())return false;
        var system=(SystemTypes)target;
        if(!ship||!ship.Systems.ContainsKey(system))return false;
        if(CurrentSabotageSystem()?.AnyActive==true&&!overlapSabotages){ExplainAction("A sabotage is already active. Enable overlapping sabotages to request another.");return true;}
        byte amount;
        switch(system)
        {
            case SystemTypes.Reactor:case SystemTypes.Laboratory:case SystemTypes.LifeSupp:case SystemTypes.Comms:case SystemTypes.HeliSabotage:amount=128;break;
            case SystemTypes.Electrical:
                var switches=ship.Systems[system].TryCast<SwitchSystem>();
                if(switches==null)return false;
                amount=ShipControlRules.LightDamage(switches.ActualSwitches,switches.ExpectedSwitches);break;
            case SystemTypes.MushroomMixupSabotage:amount=(byte)MushroomMixupSabotageSystem.Operation.TriggerSabotage;break;
            default:return false;
        }
        var client=AmongUsClient.Instance;
        if(client.AmHost||client.NetworkMode==NetworkModes.FreePlay)
        {
            ship.RpcUpdateSystem(system,amount);
            var sabotage=CurrentSabotageSystem();if(sabotage!=null)sabotage.Timer=Mathf.Max(sabotage.Timer,30);
        }
        else
        {
            var writer=client.StartRpcImmediately(ship.NetId,(byte)RpcCalls.UpdateSystem,SendOption.Reliable,client.HostId);
            try{writer.Write((byte)system);writer.WriteNetObject(PlayerControl.LocalPlayer);writer.Write(amount);}finally{client.FinishRpcImmediately(writer);}
        }
        return true;
    }
    private void MaintainHydraMethods()
    {
        try
        {
            var p=PlayerControl.LocalPlayer;var ship=ShipStatus.Instance;var meeting=MeetingHud.Instance;
            var wanted=immortality&&OwnRound(p)&&p!.Data!.IsDead==false&&ship&&ship.Systems.ContainsKey(SystemTypes.Ventilation);
            if(!wanted){RestoreVirtualProtection();}
            else
            {
                if(virtualVentPlayer!=p||virtualVentShip!=ship.Pointer)
                {RestoreVirtualProtection();virtualVentPlayer=p;virtualVentShip=ship.Pointer;SendVirtualProtection(VentilationSystem.Operation.Enter);}
                if(meeting){ventMeetingObserved=true;virtualVentMeeting=meeting.Pointer;}
                else if(ventMeetingObserved){ventMeetingObserved=false;virtualVentMeeting=IntPtr.Zero;SendVirtualProtection(VentilationSystem.Operation.Enter);}
            }
            if(emergencyQuotaPlayer&&!Opt(AdvancedFeature.UnlimitedMeetings))RestoreEmergencyQuota();
        }
        catch(Exception ex){FeatureError("Native ability methods",ex);}
    }
    private void SendVirtualProtection(VentilationSystem.Operation operation)
    {sendingVirtualVent=true;try{VentilationSystem.Update(operation,VirtualProtectionVent);}finally{sendingVirtualVent=false;}}
    private void RestoreVirtualProtection()
    {
        var p=virtualVentPlayer;virtualVentPlayer=null;ventMeetingObserved=false;virtualVentMeeting=IntPtr.Zero;
        if(p&&p==PlayerControl.LocalPlayer&&ShipStatus.Instance&&ShipStatus.Instance.Pointer==virtualVentShip)
            SendVirtualProtection(VentilationSystem.Operation.Exit);
        virtualVentShip=IntPtr.Zero;
    }
    [HideFromIl2Cpp]
    internal bool AllowOwnVentUpdate(VentilationSystem.Operation operation,int vent)
        =>sendingVirtualVent||!immortality||!OwnRound()||PlayerControl.LocalPlayer.Data.IsDead||vent==VirtualProtectionVent||
          operation is not (VentilationSystem.Operation.Enter or VentilationSystem.Operation.Exit or VentilationSystem.Operation.Move);
    [HideFromIl2Cpp]
    internal void PrepareUnlimitedEmergency()
    {
        if(!Opt(AdvancedFeature.UnlimitedMeetings)||!OwnRound()||PlayerControl.LocalPlayer.Data.IsDead)return;
        emergencyQuotaPlayer=PlayerControl.LocalPlayer;
        emergencyQuota=GameManager.Instance.LogicOptions.GetNumEmergencyMeetings();
        emergencyQuotaPlayer.RemainingEmergencies=999999;
    }
    private void RestoreEmergencyQuota()
    {
        var p=emergencyQuotaPlayer;emergencyQuotaPlayer=null;
        if(p&&p==PlayerControl.LocalPlayer){p!.RemainingEmergencies=emergencyQuota;var panel=Minigame.Instance?.TryCast<EmergencyMinigame>();if(panel)panel!.state=-1;}
    }
    [HideFromIl2Cpp]
    internal bool SkipOwnDeathOverlay(object[] args)
    {
        if(!Opt(AdvancedFeature.SkipDeathAnimation)||!SessionScope())return false;
        var p=PlayerControl.LocalPlayer;var victim=args.OfType<NetworkedPlayerInfo>().LastOrDefault();
        if(victim)return victim!.PlayerId==p.PlayerId;
        var data=args.OfType<KillOverlayInitData>().FirstOrDefault();
        return data!=null&&p.Data.IsDead&&data.victimOutfit!=null&&data.victimOutfit.PlayerName==p.CurrentOutfit.PlayerName&&data.victimOutfit.ColorId==p.CurrentOutfit.ColorId;
    }
}
[HarmonyPatch(typeof(ShipStatus),nameof(ShipStatus.RpcUpdateSystem),new[]{typeof(SystemTypes),typeof(byte)})]
internal static class DirectOwnSabotageRequest
{private static bool Prefix(ShipStatus __instance,SystemTypes __0,byte __1)=>OrbitOverlay.Current?.DirectSabotage(__instance,__0,__1)!=true;}
[HarmonyPatch(typeof(VentilationSystem),nameof(VentilationSystem.Update))]
internal static class VirtualOwnVentState
{private static bool Prefix(VentilationSystem.Operation __0,int __1)=>OrbitOverlay.Current?.AllowOwnVentUpdate(__0,__1)!=false;}
[HarmonyPatch(typeof(EmergencyMinigame),nameof(EmergencyMinigame.Begin))]
internal static class ReplenishEmergencyOnOpen
{private static void Prefix()=>OrbitOverlay.Current?.PrepareUnlimitedEmergency();}
[HarmonyPatch]
internal static class SkipOwnKillOverlay
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>typeof(KillOverlay).GetMethods().Where(m=>m.Name==nameof(KillOverlay.ShowKillAnimation));
    private static bool Prefix(object[] __args)=>OrbitOverlay.Current?.SkipOwnDeathOverlay(__args)!=true;
}
