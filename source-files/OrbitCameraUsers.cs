using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private sealed record CameraUserLabel(SurvCamera Camera,TextMeshPro Text,Material Material);
    private readonly Dictionary<IntPtr,CameraUserLabel> cameraUserLabels=new();
    private SurvCamera[] cameraObjects=Array.Empty<SurvCamera>();
    private IntPtr cameraObjectsShip;
    private float nextCameraLabels,nextCameraLabelsError;
    private void UpdateCameraUserLabels()
    {
        if(!showCameraUsers||!SessionScope()||!ShipStatus.Instance||MeetingHud.Instance){ClearCameraUserLabels();return;}
        if(Time.unscaledTime<nextCameraLabels)return;nextCameraLabels=Time.unscaledTime+.2f;
        try
        {
            var ship=ShipStatus.Instance;
            if(cameraObjectsShip!=ship.Pointer)
            {ClearCameraUserLabels();cameraObjectsShip=ship.Pointer;cameraObjects=Object.FindObjectsOfType<SurvCamera>();}
            if(!ship.Systems.ContainsKey(SystemTypes.Security)){ClearCameraUserLabels();return;}
            var system=ship.Systems[SystemTypes.Security].TryCast<SecurityCameraSystemType>();
            var source=PlayerControl.LocalPlayer?.cosmetics?.nameText;
            if(system?.PlayersUsing==null||!source||!source!.font||!source.fontSharedMaterial){ClearCameraUserLabels();return;}
            var names=new List<(byte Id,string Text)>();
            foreach(var id in system.PlayersUsing)
            {
                var p=FindHostPlayer(id);if(!p||p!.Data==null||p.Data.Disconnected)continue;
                names.Add((id,"<color=#"+ColorUtility.ToHtmlStringRGB(ReadableColor(p.Data.Color))+">"+Clean(p.Data.PlayerName,24)+"</color>"));
            }
            if(names.Count==0){ClearCameraUserLabels(false);return;}
            var value="<size=75%>CAMERA USERS</size>\n"+string.Join("\n",names.OrderBy(n=>n.Id).Select(n=>n.Text));
            var seen=new HashSet<IntPtr>();
            foreach(var cam in cameraObjects)
            {
                if(!cam||!cam.gameObject.activeInHierarchy)continue;seen.Add(cam.Pointer);
                if(!cameraUserLabels.TryGetValue(cam.Pointer,out var entry)||!entry.Text)
                {
                    var go=new GameObject("Orbit.CameraUsers"){hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};
                    go.transform.SetParent(cam.transform,false);go.transform.position=cam.transform.position+new Vector3(0,.6f,-.1f);
                    // Parent cameras can be rotated or mirrored. Native names remain upright.
                    go.transform.rotation=Quaternion.identity;
                    var scale=go.transform.lossyScale;go.transform.localScale=new Vector3(Mathf.Abs(scale.x)>.001f?1/scale.x:1,Mathf.Abs(scale.y)>.001f?1/scale.y:1,1);
                    var label=go.AddComponent<TextMeshPro>();var material=new Material(source.fontSharedMaterial){hideFlags=HideFlags.DontSave};
                    material.DisableKeyword("MASK_SOFT");material.DisableKeyword("MASK_HARD");material.EnableKeyword("MASK_OFF");
                    if(material.HasProperty("_StencilComp"))material.SetInt("_StencilComp",8);
                    if(material.HasProperty("_ClipRect"))material.SetVector("_ClipRect",new Vector4(-32767,-32767,32767,32767));
                    if(material.HasProperty("_MaskCoord"))material.SetVector("_MaskCoord",new Vector4(0,0,32767,32767));
                    label.font=source.font;label.fontSharedMaterial=material;label.fontSize=source.fontSize*.75f;label.fontStyle=source.fontStyle;label.fontWeight=source.fontWeight;
                    label.enableAutoSizing=false;label.enableWordWrapping=false;label.richText=true;label.raycastTarget=false;
                    label.alignment=TextAlignmentOptions.Center;label.overflowMode=TextOverflowModes.Overflow;label.outlineWidth=source.outlineWidth;
                    label.rectTransform.sizeDelta=new Vector2(4,2);label.sortingLayerID=source.sortingLayerID;label.sortingOrder=source.sortingOrder+1;
                    entry=new CameraUserLabel(cam,label,material);cameraUserLabels[cam.Pointer]=entry;
                }
                entry.Text.text=value;entry.Text.color=Color.white;
            }
            foreach(var pair in cameraUserLabels.ToArray())if(!seen.Contains(pair.Key))
            {DestroyCameraUserLabel(pair.Value);cameraUserLabels.Remove(pair.Key);}
        }
        catch(Exception ex){ClearCameraUserLabels();if(Time.unscaledTime>=nextCameraLabelsError){nextCameraLabelsError=Time.unscaledTime+5;FeatureError("Camera Users",ex);}}
    }
    [HideFromIl2Cpp]
    private static void DestroyCameraUserLabel(CameraUserLabel entry){if(entry.Text)Object.Destroy(entry.Text.gameObject);if(entry.Material)Object.Destroy(entry.Material);}
    private void ClearCameraUserLabels(bool clearObjects=true)
    {
        foreach(var entry in cameraUserLabels.Values)DestroyCameraUserLabel(entry);cameraUserLabels.Clear();
        if(clearObjects){cameraObjects=Array.Empty<SurvCamera>();cameraObjectsShip=IntPtr.Zero;}
    }
}
