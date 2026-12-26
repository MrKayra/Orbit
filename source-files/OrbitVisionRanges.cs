using AmongUs.GameOptions;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool visionSelf,visionCrew,visionImpostors;
    private float LobbyLightsLevel()
    {
        var ship=ShipStatus.Instance;
        if(ship&&ship.Systems!=null&&ship.Systems.TryGetValue(SystemTypes.Electrical,out var system))
        {var switches=system.TryCast<SwitchSystem>();if(switches!=null)return Mathf.Clamp01(switches.Value/255f);}
        return 1;
    }
    private void DrawVisionRanges(float scale)
    {
        if(Event.current.type!=EventType.Repaint||!(visionSelf||visionCrew||visionImpostors)||!SessionScope()||!WorldProjection||
            !GameplayZoomReady()||MeetingHud.Instance||Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen)return;
        var ship=ShipStatus.Instance;var options=GameOptionsManager.Instance?.CurrentGameOptions;
        if(!ship||options==null||!NormalRoleMode())return;
        var crew=options.GetFloat(FloatOptionNames.CrewLightMod);var impostor=options.GetFloat(FloatOptionNames.ImpostorLightMod);var lights=LobbyLightsLevel();
        foreach(var player in StableHostRoster())
        {
            if(!player||player.Data==null||player.Data.IsDead||player.Data.Disconnected||player.Data.Role==null||player.inVent)continue;
            var self=player==PlayerControl.LocalPlayer;var imp=player.Data.Role.IsImpostor;
            if(!(self?visionSelf:imp?visionImpostors:visionCrew))continue;
            var radius=VisionRangeRules.Radius(ship.MinLightRadius,ship.MaxLightRadius,imp?impostor:crew,lights,imp);
            if(radius<=0)continue;
            var color=self?new Color(.35f,.88f,1,.8f):imp?new Color(1,.34f,.4f,.6f):new Color(.45f,.95f,.65f,.55f);
            DrawVisionRectangle(player.GetTruePosition(),radius,color,scale,self);
        }
    }
    private void DrawVisionRectangle(Vector2 center,float radius,Color color,float scale,bool self)
    {
        if(!camera||scale<=0)return;
        var viewport=camera!.pixelRect;
        var point=self?new Vector3(viewport.center.x,viewport.center.y,1):WorldProjection!.WorldToScreenPoint(new Vector3(center.x,center.y,0));
        if(point.z<0)return;
        // Preserve the original world-space footprint; zoom changes only its projected screen size.
        var size=VisionRangeRules.ScreenRectangle(radius,originalZoom,camera!.pixelRect.height,camera.aspect);
        if(size.Width<=0||size.Height<=0)return;
        var projectionRatio=originalZoom/Mathf.Max(.001f,WorldProjection!.orthographicSize);
        var width=size.Width*projectionRatio/scale;var height=size.Height*projectionRatio/scale;var stroke=1.6f/scale;
        var rectangle=new Rect(point.x/scale-width*.5f,(Screen.height-point.y)/scale-height*.5f,width,height);
        Fill(new Rect(rectangle.x,rectangle.y,rectangle.width,stroke),color);
        Fill(new Rect(rectangle.x,rectangle.yMax-stroke,rectangle.width,stroke),color);
        Fill(new Rect(rectangle.x,rectangle.y,stroke,rectangle.height),color);
        Fill(new Rect(rectangle.xMax-stroke,rectangle.y,stroke,rectangle.height),color);
    }
}
