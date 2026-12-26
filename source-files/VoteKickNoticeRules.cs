namespace OrbitMenu;
internal static class VoteKickNoticeRules
{
    // Native VoteBanSystem uses zero-filled, fixed-length voter arrays.
    internal static bool RealVote(int source,int target)=>source>0&&target>0&&source!=target;
}
