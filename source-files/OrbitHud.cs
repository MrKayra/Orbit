using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed record HudButtonPose(ActionButton Button,Vector3 Position,Vector3 Scale);
    private readonly List<HudButtonPose> hudButtonPoses=new();
    private FollowerCamera? roamingCamera;
    private MeetingHud? roamingCameraMeeting;
    private MonoBehaviour? meetingCameraTarget;
    private bool meetingCameraLocked;
    private Vector2 meetingCameraOffset,meetingCameraCenter;
    private Vector3 meetingCameraPosition;
    private bool independentUiCamera;
    private bool adjustingHudAnchors,arrangingHud;

    private void AdjustHudAnchors()
    {
        if(adjustingHudAnchors)return;
        adjustingHudAnchors=true;
        try{foreach(var anchor in hudAnchors)if(anchor&&anchor.isActiveAndEnabled)anchor.AdjustPosition();}
        finally{adjustingHudAnchors=false;}
    }

    private void CaptureHudButtons()
    {
        hudButtonPoses.Clear();if(!viewHud)return;
        // Fixed ordering gives each visible native control its own slot. Hidden
        // controls consume no space; a role-free vent never shares Use/Report.
        AddHudButton(viewHud!.UseButton);AddHudButton(viewHud.PetButton);
        AddHudButton(viewHud.ReportButton);AddHudButton(viewHud.AbilityButton);
        AddHudButton(viewHud.KillButton);AddHudButton(viewHud.SabotageButton);
        AddHudButton(viewHud.ImpostorVentButton);AddHudButton(viewHud.SecondaryAbilityButton);
        AddHudButton(viewHud.AdminButton);
    }
    [HideFromIl2Cpp]
    private void AddHudButton(ActionButton? button)
    {
        if(!button||hudButtonPoses.Any(p=>p.Button.Pointer==button!.Pointer))return;
        hudButtonPoses.Add(new HudButtonPose(button!,button!.transform.localPosition,button.transform.localScale));
    }
    private void ArrangeHudButtons()
    {
        if(arrangingHud||adjustingHudAnchors||!viewHud||!camera||!Allowed||!ViewAllowed())return;
        arrangingHud=true;
        try{ArrangeHudButtonsCore();}finally{arrangingHud=false;}
    }
    private void ArrangeHudButtonsCore()
    {
        var projection=independentUiCamera?uiCamera:camera;if(!projection)return;
        var viewport=projection!.pixelRect;var diameter=0f;var visibleCount=0;
        foreach(var pose in hudButtonPoses)
        {
            var button=pose.Button;if(!button||!button.gameObject.activeInHierarchy||!button.graphic||!button.graphic.enabled)continue;
            visibleCount++;button.transform.localScale=pose.Scale;
            var bounds=button.graphic.bounds;
            var lo=projection.WorldToScreenPoint(bounds.min);var hi=projection.WorldToScreenPoint(bounds.max);
            diameter=Mathf.Max(diameter,Mathf.Abs(hi.x-lo.x),Mathf.Abs(hi.y-lo.y));
        }
        var index=0;
        foreach(var pose in hudButtonPoses)
        {
            var button=pose.Button;if(!button||!button.gameObject.activeInHierarchy||!button.graphic||!button.graphic.enabled)continue;
            var slot=HudLayoutRules.Button(index++,viewport.width,viewport.height,diameter,visibleCount);
            if(diameter>slot.Diameter&&diameter>0)button.transform.localScale=pose.Scale*(slot.Diameter/diameter);
            var center=button.graphic.bounds.center;
            var depth=projection.WorldToScreenPoint(center).z;
            var target=projection.ScreenToWorldPoint(new Vector3(viewport.x+slot.X,viewport.y+slot.Y,depth));
            button.transform.position+=target-center;
        }
        // Native hit tests use physics colliders. LateUpdate layout must reach
        // those colliders before the next input pass, even between fixed ticks.
        Physics2D.SyncTransforms();
    }
    private void RestoreHudButtons()
    {
        foreach(var pose in hudButtonPoses)if(pose.Button)
        {pose.Button.transform.localPosition=pose.Position;pose.Button.transform.localScale=pose.Scale;}
    }
    private void MaintainMeetingCamera()
    {
        var hud=OrbitOverlay.ExistingHud();
        if(!MeetingRoaming()||!hud||!hud.PlayerCam){RestoreMeetingCamera();return;}
        PrepareRoamingCamera(hud!.PlayerCam);
    }
    [HideFromIl2Cpp]
    internal void PrepareRoamingCamera(FollowerCamera follower)
    {
        var hud=OrbitOverlay.ExistingHud();var player=PlayerControl.LocalPlayer;var meeting=MeetingHud.Instance;
        if(!MeetingRoaming()||!hud||follower!=hud.PlayerCam||!player)return;
        if(roamingCamera!=follower||roamingCameraMeeting!=meeting)
        {
            RestoreMeetingCamera();roamingCamera=follower;roamingCameraMeeting=meeting;
            meetingCameraTarget=follower.Target;meetingCameraLocked=follower.Locked;
            meetingCameraOffset=follower.Offset;meetingCameraCenter=follower.centerPosition;
            meetingCameraPosition=follower.transform.position;
            follower.SetTarget(player);follower.Locked=false;follower.SnapToTarget();
        }
        follower.Target=player;follower.Locked=false;
    }
    private void RestoreMeetingCamera()
    {
        // The round/exile camera owns its own state after the meeting disappears.
        // Restore the meeting snapshot only while that same meeting still exists.
        if(roamingCamera&&roamingCameraMeeting&&MeetingHud.Instance==roamingCameraMeeting&&!ExileController.Instance)
        {
            roamingCamera!.Target=meetingCameraTarget;roamingCamera.Locked=meetingCameraLocked;
            roamingCamera.Offset=meetingCameraOffset;roamingCamera.centerPosition=meetingCameraCenter;
            if((int)roamingCameraMeeting!.state is >=1 and <=3)roamingCamera.transform.position=meetingCameraPosition;
        }
        roamingCamera=null;roamingCameraMeeting=null;meetingCameraTarget=null;
    }
}

