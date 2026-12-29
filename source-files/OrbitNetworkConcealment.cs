using HarmonyLib;
using Hazel;
using InnerNet;
using AmongUs.InnerNet.GameDataMessages;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool manualNetworkInvisible,networkConcealed,rawPhantomActive;
    private PlayerControl? concealedPlayer;
    private IntPtr concealedShip;
    private int concealedGame;
    private float silentPhantomUntil,nextConcealBroadcast;

    private static bool HostConcealmentAuthority()
    {
        var c=AmongUsClient.Instance;
        return c&&NetworkConcealRules.HasAuthority(c.AmHost,c.NetworkMode==NetworkModes.FreePlay);
    }

    private bool CanConcealPlayer()
    {
        var p=PlayerControl.LocalPlayer;
        return HostConcealmentAuthority()&&OwnRound(p)&&p.Data.IsDead==false&&!MeetingHud.Instance&&!ExileController.Instance&&
            !p.inVent&&!p.walkingToVent&&!p.onLadder&&!p.inMovingPlat&&!p.shapeshifting;
    }
    private static Vector2 ConcealedPosition()
        =>new(NetHelpers.XRange.max-.5f,NetHelpers.YRange.max-.5f);

    private void ToggleInvisibility()
    {
        if(manualNetworkInvisible)
        {manualNetworkInvisible=false;MaintainNetworkConcealment();ExplainAction("Invisibility disabled; your current position restored for everyone.");return;}
        var p=PlayerControl.LocalPlayer;
        if(!OwnRound(p)||p.Data.IsDead||MeetingHud.Instance||ExileController.Instance)
        {ExplainAction("Invisibility requires your living player in a loaded round outside a meeting.");return;}
        if(!HostConcealmentAuthority())
        {ExplainAction("Invisibility requires hosting this lobby. It was not enabled.");return;}
        if(Time.unscaledTime<nextInvisibilityKey)return;
        nextInvisibilityKey=Time.unscaledTime+.25f;
        manualNetworkInvisible=true;MaintainNetworkConcealment();
        ExplainAction("Invisibility enabled. Your role and local movement are preserved.");
    }
    private void MaintainNetworkConcealment()
    {
        try
        {
            var p=PlayerControl.LocalPlayer;var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
            if(!p||p.Data?.IsDead!=false){manualNetworkInvisible=false;silentPhantomUntil=0;rawPhantomActive=false;}
            if(!HostConcealmentAuthority()){manualNetworkInvisible=false;silentPhantomUntil=0;}
            if(rawPhantomActive&&p&&p.Data?.Role?.TryCast<PhantomRole>()==null)rawPhantomActive=false;
            if(!Opt(AdvancedFeature.NoPhantomAnimation))silentPhantomUntil=0;
            var wanted=(manualNetworkInvisible||Time.unscaledTime<silentPhantomUntil)&&CanConcealPlayer();
            if(concealedPlayer&&(concealedPlayer!=p||!ship||concealedShip!=ship.Pointer||!c||concealedGame!=c.GameId))
                ReleaseNetworkConcealment(false);
            if(!wanted){ReleaseNetworkConcealment(true);return;}
            if(!networkConcealed)
            {
                concealedPlayer=p;concealedShip=ship.Pointer;concealedGame=c.GameId;
                networkConcealed=true;nextConcealBroadcast=0;
                p.NetTransform.sendQueue?.Clear();
            }
            if(Time.unscaledTime>=nextConcealBroadcast)
            {
                BroadcastConcealPosition(p,ConcealedPosition(),true);
                nextConcealBroadcast=Time.unscaledTime+.25f;
            }
        }
        catch(Exception ex)
        {
            manualNetworkInvisible=false;silentPhantomUntil=0;
            try{ReleaseNetworkConcealment(true);}catch{networkConcealed=false;concealedPlayer=null;}
            FeatureError("Network invisibility",ex);
        }
    }
    [HideFromIl2Cpp]
    private static void BroadcastConcealPosition(PlayerControl player,Vector2 position,bool hidden)
    {
        var c=AmongUsClient.Instance;var transform=player.NetTransform;
        if(!c||!transform||c.NetworkMode==NetworkModes.FreePlay)return;
        if(hidden&&!c.AmHost)return;
        // Send the ordinary own-transform SnapTo shape, without applying the
        // remote position to our own Rigidbody or changing any role/team.
        transform.lastSequenceId=unchecked((ushort)(transform.lastSequenceId+1));
        var writer=c.StartRpcImmediately(transform.NetId,(byte)RpcCalls.SnapTo,SendOption.Reliable,-1);
        try{NetworkConcealWire.Snap(writer,position,transform.lastSequenceId);c.FinishRpcImmediately(writer);}
        catch{writer.Recycle();throw;}
        if(c.AmHost)
        {
            // FixedUpdate is suppressed during concealment, so it cannot mark
            // the transform dirty. Explicitly publish authoritative movement
            // state as well as the immediate snap, and keep native streaming
            // dirty so a later snapshot cannot reveal the real local position.
            transform.lastSequenceId=unchecked((ushort)(transform.lastSequenceId+1));
            var state=MessageWriter.Get(SendOption.Reliable);
            try
            {
                NetworkConcealWire.HostState(state,c.GameId,transform.NetId,transform.lastSequenceId,position);
                c.SendOrDisconnect(state);
            }
            finally{state.Recycle();}
        }
        transform.SetDirtyBit(2);
    }
    private void ReleaseNetworkConcealment(bool restore)
    {
        var p=concealedPlayer;var was=networkConcealed;
        networkConcealed=false;concealedPlayer=null;nextConcealBroadcast=0;
        var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
        if(was&&restore&&p&&p==PlayerControl.LocalPlayer&&p.NetTransform&&p.NetTransform.body&&
            c&&c.GameId==concealedGame&&ship&&ship.Pointer==concealedShip)
        {
            p.NetTransform.sendQueue?.Clear();
            var actual=p.NetTransform.body.position;
            p.NetTransform.lastPosSent=actual;
            BroadcastConcealPosition(p,actual,false);
        }
        concealedShip=IntPtr.Zero;concealedGame=0;
    }
    private void ResetNetworkConcealment()
    {
        manualNetworkInvisible=false;silentPhantomUntil=0;rawPhantomActive=false;
        ReleaseNetworkConcealment(true);
    }
    [HideFromIl2Cpp]
    internal bool ConcealsTransform(CustomNetworkTransform transform)
        =>networkConcealed&&transform&&concealedPlayer&&transform.myPlayer==concealedPlayer&&CanConcealPlayer();

    [HideFromIl2Cpp]
    internal bool SerializeConcealment(CustomNetworkTransform transform,MessageWriter writer,bool initial)
    {
        if(!ConcealsTransform(transform))return false;
        if(!initial)transform.lastSequenceId=unchecked((ushort)(transform.lastSequenceId+1));
        var position=ConcealedPosition();
        NetworkConcealWire.Movement(writer,initial,transform.lastSequenceId,position);
        transform.lastPosSent=position;transform.sendQueue?.Clear();
        return true;
    }
    [HideFromIl2Cpp]
    internal void BeginSilentPhantom(PlayerControl player)
    {
        if(!SkipOwnPhantomAnimation(player))return;
        var manager=RoleManager.Instance;
        var charge=manager&&manager.vanish_ChargeAnim&&manager.vanish_ChargeAnim.Clip?manager.vanish_ChargeAnim.Clip.length:1;
        var poof=manager&&manager.vanish_PoofAnim&&manager.vanish_PoofAnim.Clip?manager.vanish_PoofAnim.Clip.length:1;
        var ping=AmongUsClient.Instance?AmongUsClient.Instance.Ping/1000f:0;
        silentPhantomUntil=Time.unscaledTime+NetworkConcealRules.AnimationWindow(charge,poof,ping);
        MaintainNetworkConcealment();
    }
    [HideFromIl2Cpp]
    internal void EndSilentPhantom(PlayerControl player)
    {if(player==PlayerControl.LocalPlayer){silentPhantomUntil=0;MaintainNetworkConcealment();}}

    [HideFromIl2Cpp]
    internal bool RequestOwnPhantomVanish(PlayerControl player)
    {
        BeginSilentPhantom(player);
        var role=player?player.Data?.Role?.TryCast<PhantomRole>():null;
        if(!role||!OwnExtendedRole(role!,AdvancedFeature.PhantomCooldown))return false;
        // Pair raw native vanish/appear when the local cooldown override is
        // selected; do not submit a stale cooldown to CheckVanish.
        rawPhantomActive=true;
        player.SetRoleInvisibility(true,!SkipOwnPhantomAnimation(player),false);
        player.RpcVanish();player.HandleServerVanish();return true;
    }
    [HideFromIl2Cpp]
    internal bool RequestOwnPhantomAppear(PlayerControl player,ref bool animate)
    {
        if(SkipOwnPhantomAnimation(player))animate=false;
        if(!rawPhantomActive||player!=PlayerControl.LocalPlayer)return false;
        rawPhantomActive=false;player.HandleServerAppear(animate);player.RpcAppear(animate);return true;
    }
}

