using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private byte? queuedKill;
    private uint queuedKillNet;
    private float queuedKillUntil,killRequestAt=-100;
    private bool killRequestPending;
    private PlayerControl? killRequestPlayer;
    [HideFromIl2Cpp]
    private string KillBlockedReason(PlayerControl p,PlayerControl? target,bool ignoreBusy=false)
    {
        if(!p||p.Data==null||p.Data.IsDead)return "Kill: you must be alive.";
        if(p.Data.Role?.CanUseKillButton!=true)return "Kill: your current role cannot kill.";
        if(MeetingHud.Instance&&!MeetingRoaming())return "Kill: the meeting is still active.";
        if(Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpenStopped||IntroCutscene.Instance)return "Kill: close the blocking screen or wait for the intro.";
        if(p.inVent||p.walkingToVent||p.onLadder||p.inMovingPlat||p.shapeshifting||p.petting)return "Kill: finish the movement or role animation first.";
        if(!ignoreBusy&&(p.isKilling||!p.CanMove))return "Kill: waiting for the current kill animation or host response.";
        if(!KillCooldownOverride(p)&&!ReducedKillCooldownReady(p)&&p.killTimer>0)
            return "Kill: cooldown remaining "+(noKillCooldown?Mathf.Max(0,p.killTimer-LobbyKillReduction()):p.killTimer).ToString("0.0")+" s.";
        if(!target||target!.Data==null||target.Data.IsDead||target.Data.Disconnected||target==p)return "Kill: no living target is selected.";
        if(OwnUnrestrictedTarget()&&!ValidUnrestrictedTarget(target.Data))return "Kill: the target must be visible and fully loaded.";
        if(!OwnUnrestrictedTarget()&&(target.Data.Role?.CanBeKilled!=true||p.Data.Role.IsImpostor&&target.Data.Role?.IsImpostor==true))return "Kill: this target cannot be killed by your role.";
        if(!OwnUnrestrictedTarget()&&(target.inVent||target.walkingToVent||target.onLadder||target.inMovingPlat||target.isKilling))return "Kill: the target is in a movement or kill animation.";
        var options=GameManager.Instance?.LogicOptions;if(options==null)return "Kill: game options are not ready.";
        var from=p.GetTruePosition();var to=target.GetTruePosition();
        if(Vector2.Distance(from,to)>OwnKillDistance(options))return "Kill: the target is outside the lobby's kill distance.";
        if(PhysicsHelpers.AnythingBetween(p.Collider,from,to,Constants.ShipOnlyMask,false))return "Kill: a wall blocks the target.";
        return "";
    }
    [HideFromIl2Cpp]
    private PlayerControl? FreshKillTarget(PlayerControl p,PlayerControl? preferred,bool ignoreBusy)
    {
        if(KillBlockedReason(p,preferred,ignoreBusy).Length==0)return preferred;
        PlayerControl? best=null;var distance=float.MaxValue;
        foreach(var candidate in StableHostRoster())
        {
            if(KillBlockedReason(p,candidate,ignoreBusy).Length>0)continue;
            var d=Vector2.Distance(p.GetTruePosition(),candidate.GetTruePosition());if(d<distance){distance=d;best=candidate;}
        }
        return best;
    }
    [HideFromIl2Cpp]
    internal bool HandleOrbitKillClick(KillButton button,PlayerControl? requested=null)
    {
        if(MeetingRoaming())return false;
        if(BlocksGameClick())return true;
        var p=PlayerControl.LocalPlayer;if(!p)return false;
        var target=FreshKillTarget(p,requested?requested:button.currentTarget,true);
        var reason=KillBlockedReason(p,target,true);
        if(reason.Length>0){ExplainAction(reason);return true;}
        var cooldownBypass=KillCooldownOverride(p)||ReducedKillCooldownReady(p);
        if(!cooldownBypass&&!InvisiblePhantomKill(p)&&!OwnUnrestrictedTarget()&&!PersonalReachActive())
        {if(p.isKilling||!p.CanMove){ExplainAction(KillBlockedReason(p,target));return true;}return false;}
        if(!cooldownBypass&&(p.isKilling||!p.CanMove||killRequestPending)){ExplainAction("Kill: wait for the animation or host response.");return true;}
        if(p.isKilling||!p.CanMove||killRequestPending)
        {
            queuedKill=target!.PlayerId;queuedKillNet=target.NetId;queuedKillUntil=Time.unscaledTime+4;
            ExplainAction("Kill queued once. Waiting for the current animation/host response; the target must remain nearby.");return true;
        }
        SubmitOrbitKill(p,target!,button);return true;
    }
    [HideFromIl2Cpp]
    private void SubmitOrbitKill(PlayerControl player,PlayerControl target,KillButton button)
    {
        if(KillBlockedReason(player,target).Length>0)return;
        killRequestPending=true;killRequestPlayer=player;killRequestAt=Time.unscaledTime;
        try
        {
            var cooldownBypass=KillCooldownOverride(player);
            if(cooldownBypass){player.SetKillTimer(0);button.isCoolingDown=false;}button.SetTarget(target);
            // A real host can emit its own validated native kill directly.
            // Protected hits retain the normal request path and shield rules.
            if(cooldownBypass&&AmongUsClient.Instance.AmHost&&target.protectedByGuardianId<0)player.RpcMurderPlayer(target,true);
            else player.CmdCheckMurder(target);
        }
        catch(Exception ex){killRequestPending=false;FeatureError("Kill request",ex);}
    }
    private void UpdateKillRequests()
    {
        var p=PlayerControl.LocalPlayer;var hud=ExistingHud();
        if(!p||!SessionScope()||!p.Data||p.Data.IsDead||!(noKillCooldown||phantomKills||OwnUnrestrictedTarget())){queuedKill=null;killRequestPending=false;return;}
        if(hud&&hud.KillButton)
        {
            if(KillCooldownOverride(p)){hud.KillButton.isCoolingDown=false;hud.KillButton.SetCoolDown(0,1);}
            else if(noKillCooldown)
            {
                var total=GameManager.Instance?.LogicOptions?.GetKillCooldown()??22.5f;
                var reduction=LobbyKillReduction();
                var remaining=Mathf.Max(0,p.killTimer-reduction);hud.KillButton.SetCoolDown(remaining,Mathf.Max(.1f,total-reduction));
                hud.KillButton.isCoolingDown=remaining>.01f;
            }
        }
        if(killRequestPending&&Time.unscaledTime-killRequestAt>Mathf.Max(3,AmongUsClient.Instance.Ping/1000f*4))
        {killRequestPending=false;queuedKill=null;ExplainAction("Kill was not confirmed. The host/server may have rejected it. No kill or animation was forced.");}
        if(!queuedKill.HasValue||!hud||!hud.KillButton)return;
        if(Time.unscaledTime>queuedKillUntil){queuedKill=null;ExplainAction("Queued kill expired while waiting for the animation or host.");return;}
        if(killRequestPending||p.isKilling||!p.CanMove)return;
        var target=FindHostPlayer(queuedKill.Value);queuedKill=null;
        if(!target||target!.NetId!=queuedKillNet){ExplainAction("Queued kill cancelled: the selected target left or changed.");return;}
        var reason=KillBlockedReason(p,target);if(reason.Length>0){ExplainAction(reason);return;}
        SubmitOrbitKill(p,target,hud.KillButton);
    }
    [HideFromIl2Cpp]
    internal void OrbitKillResult(PlayerControl actor,PlayerControl target,MurderResultFlags flags)
    {
        if(actor!=PlayerControl.LocalPlayer)return;
        killRequestPending=false;
        if((flags&MurderResultFlags.FailedProtected)!=0)ExplainAction("Kill blocked: the target was protected.");
        else if((flags&MurderResultFlags.Succeeded)==0)ExplainAction("Kill rejected by native host/server validation.");
    }
}
[HarmonyPatch(typeof(KillButton),nameof(KillButton.DoClick))]
internal static class OrbitRapidKillClick
{private static bool Prefix(KillButton __instance)=>OrbitOverlay.Current?.HandleOrbitKillClick(__instance)!=true;}
[HarmonyPatch(typeof(KillButton),nameof(KillButton.CheckClick))]
internal static class OrbitRapidKillCheck
{private static bool Prefix(KillButton __instance,PlayerControl __0)=>OrbitOverlay.Current?.HandleOrbitKillClick(__instance,__0)!=true;}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.MurderPlayer))]
internal static class OrbitKillConfirmation
{private static void Postfix(PlayerControl __instance,PlayerControl __0,MurderResultFlags __1)=>OrbitOverlay.Current?.OrbitKillResult(__instance,__0,__1);}
