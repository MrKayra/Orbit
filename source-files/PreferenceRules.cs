namespace OrbitMenu;
internal static class PreferenceRules
{
    internal const float SaveDelay=.25f;
    internal static float Finite(float value,float min,float max,float fallback)
        =>float.IsNaN(value)||float.IsInfinity(value)?fallback:Math.Clamp(value,min,max);
}
