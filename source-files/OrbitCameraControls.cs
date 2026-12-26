using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool freeCamera,followCamera,pictureInPicture,freeCameraInitialized;
    private Vector3 freeCameraPosition;
    private sealed record CameraTarget(PlayerControl Player,byte Id,uint Net,int Owner,int Game);
    private CameraTarget? followTarget,pipTarget;
    private Camera? pipCamera;
    private RenderTexture? pipTexture;
    private Texture2D? pipDisplay;
    private GUIStyle? pipImageStyle;
    private float nextPipUpload;
    private Renderer[] pipHudRenderers=Array.Empty<Renderer>();
    private readonly List<Renderer> pipHiddenRenderers=new();
    private IntPtr pipHud;
    private float nextPipHudScan;
    private Rect pipRect;
    private bool pipDragging;
    private Vector2 pipDragOffset;
    private float nextCameraToolError;
    [HideFromIl2Cpp]
    private static bool LiveCameraTarget(CameraTarget? target)=>target!=null&&target.Player&&target.Player.Data!=null&&!target.Player.Data.Disconnected&&
        target.Player.PlayerId==target.Id&&target.Player.NetId==target.Net&&target.Player.OwnerId==target.Owner&&AmongUsClient.Instance&&AmongUsClient.Instance.GameId==target.Game;
    [HideFromIl2Cpp]
    private static CameraTarget MakeCameraTarget(PlayerControl p)=>new(p,p.PlayerId,p.NetId,p.OwnerId,AmongUsClient.Instance.GameId);
    private bool CameraToolsReady()=>!featuresPaused&&!failed&&SessionScope()&&!MeetingHud.Instance&&!IntroCutscene.Instance&&!ExileController.Instance;
    [HideFromIl2Cpp]
    internal bool FreeCameraHoldsPlayer(PlayerControl player)=>freeCamera&&CameraToolsReady()&&player==PlayerControl.LocalPlayer;
    private void SetFreeCamera(bool enabled)
    {
        freeCamera=enabled;if(enabled){followCamera=false;freeCameraInitialized=false;}
        else freeCameraInitialized=false;
    }
    private void ReturnCameraToSelf(){SetFreeCamera(false);followCamera=false;notice="Camera returned to you.";}
    private void ToggleFollowCamera()
    {
        if(followCamera){followCamera=false;return;}
        if(!LiveCameraTarget(followTarget)){notice="Select a player under Display > Camera Controls first.";return;}
        SetFreeCamera(false);followCamera=true;
    }
    private void TogglePictureInPicture()
    {
        if(pictureInPicture){pictureInPicture=false;ReleasePipCamera();return;}
        if(!LiveCameraTarget(pipTarget)){notice="Select a picture-in-picture player under Display > Camera Controls first.";return;}
        pictureInPicture=true;
    }
    private void MaintainCameraControls()
    {
        if(!LiveCameraTarget(followTarget)&&followTarget!=null){followTarget=null;followCamera=false;}
        if(!LiveCameraTarget(pipTarget)&&pipTarget!=null){pipTarget=null;pictureInPicture=false;ReleasePipCamera();}
        if(!CameraToolsReady()||!freeCamera)return;
        if(!freeCameraInitialized)
        {
            var hud=ExistingHud();var source=hud&&hud.PlayerCam?hud.PlayerCam.GetComponent<Camera>():Camera.main;
            if(!source)return;freeCameraPosition=source.transform.position;freeCameraInitialized=true;
        }
        var p=PlayerControl.LocalPlayer;if(p&&p.MyPhysics&&p.MyPhysics.body)p.MyPhysics.body.velocity=Vector2.zero;
        if(!CameraPanInputAllowed())return;
        var x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
        var y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
        var delta=Vector2.ClampMagnitude(new Vector2(x,y),1)*freeCameraSpeed*Time.unscaledDeltaTime;
        freeCameraPosition+=new Vector3(delta.x,delta.y,0);
    }
    private bool CameraPanInputAllowed()=>!CapturesKeyboard()&&!NativeChatTyping()&&!Minigame.Instance&&!(MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen);
    [HideFromIl2Cpp]
    internal bool TryCameraViewPosition(Camera source,out Vector3 position)
    {
        position=source.transform.position;
        if(source!=camera||!Allowed||!CameraToolsReady()||Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen)return false;
        if(freeCamera&&freeCameraInitialized){position=new Vector3(freeCameraPosition.x,freeCameraPosition.y,position.z);return true;}
        if(followCamera&&LiveCameraTarget(followTarget)){var p=followTarget!.Player.transform.position;position=new Vector3(p.x,p.y,position.z);return true;}
        return false;
    }
    private void RenderPictureInPicture()
    {
        if(!pictureInPicture||!LiveCameraTarget(pipTarget)||!CameraToolsReady()||!camera)
        {if(pipCamera)pipCamera!.enabled=false;return;}
        try
        {
            if(!pipCamera)
            {
                var go=new GameObject("Orbit Picture-in-Picture"){hideFlags=HideFlags.HideAndDontSave};pipCamera=go.AddComponent<Camera>();pipCamera.enabled=false;
            }
            var width=Math.Clamp((int)pipWidth,200,640);var height=width*9/16;
            if(!pipTexture||pipTexture!.width!=width)
            {
                if(pipTexture){pipTexture!.Release();Object.Destroy(pipTexture);}
                if(pipDisplay)Object.Destroy(pipDisplay);
                pipTexture=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){hideFlags=HideFlags.HideAndDontSave,name="Orbit.PIP"};pipTexture.Create();
                pipDisplay=new Texture2D(width,height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,name="Orbit.PIP.Display",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                pipImageStyle=null;nextPipUpload=0;
            }
            var output=pipCamera!;var main=camera!;
            output.CopyFrom(main);output.enabled=false;output.targetTexture=pipTexture;output.rect=new Rect(0,0,1,1);output.aspect=16f/9;
            output.clearFlags=CameraClearFlags.SolidColor;output.backgroundColor=Color.black;
            var pos=pipTarget!.Player.transform.position;output.transform.SetPositionAndRotation(new Vector3(pos.x,pos.y,main.transform.position.z),main.transform.rotation);
            output.orthographicSize=main.orthographicSize;
            var shadow=shadowQuad?shadowQuad:ExistingHud()?.ShadowQuad;var shadowEnabled=shadow&&shadow!.enabled;
            var previous=RenderTexture.active;
            try
            {
                var hud=ExistingHud();
                if(hud&&(pipHud!=hud.Pointer||Time.unscaledTime>=nextPipHudScan))
                {pipHud=hud.Pointer;nextPipHudScan=Time.unscaledTime+1;pipHudRenderers=hud.GetComponentsInChildren<Renderer>(true).Where(r=>r&&!r.GetComponentInParent<PlayerControl>()).ToArray();}
                pipHiddenRenderers.Clear();
                foreach(var renderer in pipHudRenderers)if(renderer&&renderer.enabled){pipHiddenRenderers.Add(renderer);renderer.enabled=false;}
                if(shadow)shadow!.enabled=false;output.Render();
                if((SystemInfo.copyTextureSupport&UnityEngine.Rendering.CopyTextureSupport.RTToTexture)!=0)
                    Graphics.CopyTexture(pipTexture!,pipDisplay!);
                else if(Time.unscaledTime>=nextPipUpload)
                {nextPipUpload=Time.unscaledTime+1f/30;RenderTexture.active=pipTexture;pipDisplay!.ReadPixels(new Rect(0,0,width,height),0,0,false);pipDisplay.Apply(false,false);}
            }
            finally
            {
                RenderTexture.active=previous;
                foreach(var renderer in pipHiddenRenderers)if(renderer)renderer.enabled=true;
                pipHiddenRenderers.Clear();if(shadow)shadow!.enabled=shadowEnabled;
            }
        }
        catch(Exception ex){ReleasePipCamera();if(Time.unscaledTime>=nextCameraToolError){nextCameraToolError=Time.unscaledTime+5;FeatureError("Picture-in-Picture",ex);}}
    }
    private void ReleasePipCamera()
    {
        if(pipCamera){pipCamera!.targetTexture=null;Object.Destroy(pipCamera.gameObject);}pipCamera=null;
        if(pipTexture){pipTexture!.Release();Object.Destroy(pipTexture);}pipTexture=null;pipDragging=false;
        if(pipDisplay)Object.Destroy(pipDisplay);pipDisplay=null;pipImageStyle=null;
        pipHudRenderers=Array.Empty<Renderer>();pipHud=IntPtr.Zero;
    }
    private void ReleaseCameraResources(){ReleasePipCamera();freeCameraInitialized=false;}
    private bool PipBlocksPointer()
    {
        if(!pictureInPicture||!pipDisplay||!CameraToolsReady()||OrbitOwnsPointer())return false;
        var p=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);return pipRect.Contains(p)||pipDragging;
    }
    private void DrawPictureInPicture()
    {
        if(!pictureInPicture||!pipDisplay||!LiveCameraTarget(pipTarget)||!CameraToolsReady())return;
        Styles();ApplyMenuSurfaces();var width=Mathf.Min(pipWidth,Screen.width-20);var height=width*9/16+34;
        if(pipRect.width<=0)pipRect=new Rect(Screen.width-width-18,Screen.height-height-22,width,height);
        pipRect.width=width;pipRect.height=height;pipRect.x=Mathf.Clamp(pipRect.x,8,Mathf.Max(8,Screen.width-width-8));pipRect.y=Mathf.Clamp(pipRect.y,8,Mathf.Max(8,Screen.height-height-8));
        var e=Event.current;
        var ownsPointer=!OrbitOwnsPointer();var wasEnabled=GUI.enabled;
        if(ownsPointer&&e.type==EventType.MouseDown&&e.button==0&&new Rect(pipRect.x,pipRect.y,width-38,32).Contains(e.mousePosition))
        {pipDragging=true;pipDragOffset=e.mousePosition-pipRect.position;e.Use();}
        if(pipDragging&&e.type==EventType.MouseDrag){pipRect.position=e.mousePosition-pipDragOffset;e.Use();}
        if(e.rawType==EventType.MouseUp)pipDragging=false;
        try
        {
            GUI.Box(pipRect,"",card);GUI.Label(new Rect(pipRect.x+10,pipRect.y+7,width-48,24),Clean(pipTarget!.Player.Data.PlayerName,32),text);
            GUI.enabled=wasEnabled&&ownsPointer;
            if(GUI.Button(new Rect(pipRect.xMax-31,pipRect.y+3,26,26),"×",button)){pictureInPicture=false;ReleasePipCamera();return;}
            GUI.enabled=wasEnabled;
            // GUI.DrawTexture is stripped in this Unity player. GUIStyle uses
            // the game's working textured-box path, with a GPU-copied Texture2D.
            pipImageStyle??=new GUIStyle{border=new RectOffset(),padding=new RectOffset(),margin=new RectOffset()};
            pipImageStyle.normal.background=pipDisplay;
            GUI.Box(new Rect(pipRect.x+3,pipRect.y+32,width-6,height-35),"",pipImageStyle);
            if(ownsPointer&&(e.type is EventType.MouseDown or EventType.MouseUp or EventType.ScrollWheel)&&pipRect.Contains(e.mousePosition))e.Use();
        }
        finally{GUI.enabled=wasEnabled;}
    }
    private float CameraControlsPanel()
    {
        var y=0f;
        var next=Toggle(y,"Free Camera","Move your view with WASD or arrow keys while your character stays in place, including while Orbit windows are open. Typing in a text field takes priority over camera keys. Bind its shortcut in Settings.",freeCamera);
        if(next!=freeCamera)SetFreeCamera(next);y+=42;
        freeCameraSpeed=DenseSlider(y,"Camera Speed","Free camera movement in world units per second.",freeCameraSpeed,1,20," /s");y+=72;
        if(Button(0,y,contentWidth,"Return to Yourself"))ReturnCameraToSelf();y+=36;
        next=Toggle(y,"Follow Camera","Follow the selected player's client-received position. Select a player below. Returning to yourself leaves Picture-in-Picture open.",followCamera);
        if(next!=followCamera)ToggleFollowCamera();y+=42;
        next=Toggle(y,"Picture-in-Picture","Keep the main view and show a second viewport following the selected player. Drag its header to reposition it. Only client-received map and player state can be rendered.",pictureInPicture);
        if(next!=pictureInPicture)TogglePictureInPicture();y+=42;
        pipWidth=DenseSlider(y,"Viewport Width","Width of the second viewport in screen pixels.",pipWidth,200,640," px");y+=72;
        GUI.Label(new Rect(4,y,contentWidth-8,42),"Follow: "+(LiveCameraTarget(followTarget)?Clean(followTarget!.Player.Data.PlayerName,24):"Choose a player")+"\nSecond view: "+(LiveCameraTarget(pipTarget)?Clean(pipTarget!.Player.Data.PlayerName,24):"Choose a player"),small);y+=48;
        foreach(var p in StableHostRoster())
        {
            if(!p||p.Data==null||p.Data.Disconnected)continue;
            GUI.Label(new Rect(4,y+4,contentWidth-146,27),Clean(p.Data.PlayerName,32),text);
            if(Button(contentWidth-138,y,66,"Follow",followTarget?.Player==p)){followTarget=MakeCameraTarget(p);SetFreeCamera(false);followCamera=true;}
            if(Button(contentWidth-66,y,66,"PIP",pipTarget?.Player==p)){pipTarget=MakeCameraTarget(p);pictureInPicture=true;}y+=36;
        }
        return y;
    }
}
[HarmonyPatch(typeof(PlayerControl),"get_CanMove")]
internal static class FreeCameraNativeMovement
{
    private static void Postfix(PlayerControl __instance,ref bool __result)
    {if(OrbitOverlay.Current?.FreeCameraHoldsPlayer(__instance)==true)__result=false;}
}
