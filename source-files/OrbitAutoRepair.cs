using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool autoRepair;
    private float repairDelay=.65f;
    private IntPtr repairRequestedWindow;
    
    private bool IsRepairWindow(Minigame mg)=>mg&&mg.MyTask!=null&&mg.TaskType is TaskTypes.FixLights or TaskTypes.ResetReactor or TaskTypes.ResetSeismic or TaskTypes.RestoreOxy or TaskTypes.FixComms or TaskTypes.StopCharles;
    [HideFromIl2Cpp]
    private ISystemType? RepairSystem(Minigame mg)
    {
        var ship=ShipStatus.Instance;if(!ship||ship.Systems==null)return null;
        var key=mg.TaskType switch{TaskTypes.FixLights=>SystemTypes.Electrical,TaskTypes.ResetReactor=>SystemTypes.Reactor,TaskTypes.ResetSeismic=>SystemTypes.Laboratory,TaskTypes.RestoreOxy=>SystemTypes.LifeSupp,TaskTypes.FixComms=>SystemTypes.Comms,TaskTypes.StopCharles=>SystemTypes.HeliSabotage,_=>SystemTypes.Sabotage};
        return ship.Systems.ContainsKey(key)?ship.Systems[key]:null;
    }
    [HideFromIl2Cpp]
    private void HandleRepairWindow(Minigame mg)
    {
        if(!SessionScope()||MeetingHud.Instance||IntroCutscene.Instance||!mg||mg!=Minigame.Instance)return;
        var player=PlayerControl.LocalPlayer;if(!player||player.Data==null||player.Data.IsDead)return;
        try
        {
            var system=RepairSystem(mg);if(system==null)return;
            var console=mg.ConsoleId;
            var oxygen=system.TryCast<LifeSuppSystemType>();
            var hq=system.TryCast<HqHudSystemType>();var heli=system.TryCast<HeliSabotageSystem>();
            var ownPanelDone=console is 0 or 1&&(oxygen?.GetConsoleComplete(console)==true||hq?.IsConsoleOkay(console)==true||heli?.IsConsoleOkay(console)==true);
            if(system.TryCast<IActivatable>()?.IsActive==false||ownPanelDone)
            {if(repairRequestedWindow==mg.Pointer)mg.Close();return;}
            if(taskHandled)return;taskHandled=true;repairRequestedWindow=mg.Pointer;
            var ship=ShipStatus.Instance;
            var lights=system.TryCast<SwitchSystem>();
            if(lights!=null)
            {foreach(var i in RepairAutomationRules.LightSwitches(lights.ActualSwitches,lights.ExpectedSwitches,SwitchSystem.NumSwitches))ship.RpcUpdateSystem(SystemTypes.Electrical,i);}
            else if(system.TryCast<ReactorSystemType>()!=null)
            {
                var panel=mg.TryCast<ReactorMinigame>();
                if(panel==null||console is not (0 or 1)){notice="Use this repair panel's native controls.";return;}
                // ButtonDown toggles the native hold and adds only our console. Close removes it.
                // Native completion still requires the other panel's participant.
                if(!panel.isButtonDown)panel.ButtonDown();
                notice="Holding this panel; waiting for the other side.";return;
            }
            else if(oxygen!=null&&RepairAutomationRules.TryPanelRequest(console,LifeSuppSystemType.AddUserOp,out var oxygenRequest))ship.RpcUpdateSystem(SystemTypes.LifeSupp,oxygenRequest);
            else if(hq!=null&&RepairAutomationRules.TryPanelRequest(console,16,out var commsRequest))ship.RpcUpdateSystem(SystemTypes.Comms,commsRequest);
            else if(system.TryCast<HudOverrideSystemType>()!=null)ship.RpcUpdateSystem(SystemTypes.Comms,0);
            else if(heli!=null&&RepairAutomationRules.TryPanelRequest(console,16,out var heliRequest))ship.RpcUpdateSystem(SystemTypes.HeliSabotage,heliRequest);
            else{notice="This repair panel is not supported; use its native controls.";return;}
            notice="Repair requested. The window closes after native confirmation.";
        }
        catch(Exception ex){FeatureError("Automatic repair",ex);}
    }
}