[HarmonyPatch(typeof(PassiveButtonManager),nameof(PassiveButtonManager.Update))]
internal static class NativeHudInputProjection
{
    internal readonly record struct State(Controller? Controller,Camera? Camera);
    private static void Prefix(PassiveButtonManager __instance,out State __state)
    {
        __state=default;
        var hud=OrbitOverlay.ExistingHud();var controller=__instance.controller;
        if(OrbitOverlay.Current==null||!OrbitOverlay.SessionScope()||!hud||!hud.UICamera||controller==null)return;
        __state=new State(controller,controller.mainCam);
        controller.mainCam=OrbitOverlay.Current.NativeInputCamera(__instance)??controller.mainCam;
    }
    private static Exception? Finalizer(Exception? __exception,State __state)
    {if(__state.Controller!=null)__state.Controller.mainCam=__state.Camera;return __exception;}
}

[HarmonyPatch(typeof(ButtonBehavior),nameof(ButtonBehavior.Update))]
internal static class NativeStandaloneInputProjection
{
    private static void Prefix(ButtonBehavior __instance,out NativeHudInputProjection.State __state)
    {
        __state=default;var orbit=OrbitOverlay.Current;var controller=__instance.myController;
        if(orbit==null||!OrbitOverlay.SessionScope()||controller==null)return;
        __state=new NativeHudInputProjection.State(controller,controller.mainCam);
        Physics2D.SyncTransforms();controller.mainCam=orbit.RenderingCamera(__instance.transform)??controller.mainCam;
    }
    private static Exception? Finalizer(Exception? __exception,NativeHudInputProjection.State __state)
    {if(__state.Controller!=null)__state.Controller.mainCam=__state.Camera;return __exception;}
}

[HarmonyPatch(typeof(ArrowBehaviour),nameof(ArrowBehaviour.UpdatePosition))]
internal static class StableNativeWarningArrow
{
    private static void Postfix(ArrowBehaviour __instance)
    {
        if(OrbitOverlay.Current==null||!OrbitOverlay.SessionScope()||!__instance.image||!__instance.isActiveAndEnabled)return;
        // Native distance/orthographic-size gating hides active warnings at
        // wide zoom. The owning sabotage still controls this object's lifetime.
        __instance.image.enabled=true;
        OrbitOverlay.Current.SetArrowScreenSize(__instance.image,Mathf.Clamp(Screen.height*.075f,48,76),__instance.transform);
    }
}

[HarmonyPatch(typeof(Controller),nameof(Controller.Update))]
internal static class NativeMenuControllerProjection
{
    private static void Prefix(Controller __instance,out Camera? __state)
    {
        __state=__instance.mainCam;
        if(OrbitOverlay.Current!=null&&OrbitOverlay.SessionScope())
        {var projection=OrbitOverlay.Current.ActiveNativeMenuCamera();if(projection)__instance.mainCam=projection;}
    }
    private static Exception? Finalizer(Exception? __exception,Controller __instance,Camera? __state)
    {__instance.mainCam=__state;return __exception;}
}

[HarmonyPatch(typeof(FollowerCamera),nameof(FollowerCamera.Update))]
internal static class LocalMeetingCameraFollow
{
    private static void Prefix(FollowerCamera __instance)=>OrbitOverlay.Current?.PrepareRoamingCamera(__instance);
}
