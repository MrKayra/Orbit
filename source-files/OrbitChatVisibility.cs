using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed class ChatDrawing
    {
        internal ChatBubble Row=null!;internal Renderer[] Renderers=Array.Empty<Renderer>();
        internal float Bottom,Top;internal bool Hidden,MaskDirty=true;
        internal void Refresh()
        {
            // Never restore an obsolete Renderer.enabled snapshot over native TMP/vote changes.
            foreach(var renderer in Renderers)if(renderer)renderer.forceRenderingOff=false;
            if(!Row){Renderers=Array.Empty<Renderer>();return;}
            Renderers=Row.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in Renderers)if(renderer)renderer.forceRenderingOff=Hidden;
        }
        internal void Show(bool show)
        {
            if(Hidden==!show)return;
            // Cosmetics and fallback-font submeshes can arrive after the first formatting pass.
            Refresh();Hidden=!show;
            foreach(var renderer in Renderers)if(renderer)renderer.forceRenderingOff=Hidden;
        }
    }
    private readonly Dictionary<IntPtr,ChatDrawing> chatDrawings=new();
    private bool chatVisibilityDirty=true,chatVisibilityWasOpen,chatAllHidden;private int chatVisibilityFrame=-1;
    private float chatVisibleOffset=float.NaN;private ChatController? drawingChat;
    private Vector2 chatDrawingViewport;
    [HideFromIl2Cpp]internal void InvalidateChatVisibility()=>chatVisibilityDirty=true;
    [HideFromIl2Cpp]internal void InvalidateChatLayout(){compactDirty=true;chatVisibilityDirty=true;}
    [HideFromIl2Cpp]private void RestoreChatVisibility(ChatBubble row){if(chatDrawings.Remove(row.Pointer,out var saved))saved.Show(true);}
    private void RestoreAllChatVisibility(){foreach(var row in chatDrawings.Values)row.Show(true);chatDrawings.Clear();drawingChat=null;chatVisibilityDirty=true;}
    private void HideChatVisibility(){if(chatAllHidden)return;foreach(var row in chatDrawings.Values)row.Show(false);chatAllHidden=true;chatVisibleOffset=float.NaN;}
    private void MaintainChatVisibility()
    {
        if(chatVisibilityFrame==Time.frameCount&&!chatVisibilityDirty)return;chatVisibilityFrame=Time.frameCount;
        var hud=ExistingHud();var chat=hud?hud.Chat:null;
        if(!NativeHistoryEnabled()&&(!compactChat||featuresPaused)&&(!chat||!chat!.chatBubblePool||chat.chatBubblePool.activeChildren.Count<=32)){RestoreAllChatVisibility();return;}
        if(!chat||!chat!.scroller||!chat.scroller.Inner){HideChatVisibility();return;}
        if(drawingChat!=chat){RestoreAllChatVisibility();drawingChat=chat;}
        if(!chat.IsOpenOrOpening||!chat.chatScreen.activeInHierarchy){
            if(chatVisibilityDirty){foreach(var item in chat.chatBubblePool.activeChildren){var b=item?item.TryCast<ChatBubble>():null;if(!b||chatDrawings.ContainsKey(b!.Pointer))continue;var drawing=new ChatDrawing{Row=b};drawing.Refresh();chatDrawings[b.Pointer]=drawing;}chatAllHidden=false;chatVisibilityDirty=false;}
            HideChatVisibility();chatVisibilityWasOpen=false;return;
        }
        if(!chatVisibilityWasOpen){chatVisibilityWasOpen=true;chatVisibilityDirty=true;}
        if(chat.IsAnimating)return;
        var offset=chat.scroller.Inner.localPosition.y;
        if(chatVisibilityDirty){
            var present=new HashSet<IntPtr>();
            var reference=chat.scroller.Inner.parent;chatDrawingViewport=CompactViewport(chat);
            foreach(var item in chat.chatBubblePool.activeChildren){var b=item?item.TryCast<ChatBubble>():null;if(!b||!b!.Background)continue;
                var y=CompactFrameY(b,reference);present.Add(b.Pointer);
                if(!chatDrawings.TryGetValue(b.Pointer,out var drawing)){drawing=new ChatDrawing{Row=b};drawing.Refresh();chatDrawings[b.Pointer]=drawing;}
                drawing.Bottom=y.x-offset;drawing.Top=y.y-offset;
            }
            foreach(var key in chatDrawings.Keys.ToArray())if(!present.Contains(key)){chatDrawings[key].Show(true);chatDrawings.Remove(key);}
            chatVisibilityDirty=false;chatAllHidden=false;chatVisibleOffset=float.NaN;
        }
        if(Mathf.Approximately(offset,chatVisibleOffset))return;chatVisibleOffset=offset;
        // Hide old stencil writers before reusing their slots for currently visible rows.
        var visible=new List<ChatDrawing>();
        foreach(var row in chatDrawings.Values){
            if(row.Top+offset>=chatDrawingViewport.x-.15f&&row.Bottom+offset<=chatDrawingViewport.y+.15f)visible.Add(row);
            else row.Show(false);
        }
        var masks=new HashSet<int>();
        foreach(var row in visible){
            var slot=ChatStencilRules.Available(ChatStencilRules.Normalize(row.Row.maskLayer,row.Row.PoolIndex),masks);
            if(row.MaskDirty||row.Row.maskLayer!=slot){row.Row.maskLayer=slot;row.Row.SetMaskLayer();row.MaskDirty=false;}
            row.Show(true);
        }
    }
}

[HarmonyPatch(typeof(ChatBubble),nameof(ChatBubble.SetMaskLayer))]
internal static class BoundNativeChatStencil
{
    // Also cover native updates that run before Orbit's visibility pass.
    private static void Prefix(ChatBubble __instance)
        =>__instance.maskLayer=ChatStencilRules.Normalize(__instance.maskLayer,__instance.PoolIndex);
    private static void Postfix()=>OrbitOverlay.Current?.InvalidateChatVisibility();
}

[HarmonyPatch]
internal static class InvalidateNativeChatGeometry
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods(){foreach(var name in new[]{nameof(ChatController.OnResolutionChanged),nameof(ChatController.OnChatModeSettingsChanged),nameof(ChatController.OnMeetingStart)})yield return AccessTools.DeclaredMethod(typeof(ChatController),name);}
    private static void Postfix()=>OrbitOverlay.Current?.InvalidateChatLayout();
}
