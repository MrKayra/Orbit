namespace OrbitMenu;
internal static class PeopleInteractionRules
{
    internal static bool Enabled(bool connected,bool practice,bool mapLoaded)=>connected||practice&&mapLoaded;
}
