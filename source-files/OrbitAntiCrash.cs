using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private const float AntiCrashStartupWindow=8f;
    private readonly HashSet<string> antiCrashReported=new(StringComparer.Ordinal);
    private int antiCrashGame=-1;
    private float antiCrashRoundStarted=-1;

    private bool AntiCrashHostActive()
    {
        var client=AmongUsClient.Instance;
        return client&&client.AmConnected&&client.AmHost&&client.IsGameStarted&&
            client.NetworkMode!=NetworkModes.FreePlay&&ShipStatus.Instance;
    }

    [HideFromIl2Cpp]
    private void MaintainAntiCrashClock()
    {
        var client=AmongUsClient.Instance;
        if(!client||!client.AmConnected||!client.AmHost||client.NetworkMode==NetworkModes.FreePlay||!client.IsGameStarted)
        {
            antiCrashGame=client&&client.AmConnected?client.GameId:-1;antiCrashRoundStarted=-1;antiCrashReported.Clear();return;
        }
        if(antiCrashGame!=client.GameId||antiCrashRoundStarted<0)
        {antiCrashGame=client.GameId;antiCrashRoundStarted=Time.unscaledTime;antiCrashReported.Clear();}
    }

    [HideFromIl2Cpp]
    private void AntiCrashNotice(string key,string message)
    {
        if(!Opt(AdvancedFeature.AntiCrashDiagnostics)||!AntiCrashHostActive())return;
        var client=AmongUsClient.Instance;var unique=client!.GameId+":"+key;
        if(!antiCrashReported.Add(unique))return;
        Plugin.Instance.Log.LogWarning("AntiCrash: "+message);
        PublishOrbitNotice(message,OrbitNoticeKind.Warning,"ANTI-CRASH",9,"anti-crash:"+unique,10);
    }

    [HideFromIl2Cpp]
    internal bool ValidateTaskCompleteRpc(PlayerControl player,byte call,MessageReader reader)
    {
        if(!Opt(AdvancedFeature.AntiCrashTaskRpc)||!AntiCrashHostActive()||
            (RpcCalls)call!=RpcCalls.CompleteTask)return true;
        var start=reader.Position;
        try
        {
            var taskId=reader.ReadPackedUInt32();
            // Unknown payload variants are left to the native game. Only make
            // a decision when the observed packet is exactly this task id.
            if(reader.Position!=reader.Length||!player||player.Data==null||player.Data.Disconnected)return true;
            if(player.Data.IsDead)
            {
                AntiCrashNotice("dead-task-rpc:"+player.PlayerId,"Dropped a task-completion request from a dead player.");
                return false;
            }
            var assigned=player.Data.Tasks;
            if(assigned==null||assigned.Count==0)return true; // Task assignment may still be arriving.
            var found=false;var alreadyComplete=false;
            foreach(var item in assigned)
            {
                if(item.Id!=taskId)continue;
                found=true;alreadyComplete=item.Complete;break;
            }
            if(!found)
            {
                AntiCrashNotice("unknown-task:"+player.PlayerId+":"+taskId,"Dropped an unassigned task-completion request from player "+Clean(player.Data.PlayerName,30)+".");
                return false;
            }
            if(alreadyComplete)
            {
                AntiCrashNotice("duplicate-task:"+player.PlayerId+":"+taskId,"Dropped a duplicate task-completion request from player "+Clean(player.Data.PlayerName,30)+".");
                return false;
            }
            return true;
        }
        catch(Exception ex)
        {
            Plugin.Instance.Log.LogDebug("AntiCrash left an unrecognized task RPC to native handling: "+ex.Message);
            return true;
        }
        finally{reader.Position=start;}
    }

    [HideFromIl2Cpp]
    internal bool AllowAntiCrashMeetingStart(ShipStatus ship,PlayerControl reporter,NetworkedPlayerInfo? target)
    {
        if(!Opt(AdvancedFeature.AntiCrashMeetings)||!AntiCrashHostActive())return true;
        string? reason=null;
        if(ship!=ShipStatus.Instance||!reporter||reporter.Data==null||reporter.Data.Disconnected||reporter.Data.IsDead)
            reason="Dropped a meeting request with no valid living reporter.";
        else if(IntroCutscene.Instance)
            reason="Dropped a meeting request before the round intro finished.";
        else if(target!=null&&!target.IsDead)
            reason="Dropped a body-report request for a player who is not dead.";
        else
        {
            var meeting=MeetingHud.Instance;
            if(meeting&&meeting!.gameObject.activeInHierarchy&&meeting.state<MeetingHud.MeetingStates.Proceeding)
                reason="Dropped a duplicate meeting request while another meeting was active.";
        }
        if(reason==null)return true;
        AntiCrashNotice("meeting:"+reporter?.PlayerId+":"+reason,reason);
        return false;
    }

    [HideFromIl2Cpp]
    internal void SuppressPrematureTaskVictory(PlayerControl player,ref bool result)
    {
        if(!result||!Opt(AdvancedFeature.AntiCrashTaskVictory)||!AntiCrashHostActive())return;
        MaintainAntiCrashClock();
        if(antiCrashRoundStarted<0||Time.unscaledTime-antiCrashRoundStarted>=AntiCrashStartupWindow)return;
        var options=GameOptionsManager.Instance?.CurrentGameOptions;
        var expected=options?.TotalTaskCount??0;
        if(expected<=0)return;
        var data=GameData.Instance;
        if(data&&data.TotalTasks>0&&data.CompletedTasks>=0&&data.CompletedTasks<data.TotalTasks)return;
        result=false;
        AntiCrashNotice("premature-task-victory","Held a task-victory check during startup because task data was uninitialized, inconsistent, or claimed an immediate completion.");
    }

    [HideFromIl2Cpp]
    internal bool BlockPrematureTaskEnd(GameOverReason reason)
    {
        if(reason!=GameOverReason.CrewmatesByTask||!Opt(AdvancedFeature.AntiCrashTaskVictory)||!AntiCrashHostActive())return false;
        MaintainAntiCrashClock();
        if(antiCrashRoundStarted<0||Time.unscaledTime-antiCrashRoundStarted>=AntiCrashStartupWindow)return false;
        AntiCrashNotice("early-task-end","Rejected a task-victory end request during the first eight seconds of the round.");
        return true;
    }

    private float AntiCrashPanel()
    {
        var client=AmongUsClient.Instance;var host=client&&client.AmConnected&&client.AmHost&&client.NetworkMode!=NetworkModes.FreePlay;
        var enabled=GUI.enabled;GUI.enabled=enabled&&host;
        Card(0,50);GUI.Label(new Rect(12,8,contentWidth-24,22),"AntiCrash Protections",sectionTitle);
        GUI.Label(new Rect(12,30,contentWidth-24,16),host?"Host-side safety checks; no automatic kick or ban.":"Host the lobby to enable the protection switches.",small);
        var y=56f;
        y=Option(y,"Validate Task Completions","Host only: drop a task-completion RPC only when a populated task list proves the task is unassigned, already complete, or the sender is dead. Unknown payloads and uninitialized task lists pass through.",AdvancedFeature.AntiCrashTaskRpc);
        y=Option(y,"Validate Meeting Requests","Host only: drop clearly invalid meeting starts from dead/missing reporters, during the intro, for living body targets, or while another meeting is active.",AdvancedFeature.AntiCrashMeetings);
        y=Option(y,"Startup Task-Win Guard","Host only: during the first 8 seconds, hold a task win if task data is missing/inconsistent or all tasks appear completed. Also rejects a direct task-win end request in this window; kill and sabotage win checks are unaffected.",AdvancedFeature.AntiCrashTaskVictory);
        y=Option(y,"AntiCrash Diagnostics","Log rejected actions and show one Orbit alert for each distinct check per round. No automatic kick or ban is performed.",AdvancedFeature.AntiCrashDiagnostics);
        GUI.enabled=enabled;
        GUI.Label(new Rect(4,y+3,contentWidth-8,40),host?"Host-side checks only cover RPCs your client can inspect. Public-server authority, rate limits, and server disconnects remain outside the mod's control; these checks do not require +25.":"Host this lobby to configure crash guards.",small);
        return y+48;
    }
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.HandleRpc))]
internal static class OrbitAntiCrashTaskRpc
{private static bool Prefix(PlayerControl __instance,byte __0,MessageReader __1)=>OrbitOverlay.Current?.ValidateTaskCompleteRpc(__instance,__0,__1)!=false;}

[HarmonyPatch(typeof(ShipStatus),nameof(ShipStatus.StartMeeting))]
internal static class OrbitAntiCrashMeetingStart
{private static bool Prefix(ShipStatus __instance,PlayerControl __0,NetworkedPlayerInfo __1)=>OrbitOverlay.Current?.AllowAntiCrashMeetingStart(__instance,__0,__1)!=false;}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.AllTasksCompleted))]
internal static class OrbitAntiCrashTaskVictory
{private static void Postfix(PlayerControl __instance,ref bool __result)=>OrbitOverlay.Current?.SuppressPrematureTaskVictory(__instance,ref __result);}
