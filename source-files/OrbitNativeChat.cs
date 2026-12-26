using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private ChatController? revealedChat;
    private bool originalChatVisible;
    [HideFromIl2Cpp]
    internal bool NativeGhostChatEnabled()=>showGhostMessages&&SessionScope()&&PlayerControl.LocalPlayer.Data?.IsDead==false&&
        !Minigame.Instance&&!(MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen)&&!ExileController.Instance;
    private void MaintainNativeGhostChat()
    {
        var hud=ExistingHud();var chat=hud?hud.Chat:null;
        if(!NativeGhostChatEnabled()||chat is null||!chat){RestoreNativeGhostChat();return;}
        if(revealedChat!=chat)
        {
            RestoreNativeGhostChat();revealedChat=chat;originalChatVisible=chat.gameObject.activeSelf;
            chat.gameObject.SetActive(true);
        }
    }
    private void RestoreNativeGhostChat()
    {
        if(revealedChat)
        {
            var local=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
            var nativeVisible=(bool)MeetingHud.Instance||local&&local.Data?.IsDead==true||client&&client.AmConnected&&!client.IsGameStarted;
            if(!SessionScope())nativeVisible=originalChatVisible;
            if(Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen)nativeVisible=false;
            if(!nativeVisible)revealedChat!.ForceClosed();
            revealedChat!.gameObject.SetActive(nativeVisible);
        }
        revealedChat=null;
    }
    [HideFromIl2Cpp]
    internal bool RenderReceivedGhostChat(ChatController chat,PlayerControl source,string message,bool censor)
    {
        var local=PlayerControl.LocalPlayer;var data=source?source.Data:null;
        if(!chat||data==null||!local||local.Data==null||!InsightRules.GhostMessageVisible(showGhostMessages,data.IsDead,local.Data.IsDead,SessionScope()))return false;
        try
        {
            // Mirror the native AddChat presentation after its dead/alive guard.
            // Never change NetworkedPlayerInfo.IsDead or send a new message.
            if(!chat.scroller||!chat.scroller.Inner)return false;
            var bubble=chat.GetPooledBubble();if(!bubble)return false;
            bubble.transform.SetParent(chat.scroller.Inner,false);bubble.transform.localScale=Vector3.one;
            bubble.SetLeft();bubble.SetCosmetics(data);
            bubble.SetName(data.PlayerName,true,MeetingHud.Instance&&MeetingHud.Instance.DidVote(source.PlayerId),PlayerNameColor.Get(data));
            var settings=AmongUs.Data.DataManager.Settings;
            var text=censor&&settings?.Multiplayer?.CensorChat==true?BlockedWords.CensorWords(message,false):message;
            bubble.SetText(text);bubble.AlignChildren();chat.AlignAllBubbles();
            if(!chat.IsOpenOrOpening)
            {
                if(chat.chatNotifyDot)chat.chatNotifyDot.enabled=true;
                if(chat.chatNotification)chat.chatNotification.SetUp(source,text);
            }
            return true;
        }
        catch(Exception ex){InsightError("Native ghost chat",ex);return false;}
    }
}

[HarmonyPatch(typeof(ChatController),nameof(ChatController.SetVisible))]
internal static class KeepNativeGhostChatVisible
{
    private static bool Prefix(ChatController __instance,bool __0)
    {
        if(__0||OrbitOverlay.Current?.NativeGhostChatEnabled()!=true)return true;
        __instance.gameObject.SetActive(true);
        // SetVisible always force-closes the chat, even when told true. Suppress
        // only native hide requests while this local reading option is enabled.
        return false;
    }
}
