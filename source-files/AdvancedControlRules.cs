using System.Globalization;
namespace OrbitMenu;
internal static class AdvancedControlRules
{
    internal static bool Level(string input,out uint level)=>uint.TryParse(input,NumberStyles.None,CultureInfo.InvariantCulture,out level);
    internal static bool Rescue(bool active,float remaining)=>active&&float.IsFinite(remaining)&&remaining>0&&remaining<=3;
    internal static (float Minus,float Counter,float Plus,float Crown,float Y,float Size) VoteLayout(float left,float width,float bottom)
    {
        var start=left+width*.55f;var end=left+width-Math.Min(.18f,width*.08f);var step=(end-start)/3;
        return (start,start+step,start+step*2,end,bottom+.16f,Math.Clamp(step*.8f,.05f,.26f));
    }
}
