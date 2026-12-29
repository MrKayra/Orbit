namespace OrbitMenu;

internal static class GameplayOverrideRules
{
    internal static bool Kill(bool enabled,bool ownPlayer,bool session,bool started,bool assigned,bool alive,bool killRole,bool intro,bool restoring)
        =>enabled&&ownPlayer&&session&&started&&assigned&&alive&&killRole&&!intro&&!restoring;
    internal static bool Sabotage(bool enabled,bool session,bool started,bool assigned,bool intro,bool meeting)
        =>enabled&&session&&started&&assigned&&!intro&&!meeting;
    internal static float CaptureDue(float now,float requested,float previous)
        =>float.IsFinite(now)&&float.IsFinite(requested)&&requested>0?now+requested:previous;
    internal static float RestoreTimer(float existing,float due,float now)
    {
        var current=float.IsFinite(existing)?Math.Max(0,existing):0;
        return float.IsFinite(due)&&float.IsFinite(now)&&due>=0?Math.Max(current,due-now):current;
    }
}
