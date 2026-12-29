using HarmonyLib;
using InnerNet;
using AmongUs.Data.Player;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    internal bool RedirectImmuneVote(MeetingHud meeting,PlayerId voter,ref PlayerId target)
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
        var voting=meeting&&meeting==MeetingHud.Instance&&meeting.state>MeetingHud.MeetingStates.Animating&&meeting.state<MeetingHud.MeetingStates.Results;
        if(!p||p.Data==null||!OrbitMeetingProtectionRules.Redirect(Opt(AdvancedFeature.VoteImmunity),c&&(c.AmHost||c.NetworkMode==NetworkModes.FreePlay),voting,!p.Data.IsDead,target.Value,p.PlayerId,PlayerVoteArea.SkippedVote))return false;
        var row=meeting.playerStates?.FirstOrDefault(r=>r&&r.PlayerId.Value==voter.Value);
        if(!row||row!.DidVote||row.AmDead)return false;
        // Redirect before native CastVote checks completion, including the last vote.
        target=new PlayerId(PlayerVoteArea.SkippedVote);return true;
    }
    internal bool ClearDisconnectPenalty(PlayerBanData data)
    {
        if(!Opt(AdvancedFeature.BypassPenalties)||data==null)return false;
        var hadPenalty=data.banPoints>0;data.banPoints=0;
        if(hadPenalty)notice="Local disconnect penalty cleared.";
        return true;
    }
}
[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.CastVote))]
internal static class OrbitImmuneMeetingVote
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MeetingHud __instance,PlayerId __0,ref PlayerId __1,out bool __state)=>__state=OrbitOverlay.Current?.RedirectImmuneVote(__instance,__0,ref __1)==true;
    private static void Postfix(bool __state)
    {
        var current=OrbitOverlay.Current;
        if(__state)current?.PublishOrbitNotice("A vote against you was changed to Skip.",OrbitNoticeKind.Protection,"VOTE IMMUNITY",5,"vote-immunity",.5f);
    }
}
[HarmonyPatch(typeof(PlayerBanData),nameof(PlayerBanData.BanMinutesLeft),MethodType.Getter)]
internal static class OrbitBypassDisconnectPenalty
{private static bool Prefix(PlayerBanData __instance,ref int __result){if(OrbitOverlay.Current?.ClearDisconnectPenalty(__instance)!=true)return true;__result=0;return false;}}
