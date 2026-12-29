namespace OrbitMenu;
internal static class OverlayRules
{
    // Screen UI depends on resolution and the user's UI setting, never world zoom.
    internal const float MinimumScale=.25f, MaximumScale=2f, MinimumZoom=.02f, MaximumZoom=2f;
    internal static float Scale(float width,float height,float preference) =>
        Math.Max(.05f,Math.Min(width/1120f,height/800f))*Math.Clamp(preference,MinimumScale,MaximumScale);
    internal static float ZoomFromSlider(float value) =>
        MinimumZoom*(float)Math.Pow(MaximumZoom/MinimumZoom,Math.Clamp(value,0,1));
    internal static float SliderFromZoom(float value) =>
        (float)(Math.Log(Math.Clamp(value,MinimumZoom,MaximumZoom)/MinimumZoom)/Math.Log(MaximumZoom/MinimumZoom));
    internal static float HudRatio(float currentWorldSize,float originalWorldSize) =>
        originalWorldSize>0?currentWorldSize/originalWorldSize:1;
    // Intersect a ray from screen center with an inset rectangle to retain its bearing.
    internal static (float X,float Y) EdgePoint(float x,float y,float width,float height,float insetX,float insetY)
    {
        var cx=width/2;var cy=height/2;var dx=x-cx;var dy=y-cy;
        var ex=Math.Max(1,cx-insetX);var ey=Math.Max(1,cy-insetY);
        var factor=Math.Max(Math.Abs(dx)/ex,Math.Abs(dy)/ey);
        if(factor<=1)return (x,y);
        return (cx+dx/factor,cy+dy/factor);
    }
}
