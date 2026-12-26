using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    private bool TryNativeKick(PlayerControl? target,int expectedOwner,uint expectedNet,byte expectedPlayer,int expectedLobby,out string status,bool manualRequest=false,bool ban=true)
    {
        status="Kick cancelled / the host, lobby or target changed.";
        if(!manualRequest){status="Automatic player removals are disabled. Orbit only notifies.";return false;}
        ManualRemovalScope.Depth++;
        try
        {
            var client=AmongUsClient.Instance;var local=PlayerControl.LocalPlayer;
            if(!client||!client.AmConnected||client.GameId!=expectedLobby||!local||local.Data==null)return false;
            if(!target||target!.Data==null||target.Data.Disconnected||target.OwnerId!=expectedOwner||target.NetId!=expectedNet||target.PlayerId!=expectedPlayer)return false;
            if(target==local||target.OwnerId==client.ClientId)
            {status="You cannot remove your own character.";return false;}
            if(target.OwnerId==client.HostId)
            {status="You are not able to kick out the host of the lobby.";return false;}

            var entry=client.FindClientById(expectedOwner);
            var matching=entry!=null&&entry.Character==target&&client.GetClientIdFromCharacter(target)==expectedOwner;
            if(!matching)
            {status="This player is no longer eligible for kick.";return false;}

            bool shiftHeld=Input.GetKey(KeyCode.LeftShift);
            bool inMatch=ShipStatus.Instance!=null;
            bool preferHost=shiftHeld||(client.AmHost&&!inMatch);

            if(preferHost)
            {
                if(!client.AmHost){status="Only the host can remove players.";return false;}
                client.KickPlayer(expectedOwner,ban);
                status=ban?"Host ban requested.":"Host kick requested.";
                return true;
            }

            if(!inMatch)
            {status="The game must have started in order for this feature to work.";return false;}

            var batch=new OrbitBatchedMessage(expectedOwner);
            var writer=MessageWriter.Get(SendOption.None);
            writer.Write((ushort)0);
            writer.Write((byte)VentilationSystem.Operation.Enter);
            writer.Write((byte)0);
            batch.QueueUpdateSystem(PlayerControl.LocalPlayer,SystemTypes.Ventilation,writer);
            writer.Recycle();

            var writer2=MessageWriter.Get(SendOption.None);
            writer2.Write((ushort)1);
            writer2.Write((byte)VentilationSystem.Operation.BootImpostors);
            writer2.Write((byte)0);
            batch.QueueUpdateSystem(PlayerControl.LocalPlayer,SystemTypes.Ventilation,writer2);
            writer2.Recycle();
            batch.FinishBatch();

            status="Removal request sent.";
            return true;
        }
        catch(Exception ex){status="Kick failed / "+Clean(ex.Message,80);return false;}
        finally{ManualRemovalScope.Depth=Math.Max(0,ManualRemovalScope.Depth-1);}
    }
}
