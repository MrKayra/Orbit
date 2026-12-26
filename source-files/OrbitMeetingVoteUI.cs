namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool meetingVoteControls=true;
    private bool MeetingControlsReady()
    {
        if(failed||!meetingVoteControls||!ShipStatus.Instance||IntroCutscene.Instance)return false;
        var meeting=MeetingHud.Instance;if(!meeting||!meeting.gameObject.activeInHierarchy)return false;
        var local=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        return local&&local.Data!=null&&client&&(client.IsGameStarted||client.NetworkMode==NetworkModes.FreePlay);
    }
    private void QueueMeetingVote(byte id,uint netId,int step)
    {
        if(!CanChooseHostOutcome()||hostOutcomeSent)return;
        hostOutcomeTarget=id==PlayerVoteArea.SkippedVote?null:id;hostOutcomeTargetNetId=netId;
        var prior=hostVoteChanges.GetValueOrDefault(id);
        if(prior!=null&&prior.NetId!=netId)hostVoteChanges.Remove(id);
        ChangeHostVotes(step);
    }
}
