namespace OrbitMenu;
internal static class MeetingPreviewRules
{
    // Move only the controls. Ballot positions, scale and horizontal spacing
    // remain the same whether the control strip is enabled or disabled.
    internal static float ControlsY(float preferred,float controlsRadius,float voteY,float voteRadius,float bottom,float top)
    {
        if(!float.IsFinite(preferred)||!float.IsFinite(controlsRadius)||!float.IsFinite(voteY)||
            !float.IsFinite(voteRadius)||!float.IsFinite(bottom)||!float.IsFinite(top))return preferred;
        controlsRadius=Math.Max(0,controlsRadius);voteRadius=Math.Max(0,voteRadius);
        const float gap=.06f;
        if(preferred+controlsRadius<=voteY-voteRadius-gap||preferred-controlsRadius>=voteY+voteRadius+gap)return preferred;
        var above=voteY+voteRadius+gap+controlsRadius;
        if(above+controlsRadius<=top-.02f)return above;
        var below=voteY-voteRadius-gap-controlsRadius;
        if(below-controlsRadius>=bottom+.02f)return below;
        // A cramped row must not collapse votes to one point. Keep the controls
        // separated even if their strip extends beyond the background artwork.
        return above;
    }
}