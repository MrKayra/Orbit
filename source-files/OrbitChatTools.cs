using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private TextBoxTMP? extendedChatBox;
    private int chatOriginalLimit;
    private bool chatOriginalAll,chatOriginalSymbols,chatOriginalEmail,chatOriginalPaste;
    private bool whisperEnabled,whisperListOpen,whisperDispatchPending;
    private int whisperTargetOwner=-1;
    [HideFromIl2Cpp]
    private PlayerControl[] WhisperTargets()=>StableHostRoster().Where(p=>p&&p!=PlayerControl.LocalPlayer&&p.Data!=null&&!p.Data.Disconnected).OrderBy(p=>p.Data.PlayerName,StringComparer.OrdinalIgnoreCase).ToArray();
    [HideFromIl2Cpp]
    internal bool RouteWhisperRpc(PlayerControl sender)=>whisperDispatchPending&&sender==PlayerControl.LocalPlayer;
    [HideFromIl2Cpp]
    internal bool InterceptNativeChat(ChatController chat)
    {
        if(whisperEnabled)whisperDispatchPending=true;
        else whisperDispatchPending=false;
        return SendUrlFriendly(chat);
    }
    [HideFromIl2Cpp]
    internal void FinishNativeChatDispatch()=>whisperDispatchPending=false;
    [HideFromIl2Cpp]
    internal void SetWhisperMode(bool enabled)
    {
        if(featuresPaused){notice="Features are paused. Whisper mode was not changed.";return;}
        whisperEnabled=enabled;
        if(!enabled)whisperListOpen=false;
        notice=enabled?"Whisper mode on. Choose a recipient in People.":"Whisper mode off. Chat is public.";
    }
    [HideFromIl2Cpp]
    internal bool SendWhisper(string message)
    {
        var c=AmongUsClient.Instance;var local=PlayerControl.LocalPlayer;
        if(featuresPaused){notice="Features are paused. Whisper was not sent publicly.";return false;}
        var target=WhisperTargets().FirstOrDefault(p=>p.OwnerId==whisperTargetOwner);
        if(!c||!c.AmConnected||!local||local.Data==null||target==null||target.Data==null||target.OwnerId==c.ClientId||string.IsNullOrWhiteSpace(message))
        {notice="Whisper not sent. Choose a connected player; message was not made public.";return false;}
        try
        {
            var batch=new OrbitBatchedMessage(target.OwnerId);batch.QueueSendChat(local,message);batch.FinishBatch();
            AddLocalWhisperBubble(local,target,message);notice="Private whisper sent to "+Clean(target.Data.PlayerName,28)+".";return true;
        }
        catch(Exception ex){FeatureError("Whisper",ex);notice="Whisper failed; message was not made public.";return false;}
    }
    [HideFromIl2Cpp]
    private void AddLocalWhisperBubble(PlayerControl sender,PlayerControl target,string message)
    {
        var chat=ExistingHud()?ExistingHud()!.Chat:null;
        if(!chat||!chat!.scroller||!chat.scroller.Inner||sender.Data==null||target.Data==null)return;
        var bubble=chat.GetPooledBubble();if(!bubble)return;
        try
        {
            bubble.transform.SetParent(chat.scroller.Inner,false);bubble.transform.localScale=Vector3.one;bubble.SetRight();bubble.SetCosmetics(sender.Data);
            var didVote=MeetingHud.Instance&&MeetingHud.Instance.DidVote(sender.PlayerId);
            bubble.SetName("You → "+target.Data.PlayerName,sender.Data.IsDead,didVote,PlayerNameColor.Get(sender.Data));
            bubble.SetText(message);bubble.AlignChildren();chat.AlignAllBubbles();
            if(!chat.IsOpenOrOpening&&chat.chatNotification)chat.chatNotification.SetUp(sender,message);
        }
        catch{chat.chatBubblePool.Reclaim(bubble);throw;}
    }
    private void MaintainChatTools()
    {
        var hud=ExistingHud();var box=hud&&hud.Chat&&hud.Chat.freeChatField?hud.Chat.freeChatField.textArea:null;
        if(!box){RestoreChatBox();return;}
        if(extendedChatBox!=box)
        {
            RestoreChatBox();extendedChatBox=box;chatOriginalLimit=box!.characterLimit;
            chatOriginalAll=box.allowAllCharacters;chatOriginalSymbols=box.AllowSymbols;chatOriginalEmail=box.AllowEmail;chatOriginalPaste=box.AllowPaste;
        }
        var extra=Opt(AdvancedFeature.ChatCharacters);
        box!.characterLimit=extra?Math.Max(120,chatOriginalLimit):chatOriginalLimit;
        box.allowAllCharacters=extra||chatOriginalAll;box.AllowSymbols=extra||chatOriginalSymbols;
        box.AllowEmail=Opt(AdvancedFeature.ChatUrls)||chatOriginalEmail;box.AllowPaste=Opt(AdvancedFeature.ChatClipboard)||chatOriginalPaste;
    }
    private void RestoreChatBox()
    {
        if(extendedChatBox)
        {
            var box=extendedChatBox!;box.characterLimit=chatOriginalLimit;box.allowAllCharacters=chatOriginalAll;
            box.AllowSymbols=chatOriginalSymbols;box.AllowEmail=chatOriginalEmail;box.AllowPaste=chatOriginalPaste;
        }
        extendedChatBox=null;
    }
    private float WhisperSettings(float y)
    {
        var next=Toggle(y,"Whisper Mode","Send your next native chat messages only to one selected player using a targeted native chat packet. The selected player does not need Orbit. If the target is unavailable, Orbit blocks the send instead of broadcasting it. Set a toggle shortcut in Settings > Keyboard Shortcuts.",whisperEnabled);y+=42;
        if(next!=whisperEnabled)SetWhisperMode(next);
        if(!whisperEnabled){whisperListOpen=false;return y;}
        var targets=WhisperTargets();var selected=targets.FirstOrDefault(p=>p.OwnerId==whisperTargetOwner);
        if(selected==null&&targets.Length>0){selected=targets[0];whisperTargetOwner=selected.OwnerId;}
        if(Button(0,y,contentWidth,(whisperListOpen?"▾  ":"▸  ")+"Recipient: "+(selected?.Data?.PlayerName??"Choose a player")))whisperListOpen=!whisperListOpen;y+=34;
        if(whisperListOpen)
        {
            foreach(var target in targets)
            {
                if(Button(8,y,contentWidth-8,target.Data.PlayerName,target.OwnerId==whisperTargetOwner))whisperTargetOwner=target.OwnerId;
                y+=31;
            }
            if(targets.Length==0){Caption(y,"No other connected players","Whisper mode will not send publicly if nobody is available.");y+=42;}
        }
        return y+4;
    }
    [HideFromIl2Cpp]
    internal bool AllowExtraChatCharacter(TextBoxTMP box,char value)
        =>Opt(AdvancedFeature.ChatCharacters)&&box&&box==extendedChatBox&&!char.IsControl(value);
    [HideFromIl2Cpp]
    internal void DecorateChatName(ChatBubble bubble)
    {
        if(!bubble||!bubble.NameText)return;
        var data=bubble.playerInfo;var value=bubble.NameText.text;
        if(meetingRoles&&data?.Role!=null)
        {
            var role=Pretty(data.Role.Role.ToString());
            value+=" <size=80%><color="+(data.Role.IsImpostor?"#ff6868":"#b6eaff")+">["+role+"]</color></size>";
        }
        if(Opt(AdvancedFeature.ChatTimestamp))value+=" <size=65%><color=#aebac8>"+DateTime.Now.ToString("HH:mm:ss")+"</color></size>";
        bubble.NameText.text=value;
        RememberChatLevelBase(bubble);
    }
    [HideFromIl2Cpp]
    internal void LowerChatWait(ChatController chat)
    {if(Opt(AdvancedFeature.ChatRate)&&chat&&chat.timeSinceLastMessage<.01f)chat.timeSinceLastMessage+=1;}
    [HideFromIl2Cpp]
    internal bool SendUrlFriendly(ChatController chat)
    {
        if(!Opt(AdvancedFeature.ChatUrls)||!chat||!chat.freeChatField||!PlayerControl.LocalPlayer)return false;
        var original=chat.freeChatField.Text;
        if(string.IsNullOrWhiteSpace(original))return false;
        // Keep native RPC ownership/routing. Only URL-like punctuation is made
        // visibly distinct; this is not server validation suppression.
        var value=System.Text.RegularExpressions.Regex.Replace(original,@"(?:https?://|www\.)\S+|[\w.-]+\.[a-zA-Z]{2,}(?:/\S*)?",m=>m.Value.Replace('.', '\uFF0E'));
        if(value==original)return false;
        if(!PlayerControl.LocalPlayer.RpcSendChat(value))return false;
        chat.freeChatField.Clear();chat.timeSinceLastMessage=0;return true;
    }
}
[HarmonyPatch(typeof(ChatBubble),nameof(ChatBubble.SetName))]
internal static class NativeChatRoleAndTime
{private static void Postfix(ChatBubble __instance)=>OrbitOverlay.Current?.DecorateChatName(__instance);}
[HarmonyPatch(typeof(ChatController),nameof(ChatController.SendChat))]
internal static class LocalChatWait
{private static void Postfix(ChatController __instance)=>OrbitOverlay.Current?.LowerChatWait(__instance);}
[HarmonyPatch(typeof(ChatController),nameof(ChatController.SendFreeChat))]
internal static class UrlFriendlyNativeChat
{
    private static bool Prefix(ChatController __instance)=>OrbitOverlay.Current?.InterceptNativeChat(__instance)!=true;
    private static Exception? Finalizer(Exception? __exception){OrbitOverlay.Current?.FinishNativeChatDispatch();return __exception;}
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.RpcSendChat))]
internal static class TargetedWhisperChat
{
    private static bool Prefix(PlayerControl __instance,string __0,ref bool __result)
    {
        var current=OrbitOverlay.Current;if(current?.RouteWhisperRpc(__instance)!=true)return true;
        __result=current.SendWhisper(__0);return false;
    }
}
[HarmonyPatch(typeof(TextBoxTMP),nameof(TextBoxTMP.IsCharAllowed))]
internal static class NativeChatCharacters
{private static void Postfix(TextBoxTMP __instance,char __0,ref bool __result){if(OrbitOverlay.Current?.AllowExtraChatCharacter(__instance,__0)==true)__result=true;}}
