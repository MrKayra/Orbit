using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed record ZoomPose(Transform Transform,Vector3 Position,Vector3 Scale,bool Arrow);
    private readonly Dictionary<IntPtr,ZoomPose> zoomInterfaces=new();
    private void MaintainZoomInterfaces()
    {
        foreach(var stale in zoomInterfaces.Where(p=>!p.Value.Transform).Select(p=>p.Key).ToArray())zoomInterfaces.Remove(stale);
        var map=MapBehaviour.Instance;if(map&&map.IsOpen)RegisterUiMenu(map.transform);
        var task=Minigame.Instance;if(task)RegisterUiMenu(task.transform);
        var hud=ExistingHud();
        if(hud&&hud.Chat&&hud.Chat.IsOpenOrOpening)RegisterUiMenu(hud.Chat.transform);
        if(hud&&hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy)RegisterUiMenu(hud.GameMenu.transform);
        MaintainAdditionalMenus();
        RestoreClosedUiMenus();
        var vent=Vent.currentVent;var player=PlayerControl.LocalPlayer;
        if(vent&&player&&player.inVent&&vent.Buttons!=null)
            foreach(var button in vent.Buttons)if(button&&button.gameObject.activeInHierarchy)CompensateZoomInterface(button.transform,true);
        Physics2D.SyncTransforms();
    }
    private void CompensateZoomInterface(Transform target,bool arrow)
    {
        if(!arrow){RegisterUiMenu(target);return;}
        if(!zoomInterfaces.TryGetValue(target.Pointer,out var pose))
        {pose=new ZoomPose(target,target.localPosition,target.localScale,arrow);zoomInterfaces.Add(target.Pointer,pose);}
        var ratio=1f;
        // Only world-space vent arrows need zoom-dependent size and spread.
        var projection=RenderingCamera(target);
        if(projection==WorldProjection)ratio=1/zoom;
        var image=target.GetComponentInChildren<SpriteRenderer>();if(image)SetArrowScreenSize(image!,Mathf.Clamp(Screen.height*.045f,28,48),target);
        target.localPosition=new Vector3(pose.Position.x*ratio,pose.Position.y*ratio,pose.Position.z);
    }
    private void RestoreZoomInterfaces()
    {
        foreach(var pose in zoomInterfaces.Values)if(pose.Transform)
        {pose.Transform.localScale=pose.Scale;if(pose.Arrow)pose.Transform.localPosition=pose.Position;}
        zoomInterfaces.Clear();
        RestorePopupProjection();
    }
    internal Camera? RenderingCamera(Transform target)
    {
        var hud=ExistingHud();if(!hud)return null;
        if(camera&&hud.UICamera)
        {
            var canvas=target.GetComponentInParent<Canvas>();
            if(canvas&&canvas.renderMode!=RenderMode.WorldSpace)return canvas.renderMode==RenderMode.ScreenSpaceCamera?canvas.worldCamera??hud.UICamera:hud.UICamera;
            // Collider-only controls still have a rendering layer. Choosing a
            // descendant renderer can select a shadow or background instead.
            var layer=1<<target.gameObject.layer;
            if((hud.UICamera.cullingMask&layer)!=0&&(camera!.cullingMask&layer)==0)return hud.UICamera;
        }
        return WorldProjection??Camera.main;
    }
    internal Camera? ActiveNativeMenuCamera()
    {
        var additional=ActiveAdditionalMenu();if(additional){RegisterUiMenu(additional!);return uiCamera??RenderingCamera(additional!);}
        var task=Minigame.Instance;if(task){RegisterUiMenu(task.transform);return uiCamera??RenderingCamera(task.transform);}
        var map=MapBehaviour.Instance;if(map&&map.IsOpen){RegisterUiMenu(map.transform);return uiCamera??RenderingCamera(map.transform);}
        var hud=ExistingHud();if(hud&&(hud.Chat&&hud.Chat.IsOpenOrOpening||hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy))return hud.UICamera;
        return null;
    }
    internal Camera? NativeInputCamera(PassiveButtonManager manager)
    {
        Physics2D.SyncTransforms();var nativeMenu=ActiveNativeMenuCamera();if(nativeMenu)return nativeMenu;
        var chosen=manager.controller?.mainCam;var depth=float.MaxValue;
        if(manager.Buttons==null)return chosen;
        foreach(var button in manager.Buttons)
        {
            if(!button||!button.isActiveAndEnabled||button.Colliders==null)continue;
            var projection=RenderingCamera(button.transform);if(!projection)continue;
            var point=(Vector2)projection!.ScreenToWorldPoint(Input.mousePosition);
            foreach(var collider in button.Colliders)
                if(collider&&collider.enabled&&collider.OverlapPoint(point)&&button.CachedZ<depth)
                {chosen=projection;depth=button.CachedZ;}
        }
        return chosen;
    }
    internal void SetArrowScreenSize(SpriteRenderer image,float pixels,Transform? scaleTarget=null)
    {
        var projection=RenderingCamera(image.transform);if(!projection||!image.sprite)return;
        // Sprite-local dimensions avoid rotation-dependent bounds and native
        // distance scaling. Normalize against the current full parent scale.
        var extent=Mathf.Max(image.sprite.bounds.size.x,image.sprite.bounds.size.y);
        if(extent<=0||projection!.pixelHeight<=0)return;
        var target=scaleTarget??image.transform;
        if(Mathf.Abs(target.localScale.x)<.000001f||Mathf.Abs(target.localScale.y)<.000001f)
            target.localScale=new Vector3(1,1,target.localScale.z);
        var current=Mathf.Max(Mathf.Abs(image.transform.lossyScale.x),Mathf.Abs(image.transform.lossyScale.y));
        if(current<=.000001f)return;
        var desired=pixels*(2*projection.orthographicSize/projection.pixelHeight)/extent;
        target.localScale*=desired/current;
    }
}
