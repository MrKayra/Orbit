using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    private static float VoteControlsY(PlayerVoteArea row,bool skip,float preferred,float size,float bottom,float top)
    {
        var meeting=MeetingHud.Instance;
        var spreader=skip&&meeting&&meeting.SkippedVoting?meeting.SkippedVoting.GetComponent<VoteSpreader>():row.GetComponent<VoteSpreader>();
        if(!spreader||!meeting||!meeting.PlayerVotePrefab||!meeting.PlayerVotePrefab.sprite)return preferred;
        var prefab=meeting.PlayerVotePrefab;
        // Include the Judge badge above a crewmate marker, and the controls'
        // hit circles at their maximum hover size rather than only their glyphs.
        var scale=prefab.transform.localScale;
        if(scale.sqrMagnitude<=.0001f)scale=Vector3.one;
        var voteRadius=prefab.sprite.bounds.extents.y*Mathf.Abs(scale.y)*2f;
        return MeetingPreviewRules.ControlsY(preferred,size*.6f,spreader!.CounterY,voteRadius,bottom,top);
    }
}
