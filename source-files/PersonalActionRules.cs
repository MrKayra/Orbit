namespace OrbitMenu;
internal enum SelfDeathRoute { Unavailable, Practice, Host, SharedHost }
internal static class PersonalActionRules
{
    internal static SelfDeathRoute SelfDeathAuthority(bool practice,bool host,bool grant)
        =>practice?SelfDeathRoute.Practice:host?SelfDeathRoute.Host:grant?SelfDeathRoute.SharedHost:SelfDeathRoute.Unavailable;
    internal static bool Comms(bool enabled,bool session,bool started,bool own,bool currentRole,bool intro,bool meeting,bool failed)
        =>enabled&&session&&started&&own&&currentRole&&!intro&&!meeting&&!failed;
    internal static bool SelfDeath(bool session,bool authority,bool started,bool normal,bool alive,bool connected,bool ready,bool blocked,bool busy)
        =>session&&authority&&started&&normal&&alive&&connected&&ready&&!blocked&&!busy;
}
