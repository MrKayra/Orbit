using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private readonly RoundHistoryRules nativeChatRounds=new();
    private GameObject? historyCacheRoot,historyRowsRoot;
    private ObjectPoolBehavior? historyPool,historyOriginalPool;
    private ChatController? historyChat;
    private int historyLastMarker;
    private int historyParentedCount,historyUiLayer=-1;
    private bool maintainingHistory,addingHistoryMarker;
    private float nextHistoryError;private int historyMaintainedFrame=-1;
    private bool NativeHistoryEnabled()=>Opt(AdvancedFeature.ChatLog)||featuresPaused&&pausedChatHistory;
    [HideFromIl2Cpp]
    internal bool PreserveHistoryPool(ObjectPoolBehavior pool)=>NativeHistoryEnabled()&&historyPool&&pool==historyPool;
    private void ObserveChatRound()
    {
        var c=AmongUsClient.Instance;
        nativeChatRounds.Observe(c&&!c.IsGameOver&&(c.IsGameStarted||c.NetworkMode==NetworkModes.FreePlay&&ShipStatus.Instance&&PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.roleAssigned));
    }
    [HideFromIl2Cpp]
    private void CreateHistoryPool(ChatController chat)
    {
        historyCacheRoot=new GameObject("Orbit.NativeChatHistory"){hideFlags=HideFlags.HideAndDontSave};Object.DontDestroyOnLoad(historyCacheRoot);
        var poolGo=new GameObject("Retained Chat Pool");poolGo.SetActive(false);poolGo.transform.SetParent(historyCacheRoot.transform,false);
        historyPool=poolGo.AddComponent<ObjectPoolBehavior>();historyPool.AutoInit=false;historyPool.DetachOnGet=true;
        historyPool.activeChildren=new Il2CppSystem.Collections.Generic.List<PoolableBehavior>();
        historyPool.inactiveChildren=new Il2CppSystem.Collections.Generic.List<PoolableBehavior>();historyPool.poolSize=0;
        var templates=new GameObject("Chat Template");templates.transform.SetParent(historyCacheRoot.transform,false);templates.SetActive(false);
        var prefab=Object.Instantiate(chat.chatBubblePool.Prefab,templates.transform,false);prefab.gameObject.SetActive(false);prefab.OwnerPool=historyPool;
        historyPool.Prefab=prefab;poolGo.SetActive(true);
        historyRowsRoot=new GameObject("Retained Chat Messages");historyRowsRoot.transform.SetParent(historyCacheRoot.transform,false);historyRowsRoot.SetActive(true);
    }
    [HideFromIl2Cpp]
    private void MoveChatRows(ObjectPoolBehavior from,ObjectPoolBehavior to,Transform parent)
    {
        RestoreAllChatVisibility();
        var items=from.activeChildren.ToArray();from.activeChildren.Clear();
        foreach(var item in items)
        {
            if(!item)continue;item.OwnerPool=to;item.PoolIndex=to.childIndex++;to.activeChildren.Add(item);
            item.transform.SetParent(parent,false);
        }
        to.poolSize=Math.Max(to.poolSize,to.activeChildren.Count+to.inactiveChildren.Count);
        compactDirty=true;chatVisibilityDirty=true;
    }
    [HideFromIl2Cpp]
    private void AttachHistory(ChatController chat)
    {
        if(!historyPool)CreateHistoryPool(chat);
        if(chat.chatBubblePool==historyPool&&historyChat!=chat){historyChat=chat;historyOriginalPool=null;historyUiLayer=-1;compactDirty=true;chatVisibilityDirty=true;}
        if(chat.chatBubblePool!=historyPool)
        {
            historyOriginalPool=chat.chatBubblePool;historyChat=chat;
            MoveChatRows(historyOriginalPool,historyPool!,historyRowsRoot!.transform);
            chat.chatBubblePool=historyPool;
            foreach(var row in historyPool!.activeChildren)if(row)row.transform.SetParent(historyRowsRoot!.transform,false);
            historyParentedCount=historyPool.activeChildren.Count;historyUiLayer=-1;
            chat.AlignAllBubbles();
        }
    }
    [HideFromIl2Cpp]
    internal void PrepareRetainedChatBubble(ChatController chat)
    {
        if(!NativeHistoryEnabled()||!chat||!chat.chatBubblePool||!chat.scroller||!chat.scroller.Inner)return;
        if(chat.chatBubblePool!=historyPool)AttachHistory(chat);
        if(historyPool!.NotInUse==0){historyPool.CreateOneInactive(historyPool.Prefab);historyPool.poolSize++;}
    }
    [HideFromIl2Cpp]
    internal void RetainNativeChatRows(ChatController chat)
    {
        if(!NativeHistoryEnabled()||chat!=historyChat||!historyPool||!historyRowsRoot)return;
        var rows=historyPool!.activeChildren;
        for(var i=Math.Min(historyParentedCount,rows.Count);i<rows.Count;i++)
        {
            var row=rows[i];if(!row)continue;row.transform.SetParent(historyRowsRoot!.transform,false);
            if(historyUiLayer>=0)foreach(var t in row.GetComponentsInChildren<Transform>(true))t.gameObject.layer=historyUiLayer;
        }
        if(historyParentedCount!=rows.Count){compactDirty=true;chatVisibilityDirty=true;}historyParentedCount=rows.Count;
    }
    private void MaintainNativeChatHistory()
    {
        if(maintainingHistory||historyMaintainedFrame==Time.frameCount)return;historyMaintainedFrame=Time.frameCount;maintainingHistory=true;
        try
        {
            var hud=ExistingHud();var chat=hud?hud.Chat:null;
            if(!NativeHistoryEnabled()){DetachNativeChatHistory();return;}
            if(!chat||!chat!.chatBubblePool||!chat.scroller||!chat.scroller.Inner)
            {HideChatVisibility();return;}
            AttachHistory(chat);RetainNativeChatRows(chat);
            var inner=chat.scroller.Inner;var root=historyRowsRoot!.transform;
            root.SetPositionAndRotation(inner.position,inner.rotation);root.localScale=inner.lossyScale;
            // Keep retained objects alive across closing the chat. Hiding renderers avoids replaying
            // ChatBubble.OnEnable against stale player data and reassigning all masks every open.
            if(!historyRowsRoot.activeSelf)historyRowsRoot.SetActive(true);
            var layer=inner.gameObject.layer;
            if(layer!=historyUiLayer){foreach(var t in historyRowsRoot.GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;historyUiLayer=layer;chatVisibilityDirty=true;}
            if(!addingHistoryMarker&&nativeChatRounds.Number>historyLastMarker)
            {
                addingHistoryMarker=true;
                try{chat.AddChatWarning("------  Round "+nativeChatRounds.Number+"  ------");historyLastMarker=nativeChatRounds.Number;RetainNativeChatRows(chat);}
                finally{addingHistoryMarker=false;}
            }
        }
        catch(Exception ex){if(Time.unscaledTime>=nextHistoryError){nextHistoryError=Time.unscaledTime+5;FeatureError("Chat History",ex);}}
        finally{maintainingHistory=false;}
    }
    private void DetachNativeChatHistory()
    {
        if(historyChat&&historyPool&&historyChat!.chatBubblePool==historyPool)
        {
            if(!historyOriginalPool){
                var go=new GameObject("Orbit.RecoveredNativeChatPool");go.SetActive(false);go.transform.SetParent(historyChat.transform,false);
                var pool=go.AddComponent<ObjectPoolBehavior>();pool.AutoInit=false;pool.DetachOnGet=true;
                pool.activeChildren=new Il2CppSystem.Collections.Generic.List<PoolableBehavior>();pool.inactiveChildren=new Il2CppSystem.Collections.Generic.List<PoolableBehavior>();
                var template=Object.Instantiate(historyPool!.Prefab,go.transform,false);template.gameObject.SetActive(false);template.OwnerPool=pool;pool.Prefab=template;pool.poolSize=20;go.SetActive(true);pool.InitPool(template);historyOriginalPool=pool;
            }
        }
        if(historyChat&&historyOriginalPool&&historyPool&&historyChat!.chatBubblePool==historyPool)
        {
            historyChat.chatBubblePool=historyOriginalPool;
            MoveChatRows(historyPool!,historyOriginalPool!,historyChat.scroller.Inner);
            historyChat.AlignAllBubbles();
        }
        historyChat=null;historyOriginalPool=null;historyParentedCount=0;HideChatVisibility();if(historyRowsRoot)historyRowsRoot!.SetActive(false);
    }
    private void DestroyNativeChatHistory()
    {DetachNativeChatHistory();if(historyCacheRoot)Object.Destroy(historyCacheRoot);historyCacheRoot=historyRowsRoot=null;historyPool=null;}
}
[HarmonyPatch(typeof(ChatController),nameof(ChatController.GetPooledBubble))]
internal static class GrowNativeChatHistory
{private static void Prefix(ChatController __instance)=>OrbitOverlay.Current?.PrepareRetainedChatBubble(__instance);}
[HarmonyPatch]
internal static class KeepNativeChatHistoryRows
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {foreach(var name in new[]{nameof(ObjectPoolBehavior.ReclaimAll),nameof(ObjectPoolBehavior.ReclaimOldest),nameof(ObjectPoolBehavior.Reclaim)})yield return AccessTools.DeclaredMethod(typeof(ObjectPoolBehavior),name);}
    private static bool Prefix(ObjectPoolBehavior __instance)=>OrbitOverlay.Current?.PreserveHistoryPool(__instance)!=true;
}
[HarmonyPatch]
internal static class KeepNativeRowsAfterFormatting
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {foreach(var name in new[]{nameof(ChatController.AddChat),nameof(ChatController.AddChatWarning),nameof(ChatController.AddChatNote)})yield return AccessTools.DeclaredMethod(typeof(ChatController),name);}
    private static void Postfix(ChatController __instance)=>OrbitOverlay.Current?.RetainNativeChatRows(__instance);
}
