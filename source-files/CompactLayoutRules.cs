namespace OrbitMenu;
internal static class CompactLayoutRules
{
    internal static int PeopleColumns(float width)=>float.IsFinite(width)&&width>=736?3:float.IsFinite(width)&&width>=488?2:1;
    internal static int NameLimit(float width)=>Math.Clamp((int)((width-70)/8),10,32);
}
