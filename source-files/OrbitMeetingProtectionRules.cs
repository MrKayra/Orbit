namespace OrbitMenu;
internal static class OrbitMeetingProtectionRules
{
    internal static bool Redirect(bool enabled,bool authority,bool voting,bool alive,byte target,byte local,byte skip)
        =>enabled&&authority&&voting&&alive&&target==local&&target!=skip;
}
