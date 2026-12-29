namespace OrbitMenu;
// Native row coordinates, independent of the Orbit scale or world camera.
internal static class MeetingWidgetRules
{
    internal static (float Minus,float Counter,float Plus,float Crown,float Y,float Size) Layout(float left,float width,float bottom,float height)
    {
        var available=Math.Max(.1f,width*.42f);
        var size=Math.Clamp(Math.Min(available/4.7f,Math.Max(.1f,height*.32f)),.10f,.26f);
        var step=size*1.04f;var right=left+width-size*.65f;
        return(right-step*3,right-step*2,right-step,right,bottom+Math.Max(size*.58f,height*.18f),size);
    }
}
