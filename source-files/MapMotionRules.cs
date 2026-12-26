namespace OrbitMenu;

internal static class MapMotionRules
{
    // Exponential interpolation has the same response at every frame rate and
    // never overshoots a stopped player. Large discontinuities are teleports.
    internal static float SmoothAlpha(float deltaTime)=>
        !float.IsFinite(deltaTime)||deltaTime<=0?0:1-(float)Math.Exp(-18*Math.Min(deltaTime,.25f));
    internal static bool ShouldSnap(float mapDistanceSquared,float mapScale)=>
        !float.IsFinite(mapDistanceSquared)||!float.IsFinite(mapScale)||mapScale<=0||
        mapDistanceSquared*mapScale*mapScale>36;
}
