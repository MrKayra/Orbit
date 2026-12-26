namespace OrbitMenu;
internal static class MeetingActionRules
{
    internal static bool CanKill(bool roaming,bool ownPlayer,bool alive,bool killRole,bool targetAlive,bool eligibleTarget,
        bool actorBusy,bool targetBusy,bool controlsBlocked,float cooldown,float distance,float range,bool wallBlocked)
        =>roaming&&ownPlayer&&alive&&killRole&&targetAlive&&eligibleTarget&&!actorBusy&&!targetBusy&&!controlsBlocked&&
        float.IsFinite(cooldown)&&cooldown<=.001f&&float.IsFinite(distance)&&float.IsFinite(range)&&range>0&&distance<=range&&!wallBlocked;
}
