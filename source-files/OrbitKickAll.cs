using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private readonly List<(int Owner,uint Net,byte Player)> kickAllTargets=new();
    private int kickAllGameId,kickAllClientId;
    private float kickAllConfirmUntil;
    private bool kickAllImpostorsOnly;

    private bool KickAllReady()
    {
        var client=AmongUsClient.Instance;var local=PlayerControl.LocalPlayer;
        return client&&KickAllRules.Ready(client.AmConnected,local&&local.Data!=null);
    }
    private void CancelKickAll(){kickAllTargets.Clear();kickAllConfirmUntil=0;}
    private void MaintainKickAll()
    {
        if(kickAllTargets.Count==0)return;
        var client=AmongUsClient.Instance;
        if(!client||!KickAllRules.Confirm(KickAllReady(),client.GameId,kickAllGameId,
            client.ClientId,kickAllClientId,Time.unscaledTime,kickAllConfirmUntil))CancelKickAll();
    }
    [HideFromIl2Cpp]
    private void PrepareKickAll(bool impostorsOnly=false)
    {
        CancelKickAll();
        if(!KickAllReady()){ExplainAction("Kick All: join a lobby with an active player first.");return;}
        var client=AmongUsClient.Instance;var players=StableHostRoster();
        kickAllImpostorsOnly=impostorsOnly;
        CancelKick();
        foreach(var player in players)
            if(player&&player.Data!=null&&!player.Data.Disconnected&&player!=PlayerControl.LocalPlayer&&
                KickAllRules.Removable(player.OwnerId,client.ClientId)&&KickAllRules.MatchesRole(impostorsOnly,player.Data.Role?.IsImpostor==true)&&
                !kickAllTargets.Any(target=>target.Owner==player.OwnerId))
                kickAllTargets.Add((player.OwnerId,player.NetId,player.PlayerId));
        if(kickAllTargets.Count==0){ExplainAction(impostorsOnly?"There are no other connected impostors known to your client.":"There are no other connected players to kick.");return;}
        kickAllGameId=client.GameId;kickAllClientId=client.ClientId;kickAllConfirmUntil=Time.unscaledTime+10;
    }
    [HideFromIl2Cpp]
    private void ConfirmKickAll()
    {
        var targets=kickAllTargets.ToArray();var client=AmongUsClient.Instance;
        var valid=targets.Length>0&&client&&KickAllRules.Confirm(KickAllReady(),client.GameId,kickAllGameId,
            client.ClientId,kickAllClientId,Time.unscaledTime,kickAllConfirmUntil);
        var expectedGame=kickAllGameId;var expectedClient=kickAllClientId;var impostorsOnly=kickAllImpostorsOnly;CancelKickAll();
        if(!valid){ExplainAction("Kick All cancelled / the lobby or confirmation changed.");return;}
        var sent=0;var skipped=0;
        foreach(var target in targets)
        {
            if(!KickAllReady()||client.GameId!=expectedGame||client.ClientId!=expectedClient)break;
            var player=FindHostPlayer(target.Player);
            if(impostorsOnly&&(!player||player!.Data?.Role?.IsImpostor!=true)){skipped++;continue;}
            if(TryNativeKick(player,target.Owner,target.Net,target.Player,expectedGame,out _,true))sent++;
            else skipped++;
        }
        ExplainAction($"{(impostorsOnly?"Kick All Impostors":"Kick All")}: {sent} request(s) sent using the original kick method; {skipped} skipped or rejected.");
    }
    private float KickAllPanel()
    {
        MaintainKickAll();var pending=kickAllTargets.Count>0;
        Card(0,pending?100:102);
        GUI.Label(new Rect(12,8,contentWidth-48,22),"Close your session",text);
        InfoButton(new Rect(contentWidth-32,8,20,20),"Kick All Players",
            "Kick All uses the original player-list kick method. Kick All Impostors uses the original kick method for connected players with a known impostor role, including dead impostors; your own character stays connected. Confirm within 10 seconds. Roles are checked again on confirmation.");
        var prior=GUI.enabled;
        try
        {
            GUI.enabled=prior&&KickAllReady();
            if(pending)
            {
                GUI.Label(new Rect(12,34,contentWidth-24,22),$"Send kicks for {kickAllTargets.Count} other {(kickAllImpostorsOnly?"impostor(s)":"player(s)")}?",small);
                if(Button(12,64,(contentWidth-32)/2,"Confirm kicks"))ConfirmKickAll();
                GUI.enabled=prior;
                if(Button((contentWidth+8)/2,64,(contentWidth-32)/2,"Cancel"))CancelKickAll();
            }
            else
            {
                if(Button(12,34,contentWidth-24,"Kick All Players"))PrepareKickAll();
                GUI.enabled=KickAllReady();
                if(Button(12,68,contentWidth-24,"Kick All Impostors"))PrepareKickAll(true);
            }
        }
        finally{GUI.enabled=prior;}
        return 112;
    }
}
