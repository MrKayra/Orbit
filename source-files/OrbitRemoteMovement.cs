using AmongUs.GameOptions;
using AmongUs.InnerNet.GameDataMessages;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed record MovementTarget(byte Player,int Owner,uint Net,int Game,uint Manager);
    private MovementTarget? movementTarget;
    private float targetMovementSpeed=1,nextRemoteMovementRequest;
    private bool movementEditorJump;
    private string movementRequestStatus="";

    [HideFromIl2Cpp]
    private static bool MatchesMovementTarget(PlayerControl? player,MovementTarget target)
    {
        var c=AmongUsClient.Instance;var gm=GameManager.Instance;
        return player&&c&&gm&&player!.Data!=null&&!player.Data.Disconnected&&
            player.PlayerId==target.Player&&player.OwnerId==target.Owner&&player.NetId==target.Net&&
            c.GameId==target.Game&&gm.NetId==target.Manager;
    }
    [HideFromIl2Cpp]
    private void OpenPlayerMovement(PlayerControl player)
    {
        var c=AmongUsClient.Instance;var gm=GameManager.Instance;
        if(!c||!gm||!player||player.Data==null){ExplainAction("Player movement: game settings are not ready.");return;}
        if(movementTarget!=null&&MatchesMovementTarget(player,movementTarget)){movementTarget=null;return;}
        movementTarget=new(player.PlayerId,player.OwnerId,player.NetId,c.GameId,gm.NetId);
        targetMovementSpeed=Math.Clamp(gm.LogicOptions?.currentGameOptions?.GetFloat(FloatOptionNames.PlayerSpeedMod)??1,.25f,5);
        movementRequestStatus=CanSendPlayerSpeed()?"Select a speed or movement action. Updates are sent only to this player.":MovementAuthorityReason();
        editingRolePlayer=null;movementEditorJump=true;
    }
    [HideFromIl2Cpp]
    private float PlayerMovementEditor(PlayerControl player,float y)
    {
        if(movementEditorJump){pendingContentScroll=sectionYOffset+y;movementEditorJump=false;}
        GUI.Label(new Rect(3,y,contentWidth-110,24),"Movement for "+Clean(player.Data.PlayerName,28),sectionTitle);
        if(Button(contentWidth-95,y,95,"Close"))movementTarget=null;y+=34;
        targetMovementSpeed=DenseSlider(y,"Player Speed","Requires the actual host of a registered modded online lobby or a Local lobby. Other players do not need Orbit. The recipient's native speed is changed without editing your own options. Non-host updates are blocked because they caused server Hacking disconnects. Native settings synchronization can replace an applied speed.",targetMovementSpeed,.25f,5);y+=68;
        var old=GUI.enabled;
        try
        {
            var c=AmongUsClient.Instance;
            GUI.enabled=old&&CanSendPlayerSpeed()&&c&&RemoteMovementRules.Eligible(player.OwnerId,c.ClientId,c.HostId,player.Data.Disconnected,player.Data.IsDead);
            var width=(contentWidth-8)/2;
            if(HostButton(0,y,width,"Apply Speed"))RequestPlayerSpeed(player,targetMovementSpeed,false);
            if(HostButton(width+8,y,width,"Freeze Movement"))RequestPlayerSpeed(player,0,false);y+=36;
            if(HostButton(0,y,contentWidth-32,"Restore Speed"))RequestPlayerSpeed(player,0,true);
            InfoButton(new Rect(contentWidth-24,y+3,22,22),"Restore Speed","Requires hosting. Restore this player's speed from the current lobby settings. This changes movement speed only; it does not disable or restore other controls.");y+=36;
        }
        finally{GUI.enabled=old;}
        GUI.Label(new Rect(3,y,contentWidth-32,24),"Remote Noclip: Unavailable",text);
        InfoButton(new Rect(contentWidth-24,y,22,22),"Remote Noclip","The previous lobby death-message trick was removed after server Hacking disconnects. It did not provide in-round collision control. No working method to grant unmodified players remote noclip during matches has been verified.");y+=32;
        GUI.Label(new Rect(3,y,contentWidth-6,58),movementRequestStatus,muted);y+=62;
        GUI.Label(new Rect(3,y,contentWidth-6,44),"Living remote players only. Your player and the lobby host use their own movement settings.",small);
        return y+48;
    }
    [HideFromIl2Cpp]
    private static bool CanSendPlayerSpeed()
    {
        var c=AmongUsClient.Instance;
        return c&&RemoteMovementRules.CanSendSpeed(c.AmConnected,c.AmHost,c.NetworkMode==NetworkModes.LocalGame,c.AmModdedHost);
    }
    private static string MovementAuthorityReason()
    {
        var c=AmongUsClient.Instance;
        if(!c||!c.AmConnected)return "Join a lobby to view player movement controls.";
        if(!c.AmHost)return "Requires the lobby host. Non-host updates were rejected by the server and are blocked before sending.";
        return "Create a registered modded online lobby first. Enable Share Host Controls before creating it. A Local lobby also supports host movement settings.";
    }
    [HideFromIl2Cpp]
    private bool CanRequestPlayerMovement(PlayerControl player)
    {
        // The sender must own host authority. A peer grant or a correctly
        // formatted payload does not give a joining client that authority.
        if(!CanSendPlayerSpeed()){movementRequestStatus=MovementAuthorityReason();ExplainAction(movementRequestStatus);return false;}
        var c=AmongUsClient.Instance;
        if(movementTarget==null||!MatchesMovementTarget(player,movementTarget)||!c||!c.AmConnected||
           !RemoteMovementRules.Eligible(player.OwnerId,c.ClientId,c.HostId,player.Data.Disconnected,player.Data.IsDead))
        {ExplainAction("Movement request cancelled: select a connected living player other than yourself or the host.");return false;}
        if(Time.unscaledTime<nextRemoteMovementRequest)return false;
        nextRemoteMovementRequest=Time.unscaledTime+.5f;return true;
    }
    [HideFromIl2Cpp]
    private void RequestPlayerSpeed(PlayerControl player,float speed,bool restore)
    {
        if(!CanRequestPlayerMovement(player))return;
        try
        {
            var c=AmongUsClient.Instance;var gm=GameManager.Instance;var logic=gm.LogicOptions;
            if(logic==null||logic.currentGameOptions==null)throw new InvalidOperationException("Game options are not ready.");
            if(HideAndSeekMode()){ExplainAction("Player speed currently supports Classic mode. Hide and Seek uses different movement rules.");return;}
            var index=-1;
            for(int i=0;i<gm.LogicComponents.Count;i++)if(gm.LogicComponents[i]?.Pointer==logic.Pointer){index=i;break;}
            if(index<0||index>byte.MaxValue)throw new InvalidOperationException("The native options component was not found.");
            // Clone instead of mutating either the lobby snapshot or this client's own options.
            var factory=logic.gameOptionsFactory;
            var copy=factory.FromBytes(factory.ToBytes(logic.currentGameOptions,false));
            if(restore)speed=copy.GetFloat(FloatOptionNames.PlayerSpeedMod);
            else if(!RemoteMovementRules.ValidSpeed(speed))throw new ArgumentOutOfRangeException(nameof(speed));
            copy.SetFloat(FloatOptionNames.PlayerSpeedMod,speed);
            // Recheck at the dispatch boundary, before allocating a network
            // writer. Losing host authority while preparing a clone sends zero
            // packets, even if a stale UI action reaches this method.
            var sent=RemoteMovementRules.TryDispatch(c.AmConnected,c.AmHost,c.NetworkMode==NetworkModes.LocalGame,c.AmModdedHost,()=>
            {
                var writer=MessageWriter.Get(SendOption.Reliable);
                try
                {
                    RemoteMovementWire.Options(writer,c.GameId,player.OwnerId,gm.NetId,(byte)index,factory.ToBytes(copy,false));
                    c.SendOrDisconnect(writer);
                }
                finally{writer.Recycle();}
            });
            if(!sent){movementRequestStatus=MovementAuthorityReason();ExplainAction(movementRequestStatus);return;}
            movementRequestStatus=(restore?"Lobby speed restoration":speed==0?"Movement freeze":"Speed "+speed.ToString("0.00")+"×")+" requested for "+Clean(player.Data.PlayerName,28)+". Delivery/acceptance is not confirmed by the game.";
            ExplainAction(movementRequestStatus);
        }
        catch(Exception ex){movementRequestStatus="Movement update could not be sent: "+Clean(ex.Message,90);ExplainAction(movementRequestStatus);FeatureError("Player movement request",ex);}
    }
}

internal static class RemoteMovementWire
{
    internal static void Options(MessageWriter writer,int game,int recipient,uint manager,byte component,Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte> options)
    {
        writer.StartMessage(Tags.GameDataTo);writer.Write(game);writer.WritePacked(recipient);
        writer.StartMessage((byte)GameDataTypes.DataFlag);writer.WritePacked(manager);
        writer.StartMessage(component);writer.WriteBytesAndSize(options);writer.EndMessage();
        writer.EndMessage();writer.EndMessage();
    }
}
