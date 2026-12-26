namespace OrbitMenu;

// Kept separate from Unity so label visibility and spacing can be checked offline.
internal static class NativeLabelRules
{
    internal static bool Visible(bool enabled,bool nameVisible,bool dead,bool showDead,bool disconnected)
        => enabled && nameVisible && (!dead || showDead) && !disconnected;

    internal static float FontRatio(bool meeting) => meeting ? .50f : .68f;

    internal static float AboveName(float nameHeight,bool meeting)
    {
        nameHeight=ValidHeight(nameHeight,.3f);
        return AboveName(nameHeight,nameHeight*FontRatio(meeting));
    }

    internal static float AboveName(float nameHeight,float roleHeight)
        => ValidHeight(nameHeight,.3f)*.5f+ValidHeight(roleHeight,.2f)*.5f+.02f;

    internal static float AboveGlyphBounds(float nameTop,float roleBottom,float nameHeight,float roleHeight)
    {
        var offset=nameTop-roleBottom+.02f;
        return float.IsNaN(offset)||float.IsInfinity(offset)?AboveName(nameHeight,roleHeight):offset;
    }

    private static float ValidHeight(float value,float fallback)
        => float.IsNaN(value)||float.IsInfinity(value)?fallback:Math.Max(.05f,value);
}
