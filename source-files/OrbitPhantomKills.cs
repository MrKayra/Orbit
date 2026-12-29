using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool phantomKills;
    private KillButton? phantomKillButton;
    private bool phantomButtonWasActive;

    [HideFromIl2Cpp]
    private bool InvisiblePhantomKill(PlayerControl player)
    {
        if(!phantomKills||failed||!player||player!=PlayerControl.LocalPlayer||!SessionScope()||
            player.Data?.IsDead!=false||player.Data.Disconnected||player.Data.Role?.CanUseKillButton!=true)return false;
        var client=AmongUsClient.Instance;var role=player.Data.Role.TryCast<PhantomRole>();
        return PhantomKillRules.Active(phantomKills,client&&client.AmHost&&client.IsGameStarted,role!=null,
            role!=null&&role.IsInvisible,role!=null&&role.IsFading,(bool)MeetingHud.Instance,(bool)IntroCutscene.Instance);
    }

    private void MaintainPhantomKillButton()
    {
        if(!phantomKills||failed||!Allowed||!ShipStatus.Instance||IntroCutscene.Instance){RestorePhantomKillButton();return;}
        var player=PlayerControl.LocalPlayer;
        if(!player||!player.roleAssigned||!InvisiblePhantomKill(player)){RestorePhantomKillButton();return;}
        var hud=ExistingHud();
        if(!player||!hud||!hud.KillButton||!InvisiblePhantomKill(player)||Minigame.Instance||
            MapBehaviour.Instance&&MapBehaviour.Instance.IsOpenStopped||hud.Chat&&hud.Chat.IsOpenOrOpening||
            hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy)
        {RestorePhantomKillButton();return;}
        try
        {
            var kill=hud.KillButton;
            if(phantomKillButton!=kill){RestorePhantomKillButton();phantomKillButton=kill;phantomButtonWasActive=kill.gameObject.activeSelf;}
            kill.gameObject.SetActive(true);kill.SetEnabled();
            kill.SetTarget(FreshKillTarget(player,kill.currentTarget,false));
            var options=GameManager.Instance?.LogicOptions;
            if(options!=null)kill.SetCoolDown(player.killTimer,Mathf.Max(.001f,options.GetKillCooldown()));
            // No visibility, role, network flags or cooldowns are changed here.
        }
        catch(Exception ex){phantomKills=false;RestorePhantomKillButton();FeatureError("Invisible Phantom kills",ex);}
    }

    private void RestorePhantomKillButton()
    {
        if(phantomKillButton)
        {
            var player=PlayerControl.LocalPlayer;var role=player?player.Data?.Role?.TryCast<PhantomRole>():null;
            if(role!=null&&role.IsInvisible)
            {phantomKillButton!.SetTarget(null);phantomKillButton.SetDisabled();phantomKillButton.gameObject.SetActive(phantomButtonWasActive);}
        }
        phantomKillButton=null;
    }
}
