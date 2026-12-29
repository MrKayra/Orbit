namespace OrbitMenu;

internal static class VisualEffectRules
{
    // Installed native task identifiers: chute 9 and garbage 10 share the hatch.
    internal static bool TaskMatches(int requested,int consoleTask)=>
        requested==consoleTask||requested==10&&consoleTask==9;
    internal static bool InRange(float distance,float usableDistance)=>
        float.IsFinite(distance)&&float.IsFinite(usableDistance)&&distance>=0&&
        distance<=Math.Max(usableDistance,1.25f)+.35f;
}
