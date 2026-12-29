namespace OrbitMenu;
internal static class TargetedCameraRules
{
    internal static bool Eligible(int owner,int host,int local,bool own,bool disconnected)
        =>owner>=0&&owner!=host&&owner!=local&&!own&&!disconnected;
}
