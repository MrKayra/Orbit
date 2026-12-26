namespace OrbitMenu;
internal static class OrbitPeerRules
{
    internal const byte Rpc=240,Protocol=1;
    internal const uint Magic=0x4F524254;
    internal static bool Accept(int game,int expectedGame,int owner,int sender,int host,bool request,bool enabled,bool registered,bool nonceMatches,uint sequence,uint previous)
        =>game==expectedGame&&owner>=0&&(sender<0||sender==owner)&&(request?owner!=host&&enabled&&registered&&nonceMatches&&sequence>previous:owner==host);
    internal static int ModdedVersion(int version,bool enabled,int revision)=>enabled&&revision%50<25?version+25:version;
}
