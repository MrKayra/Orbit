using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private sealed class LevelLabel
    {
        internal readonly TextMeshPro Text;
        internal string Original,Applied="";
        internal int Seen;
        internal LevelLabel(TextMeshPro text){Text=text;Original=text.text;}
    }
    private readonly Dictionary<IntPtr,LevelLabel> playerLevelLabels=new();
    // The native information panel renders the network level with a +1
    // account-level offset; use that same display value everywhere in Orbit.
    private static uint DisplayLevel(uint received)=>received==uint.MaxValue?received:received+1;
    private sealed class ChatLevelLabel
    {
        internal readonly TextMeshPro Text;
        internal readonly string Base;
        internal readonly IntPtr Info;
        internal uint Level;
        internal bool Enabled;
        internal ChatLevelLabel(TextMeshPro text,IntPtr info,uint level){Text=text;Base=text.text;Info=info;Level=level;}
    }
    private readonly Dictionary<IntPtr,ChatLevelLabel> chatLevelNames=new();
    private float nextChatLevelRefresh;
    private int levelLabelGeneration;
    [HideFromIl2Cpp]
    private void SetPlayerLevelLabel(TextMeshPro text,uint level)
    {
        if(!text)return;
        if(!playerLevelLabels.TryGetValue(text.Pointer,out var item))
        {item=new LevelLabel(text);playerLevelLabels.Add(text.Pointer,item);}
        if(text.text!=item.Applied)item.Original=text.text;
        item.Applied=item.Original+" - "+DisplayLevel(level);item.Seen=levelLabelGeneration;text.text=item.Applied;
    }
    private void MaintainPlayerLevelLabels()
    {
        RefreshChatLevelNames();
        if(!showPlayerLevels||featuresPaused||!SessionScope()){RestorePlayerLevelLabels();return;}
        levelLabelGeneration++;
        foreach(var player in PlayerControl.AllPlayerControls)
        {
            if(!player||player.Data==null||player.Data.Disconnected||!player.cosmetics||!player.cosmetics.nameText)continue;
            SetPlayerLevelLabel(player.cosmetics.nameText,player.Data.PlayerLevel);
        }
        var meeting=MeetingHud.Instance;
        if(meeting&&meeting.playerStates!=null)foreach(var row in meeting.playerStates)
        {
            if(!row||!row.NameText)continue;var player=FindHostPlayer(row.PlayerId.Value);
            if(player&&player!.Data!=null)SetPlayerLevelLabel(row.NameText,player.Data.PlayerLevel);
        }
        foreach(var pair in playerLevelLabels.ToArray())if(pair.Value.Seen!=levelLabelGeneration)
        {RestorePlayerLevelLabel(pair.Value);playerLevelLabels.Remove(pair.Key);}
    }
    [HideFromIl2Cpp]
    private static void RestorePlayerLevelLabel(LevelLabel item)
    {if(item.Text&&item.Text.text==item.Applied)item.Text.text=item.Original;}
    private void RestorePlayerLevelLabels()
    {foreach(var item in playerLevelLabels.Values)RestorePlayerLevelLabel(item);playerLevelLabels.Clear();}
    [HideFromIl2Cpp]
    internal void RememberChatLevelBase(ChatBubble bubble)
    {
        if(!bubble||!bubble.NameText||!bubble.playerInfo)return;
        var item=new ChatLevelLabel(bubble.NameText,bubble.playerInfo.Pointer,bubble.playerInfo.PlayerLevel);
        chatLevelNames[bubble.Pointer]=item;item.Enabled=showPlayerLevels&&!featuresPaused;
        if(item.Enabled)item.Text.text=item.Base+" - "+DisplayLevel(item.Level);
    }
    private void RefreshChatLevelNames()
    {
        if(Time.unscaledTime<nextChatLevelRefresh)return;nextChatLevelRefresh=Time.unscaledTime+.5f;
        var enabled=showPlayerLevels&&!featuresPaused;var levels=new Dictionary<IntPtr,uint>();
        foreach(var player in PlayerControl.AllPlayerControls)if(player&&player.Data!=null)levels[player.Data.Pointer]=player.Data.PlayerLevel;
        foreach(var pair in chatLevelNames.ToArray())
        {
            var item=pair.Value;if(!item.Text){chatLevelNames.Remove(pair.Key);continue;}
            var level=levels.TryGetValue(item.Info,out var known)?known:item.Level;
            if(item.Enabled==enabled&&item.Level==level)continue;
            item.Enabled=enabled;item.Level=level;item.Text.text=item.Base+(enabled?" - "+DisplayLevel(level):"");
        }
    }
}
