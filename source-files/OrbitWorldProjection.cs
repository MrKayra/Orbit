using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

// Native layout and input always see the original camera. Only the render
// interval widens its view; an unrendered camera serves Orbit's world overlays.
public sealed class OrbitWorldRender : MonoBehaviour
{
    private Camera? source;
    private float savedSize;
    private Vector3 savedPosition;
    private bool applied;
    public OrbitWorldRender(IntPtr pointer):base(pointer){}
    private void Awake()=>source=GetComponent<Camera>();
    private void OnPreCull()
    {
        Restore();
        if(!source||OrbitOverlay.Current==null)return;
        var current=OrbitOverlay.Current;
        var resized=current.TryWorldRender(source!,out var size);
        var moved=current.TryCameraViewPosition(source!,out var position);
        if(!resized&&!moved){current.RecordFrameCamera(source!);return;}
        savedSize=source!.orthographicSize;savedPosition=source.transform.position;applied=true;
        if(resized)source.orthographicSize=size;
        if(moved)source.transform.position=position;
        current.RecordFrameCamera(source);
    }
    private void OnPostRender()=>Restore();
    private void OnDisable()=>Restore();
    private void OnDestroy()=>Restore();
    [HideFromIl2Cpp] internal void Restore()
    {if(applied&&source){source!.orthographicSize=savedSize;source.transform.position=savedPosition;}applied=false;}
}

public sealed partial class OrbitOverlay
{
    private Camera? worldProjection;
    private OrbitWorldRender? worldRender;
    private void MaintainWorldProjection()
    {
        if(!ZoomProjectionAvailable())return;
        if(!worldRender)worldRender=camera!.gameObject.GetComponent<OrbitWorldRender>()??camera.gameObject.AddComponent<OrbitWorldRender>();
        if(!worldProjection)
        {
            var go=new GameObject("Orbit world projection");
            go.hideFlags=HideFlags.HideAndDontSave;
            worldProjection=go.AddComponent<Camera>();worldProjection.enabled=false;
        }
        worldProjection!.CopyFrom(camera!);worldProjection.enabled=false;
        worldProjection.transform.SetPositionAndRotation(camera!.transform.position,camera.transform.rotation);
        if(TryCameraViewPosition(camera,out var position))worldProjection.transform.position=position;
        worldProjection.orthographicSize=ZoomProjectionRules.WorldSize(camera.orthographicSize,GameplayZoomReady()?zoom:1);
    }
    [HideFromIl2Cpp]
    internal bool TryWorldRender(Camera source,out float size)
    {
        size=source.orthographicSize;
        if(source!=camera||!Allowed||!ViewAllowed()||!GameplayZoomReady()||!ZoomProjectionAvailable()||Mathf.Approximately(zoom,1))return false;
        size=ZoomProjectionRules.WorldSize(size,zoom);return true;
    }
    private void RestoreWorldProjection()
    {
        if(worldRender)worldRender!.Restore();
        if(worldProjection)Object.Destroy(worldProjection!.gameObject);
        if(worldRender)Object.Destroy(worldRender);
        worldProjection=null;worldRender=null;
    }
    private Camera? WorldProjection=>Allowed&&worldProjection?worldProjection:camera;
    private bool ZoomProjectionAvailable()=>camera&&uiCamera&&independentUiCamera&&
        ZoomProjectionRules.UiLayer(uiCamera!.cullingMask&~camera!.cullingMask)>=0;
    private static bool GameplayZoomReady()
    {
        var client=AmongUsClient.Instance;var player=PlayerControl.LocalPlayer;
        return ZoomProjectionRules.DuringGameplay(client&&client.IsGameStarted,player&&player.roleAssigned,(bool)IntroCutscene.Instance);
    }
}
