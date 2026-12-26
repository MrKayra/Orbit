using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private const float VentRangeAssist=.35f;
    private bool unlockVents,meetingRoam;
    private MeetingHud? roamingMeeting;
    private Vector3 meetingPosition;
    private PlayerControl? roamingPlayer;
    private readonly Dictionary<IntPtr,(PlayerControl Player,bool Visible)> meetingVisibility=new();
    private bool meetingMoveable;
    private float nextShipRequest;
    private Vent? orbitVent;
    private VentButton? revealedVentButton;
    private bool ventButtonWasActive;
    private bool ventTransition,ventEntering;
    private float ventRequestAt;
    private PlayerControl? effectPlayer;
    private ShipStatus? effectShip;
    private bool scannerEffect,cameraEffect;
    private float cameraExpires;
    private Vector2 scannerOrigin;
    private float nextSystemConsoles;
    private SystemConsole[] systemConsoles=Array.Empty<SystemConsole>();
    private static readonly SystemTypes[] sabotageSystems={SystemTypes.Electrical,SystemTypes.Reactor,SystemTypes.LifeSupp,SystemTypes.Comms,SystemTypes.Laboratory,SystemTypes.HeliSabotage,SystemTypes.MushroomMixupSabotage};

    internal static bool MeetingBlocksFeatures()=>MeetingHud.Instance&&!MeetingRoaming();
    internal static bool MeetingRoaming()
    {
        var current=Current;var meeting=MeetingHud.Instance;var hud=ExistingHud();
        return current!=null&&meeting&&MapRoleRules.MeetingCanRoam(current.meetingRoam,SessionScope(),(int)meeting.state,
            (bool)ExileController.Instance,hud&&hud.IsIntroDisplayed);
    }
    internal static bool CanRoamMove(PlayerControl player)
    {
        if(player!=PlayerControl.LocalPlayer||!MeetingRoaming()||!player.MyPhysics)return false;
        var hud=ExistingHud();
        return !Minigame.Instance&&!player.inVent&&!player.walkingToVent&&!player.onLadder&&!player.inMovingPlat&&!player.shapeshifting&&!player.isKilling&&!player.petting&&!player.MyPhysics.DoingCustomAnimation&&
            !(hud&&(hud.Chat&&hud.Chat.IsOpenOrOpening||hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy))&&
            !(MapBehaviour.Instance&&MapBehaviour.Instance.IsOpenStopped);
    }
    private void UpdateShipFeatures()
    {
        MaintainMeetingPresentation();
        if((scannerEffect||cameraEffect)&&(!SessionScope()||effectPlayer!=PlayerControl.LocalPlayer||effectShip!=ShipStatus.Instance||PlayerControl.LocalPlayer.Data.IsDead||MeetingHud.Instance))StopVisualEffects();
        UpdateScanSequence();
        if(cameraEffect&&Time.unscaledTime>=cameraExpires)StopCameraEffect();
    }
    private void MaintainMeetingPresentation()
    {
        try
        {
            var meeting=MeetingHud.Instance;
            if(!MeetingRoaming()){RestoreMeetingPresentation();MaintainVentButton();return;}
            if(roamingMeeting!=meeting)
            {
                RestoreMeetingPresentation();roamingMeeting=meeting;meetingPosition=meeting.transform.localPosition;
                roamingPlayer=PlayerControl.LocalPlayer;meetingMoveable=roamingPlayer.moveable;
                var hud=ExistingHud();if(hud)hud.SetHudActive(true);
            }
            // Moving the presentation preserves native Update, timers and voting RPC handling.
            // Never deactivate or destroy the actual MeetingHud.
            roamingMeeting!.transform.localPosition=meetingPosition+new Vector3(10000,0,0);
            if(roamingPlayer)roamingPlayer!.moveable=true;
            var players=PlayerControl.AllPlayerControls;
            for(var i=0;i<players.Count&&i<64;i++)
            {
                var player=players[i];
                if(!player||player.Data==null||player.Data.Disconnected||player.Data.IsDead||player.inVent||player.shouldAppearInvisible)continue;
                if(!meetingVisibility.ContainsKey(player.Pointer))meetingVisibility.Add(player.Pointer,(player,player.Visible));
                player.Visible=true;
            }
            MaintainVentButton();UpdateMeetingKillButton();
        }
        catch(Exception ex){meetingRoam=false;RestoreMeetingPresentation();FeatureError("Meeting roaming",ex);}
    }
    private void RestoreMeetingPresentation()
    {
        RestoreMeetingCamera();
        RestoreMeetingKillButton();
        if(roamingMeeting)
        {
            roamingMeeting!.transform.localPosition=meetingPosition;
            if(MeetingHud.Instance==roamingMeeting)
            {
                if(roamingPlayer)roamingPlayer!.moveable=meetingMoveable;
                foreach(var saved in meetingVisibility.Values)if(saved.Player)saved.Player.Visible=saved.Visible;
                var hud=ExistingHud();if(hud)hud.SetHudActive(false);
            }
        }
        meetingVisibility.Clear();roamingMeeting=null;roamingPlayer=null;
    }
    [HideFromIl2Cpp]
    private void FeatureError(string feature,Exception ex)
    {notice=feature+" unavailable: "+Clean(ex.Message,105);Plugin.Instance.Log.LogWarning(feature+": "+ex.Message);}

    private bool ShipRequestReady()
    {
        if(!ActionReady())return false;
        if(Time.unscaledTime<nextShipRequest){notice="Wait a moment before another ship request.";return false;}
        nextShipRequest=Time.unscaledTime+.8f;return true;
    }
    private bool HasSystem(SystemTypes type)=>ShipStatus.Instance&&ShipStatus.Instance.Systems!=null&&ShipStatus.Instance.Systems.ContainsKey(type);


    private float LegacyShipPanel()
    {
        unlockVents=Toggle(0,"Use Vents","Use nearby native vent controls with any living role. Distance, wall and animation checks remain; a remote host may reject requests.",unlockVents);
        meetingRoam=Toggle(42,"Disable Meeting Screen","Hide the meeting on this client and enable movement. Disable to restore voting; the shared meeting keeps running.",meetingRoam);
        cleanVentsOnClick=Toggle(84,"Eject Vent Occupants","Click a nearby occupied vent to request native vent cleaning. Wait for the cleaning state and occupants to exit before releasing it, with a four-second timeout. Keeps players in the lobby. Host/server may reject requests.",cleanVentsOnClick);return 126;
    }
    [HideFromIl2Cpp]
    private Vent? ClosestUsableVent()
    {
        var ship=ShipStatus.Instance;var p=PlayerControl.LocalPlayer;if(!ship||!p||ship.AllVents==null)return null;
        Vent? best=null;var distance=float.MaxValue;
        foreach(var vent in ship.AllVents)
        {
            if(!vent||!VentUsable(vent,out var d))continue;
            if(d<distance){best=vent;distance=d;}
        }
        return best;
    }
    [HideFromIl2Cpp]
    internal bool VentUsable(Vent vent,out float distance)
    {
        distance=float.MaxValue;var p=PlayerControl.LocalPlayer;
        if(!unlockVents||!SessionAllowed()||!p||p.Data?.Role?.CanVent==true||!vent||!p.MyPhysics||!p.Collider||p.onLadder||p.inMovingPlat||p.isKilling||p.shapeshifting||p.walkingToVent||p.MyPhysics.DoingCustomAnimation)return false;
        if(p.inVent){distance=0;return vent==orbitVent||vent==Vent.currentVent;}
        if(p.MustCleanVent(vent.Id))return false;
        var center=p.Collider.bounds.center;var from=(Vector2)center;var to=(Vector2)vent.transform.position;distance=Vector2.Distance(from,to);
        // Match native wall visibility. Vent interaction colliders are triggers on
        // the Objects layer; treating those as walls would block every vent.
        return distance<=vent.UsableDistance+VentRangeAssist&&!PhysicsHelpers.AnythingBetween(p.Collider,from,to,Constants.ShipOnlyMask,false);
    }
    [HideFromIl2Cpp]
    internal bool UseOrbitVent(Vent? vent)
    {
        if(PlayerControl.LocalPlayer?.Data?.Role?.CanVent==true)return false;
        if(!unlockVents&&orbitVent==null)return false;
        try
        {
            var p=PlayerControl.LocalPlayer;
            if(!SessionAllowed()||!p)return true;
            if(ventTransition||p!.walkingToVent||p.MyPhysics.DoingCustomAnimation)return true;
            if(p.inVent)
            {
                var current=Vent.currentVent??orbitVent;if(!current){notice="Current vent is unavailable.";return true;}
                ventTransition=true;ventEntering=false;ventRequestAt=Time.unscaledTime;
                p.MyPhysics.RpcExitVent(current!.Id);current.SetButtons(false);notice="Vent exit requested.";return true;
            }
            if(!unlockVents||!vent||!VentUsable(vent!,out _)){notice="Move closer to a clear, usable vent.";return true;}
            orbitVent=vent;ventTransition=true;ventEntering=true;ventRequestAt=Time.unscaledTime;
            p.MyPhysics.RpcEnterVent(vent!.Id);notice="Vent entry requested.";return true;
        }
        catch(Exception ex){ventTransition=false;FeatureError("Vents",ex);return true;}
    }
    internal static bool nativeVentShortcut;
    private void MaintainVentButton()
    {
        var hud=ExistingHud();var p=PlayerControl.LocalPlayer;
        if(p&&p.Data?.Role?.CanVent==true){
            ventTransition=false;orbitVent=null;RestoreVentButton();return;
        }
        if(ventTransition&&p&&p.MyPhysics)
        {
            var elapsed=Time.unscaledTime-ventRequestAt;
            if(elapsed>=.6f&&!p.walkingToVent&&!p.MyPhysics.DoingCustomAnimation&&p.inVent==ventEntering)
            {ventTransition=false;RestoreZoomInterfaces();if(p.inVent){orbitVent=Vent.currentVent??orbitVent;if(orbitVent)orbitVent!.SetButtons(true);}else orbitVent=null;}
            else if(elapsed>=5&&!p.onLadder&&!p.inMovingPlat&&!MeetingHud.Instance&&!Minigame.Instance)
            {
                // Recover only the locally requested transition. Native recovery
                // restores movement/visibility and clears stuck vent animation flags.
                if(orbitVent)p.MyPhysics.RpcBootFromVent(orbitVent!.Id);
                p.MyPhysics.ExitAllVents();ventTransition=false;orbitVent=null;RestoreZoomInterfaces();
                notice="Vent transition recovered. You can use the vent again.";
            }
        }
        if(!unlockVents&&orbitVent!=null&&p&&p.inVent)UseOrbitVent(orbitVent);
        if(!unlockVents||!SessionAllowed()||!hud||!hud.ImpostorVentButton||!p){RestoreVentButton();return;}
        var button=hud.ImpostorVentButton;
        if(revealedVentButton!=button){RestoreVentButton();revealedVentButton=button;ventButtonWasActive=button.gameObject.activeSelf;}
        button.gameObject.SetActive(true);button.SetTarget(p.inVent?Vent.currentVent??orbitVent:ClosestUsableVent());
    }
    [HideFromIl2Cpp]
    private void UseVentByKey()
    {
        var player=PlayerControl.LocalPlayer;
        if(player&&player.Data?.Role?.CanVent==true){
            var button=ExistingHud()?.ImpostorVentButton;
            if(!SessionAllowed()||player.walkingToVent||player.MyPhysics.DoingCustomAnimation||Minigame.Instance||MeetingHud.Instance)return;
            if(button&&button!.isActiveAndEnabled){
                if(player.inVent&&Vent.currentVent)button.SetTarget(Vent.currentVent);
                if(button.currentTarget||player.inVent){nativeVentShortcut=true;try{button.DoClick();}finally{nativeVentShortcut=false;}}
            }
            return;
        }
        UseOrbitVent(player&&player.inVent?Vent.currentVent??orbitVent:ClosestUsableVent());
    }
    private void RestoreVentButton()
    {
        var player=PlayerControl.LocalPlayer;
        var nativeVentRole=player&&player.Data?.Role?.CanVent==true&&SessionAllowed();
        if(revealedVentButton)revealedVentButton!.gameObject.SetActive(ventButtonWasActive||nativeVentRole);revealedVentButton=null;
    }
    private void RestoreShipFeatures(){StopVentCleaning();ClearVentLabels();StopVisualEffects();RestoreMeetingPresentation();RestoreVentButton();orbitVent=null;ventTransition=false;systemConsoles=Array.Empty<SystemConsole>();nextSystemConsoles=nextShipRequest=0;}

}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CanMove),MethodType.Getter)]
internal static class LocalMeetingMovement
{
    private static void Postfix(PlayerControl __instance,ref bool __result)
    {if(!__result&&OrbitOverlay.CanRoamMove(__instance))__result=true;}
}
[HarmonyPatch(typeof(Vent),nameof(Vent.CanUse))]
internal static class RoleFreeVentUse
{
    private static void Postfix(Vent __instance,NetworkedPlayerInfo __0,ref bool __1,ref bool __2,ref float __result)
    {
        var current=OrbitOverlay.Current;var local=PlayerControl.LocalPlayer;
        if(current==null||!local||__0==null||__0.Pointer!=local.Data?.Pointer)return;
        if(local.Data?.Role?.CanVent==true)return;
        if(current.CleaningVentUsable(__instance,out var cleanDistance)){__1=__2=true;__result=cleanDistance;return;}
        if(current.VentUsable(__instance,out var distance)){__1=__2=true;__result=distance;}
    }
}
[HarmonyPatch(typeof(Vent),nameof(Vent.Use))]
internal static class LocalVentButton
{
    private static bool Prefix(Vent __instance){if(PlayerControl.LocalPlayer?.Data?.Role?.CanVent==true)return true;var orbit=OrbitOverlay.Current;return orbit?.TryCleanClickedVent(__instance)!=true&&orbit?.UseOrbitVent(__instance)!=true;}
}
[HarmonyPatch(typeof(VentButton),nameof(VentButton.DoClick))]
internal static class RoleFreeVentButton
{
    private static bool Prefix(VentButton __instance)
    {
        if(!OrbitOverlay.nativeVentShortcut&&OrbitOverlay.BlocksGameClick())return false;
        if(PlayerControl.LocalPlayer?.Data?.Role?.CanVent==true)return true;
        var orbit=OrbitOverlay.Current;return orbit?.TryCleanClickedVent(__instance.currentTarget)!=true&&orbit?.UseOrbitVent(__instance.currentTarget)!=true;
    }
}
