namespace OrbitMenu;
internal static class MessageThrottleRules
{
    internal static float Interval(float configured)=>float.IsFinite(configured)&&configured>=0?Math.Max(5,configured):30;
    internal static float Remaining(float next,float now)=>float.IsFinite(next)&&float.IsFinite(now)?Math.Max(0,next-now):30;
}
