namespace OrbitMenu;

// The same pure policy is exercised in the validation harness.
internal static class SessionPolicy
{
    internal static bool AllowsPresentation(bool hasSession,bool inMeeting,bool inMinigame)
        => hasSession && !inMeeting;

    internal static bool AllowsActions(bool hasSession,bool inMeeting,bool inMinigame,bool isAlive)
        => AllowsPresentation(hasSession,inMeeting,inMinigame) && !inMinigame && isAlive;

    internal static bool Allows(string networkMode, bool hasLocalPlayer, bool hasShip,
        bool isHost, int connectedClients, bool inMeeting, bool inMinigame, bool isAlive)
    {
        if (!AllowsActions(hasLocalPlayer,inMeeting,inMinigame,isAlive)) return false;
        if (networkMode == "FreePlay") return hasShip;
        // Local-player tools do not require hosting or being the only client.
        return (networkMode == "LocalGame" || networkMode == "OnlineGame") && connectedClients >= 1;
    }
}
