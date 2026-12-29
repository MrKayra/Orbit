namespace OrbitMenu;

internal static class HudLayoutRules
{
    internal static float PresentationZoom(float savedZoom,bool nativeMap,bool nativeChat)=>savedZoom;
    internal readonly record struct Slot(float X,float Y,float Diameter);
    // Pixel geometry is independent of the world camera's orthographic size.
    // Keep a compact right-hand cluster with at least one complete icon of room.
    internal static Slot Button(int index,float width,float height,float measuredDiameter,int visibleCount=9)
    {
        width=float.IsFinite(width)?Math.Max(width,1):1;
        height=float.IsFinite(height)?Math.Max(height,1):1;
        var diameter=float.IsFinite(measuredDiameter)&&measuredDiameter>0?measuredDiameter:height*.14f;
        var maximum=Math.Min(height*.18f,width*.18f);
        diameter=Math.Clamp(diameter,Math.Min(28,maximum),maximum);
        var margin=Math.Min(height,width)*.035f;
        var gap=diameter*.16f;
        var columns=Math.Clamp((int)Math.Floor((width*.52f-2*margin+gap)/(diameter+gap)),1,4);
        var rows=(Math.Clamp(visibleCount,1,9)+columns-1)/columns;
        var fit=(height*.45f-2*margin)/(rows+.16f*(rows-1));
        if(diameter>fit)
        {
            diameter=Math.Max(.1f,fit);gap=diameter*.16f;
            columns=Math.Clamp((int)Math.Floor((width*.52f-2*margin+gap)/(diameter+gap)),1,4);
        }
        var column=Math.Max(0,index)%columns;
        var row=Math.Max(0,index)/columns;
        return new Slot(width-margin-diameter/2-column*(diameter+gap),
            margin+diameter/2+row*(diameter+gap),diameter);
    }
    internal static bool IndependentUiCamera(bool hasUiCamera,bool sameCamera)=>hasUiCamera&&!sameCamera;
    internal static float HudScale(float zoom,bool independentUi)=>independentUi?1:1/Math.Clamp(zoom,.02f,2);
}
