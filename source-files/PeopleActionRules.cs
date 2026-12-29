namespace OrbitMenu;
internal static class PeopleActionRules
{
    // Manual requests validate identity/state, without an Orbit permission grant.
    internal static bool KickRequest(bool connected,bool loaded,bool sameLobby,bool sameIdentity,bool own,bool hostTarget,bool valid)
        =>connected&&loaded&&sameLobby&&sameIdentity&&!own&&!hostTarget&&valid;
    internal static bool RoleChoice(bool connected,bool supported,bool started)=>connected&&supported&&!started;
    internal static bool PracticeRemoval(bool practice,bool loaded,bool boundDummy,bool own,bool blocked)
        =>practice&&loaded&&boundDummy&&!own&&!blocked;
}
