namespace OrbitMenu;
internal sealed class LevelSyncRules
{
    private int attempts;
    private float nextSend;
    private uint desired,net;
    private int game;
    private bool tracking;
    internal int Attempts=>attempts;
    internal void Reset(){tracking=false;attempts=0;nextSend=0;}
    internal bool Due(float now,int gameId,uint netId,uint requested,uint observed)
    {
        if(!tracking||game!=gameId||net!=netId||desired!=requested)
        {tracking=true;game=gameId;net=netId;desired=requested;attempts=0;nextSend=now;}
        if(observed==requested){if(attempts>0)nextSend=Math.Min(nextSend,now+2);attempts=0;return false;}
        if(now<nextSend)return false;
        attempts++;var delay=attempts<=3?2:Math.Min(30,2*MathF.Pow(2,Math.Min(attempts-3,4)));
        nextSend=now+delay;return true;
    }
}
