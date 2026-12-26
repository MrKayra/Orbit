namespace OrbitMenu;
internal static class KickAllRules
{
    internal static bool Ready(bool connected,bool loaded)=>connected&&loaded;
    internal static bool Removable(int targetId,int clientId)=>targetId>=0&&targetId!=clientId;
    internal static bool MatchesRole(bool impostorsOnly,bool knownImpostor)=>!impostorsOnly||knownImpostor;
    internal static bool Confirm(bool ready,int gameId,int expectedGame,int clientId,int expectedClient,float now,float expires)
        =>ready&&gameId==expectedGame&&clientId==expectedClient&&now<expires;
}
