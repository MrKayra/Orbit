using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    // Draw these in screen space with solid GUI rectangles. World LineRenderers
    // were being rendered as large white discs on some game/UI layers.
    [HideFromIl2Cpp]
    private void DrawPriorityRoleHighlights()
    {
        if(Event.current==null||Event.current.type!=EventType.Repaint||
            (!Opt(AdvancedFeature.JudgeHighlight)&&!Opt(AdvancedFeature.NoisemakerHighlight)&&!Opt(AdvancedFeature.ProtectedHighlight)&&!Opt(AdvancedFeature.HnsSeeker))||
            !SessionScope()||MeetingHud.Instance&&MeetingHud.Instance.gameObject.activeInHierarchy||!ShipStatus.Instance)return;
        var view=camera?camera:Camera.main;
        if(!view)return;
        try
        {
            if(frameCameraTime!=Time.frameCount||framePixels<=0){
                var cam=view!;
                var pos=TryCameraViewPosition(cam,out var follow)?follow:cam.transform.position;
                var height=TryWorldRender(cam,out var zoomSize)?zoomSize:cam.orthographicSize;
                SetFrameCamera(cam,pos,height);
            }
            var cfg=Plugin.Instance;
            var opacity=Mathf.Clamp01(cfg.RoleHighlightOpacity.Value);
            var baseWidth=Mathf.Clamp(cfg.RoleHighlightThickness.Value*80f,2f,10f);
            var iconScale=Mathf.Clamp(cfg.RoleHighlightIconSize.Value,.5f,1.5f);
            var pulse=Opt(AdvancedFeature.BracketPulse)?(.88f+.12f*Mathf.Sin(Time.unscaledTime*4f)):1f;
            if(frameShip!=ShipStatus.Instance.Pointer){
                frameShip=ShipStatus.Instance.Pointer;frameRoles.Clear();frameRoster.Clear();bodyFits.Clear();
            }
            var now=Time.unscaledTime;
            try{foreach(var current in StableHostRoster())if(current)frameRoster[current.PlayerId]=(current,now);}
            catch(Exception ex){FrameWarning(ex);}
            try{var all=PlayerControl.AllPlayerControls;
            if(all!=null)for(int i=0;i<all.Count;i++){
                var current=all[i];if(current&&current.Data!=null&&!current.Data.Disconnected)frameRoster[current.PlayerId]=(current,now);
            }
            }catch(Exception ex){FrameWarning(ex);}
            foreach(var slot in frameRoster.Values)
            {
                try
                {
                    var player=slot.Player;
                    if(!player||now-slot.Seen>.35f||player.Data==null)continue;
                    var id=player.PlayerId;
                    if(player.Data.Disconnected||player.Data.IsDead){frameRoles.Remove(id);shieldWindows.Remove(id);bodyFits.Remove(id);continue;}
                    var role=player.Data.Role?.Role.ToString();
                    if(string.IsNullOrEmpty(role))role=player.Data.RoleType.ToString();
                    if(!string.IsNullOrEmpty(role))frameRoles[id]=(player.OwnerId,player.NetId,role,now);
                    else if(frameRoles.TryGetValue(id,out var old)&&old.Owner==player.OwnerId&&old.Net==player.NetId&&now-old.Seen<1.25f)role=old.Role;
                    bool judge=role=="Judge"&&Opt(AdvancedFeature.JudgeHighlight);
                    bool noise=role=="Noisemaker"&&Opt(AdvancedFeature.NoisemakerHighlight);
                    bool seeker=Opt(AdvancedFeature.HnsSeeker)&&HideAndSeekMode()&&player.Data.Role?.IsImpostor==true;
                    bool shield=false;
                    if(Opt(AdvancedFeature.ProtectedHighlight))try{shield=ShieldVisible(player);}catch(Exception ex){FrameWarning(ex);}
                    if(!judge&&!noise&&!shield&&!seeker)continue;
                    PaintPlayerFrame(player,judge,noise,shield,seeker,opacity*pulse,baseWidth,iconScale);
                }
                catch(Exception ex){FrameWarning(ex);}
            }
        }
        catch(Exception ex){FrameWarning(ex);}
    }
    private int frameCameraTime=-1;
    private Vector2 frameOrigin,frameMidpoint;
    private float framePixels;
    private readonly Dictionary<byte,(IntPtr Player,IntPtr Sprite,Vector2 Offset,Vector2 Half,bool Settled)> bodyFits=new();
    [HideFromIl2Cpp]
    internal void RecordFrameCamera(Camera cam){
        if(cam!=camera||!cam.orthographic)return;
        SetFrameCamera(cam,cam.transform.position,cam.orthographicSize);
        frameCameraTime=Time.frameCount;
    }
    [HideFromIl2Cpp]
    private void SetFrameCamera(Camera cam,Vector3 position,float height){
        var rect=cam.rect;
        frameOrigin=new Vector2(position.x,position.y);
        frameMidpoint=new Vector2(rect.center.x*Screen.width,(1-rect.center.y)*Screen.height);
        framePixels=FrameGeometry.Pixels(Screen.height,rect.height,height);
    }
    // Among Us sorts sprites by changing Z as they move north or south.
    // Project XY only, using the camera actually rendered before zoom restoration.
    [HideFromIl2Cpp]
    private Vector2 MapPixel(Vector3 point)=>new Vector2(FrameGeometry.Axis(frameMidpoint.x,point.x,frameOrigin.x,framePixels),FrameGeometry.Axis(frameMidpoint.y,point.y,frameOrigin.y,-framePixels));
    [HideFromIl2Cpp]
    private void FitCharacter(PlayerControl player,Vector3 origin,out Vector2 center,out Vector2 half){
        var id=player.PlayerId;
        var known=bodyFits.TryGetValue(id,out var fit)&&fit.Player==player.Pointer;
        center=MapPixel(origin);half=new Vector2(.36f,.45f);
        try{
            var sprite=player.cosmetics?.currentBodySprite?.BodySprite;
            if(sprite&&(!known||fit.Sprite!=sprite!.Pointer||!fit.Settled)){
                var rest=player.MyPhysics&&player.MyPhysics.Animations&&!player.MyPhysics.Animations.IsPlayingRunAnimation()
                    &&player.MyPhysics.body&&player.MyPhysics.body.velocity.sqrMagnitude<.001f&&!player.inVent&&!player.walkingToVent&&!player.onLadder;
                if(!known||fit.Sprite!=sprite!.Pointer||rest){
                    var bounds=sprite!.bounds;
                    var delta=bounds.center-origin;
                    if(bounds.size.x is >.18f and <1.8f&&bounds.size.y is >.25f and <2f&&Mathf.Abs(delta.y)<1f){
                        fit=(player.Pointer,sprite.Pointer,new Vector2(0,delta.y),new Vector2(bounds.extents.x,bounds.extents.y),rest);
                        known=true;bodyFits[id]=fit;
                    }
                }
            }
        }catch(Exception ex){FrameWarning(ex);}
        if(known){center=MapPixel(origin+(Vector3)fit.Offset);half=fit.Half;}
        var padding=Mathf.Clamp(framePixels*.043f,2f,7f);
        half=half*framePixels+Vector2.one*padding;
        center=new Vector2(Mathf.Round(center.x),Mathf.Round(center.y));
    }
    private float nextPriorityRoleWarning;
    [HideFromIl2Cpp]
    private void FrameWarning(Exception ex)
    {
        if(Time.unscaledTime<nextPriorityRoleWarning)return;
        nextPriorityRoleWarning=Time.unscaledTime+5;
        Plugin.Instance.Log.LogWarning("Player frame: "+ex.Message);
    }
    private IntPtr frameShip;
    private readonly Dictionary<byte,(PlayerControl Player,float Seen)> frameRoster=new();
    private readonly Dictionary<byte,(int Owner,uint Net,string Role,float Seen)> frameRoles=new();
    [HideFromIl2Cpp]
    private bool ShieldVisible(PlayerControl p){
        if(shieldWindows.TryGetValue(p.PlayerId,out var tracked)&&FrameGeometry.Current(tracked.Ship,tracked.Owner,tracked.Net,tracked.Until,ShipStatus.Instance.Pointer,p.OwnerId,p.NetId,Time.unscaledTime))return true;
        if(activeProtections.TryGetValue(p.PlayerId,out var hit)&&hit.Expires>Time.unscaledTime&&hit.Player&&hit.Player.NetId==p.NetId)return true;
        if(p.protectedByGuardianId is >=0 and <255)return true;
        var effects=p.currentRoleAnimations;
        if(effects!=null)for(int i=0;i<effects.Count;i++){
            var fx=effects[i];
            if(fx&&fx.effectType==RoleEffectAnimation.EffectType.ProtectLoop&&fx.gameObject.activeInHierarchy)return true;
        }
        return false;
    }
    private readonly Dictionary<int,GUIStyle> roleIcons=new();
    // Keep managed helpers out of IL2CPP component registration. Captured local
    // functions can generate instance methods with managed display-class refs.
    [HideFromIl2Cpp]
    private static void DrawPlayerCorners(Vector2 center,Vector2 size,float stroke,Color edge,float offset,Color ink){
        var a=center-size-Vector2.one*offset;var b=center+size+Vector2.one*offset;
        DrawBracket(a.x,a.y,b.x,b.y,Mathf.Clamp(size.x*.48f,3,24),stroke,edge,ink);
    }
    [HideFromIl2Cpp]
    private float AbovePlayerLabel(TMPro.TextMeshPro line,Vector2 center,Vector2 size,float top){
        var y=MapPixel(line.transform.TransformPoint(new Vector3(0,line.textBounds.max.y,0))).y;
        return float.IsFinite(y)&&Mathf.Abs(center.y-y)<size.y*5+50?Mathf.Min(top,y-4):top;
    }
    [HideFromIl2Cpp]
    private void PaintPlayerFrame(PlayerControl p,bool judge,bool noise,bool shield,bool seeker,float alpha,float stroke,float scale)
    {
        var origin=p.transform.position;
        FitCharacter(p,origin,out var center,out var size);
        stroke=Mathf.Clamp(stroke,1.5f,Mathf.Max(1.5f,Mathf.Min(size.x,size.y)*.115f));
        var edge=new Color(.02f,.025f,.04f,alpha);
        var color=judge?new Color(1,.13f,.18f,alpha):new Color(1,.84f,.04f,alpha);
        if(shield){
            var teal=new Color(.1f,1,.82f,1);
            DrawPlayerCorners(center,size,stroke,edge,judge||noise?stroke+4:0,teal);
            var shieldSize=Mathf.Clamp(size.y*.92f,28,50);
            DrawRoleGlyph(5,new Rect(center.x+size.x+3,center.y-shieldSize*.5f,shieldSize,shieldSize),teal,Color.black);
        }
        if(judge||noise)DrawPlayerCorners(center,size,stroke,edge,0,color);
        if(!judge&&!noise&&!seeker)return;
        float top=center.y-size.y-6;
        try{
            var name=p.cosmetics?.nameText;
            if(name&&name!.isActiveAndEnabled){
                top=AbovePlayerLabel(name,center,size,top);
                if(headRoleLabels.TryGetValue(name.Pointer,out var label)&&label.Label&&label.Label.isActiveAndEnabled)top=AbovePlayerLabel(label.Label,center,size,top);
            }
        }catch(Exception ex){FrameWarning(ex);}
        if(seeker){
            var rect=new Rect(center.x-42,top-23,84,23);
            DrawSolidRect(rect,new Color(.25f,.02f,.03f,.9f));GUI.Label(rect,"SEEKER",GUI.skin.box);top-=26;
        }
        if(!judge&&!noise)return;
        var side=Mathf.Clamp(size.y*.83f,23,52)*scale;
        DrawRoleGlyph(judge?3:4,new Rect(center.x-side/2,Mathf.Max(1,top-side),side,side),color,edge);
    }
    [HideFromIl2Cpp]
    private void DrawRoleGlyph(int kind,Rect icon,Color color,Color edge){
        var side=icon.width;
        if(!roleIcons.TryGetValue(kind,out var style)||!style.normal.background){
            style=new GUIStyle();style.normal.background=VoteControlTexture(kind);roleIcons[kind]=style;
        }

        var old=GUI.color;
        try{
            GUI.color=edge;
            style.Draw(new Rect(icon.x-2,icon.y-2,side+4,side+4),GUIContent.none,false,false,false,false);
            GUI.color=color;style.Draw(icon,GUIContent.none,false,false,false,false);
        }finally{GUI.color=old;}
    }

    [HideFromIl2Cpp]
    private static void DrawBracket(float left,float top,float right,float bottom,float length,float width,Color outline,Color color)
    {
        DrawCorner(left,top,1,1,length,width,outline,color);
        DrawCorner(right,top,-1,1,length,width,outline,color);
        DrawCorner(left,bottom,1,-1,length,width,outline,color);
        DrawCorner(right,bottom,-1,-1,length,width,outline,color);
    }

    [HideFromIl2Cpp]
    private static void DrawCorner(float x,float y,int xDir,int yDir,float length,float width,Color outline,Color color)
    {
        var outer=width+2f;
        DrawSolidRect(new Rect(xDir>0?x-outer*.5f:x-length-outer*.5f,y-outer*.5f,length+outer,outer),outline);
        DrawSolidRect(new Rect(x-outer*.5f,yDir>0?y-outer*.5f:y-length-outer*.5f,outer,length+outer),outline);
        DrawSolidRect(new Rect(xDir>0?x-width*.5f:x-length-width*.5f,y-width*.5f,length+width,width),color);
        DrawSolidRect(new Rect(x-width*.5f,yDir>0?y-width*.5f:y-length-width*.5f,width,length+width),color);
    }

    private static GUIStyle? solidOverlay;
    [HideFromIl2Cpp]
    private static void DrawSolidRect(Rect rect,Color color)
    {
        if(Event.current.type!=EventType.Repaint)return;
        if(solidOverlay==null)
        {
            solidOverlay=new GUIStyle();
            solidOverlay.normal.background=Texture2D.whiteTexture;
        }
        var previous=GUI.color;
        try{GUI.color=color;solidOverlay.Draw(rect,GUIContent.none,false,false,false,false);}
        finally{GUI.color=previous;}
    }
}
