namespace OrbitMenu;
internal static class ZoomProjectionRules
{
    internal static bool DuringGameplay(bool started,bool roleAssigned,bool introPresent)
        =>!introPresent&&(!started||roleAssigned);
    internal static int UiLayer(int uiOnlyMask)
    {for(var layer=0;layer<32;layer++)if((uiOnlyMask&(1<<layer))!=0)return layer;return -1;}
    internal static float WorldSize(float nativeSize,float zoom)
    {
        if(!float.IsFinite(nativeSize)||nativeSize<=0)return 3;
        return nativeSize/(float.IsFinite(zoom)?Math.Clamp(zoom,.02f,2):1);
    }
}
