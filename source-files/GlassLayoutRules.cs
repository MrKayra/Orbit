namespace OrbitMenu;

internal static class GlassLayoutRules
{
    internal const float ColumnGap=16,ColumnThreshold=620,SectionHeader=42,SectionInset=10;
    internal static bool Columns(float width)=>float.IsFinite(width)&&width>=ColumnThreshold;
    internal static float ColumnWidth(float width)=>Columns(width)?(width-ColumnGap)*.5f:width;
    internal static float SectionHeight(float body,bool open)=>SectionHeader+(open?body+SectionInset*2:0);
    internal static float SearchWidth(float panelWidth,float contentLeft)=>Math.Max(150,panelWidth-contentLeft-72);
    internal static (float X,float Y,float Width,float Height) Crop(float x,float y,float width,float height,float screenWidth,float screenHeight)
    {
        if(screenWidth<=0||screenHeight<=0||!float.IsFinite(screenWidth)||!float.IsFinite(screenHeight))return (0,0,1,1);
        var u=Math.Clamp(x/screenWidth,0,1);var v=Math.Clamp(1-(y+height)/screenHeight,0,1);
        return (u,v,Math.Clamp(width/screenWidth,0,1-u),Math.Clamp(height/screenHeight,0,1-v));
    }
    // CopyTexture uses integer texels. Match the physical GUI rectangle exactly;
    // neither camera projection nor the world zoom belongs in this calculation.
    internal static (int X,int Y,int Width,int Height) PixelCrop(float x,float y,float width,float height,int screenWidth,int screenHeight)
    {
        var left=Math.Clamp((int)MathF.Round(x),0,Math.Max(0,screenWidth-1));
        var top=Math.Clamp((int)MathF.Round(y),0,Math.Max(0,screenHeight-1));
        var right=Math.Clamp((int)MathF.Round(x+width),left+1,Math.Max(left+1,screenWidth));
        var bottom=Math.Clamp((int)MathF.Round(y+height),top+1,Math.Max(top+1,screenHeight));
        return (left,screenHeight-bottom,right-left,bottom-top);
    }
}
