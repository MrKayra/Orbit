namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private readonly LevelSyncRules sessionLevelSync=new();
    private void MaintainSessionLevel()
    {
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        if(!SessionScope()||!player||!client||!client.AmConnected||player.Data==null)
        {sessionLevelSync.Reset();return;}
        var desired=selectedSessionLevel;
        if(!sessionLevelSync.Due(UnityEngine.Time.unscaledTime,client.GameId,player.NetId,desired,player.Data.PlayerLevel))return;
        try{player.RpcSetLevel(desired);}
        catch(Exception ex){FeatureError("Displayed Player Level",ex);}
    }
}
