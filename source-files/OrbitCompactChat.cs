using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private ChatController? compactedChat;
    private Vector3 compactNativeScale,compactAppliedScale;
    private float compactAppliedFactor=1;
    private bool compactApplying,compactLayout,compactDirty=true;
    private int compactLastFrame=-1;private bool compactWasOpen;private float compactLastWindow=-1,compactLastContent=-1;
    private long compactGeometryPasses;
    // Preserve native text geometry; fit frames to glyphs and consistently sized cosmetics.
    private sealed class CompactRow
    {
        internal ChatBubble Bubble;internal Vector3 Scale,BackgroundPosition;internal Vector2 BackgroundSize,FittedSize,MaskSize;internal Vector3 MaskPosition,PlayerPosition,PlayerScale,ColorPosition;internal Vector3 FittedPosition;internal bool LaidOut;internal string Text="",Name="";internal float BaseX,Anchor,Relative=-1;
        internal CompactRow(ChatBubble b){Bubble=b;Scale=b.transform.localScale;BaseX=b.transform.localPosition.x;Anchor=b.Background?b.Background.transform.localPosition.x:0;BackgroundPosition=b.Background.transform.localPosition;BackgroundSize=b.Background.size;if(b.Player){PlayerPosition=b.Player.transform.localPosition;PlayerScale=b.Player.transform.localScale;}if(b.ColorBlindName)ColorPosition=b.ColorBlindName.transform.localPosition;if(b.MaskArea){MaskSize=b.MaskArea.size;MaskPosition=b.MaskArea.transform.localPosition;}}
    }
    private readonly Dictionary<IntPtr,CompactRow> compactRows=new();
    private int compactLayoutCount=-1;
    private float compactScrollMin;private Vector2 compactViewport;
    private float ContentScale=>1-.18f*Mathf.Clamp01(chatCompactness);
    private void MaintainCompactChat()
    {
        var hud=ExistingHud();var chat=hud?hud.Chat:null;
        if(!compactChat||featuresPaused||!chat||!chat!.chatScreen){RestoreCompactChat();return;}
        if(compactApplying||compactLastFrame==Time.frameCount)return;compactLastFrame=Time.frameCount;
        // Native open/close coroutines own the scale during animation. Never capture their intermediate scale.
        var open=chat.IsOpenOrOpening&&chat.chatScreen.activeInHierarchy;
        if(!open||chat.IsAnimating){compactWasOpen=false;return;}
        if(!compactWasOpen){compactWasOpen=true;compactDirty=true;}
        compactApplying=true;
        try
        {
            if(compactedChat!=chat){RestoreCompactChat();compactedChat=chat;compactNativeScale=chat.chatScreen.transform.localScale;compactDirty=true;}
            var factor=Mathf.Clamp(chatWindowSize,.6f,1.25f);
            if(hud!.UICamera&&chat.backgroundImage){var box=CompactSpriteBounds(chat.backgroundImage,chat.backgroundImage.size);var scale=chat.backgroundImage.transform.lossyScale;var currentFactor=chat.chatScreen.transform.localScale==compactAppliedScale?compactAppliedFactor:1;factor=Mathf.Min(factor,hud.UICamera.orthographicSize*2*.94f/Mathf.Max(.01f,box.size.y*Mathf.Abs(scale.y)/currentFactor),hud.UICamera.orthographicSize*2*hud.UICamera.aspect*.96f/Mathf.Max(.01f,box.size.x*Mathf.Abs(scale.x)/currentFactor));}
            if(!Mathf.Approximately(factor,compactAppliedFactor)||chatWindowSize!=compactLastWindow||chatCompactness!=compactLastContent)compactDirty=true;
            compactAppliedFactor=factor;compactLastWindow=chatWindowSize;compactLastContent=chatCompactness;
            compactAppliedScale=new Vector3(compactNativeScale.x*factor,compactNativeScale.y*factor,compactNativeScale.z);
            if(chat.chatScreen.transform.localScale!=compactAppliedScale){chat.chatScreen.transform.localScale=compactAppliedScale;compactDirty=true;}
            if(chat.chatBubblePool.activeChildren.Count!=compactLayoutCount)compactDirty=true;
            if(compactDirty){LayoutCompactChat(chat);compactDirty=false;}
            ClampCompactScroll(chat);
        }
        finally{compactApplying=false;}
    }
    private float CompactRowScale=>Mathf.Min(ContentScale,compactAppliedFactor)/compactAppliedFactor;
    [HideFromIl2Cpp]
    private bool ApplyCompactRow(ChatBubble b)
    {
        if(!b.Background)return false;
        if(!compactRows.TryGetValue(b.Pointer,out var row)){row=new CompactRow(b);compactRows.Add(b.Pointer,row);}
        var relative=CompactRowScale;var changed=!Mathf.Approximately(relative,row.Relative);
        if(row.Relative<0||row.Text!=b.TextArea.text||row.Name!=b.NameText.text){FitNativeBubble(row);changed=true;}
        row.Relative=relative;ApplyCompactFrame(row);
        b.transform.localScale=new Vector3(row.Scale.x*relative,row.Scale.y*relative,row.Scale.z);
        SetCompactX(b.transform,row.BaseX);
        AlignCompactRow(row);
        return changed;
    }
    [HideFromIl2Cpp]
    private static Bounds CompactSpriteBounds(SpriteRenderer renderer,Vector2 size)
    {
        var bounds=renderer.sprite.bounds;
        if(renderer.drawMode==SpriteDrawMode.Simple)return bounds;
        var factor=new Vector3(size.x/Mathf.Max(.001f,bounds.size.x),size.y/Mathf.Max(.001f,bounds.size.y),1);
        return new Bounds(Vector3.Scale(bounds.center,factor),new Vector3(size.x,size.y,bounds.size.z));
    }
    [HideFromIl2Cpp]
    private void AlignCompactRow(CompactRow row)
    {
        var chat=compactedChat;var b=row.Bubble;if(chat==null||!chat||!chat.backgroundImage||!b.transform.parent)return;
        var frame=chat!.backgroundImage;var parent=b.transform.parent;
        var frameBox=CompactSpriteBounds(frame,frame.size);var bubbleBox=CompactSpriteBounds(b.Background,row.FittedSize);
        var left=parent.InverseTransformPoint(frame.transform.TransformPoint(frameBox.min)).x;
        var right=parent.InverseTransformPoint(frame.transform.TransformPoint(frameBox.max)).x;
        var lo=Mathf.Min(left,right);var hi=Mathf.Max(left,right);
        if(chat.scroller&&chat.scroller.Hitbox){var clip=chat.scroller.Hitbox.bounds;lo=Mathf.Max(lo,parent.InverseTransformPoint(clip.min).x);hi=Mathf.Min(hi,parent.InverseTransformPoint(clip.max).x);}
        lo+=.12f;hi-=.12f;
        var bubbleLeft=parent.InverseTransformPoint(b.Background.transform.TransformPoint(bubbleBox.min)).x;
        var bubbleRight=parent.InverseTransformPoint(b.Background.transform.TransformPoint(bubbleBox.max)).x;
        var avatar=b.Player&&b.Player.gameObject.activeSelf;
        var delta=!avatar?(lo+hi-bubbleLeft-bubbleRight)/2:row.PlayerPosition.x>row.Anchor?hi-bubbleRight:lo-bubbleLeft;
        var pos=b.transform.localPosition;pos.x+=delta;b.transform.localPosition=pos;
    }
    [HideFromIl2Cpp]
    private static bool CompactChildActive(Transform child,Transform row)
    {
        for(var current=child;current;current=current.parent){if(!current.gameObject.activeSelf)return false;if(current==row)return true;}return false;
    }
    [HideFromIl2Cpp]
    private static void FitNativeBubble(CompactRow row)
    {
        var b=row.Bubble;float minX=float.PositiveInfinity,minY=minX,maxX=float.NegativeInfinity,maxY=maxX;
        void Include(Transform source,Bounds bounds){var a=b.transform.InverseTransformPoint(source.TransformPoint(bounds.min));var z=b.transform.InverseTransformPoint(source.TransformPoint(bounds.max));minX=Mathf.Min(minX,a.x,z.x);minY=Mathf.Min(minY,a.y,z.y);maxX=Mathf.Max(maxX,a.x,z.x);maxY=Mathf.Max(maxY,a.y,z.y);}
        void TextBounds(TMPro.TextMeshPro text){if(!text||!CompactChildActive(text.transform,b.transform)||string.IsNullOrEmpty(text.text))return;text.ForceMeshUpdate(true,true);Include(text.transform,text.textBounds);}
        TextBounds(b.NameText);TextBounds(b.TextArea);
        if(b.Player&&CompactChildActive(b.Player.transform,b.transform)){
            var player=b.Player.transform;player.localScale=row.PlayerScale;player.localPosition=row.PlayerPosition;
            if(b.ColorBlindName)b.ColorBlindName.transform.localPosition=row.ColorPosition;
            var captionOffset=b.ColorBlindName?player.InverseTransformPoint(b.ColorBlindName.transform.position):Vector3.zero;
            var textMinX=minX;var textMaxX=maxX;var textMinY=minY;var textTop=maxY;
            void AvatarBounds(){foreach(var sprite in b.Player.GetComponentsInChildren<SpriteRenderer>()){if(!sprite.enabled||!CompactChildActive(sprite.transform,b.transform)||!sprite.sprite)continue;var bounds=sprite.sprite.bounds;var center=bounds.center;if(sprite.flipX)center.x=-center.x;if(sprite.flipY)center.y=-center.y;bounds.center=center;Include(sprite.transform,bounds);}}
            player.localScale=row.PlayerScale*.72f;minX=minY=float.PositiveInfinity;maxX=maxY=float.NegativeInfinity;AvatarBounds();
            if(!float.IsInfinity(maxY)&&!float.IsInfinity(textTop)){var delta=b.transform.TransformVector(new Vector3(0,textTop-maxY,0));player.position+=delta;}
            if(b.ColorBlindName)b.ColorBlindName.transform.position=player.TransformPoint(captionOffset);
            minX=textMinX;maxX=textMaxX;minY=textMinY;maxY=textTop;AvatarBounds();TextBounds(b.ColorBlindName);
        }
        if(float.IsInfinity(minX)||maxX<=minX){row.FittedSize=row.BackgroundSize;row.FittedPosition=row.BackgroundPosition;}
        else{const float pad=.065f;row.FittedSize=new Vector2(maxX-minX+pad*2,maxY-minY+pad*2);var target=b.transform.TransformPoint(new Vector3((minX+maxX)/2,(minY+maxY)/2,0));target-=b.Background.transform.TransformVector(CompactSpriteBounds(b.Background,row.FittedSize).center);var local=b.Background.transform.parent.InverseTransformPoint(target);local.z=row.BackgroundPosition.z;row.FittedPosition=local;}
        row.Text=b.TextArea.text;row.Name=b.NameText.text;
    }
    [HideFromIl2Cpp]
    private static void ApplyCompactFrame(CompactRow row)
    {
        var b=row.Bubble;b.Background.size=row.FittedSize;b.Background.transform.localPosition=row.FittedPosition;
        if(b.MaskArea){b.MaskArea.size=row.FittedSize;var p=b.MaskArea.transform.position;var target=b.Background.transform.TransformPoint(CompactSpriteBounds(b.Background,row.FittedSize).center)-b.MaskArea.transform.TransformVector(CompactSpriteBounds(b.MaskArea,row.FittedSize).center);p.x=target.x;p.y=target.y;b.MaskArea.transform.position=p;}
    }
    [HideFromIl2Cpp]private static void SetCompactX(Transform t,float x){var p=t.localPosition;p.x=x;t.localPosition=p;}
    [HideFromIl2Cpp]
    internal void PrepareCompactRowText(ChatBubble b){RestoreChatVisibility(b);compactDirty=true;chatVisibilityDirty=true;if(compactRows.TryGetValue(b.Pointer,out var row)){RestoreCompactRow(row);compactRows.Remove(b.Pointer);}}
    [HideFromIl2Cpp]
    private static Vector2 CompactViewport(ChatController chat)
    {
        var reference=chat.scroller.Inner.parent;var frame=chat.backgroundImage;
        var box=CompactSpriteBounds(frame,frame.size);
        var bottom=reference.InverseTransformPoint(frame.transform.TransformPoint(box.min)).y;
        var top=reference.InverseTransformPoint(frame.transform.TransformPoint(box.max)).y;
        void ExcludeInput(Component field){if(!field||!field.gameObject.activeInHierarchy)return;foreach(var sprite in field.GetComponentsInChildren<SpriteRenderer>()){if(!sprite.enabled||!sprite.sprite)continue;bottom=Mathf.Max(bottom,reference.InverseTransformPoint(sprite.transform.TransformPoint(CompactSpriteBounds(sprite,sprite.size).max)).y);}}
        ExcludeInput(chat.freeChatField);ExcludeInput(chat.quickChatField);
        if(chat.freeChatField&&chat.freeChatField.gameObject.activeInHierarchy&&chat.freeChatField.charCountText){var label=chat.freeChatField.charCountText;bottom=Mathf.Max(bottom,reference.InverseTransformPoint(label.transform.TransformPoint(label.textBounds.max)).y);}
        return new Vector2(bottom+.09f,Mathf.Max(bottom+.2f,top-.12f));
    }
    [HideFromIl2Cpp]
    private static Vector2 CompactFrameY(ChatBubble bubble,Transform reference)
    {
        var frame=bubble.Background;var box=CompactSpriteBounds(frame,frame.size);
        return new Vector2(reference.InverseTransformPoint(frame.transform.TransformPoint(box.min)).y,reference.InverseTransformPoint(frame.transform.TransformPoint(box.max)).y);
    }
    [HideFromIl2Cpp]
    internal bool LayoutCompactChat(ChatController chat)
    {
        if(!compactChat||featuresPaused||chat!=compactedChat||compactLayout||!chat.chatBubblePool||!chat.scroller||!chat.scroller.Inner)return false;
        compactLayout=true;compactGeometryPasses++;
        try{
            var scroll=chat.scroller;var inner=scroll.Inner;var reference=inner.parent;
            // Retained rows live under a persistent root which mirrors Inner.
            if(chat==historyChat&&historyRowsRoot){var root=historyRowsRoot!.transform;root.SetPositionAndRotation(inner.position,inner.rotation);root.localScale=inner.lossyScale;}
            var viewport=CompactViewport(chat);var offset=inner.localPosition.y;
            ChatBubble? anchor=null;float anchorTop=0;
            var rows=new List<ChatBubble>();
            foreach(var item in chat.chatBubblePool.activeChildren){var row=item?item.TryCast<ChatBubble>():null;if(!row||!row!.Background)continue;
                if(offset<-.02f&&anchor==null&&compactRows.TryGetValue(row.Pointer,out var saved)&&saved.LaidOut){var y=CompactFrameY(row,reference);if(y.y>viewport.x&&y.x<viewport.y){anchor=row;anchorTop=y.y;}}
                ApplyCompactRow(row);rows.Add(row);
            }
            // Pool order is chronological. Stack upward from the newest message.
            var cursor=viewport.x;
            for(var i=rows.Count-1;i>=0;i--){var row=rows[i];var y=CompactFrameY(row,reference);var height=y.y-y.x;
                row.transform.position+=reference.TransformVector(new Vector3(0,cursor-(y.x-offset),0));
                compactRows[row.Pointer].LaidOut=true;cursor+=height+(i>0?.055f:0);
            }
            compactScrollMin=Mathf.Min(0,viewport.y-cursor);
            if(anchor){var naturalTop=CompactFrameY(anchor!,reference).y-offset;offset=anchorTop-naturalTop;}
            var position=inner.localPosition;position.y=Mathf.Clamp(offset,compactScrollMin,0);inner.localPosition=position;
            scroll.SetYBoundsMin(compactScrollMin);scroll.SetYBoundsMax(0);
            ClampCompactScroll(chat);chatVisibilityDirty=true;compactViewport=viewport;compactLayoutCount=chat.chatBubblePool.activeChildren.Count;return true;
        }finally{compactLayout=false;}
    }
    private void ClampCompactScroll(ChatController chat)
    {
        var scroll=chat.scroller;var inner=scroll.Inner;var p=inner.localPosition;var clamped=Mathf.Clamp(p.y,compactScrollMin,0);
        if(!Mathf.Approximately(p.y,clamped)){p.y=clamped;inner.localPosition=p;var velocity=scroll.velocity;velocity.y=0;scroll.velocity=velocity;}
        if(chat==historyChat&&historyRowsRoot){var root=historyRowsRoot!.transform;root.SetPositionAndRotation(inner.position,inner.rotation);root.localScale=inner.lossyScale;}
    }
    [HideFromIl2Cpp]
    private static void RestoreCompactRow(CompactRow row)
    {
        var b=row.Bubble;if(!b)return;b.transform.localScale=row.Scale;SetCompactX(b.transform,row.BaseX);if(b.Player){b.Player.transform.localScale=row.PlayerScale;b.Player.transform.localPosition=row.PlayerPosition;}if(b.ColorBlindName)b.ColorBlindName.transform.localPosition=row.ColorPosition;if(b.Background){b.Background.size=row.BackgroundSize;b.Background.transform.localPosition=row.BackgroundPosition;}if(b.MaskArea){b.MaskArea.size=row.MaskSize;b.MaskArea.transform.localPosition=row.MaskPosition;}
    }
    private void RestoreCompactChat()
    {
        var old=compactedChat;compactedChat=null;compactDirty=true;foreach(var row in compactRows.Values)RestoreCompactRow(row);compactRows.Clear();
        if(old&&old!.chatScreen&&old.chatScreen.transform.localScale==compactAppliedScale)old.chatScreen.transform.localScale=compactNativeScale;
        compactAppliedFactor=1;compactAppliedScale=Vector3.zero;compactScrollMin=0;compactLayoutCount=-1;compactViewport=new Vector2(float.NaN,float.NaN);if(old&&old!.scroller)old.AlignAllBubbles();
    }
    private float CompactChatPanel()
    {
        compactChat=Toggle(0,"Compact Chat","Separate controls for the native chat window and its message contents.",compactChat);
        chatWindowSize=DenseSlider(42,"Chat Window Size","Resize the window. Message text and avatars retain the content size selected below. Large windows fit the screen.",chatWindowSize*100,60,125,"%")/100;
        chatCompactness=DenseSlider(114,"Content Compactness","Fit bubble frames to rendered text and cosmetics, tighten row spacing, and moderately reduce content size. Native text and avatar placement are preserved.",chatCompactness*100,0,100,"%")/100;return 186;
    }
    internal bool QueueCompactLayout(ChatController chat){compactDirty=true;chatVisibilityDirty=true;return compactChat&&!featuresPaused&&chat==compactedChat&&!compactLayout;}
    internal void MaintainCompactChatFromNative(){MaintainNativeChatHistory();MaintainCompactChat();MaintainChatVisibility();}
}
[HarmonyPatch(typeof(ChatController),nameof(ChatController.LateUpdate))]
internal static class MaintainNativeCompactChat{private static void Postfix()=>OrbitOverlay.Current?.MaintainCompactChatFromNative();}
[HarmonyPatch(typeof(ChatController),nameof(ChatController.AlignAllBubbles))]
internal static class CompactNativeChatScroll
{
    private static bool Prefix(ChatController __instance)=>OrbitOverlay.Current?.QueueCompactLayout(__instance)!=true;
    private static void Postfix()=>OrbitOverlay.Current?.InvalidateChatVisibility();
}
[HarmonyPatch]
internal static class CompactNativeChatText
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods(){foreach(var n in new[]{nameof(ChatBubble.SetText),nameof(ChatBubble.SetLeft),nameof(ChatBubble.SetRight),nameof(ChatBubble.Reset),nameof(ChatBubble.SetName),nameof(ChatBubble.SetCosmetics),nameof(ChatBubble.SetNotification),nameof(ChatBubble.SetWarning),nameof(ChatBubble.AlignChildren)})yield return AccessTools.DeclaredMethod(typeof(ChatBubble),n);}
    private static void Prefix(ChatBubble __instance)=>OrbitOverlay.Current?.PrepareCompactRowText(__instance);
}

