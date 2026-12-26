using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private int moderationGame;
    private float nextModerationCheck;
    private sealed record SeenPlayer(uint Net,float Since);
    private readonly Dictionary<int,SeenPlayer> moderationSeen=new();
    private readonly HashSet<(int Game,uint Net)> earlyMeetingHandled=new();
    private float ModerationPanel()
    {
        var y=Option(0,"Cheat Alerts","Local notices for observed player, task, combat, chat, meeting, ship and mod events. Names identify the associated player object, not a verified sender. No enforcement.",AdvancedFeature.CheatDetection);
        var p=Plugin.Instance;var early=Toggle(y,"Kick Early Emergency Calls","Host-only, off by default. Kick (never ban) only an emergency-button call during the first 30 seconds of the round; legitimate body reports are allowed.",p.EarlyEmergencyKick.Value);y+=42;
        if(early!=p.EarlyEmergencyKick.Value){p.EarlyEmergencyKick.Value=early;p.Config.Save();}
        var low=Toggle(y,"Kick Below Level","Host-only, off by default. Separate from Cheat Alerts. Uses the received level after an 8-second join grace period; kicks without banning.",p.AutoKickLowLevel.Value);y+=42;
        if(low!=p.AutoKickLowLevel.Value){p.AutoKickLowLevel.Value=low;p.Config.Save();}
        var threshold=Mathf.RoundToInt(DenseSlider(y,"Minimum Level","Players below this received level are kicked when the separate rule is enabled.",p.MinimumAutoKickLevel.Value,0,100,""));y+=66;
        if(threshold!=p.MinimumAutoKickLevel.Value){p.MinimumAutoKickLevel.Value=threshold;p.Config.Save();}
        return CheatHealthPanel(y);
    }
    private void MaintainModeration()
    {
        try{DrainAutomaticRemovals();MaintainCheatHealth();MaintainModerationCore();}
        catch(Exception ex){FeatureError("Lobby Moderation",ex);}
    }
    private void MaintainModerationCore()
    {
        var c=AmongUsClient.Instance;ManualRemovalScope.GameKey=c?c.GameId:0;
        if(!c||!c.AmConnected||c.NetworkMode==NetworkModes.FreePlay){ClearModerationState();return;}
        if(moderationGame!=c.GameId){ClearModerationState();moderationGame=c.GameId;}
        if(Time.unscaledTime<nextModerationCheck)return;nextModerationCheck=Time.unscaledTime+.5f;
        if(MeetingHud.Instance)cheatLastMeeting=Time.unscaledTime;
        var present=new HashSet<int>();
        foreach(var p in StableHostRoster()){
            if(!p||p.Data==null||p.Data.Disconnected)continue;present.Add(p.OwnerId);
            if(!moderationSeen.TryGetValue(p.OwnerId,out var seen)||seen.Net!=p.NetId)moderationSeen[p.OwnerId]=new SeenPlayer(p.NetId,Time.unscaledTime);
        }
        foreach(var id in moderationSeen.Keys.ToArray())if(!present.Contains(id))moderationSeen.Remove(id);
        ApplyLowLevelKickRule(c);
    }
    private void ClearModerationState()
    {moderationSeen.Clear();cheatLastMeeting=0;cheatAlertLimiter.Clear();moderationGame=0;lowLevelKicked.Clear();earlyMeetingHandled.Clear();}

    private readonly HashSet<(int Game,uint Net)> lowLevelKicked=new();
    private void ApplyLowLevelKickRule(AmongUsClient client)
    {
        var config=Plugin.Instance;if(!config.AutoKickLowLevel.Value||!client.AmHost)return;
        foreach(var player in StableHostRoster())
        {
            if(!player||player.Data==null||player.Data.Disconnected||player==PlayerControl.LocalPlayer||player.OwnerId==client.HostId)continue;
            if(!moderationSeen.TryGetValue(player.OwnerId,out var joined)||joined.Net!=player.NetId||Time.unscaledTime-joined.Since<8)continue;
            if(player.Data.PlayerLevel>=(uint)Math.Clamp(config.MinimumAutoKickLevel.Value,0,100))continue;
            var key=(client.GameId,player.NetId);if(!lowLevelKicked.Add(key))continue;
            if(TryNativeKick(player,player.OwnerId,player.NetId,player.PlayerId,client.GameId,out var status,true,false))
                PublishOrbitNotice("Kicked "+Clean(player.Data.PlayerName,32)+" below level "+config.MinimumAutoKickLevel.Value+" (no ban).",OrbitNoticeKind.Warning,"HOST MODERATION",9,"lowlevel:"+client.GameId+":"+player.NetId,1);
            else{lowLevelKicked.Remove(key);PublishOrbitNotice("Could not kick "+Clean(player.Data.PlayerName,32)+" below the level limit: "+Clean(status,90),OrbitNoticeKind.Warning,"HOST MODERATION",9,"lowlevel-failed:"+client.GameId+":"+player.NetId,2);}
        }
    }

    [HideFromIl2Cpp]
    internal bool GuardEarlyEmergency(PlayerControl caller,object? body)
    {
        var client=AmongUsClient.Instance;var cfg=Plugin.Instance;
        if(body!=null||!cfg.EarlyEmergencyKick.Value||!client||!client.AmHost||!client.IsGameStarted||
            !caller||caller.Data==null||caller.Data.Disconnected||caller==PlayerControl.LocalPlayer||
            caller.OwnerId==client.HostId||raidShieldRoundStarted<0||Time.unscaledTime-raidShieldRoundStarted>=30)return true;
        try
        {
            var key=(client.GameId,caller.NetId);
            if(!earlyMeetingHandled.Add(key))return false;
            var name=Clean(caller.Data.PlayerName,32);
            if(TryNativeKick(caller,caller.OwnerId,caller.NetId,caller.PlayerId,client.GameId,out var status,true,false))
                PublishOrbitNotice(name+" attempted an early emergency call; the meeting was blocked and a kick was sent (no ban).",OrbitNoticeKind.Warning,"EARLY MEETING BLOCKED",10,"earlymeeting:"+client.GameId+":"+caller.NetId,1);
            else
                PublishOrbitNotice(name+" attempted an early emergency call; the meeting was blocked, but the kick failed: "+Clean(status,80),OrbitNoticeKind.Warning,"EARLY MEETING BLOCKED",10,"earlymeeting:"+client.GameId+":"+caller.NetId,1);
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Early emergency moderation: "+ex.Message);}
        return false;
    }
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.HandleRpc))]
internal static class GuardPlayerRpc
{[HarmonyPriority(Priority.First)]private static void Prefix(PlayerControl __instance,byte __0,MessageReader __1)=>OrbitOverlay.Current?.InspectPlayerRpc(__instance,__0,__1,0);}
[HarmonyPatch(typeof(PlayerPhysics),nameof(PlayerPhysics.HandleRpc))]
internal static class GuardPhysicsRpc
{private static void Prefix(PlayerPhysics __instance,byte __0,MessageReader __1)=>OrbitOverlay.Current?.InspectPlayerRpc(__instance.myPlayer,__0,__1,1);}
[HarmonyPatch(typeof(CustomNetworkTransform),nameof(CustomNetworkTransform.HandleRpc))]
internal static class GuardTransformRpc
{private static void Prefix(CustomNetworkTransform __instance,byte __0,MessageReader __1)=>OrbitOverlay.Current?.InspectPlayerRpc(__instance.myPlayer,__0,__1,2);}

[HarmonyPatch]
internal static class GuardEarlyEmergencyCall
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach(var name in new[]{"CmdReportDeadBody","ReportDeadBody"})
        {var method=AccessTools.Method(typeof(PlayerControl),name);if(method!=null)yield return method;}
    }
    private static bool Prefix(PlayerControl __instance,object? __0)
        =>OrbitOverlay.Current?.GuardEarlyEmergency(__instance,__0)!=false;
}
