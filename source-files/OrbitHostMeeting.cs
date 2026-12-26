using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private IntPtr hostOutcomeMeeting;
    private int hostOutcomeGame;
    private uint hostOutcomeTargetNetId;
    private byte? hostOutcomeTarget;
    private bool hostOutcomeSent;
    private byte? hostLeadTarget;
    private uint hostLeadNetId;
    private sealed record VoteAdjustment(uint NetId,int Delta);
    private readonly Dictionary<byte,VoteAdjustment> hostVoteChanges=new();
    private string hostOutcomeStatus="Queue adjustments; voting ends at its normal time.";
    private bool CanChooseHostOutcome()
    {
        var client=AmongUsClient.Instance;var meeting=MeetingHud.Instance;
        return HostMeetingRules.CanChoose(client&&(client.AmConnected||client.NetworkMode==NetworkModes.FreePlay),client&&(client.AmHost||client.NetworkMode==NetworkModes.FreePlay),client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay),
            meeting?(int)meeting.state:-1,failed,(bool)IntroCutscene.Instance,(bool)ExileController.Instance);
    }
    private void ClearHostMeetingChoice()
    {hostOutcomeMeeting=IntPtr.Zero;hostOutcomeGame=0;hostOutcomeTarget=null;hostOutcomeTargetNetId=0;hostOutcomeSent=false;hostLeadTarget=null;hostLeadNetId=0;hostVoteChanges.Clear();}
    private void MaintainHostMeetingChoice()
    {
        var meeting=MeetingHud.Instance;var client=AmongUsClient.Instance;
        if(!meeting||!client||!client.AmHost&&client.NetworkMode!=NetworkModes.FreePlay||!client.AmConnected&&client.NetworkMode!=NetworkModes.FreePlay){ClearHostMeetingChoice();return;}
        if(hostOutcomeMeeting!=meeting.Pointer||hostOutcomeGame!=client.GameId)
        {ClearHostMeetingChoice();hostOutcomeMeeting=meeting.Pointer;hostOutcomeGame=client.GameId;hostOutcomeStatus="Queue adjustments for this meeting.";}
    }
    [HideFromIl2Cpp]
    private void SelectHostOutcome(PlayerControl? target)
    {
        if(!CanChooseHostOutcome()){ExplainAction("Vote selection requires the actual host and an active voting meeting.");return;}
        MaintainHostMeetingChoice();
        hostOutcomeTarget=target?target!.PlayerId:null;hostOutcomeTargetNetId=target?target!.NetId:0;
        hostOutcomeStatus="Selected: "+(target?Clean(target!.Data.PlayerName,30):"Skip");
    }
    private void ChangeHostVotes(int amount)
    {
        if(!CanChooseHostOutcome()||hostOutcomeSent){ExplainAction("Vote editing requires the actual host and an active voting meeting.");return;}
        var id=hostOutcomeTarget??PlayerVoteArea.SkippedVote;
        var old=hostVoteChanges.GetValueOrDefault(id);
        var delta=Math.Clamp((old?.Delta??0)+amount,-30,30);
        if(delta==0)hostVoteChanges.Remove(id);else hostVoteChanges[id]=new VoteAdjustment(hostOutcomeTargetNetId,delta);
        hostOutcomeStatus="Queued adjustment: "+(delta>=0?"+":"")+delta+". Voting continues normally.";
    }
    [HideFromIl2Cpp]
    internal bool FinishAdjustedVoting(MeetingHud meeting)
    {
        if(!CanChooseHostOutcome()||hostOutcomeSent||!meeting||meeting!=MeetingHud.Instance)return false;
        MaintainHostMeetingChoice();
        if(hostVoteChanges.Count==0&&!hostLeadTarget.HasValue)return false;
        if(meeting.Pointer!=hostOutcomeMeeting||AmongUsClient.Instance.GameId!=hostOutcomeGame||meeting.playerStates==null)return false;
        var readiness=new List<(bool Dead,bool Voted)>();
        var original=new List<HostBallot>();var targets=new HashSet<byte>{PlayerVoteArea.SkippedVote};
        foreach(var row in meeting.playerStates)
        {
            if(!row)return false;
            readiness.Add((row.AmDead,row.DidVote));
            original.Add(new HostBallot(row.PlayerId.Value,row.VotedForId.Value));
            var info=GameData.Instance?.GetPlayerById(row.PlayerId.Value);
            if(!row.AmDead&&info!=null&&!info.IsDead&&!info.Disconnected)targets.Add(row.PlayerId.Value);
        }
        // Same completion condition as native CheckForEndVoting. Never mark
        // people voted or change the meeting timer to make this run earlier.
        if(!HostMeetingRules.Ready(readiness))return false;
        // Judge overrules are native exile overrides, not extra ordinary votes.
        // Let native CheckForEndVoting resolve its nonce/target/backfire path;
        // a queued ordinary vote edit must never erase a valid Judge decision.
        if(HasNativeJudgeOverrule(meeting))
        {hostOutcomeStatus="A Judge overrule takes priority; native voting completion is preserved.";return false;}
        var changes=new Dictionary<byte,int>();
        foreach(var pair in hostVoteChanges)
        {
            if(pair.Key==PlayerVoteArea.SkippedVote){changes[pair.Key]=pair.Value.Delta;continue;}
            var player=FindHostPlayer(pair.Key);
            if(player&&player!.NetId==pair.Value.NetId&&targets.Contains(pair.Key))changes[pair.Key]=pair.Value.Delta;
        }
        byte? lead=null;
        if(hostLeadTarget.HasValue)
        {
            var id=hostLeadTarget.Value;
            var skipped=id==PlayerVoteArea.SkippedVote;
            var player=skipped?null:FindHostPlayer(id);
            if(skipped||player&&player!.NetId==hostLeadNetId&&targets.Contains(id))lead=id;
        }
        if(changes.Count==0&&!lead.HasValue)return false;
        var local=PlayerControl.LocalPlayer;if(!local)return false;
        if(!HostMeetingRules.TryAdjust(original,changes,lead,local.PlayerId,targets,PlayerVoteArea.MissedVote,out var ballots,out var winner,out var tie))
        {hostOutcomeStatus="Adjustment exceeded the result packet limit; native votes used.";return false;}
        if(original.SequenceEqual(ballots))
        {hostOutcomeStatus="Selected target already wins; native votes left unchanged.";return false;}
        NetworkedPlayerInfo? exiled=null;
        if(!tie&&winner.HasValue&&winner.Value!=PlayerVoteArea.SkippedVote)
        {
            var player=FindHostPlayer(winner.Value);if(!player||player!.Data.IsDead)return false;
            exiled=player.Data;
        }
        var states=new Il2CppStructArray<MeetingHud.VoterState>(ballots.Length);
        for(var i=0;i<ballots.Length;i++)states[i]=new MeetingHud.VoterState{VoterId=ballots[i].Voter,VotedForId=ballots[i].Target};
        hostOutcomeSent=true;
        try
        {
            meeting.RpcVotingComplete(states,exiled!,tie,false,0);
            hostOutcomeStatus="Queued vote adjustments applied at normal voting completion.";
            return true;
        }
        catch(Exception ex){hostOutcomeSent=false;FeatureError("Host vote adjustments",ex);return false;}
    }


}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.CheckForEndVoting))]
internal static class ApplyQueuedHostVotes
{
    private static bool Prefix(MeetingHud __instance)=>OrbitOverlay.Current?.FinishAdjustedVoting(__instance)!=true;
}
