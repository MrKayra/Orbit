namespace OrbitMenu;
internal static class RemoteMovementRules
{
    internal static bool Eligible(int owner,int self,int host,bool disconnected,bool dead)
        =>owner>=0&&owner!=self&&owner!=host&&!disconnected&&!dead;
    internal static bool ValidSpeed(float speed)=>float.IsFinite(speed)&&speed>=0&&speed<=5;
    internal static bool CanSendSpeed(bool connected,bool actualHost,bool localLobby,bool registeredHost)
        =>connected&&actualHost&&(localLobby||registeredHost);
    internal static bool TryDispatch(bool connected,bool actualHost,bool localLobby,bool registeredHost,Action send)
    {
        if(!CanSendSpeed(connected,actualHost,localLobby,registeredHost))return false;
        send();return true;
    }
}