internal static class NetworkConcealWire
{
    internal static void HostState(MessageWriter writer,int game,uint net,ushort sequence,Vector2 position)
    {
        writer.StartMessage(Tags.GameData);writer.Write(game);
        writer.StartMessage((byte)GameDataTypes.DataFlag);writer.WritePacked(net);
        Movement(writer,false,sequence,position);
        writer.EndMessage();writer.EndMessage();
    }
    internal static void Snap(MessageWriter writer,Vector2 position,ushort sequence)
    {NetHelpers.WriteVector2(position,writer);writer.Write(sequence);}
    internal static void Movement(MessageWriter writer,bool initial,ushort sequence,Vector2 position)
    {
        writer.Write(sequence);
        if(!initial)writer.WritePacked(1);
        NetHelpers.WriteVector2(position,writer);
    }
}

[HarmonyPatch(typeof(CustomNetworkTransform),nameof(CustomNetworkTransform.FixedUpdate))]
internal static class OrbitConcealedMovement
{private static bool Prefix(CustomNetworkTransform __instance)=>OrbitOverlay.Current?.ConcealsTransform(__instance)!=true;}
[HarmonyPatch(typeof(CustomNetworkTransform),nameof(CustomNetworkTransform.Serialize))]
internal static class OrbitConcealedSerialization
{
    private static bool Prefix(CustomNetworkTransform __instance,MessageWriter __0,bool __1,ref bool __result)
    {if(OrbitOverlay.Current?.SerializeConcealment(__instance,__0,__1)!=true)return true;__result=true;return false;}
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CmdCheckVanish))]
internal static class OrbitSharedPhantomVanish
{private static bool Prefix(PlayerControl __instance)=>OrbitOverlay.Current?.RequestOwnPhantomVanish(__instance)!=true;}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.HandleServerVanish))]
internal static class OrbitSilentVanishConfirmation
{private static void Prefix(PlayerControl __instance)=>OrbitOverlay.Current?.BeginSilentPhantom(__instance);}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.CmdCheckAppear))]
internal static class OrbitSharedPhantomAppearance
{
    private static bool Prefix(PlayerControl __instance,ref bool __0)=>OrbitOverlay.Current?.RequestOwnPhantomAppear(__instance,ref __0)!=true;
    private static void Postfix(PlayerControl __instance)=>OrbitOverlay.Current?.EndSilentPhantom(__instance);
}
[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.RpcAppear))]
internal static class OrbitSharedPhantomAppearanceFlag
{private static void Prefix(PlayerControl __instance,ref bool __0){if(OrbitOverlay.Current?.SkipOwnPhantomAnimation(__instance)==true)__0=false;}}
