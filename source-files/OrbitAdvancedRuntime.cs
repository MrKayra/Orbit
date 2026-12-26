using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool fpsApplied;
    private int savedFps,savedVsync;
    private int raidShieldGame=-1;
    private float raidShieldRoundStarted=-1;
    private float nextColorRequest,nextCriticalRescue;
    private bool forceCrewWinner=true;
    private GameManager? noGameEndManager;
    [HideFromIl2Cpp]
    private bool OwnRound(PlayerControl? player=null)
    {
        var p=player??PlayerControl.LocalPlayer;var c=AmongUsClient.Instance;
        return !failed&&p&&p==PlayerControl.LocalPlayer&&(p.AmOwner||c&&c.NetworkMode==NetworkModes.FreePlay)&&p.Data?.Role!=null&&ShipStatus.Instance&&
            c&&(c.IsGameStarted||c.NetworkMode==NetworkModes.FreePlay)&&!IntroCutscene.Instance;
    }
    private static bool HideAndSeekMode()
    {var mode=GameOptionsManager.Instance?.CurrentGameOptions?.GameMode;return mode is GameModes.HideNSeek or GameModes.SeekFools;}
    private void MaintainAdvancedRuntime()
    {
        try
        {
            MaintainAntiCrashClock();
            MaintainNoGameEnd();
            UpdateRaidShieldRound();
            if(Opt(AdvancedFeature.FpsUnlock))
            {
                if(!fpsApplied){savedFps=Application.targetFrameRate;savedVsync=QualitySettings.vSyncCount;fpsApplied=true;}
                if(QualitySettings.vSyncCount!=0)QualitySettings.vSyncCount=0;
                var cap=Math.Clamp(requestedFps,30,1000);if(Application.targetFrameRate!=cap)Application.targetFrameRate=cap;
            }else RestoreFrameRate();
            var p=PlayerControl.LocalPlayer;var c=AmongUsClient.Instance;
            if(Opt(AdvancedFeature.ColorSniper)&&!failed&&c&&c.AmConnected&&!c.IsGameStarted&&p&&p.Data!=null&&Time.unscaledTime>=nextColorRequest)
            {
                var desired=Math.Clamp(snipeColor,0,Palette.PlayerColors.Length-1);var occupied=false;
                foreach(var other in StableHostRoster())if(other&&other!=p&&!other.Data.Disconnected&&other.Data.DefaultOutfit.ColorId==desired){occupied=true;break;}
                if(!occupied&&p.Data.DefaultOutfit.ColorId!=desired){nextColorRequest=Time.unscaledTime+1;p.CmdCheckColor((byte)desired);}
            }
            if(Opt(AdvancedFeature.CriticalRescue)&&OwnRound(p)&&c&&c.AmHost&&!MeetingHud.Instance&&Time.unscaledTime>=nextCriticalRescue)
            {
                var ship=ShipStatus.Instance;
                foreach(var kind in new[]{SystemTypes.Reactor,SystemTypes.Laboratory,SystemTypes.LifeSupp,SystemTypes.HeliSabotage})
                {
                    if(!ship.Systems.TryGetValue(kind,out var system))continue;
                    var reactor=system.TryCast<ReactorSystemType>();var oxygen=system.TryCast<LifeSuppSystemType>();var heli=system.TryCast<HeliSabotageSystem>();
                    var remaining=reactor?.Countdown??oxygen?.Countdown??heli?.Countdown??float.MaxValue;
                    var active=reactor?.IsActive??oxygen?.IsActive??heli?.IsActive??false;
                    if(!AdvancedControlRules.Rescue(active,remaining))continue;
                    nextCriticalRescue=Time.unscaledTime+1;
                    if(reactor!=null)ship.RpcUpdateSystem(kind,ReactorSystemType.ClearCountdown);
                    else if(oxygen!=null)ship.RpcUpdateSystem(kind,LifeSuppSystemType.ClearCountdown);
                    else if(heli!=null){ship.RpcUpdateSystem(kind,16);ship.RpcUpdateSystem(kind,17);}
                    ExplainAction("Last-second critical repair requested.");
                }
            }
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Advanced controls: "+ex.Message);}
    }
    private void MaintainNoGameEnd()
    {
        var client=AmongUsClient.Instance;var manager=GameManager.Instance;
        var active=Opt(AdvancedFeature.NoGameEnd)&&OwnRound()&&client&&client.AmHost&&manager;
        if(!active){RestoreNoGameEnd();return;}
        if(noGameEndManager!=manager)
        {
            RestoreNoGameEnd();noGameEndManager=manager;
        }
        if(manager!.ShouldCheckForGameEnd)manager.ShouldCheckForGameEnd=false;
    }
    private void RestoreNoGameEnd()
    {
        if(noGameEndManager)
        {
            // Always return to vanilla's enabled end-check state. A stale
            // disabled value left by an earlier toggle or scene transition
            // must not keep this manager from resuming the round.
            try{noGameEndManager!.ShouldCheckForGameEnd=true;}
            catch(Exception ex){Plugin.Instance.Log.LogWarning("Restore game-end check: "+ex.Message);}
        }
        noGameEndManager=null;
    }
    [HideFromIl2Cpp]
    internal bool HoldExileThatWouldEndRound(NetworkedPlayerInfo? exiled,out string playerName)
    {
        playerName="";
        var client=AmongUsClient.Instance;
        if(!Opt(AdvancedFeature.NoGameEnd)||!client||!client.AmConnected||!client.AmHost||!client.IsGameStarted||
            !exiled||exiled!.IsDead||exiled.Disconnected)return false;
        var impostors=0;var crew=0;
        foreach(var player in StableHostRoster())
        {
            var data=player?player.Data:null;
            if(!player||data==null||data.Disconnected||data.IsDead||data.PlayerId==exiled.PlayerId)continue;
            if(data.Role?.IsImpostor==true)impostors++;else crew++;
        }
        // Vanilla clients run their own exile end check. Suppress only an exile
        // that would produce a local victory screen while the host keeps going.
        if(impostors>0&&impostors<crew)return false;
        playerName=Clean(exiled.PlayerName,40);
        return true;
    }
    [HideFromIl2Cpp]
    internal void AnnounceHeldExile(string playerName)
    {
        PublishOrbitNotice(playerName+" stayed in the round because their exile would end the match.",
            OrbitNoticeKind.Warning,"PREVENT GAME END",8,"no-end-exile:"+playerName+":"+AmongUsClient.Instance?.GameId,1);
        var local=PlayerControl.LocalPlayer;
        if(local&&AmongUsClient.Instance?.AmHost==true)
            local.RpcSendChat("Prevent Game End: "+playerName+"'s exile was held so the round could continue.");
    }
    private void RestoreFrameRate()
    {if(fpsApplied){Application.targetFrameRate=savedFps;QualitySettings.vSyncCount=savedVsync;fpsApplied=false;}}
    private void CompleteOwnTasks()
    {
        if(!OwnRound()||MeetingHud.Instance||IntroCutscene.Instance){ExplainAction("Task completion requires your loaded round outside a meeting.");return;}
        var p=PlayerControl.LocalPlayer;var done=0;
        foreach(var task in p.myTasks)
        {var normal=task?task.TryCast<NormalPlayerTask>():null;if(!normal||normal!.Owner&&normal.Owner!=p||normal!.IsComplete)continue;normal.Complete();p.CompleteTask(normal.Id);if(AmongUsClient.Instance.NetworkMode!=NetworkModes.FreePlay)p.RpcCompleteTask(normal.Id);done++;}
        ExplainAction("Completed "+done+" of your normal tasks. Critical sabotage panels are separate.");
    }
    private void ForceStartRound()
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
        if(!c||!c.AmConnected||!c.AmHost||c.IsGameStarted||!p||p.Data==null||!GameStartManager.Instance)
        {ExplainAction("Force start requires your hosted, fully loaded lobby.");return;}
        if(StableHostRoster().Count(x=>x&&x.Data!=null&&!x.Data.Disconnected)<2){ExplainAction("Force start needs at least two connected players.");return;}
        var manager=GameStartManager.Instance;manager.CloseGameOptionsMenus();
        manager.startState=GameStartManager.StartingStates.Countdown;manager.FinallyBegin();
        ExplainAction("Native start requested. Enable No game end for small-round testing; the server can reject the player count.");
    }
    private void ForceRoundEnd()
    {
        var c=AmongUsClient.Instance;
        if(!c||!c.AmConnected||!c.AmHost||!c.IsGameStarted||!GameManager.Instance||c.IsGameOver)
        {ExplainAction("Force Round End requires the active lobby host. A remote client cannot end the shared round.");return;}
        try
        {
            GameManager.Instance.RpcEndGame(forceCrewWinner?GameOverReason.CrewmatesByVote:GameOverReason.ImpostorsByKill,false);
            ExplainAction(forceCrewWinner?"Crewmate victory requested through the host.":"Impostor victory requested through the host.");
        }
        catch(Exception ex){FeatureError("Force round end",ex);}
        finally{MaintainNoGameEnd();}
    }
    private void UpdateRaidShieldRound()
    {
        var c=AmongUsClient.Instance;
        if(!c||!c.AmConnected||!c.AmHost||!c.IsGameStarted)
        {raidShieldGame=c?c.GameId:-1;raidShieldRoundStarted=-1;return;}
        if(raidShieldGame!=c.GameId||raidShieldRoundStarted<0)
        {raidShieldGame=c.GameId;raidShieldRoundStarted=Time.unscaledTime;}
    }
    [HideFromIl2Cpp]
    internal bool BlockRaidEndGame()
    {
        var c=AmongUsClient.Instance;
        if(!Opt(AdvancedFeature.RoundStartShield)||!c||!c.AmConnected||!c.AmHost||!c.IsGameStarted)return false;
        UpdateRaidShieldRound();
        return raidShieldRoundStarted>=0&&Time.unscaledTime-raidShieldRoundStarted<15f;
    }
    [HideFromIl2Cpp]
    private float OwnKillDistance(LogicOptions options)
    {var distances=NormalGameOptionsV10.KillDistances;return ownReach>=0&&ownReach<distances.Length?distances[ownReach]:options.GetKillDistance();}
    [HideFromIl2Cpp]
    internal float NativeOwnReach(float original)
    {var range=NormalGameOptionsV10.KillDistances;return PersonalReachActive()&&ownReach<range.Length?range[ownReach]:original;}
    private bool PersonalReachActive()
    {var p=PlayerControl.LocalPlayer;var c=AmongUsClient.Instance;return ownReach>=0&&!failed&&SessionScope()&&p&&p.Data?.IsDead==false&&p.Data.Role?.CanUseKillButton==true&&c&&(c.IsGameStarted||c.NetworkMode==NetworkModes.FreePlay)&&!IntroCutscene.Instance;}
    [HideFromIl2Cpp]
    private bool OwnUnrestrictedTarget()=>Opt(AdvancedFeature.UnrestrictedKill)&&AmongUsClient.Instance&&
        (AmongUsClient.Instance.AmHost||AmongUsClient.Instance.NetworkMode==NetworkModes.FreePlay)&&OwnRound();
    [HideFromIl2Cpp]
    internal bool UseUnrestrictedTargetRule(PlayerControl actor)=>OwnUnrestrictedTarget()&&actor==PlayerControl.LocalPlayer&&actor.Data?.IsDead==false&&actor.Data.Role?.CanUseKillButton==true;
    [HideFromIl2Cpp]
    internal bool ValidUnrestrictedTarget(NetworkedPlayerInfo target)
        =>target&&target.Object&&target.Role&&target.Object.Visible&&!target.Disconnected&&!target.IsDead&&target.PlayerId!=PlayerControl.LocalPlayer.PlayerId;
    private void MaintainUnrestrictedKillTarget()
    {
        var p=PlayerControl.LocalPlayer;var hud=ExistingHud();
        if(!(OwnUnrestrictedTarget()||PersonalReachActive())||!p||p.Data?.IsDead!=false||p.Data.Role?.CanUseKillButton!=true||!hud||!hud.KillButton||
            !hud.KillButton.gameObject.activeInHierarchy||MeetingHud.Instance||Minigame.Instance||IntroCutscene.Instance)return;
        var target=FreshKillTarget(p,hud.KillButton.currentTarget,true);hud.KillButton.SetTarget(target);
        if(target&&!hud.KillButton.isCoolingDown&&p.CanMove&&!p.isKilling){hud.KillButton.canInteract=true;hud.KillButton.SetEnabled();}
    }
    [HideFromIl2Cpp]
    internal bool UnrestrictedLivingKill(PlayerControl actor,PlayerControl target)
    {
        var c=AmongUsClient.Instance;
        if(!Opt(AdvancedFeature.UnrestrictedKill)||!OwnRound(actor)||actor.Data.IsDead||actor.Data.Role?.CanUseKillButton!=true||
            !c||!(c.AmHost||c.NetworkMode==NetworkModes.FreePlay)||MeetingHud.Instance&&!MeetingRoaming()||!target||target==actor||target.Data==null||target.Data.IsDead||target.Data.Disconnected)return false;
        if(!noKillCooldown&&actor.killTimer>0)return false;
        if(KillBlockedReason(actor,target,true).Length>0)return false;
        if(!ValidUnrestrictedTarget(target.Data))return false;
        // Malum's active CmdCheckMurder path uses the actual host's native
        // RpcMurderPlayer. Practice has no remote recipients to broadcast to.
        if(c.NetworkMode==NetworkModes.FreePlay)actor.MurderPlayer(target,MurderResultFlags.Succeeded);
        else actor.RpcMurderPlayer(target,true);
        return true;
    }
    [HideFromIl2Cpp]
    private string PlayerPlatform(PlayerControl player)
    {var data=AmongUsClient.Instance?.GetClientFromCharacter(player)?.PlatformData;return data==null?"Unknown platform":data.Platform.ToString().Replace("Standalone","");}
    [HideFromIl2Cpp]
    internal void DecorateDisconnect(DisconnectPopup popup)
    {
        if(!Opt(AdvancedFeature.DisconnectDetails))return;
        var c=AmongUsClient.Instance;if(!c||!popup||!popup._textArea)return;
        var extra="\nReason: "+c.LastDisconnectReason+" ("+(int)c.LastDisconnectReason+")";
        if(!string.IsNullOrWhiteSpace(c.LastCustomDisconnect))extra+="\n"+Clean(c.LastCustomDisconnect,500);
        if(!popup._textArea.text.Contains("\nReason:"))popup.SetText(popup._textArea.text+extra);
    }
}
[HarmonyPatch(typeof(GameManager),"RpcEndGame")]
internal static class HostRoundStartShield
{private static bool Prefix(GameOverReason __0){var current=OrbitOverlay.Current;return current?.BlockPrematureTaskEnd(__0)!=true&&current?.BlockRaidEndGame()!=true;}}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CmdCheckMurder))]
internal static class OwnUnrestrictedKillRequest
{private static bool Prefix(PlayerControl __instance,PlayerControl __0)=>OrbitOverlay.Current?.UnrestrictedLivingKill(__instance,__0)!=true;}
[HarmonyPatch(typeof(ImpostorRole),nameof(ImpostorRole.IsValidTarget))]
internal static class OwnUnrestrictedRoleTargets
{
    private static void Postfix(ImpostorRole __instance,NetworkedPlayerInfo __0,ref bool __result)
    {
        var current=OrbitOverlay.Current;
        if(current?.UseUnrestrictedTargetRule(__instance.Player)==true)__result=current.ValidUnrestrictedTarget(__0);
    }
}
[HarmonyPatch(typeof(DisconnectPopup),nameof(DisconnectPopup.DoShow))]
internal static class ActualDisconnectDetails{private static void Postfix(DisconnectPopup __instance)=>OrbitOverlay.Current?.DecorateDisconnect(__instance);}
[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.RpcVotingComplete))]
internal static class HoldGameEndingExileForNoGameEnd
{
    private static void Prefix(ref NetworkedPlayerInfo __1,out string? __state)
    {
        __state=null;
        var current=OrbitOverlay.Current;
        if(current?.HoldExileThatWouldEndRound(__1,out var name)==true)
        {__state=name;__1=null!;}
    }
    private static void Postfix(string? __state)
    {if(!string.IsNullOrEmpty(__state))OrbitOverlay.Current?.AnnounceHeldExile(__state);}
}
[HarmonyPatch]
internal static class OwnReachScope
{
    [ThreadStatic]internal static bool Own;
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach(var name in new[]{nameof(PlayerControl.FixedUpdate),nameof(PlayerControl.CmdCheckMurder),nameof(PlayerControl.CheckMurder)})
        {var method=AccessTools.Method(typeof(PlayerControl),name);if(method!=null)yield return method;}
    }
    private static void Prefix(PlayerControl __instance,out bool __state){__state=Own;Own=__instance==PlayerControl.LocalPlayer;}
    private static Exception? Finalizer(Exception? __exception,bool __state){Own=__state;return __exception;}
}
[HarmonyPatch(typeof(LogicOptions),nameof(LogicOptions.GetKillDistance))]
internal static class NativePersonalKillDistance
{private static void Postfix(ref float __result){if(OwnReachScope.Own&&OrbitOverlay.Current is { } current)__result=current.NativeOwnReach(__result);}}
