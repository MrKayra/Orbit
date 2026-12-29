using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private float nextSpiritSend;
    private int spiritSendGame;
    private uint spiritSendPlayer;
    [HideFromIl2Cpp]
    private bool OwnSpiritSender()
    {
        var player=PlayerControl.LocalPlayer;var role=player?.Data?.Role;
        return SessionScope()&&player&&player!.AmOwner&&player.Data?.IsDead==true&&role&&role!.TryCast<SpiritGuideRole>();
    }
    private void ObserveSpiritSendSession()
    {
        var client=AmongUsClient.Instance;var player=PlayerControl.LocalPlayer;
        if(!client||!player)return;
        if(spiritSendGame!=client.GameId||spiritSendPlayer!=player.NetId)
        {spiritSendGame=client.GameId;spiritSendPlayer=player.NetId;nextSpiritSend=0;}
    }
    private float SpiritSendRemaining()
    {
        ObserveSpiritSendSession();
        return MessageThrottleRules.Remaining(nextSpiritSend,Time.unscaledTime);
    }
    [HideFromIl2Cpp]
    internal bool AllowSpiritMessage()
    {
        if(!OwnSpiritSender())return true;
        var remaining=SpiritSendRemaining();
        if(remaining>0)
        {notice="Influencer send limit / wait "+Mathf.CeilToInt(remaining)+" s. Extra clicks are not sent.";return false;}
        // Exact role option used by native SpiritGuideRole.SetCooldown (0x668).
        var manager=GameManager.Instance;
        var configured=manager&&manager.LogicOptions!=null?manager.LogicOptions.GetRoleFloat((FloatOptionNames)0x668):float.NaN;
        nextSpiritSend=Time.unscaledTime+MessageThrottleRules.Interval(configured);
        return true;
    }
}
[HarmonyPatch(typeof(ShipStatus),nameof(ShipStatus.SendSpiritGuideMessage))]
internal static class LimitOwnSpiritMessages
{
    private static bool Prefix()=>OrbitOverlay.Current?.AllowSpiritMessage()!=false;
}
