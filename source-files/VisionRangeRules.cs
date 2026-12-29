namespace OrbitMenu;
internal static class VisionRangeRules
{
    internal static float Radius(float minimum,float maximum,float multiplier,float lights,bool impostor)
    {
        if(!float.IsFinite(minimum)||!float.IsFinite(maximum)||!float.IsFinite(multiplier)||!float.IsFinite(lights)||minimum<0||maximum<minimum||multiplier<0)return 0;
        var radius=(impostor?maximum:minimum+(maximum-minimum)*Math.Clamp(lights,0,1))*multiplier;
        return float.IsFinite(radius)?radius:0;
    }
    internal static (float Width,float Height) ScreenRectangle(float radius,float nativeHalfHeight,float viewportHeight,float aspect)
    {
        if(!float.IsFinite(radius)||!float.IsFinite(nativeHalfHeight)||!float.IsFinite(viewportHeight)||!float.IsFinite(aspect)||radius<=0||nativeHalfHeight<=0||viewportHeight<=0||aspect<=0)return (0,0);
        // Approximate a screen-shaped footprint, limited by the lobby's sight radius.
        // Remote screen dimensions are unavailable, so use the local native aspect ratio.
        var height=viewportHeight*Math.Clamp(radius/nativeHalfHeight,0,1);var width=height*aspect;
        return float.IsFinite(width)&&float.IsFinite(height)?(width,height):(0,0);
    }
}
