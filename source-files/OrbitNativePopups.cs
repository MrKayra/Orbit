using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private readonly Dictionary<IntPtr,SpiritGuideReceivedMessage> nativeMessages=new();
    private sealed record UiLayers(Transform Root,Dictionary<IntPtr,(GameObject Object,int Layer)> Objects,
        Dictionary<IntPtr,(Canvas Canvas,Camera? Camera)> Canvases)
    {internal int Frame=-1;}
    private readonly Dictionary<IntPtr,UiLayers> nativeUiLayers=new();
    [HideFromIl2Cpp]
    internal void RegisterNativeMessage(SpiritGuideReceivedMessage message)
    {
        if(!message)return;
        if(nativeMessages.Count>=16)nativeMessages.Clear();
        nativeMessages[message.Pointer]=message;
    }
    private Transform? ActiveAdditionalMenu()
    {
        if(matchSettingsPanel&&matchSettingsPanel!.activeInHierarchy)return matchSettingsPanel.transform;
        var cosmetics=PlayerCustomizationMenu.Instance;
        if(cosmetics&&cosmetics.gameObject.activeInHierarchy)return cosmetics.transform;
        var role=PlayerControl.LocalPlayer?PlayerControl.LocalPlayer.Data?.Role?.TryCast<SpiritGuideRole>():null;
        if(role is not null&&role&&role.spiritGuidePanel&&role.spiritGuidePanel.gameObject.activeInHierarchy)return role.spiritGuidePanel.transform;
        return null;
    }
    private void MaintainAdditionalMenus()
    {
        var additional=ActiveAdditionalMenu();if(additional)PreparePopupProjection(additional!);
        foreach(var entry in nativeMessages.ToArray())
        {if(!entry.Value){nativeMessages.Remove(entry.Key);continue;}if(entry.Value.gameObject.activeInHierarchy)PreparePopupProjection(entry.Value.transform);}
    }
    private void PreparePopupProjection(Transform target)
    {
        RegisterUiMenu(target);
    }
    private void RegisterUiMenu(Transform target)
    {
        if(!target||!independentUiCamera||!uiCamera||!camera)return;
        var uiOnly=uiCamera!.cullingMask&~camera!.cullingMask;
        var layer=ZoomProjectionRules.UiLayer(uiOnly);if(layer<0)return;
        if(!nativeUiLayers.TryGetValue(target.Pointer,out var saved))
        {saved=new UiLayers(target,new(),new());nativeUiLayers.Add(target.Pointer,saved);}
        if(saved.Frame==Time.frameCount)return;saved.Frame=Time.frameCount;
        foreach(var canvas in target.GetComponentsInChildren<Canvas>(true))
            if(canvas.renderMode==RenderMode.ScreenSpaceCamera&&canvas.worldCamera==camera)
            {
                if(!saved.Canvases.ContainsKey(canvas.Pointer))saved.Canvases.Add(canvas.Pointer,(canvas,canvas.worldCamera));
                canvas.worldCamera=uiCamera;
            }
        // Preserve native positions, scales, animations and collider geometry.
        // UI-only layers are retained; world-layer menu parts join the UI camera.
        foreach(var child in target.GetComponentsInChildren<Transform>(true))
        {
            var go=child.gameObject;
            if(!saved.Objects.ContainsKey(go.Pointer))saved.Objects.Add(go.Pointer,(go,go.layer));
            if((uiOnly&(1<<go.layer))==0)go.layer=layer;
        }
    }
    private static void RestoreUiLayers(UiLayers saved)
    {
        foreach(var item in saved.Objects.Values)if(item.Object)item.Object.layer=item.Layer;
        foreach(var item in saved.Canvases.Values)if(item.Canvas)item.Canvas.worldCamera=item.Camera;
    }
    private void RestoreClosedUiMenus()
    {
        foreach(var item in nativeUiLayers.ToArray())
            if(!item.Value.Root||!item.Value.Root.gameObject.activeInHierarchy)
            {RestoreUiLayers(item.Value);nativeUiLayers.Remove(item.Key);}
    }
    private void RestorePopupProjection()
    {
        foreach(var saved in nativeUiLayers.Values)RestoreUiLayers(saved);
        nativeUiLayers.Clear();
    }
}

[HarmonyPatch(typeof(SpiritGuideReceivedMessage),nameof(SpiritGuideReceivedMessage.Run))]
internal static class RegisterSpiritGuideMessage
{
    private static void Postfix(SpiritGuideReceivedMessage __instance)=>OrbitOverlay.Current?.RegisterNativeMessage(__instance);
}
