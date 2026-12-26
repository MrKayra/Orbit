using Hazel;
using InnerNet;
using AmongUs.InnerNet.GameDataMessages;
using Il2CppInterop.Runtime.Attributes;

namespace OrbitMenu;

// Minimal GameDataTo batch writer.
internal sealed class OrbitBatchedMessage
{
    public readonly MessageWriter writer;
    public readonly int targetClientId;
    public int msgCount;

    public OrbitBatchedMessage(int targetClientId)
    {
        this.targetClientId = targetClientId;
        writer = MessageWriter.Get(SendOption.Reliable);
        writer.StartMessage(InnerNet.Tags.GameDataTo);
        writer.Write(AmongUsClient.Instance.GameId);
        writer.WritePacked(targetClientId);
    }

    public void QueueUpdateSystem(PlayerControl source, SystemTypes system, MessageWriter msg)
    {
        var ship = ShipStatus.Instance;
        if (!ship) return;
        writer.StartMessage((byte)GameDataTypes.RpcFlag);
        writer.WritePacked(ship.NetId);
        writer.Write((byte)RpcCalls.UpdateSystem);
        writer.Write((byte)system);
        writer.WriteNetObject(source);
        writer.Write(msg, false);
        writer.EndMessage();
        msgCount++;
    }

    [HideFromIl2Cpp]
    public void QueueSendChat(PlayerControl source,string message)
    {
        if(!source||source.Data==null||string.IsNullOrEmpty(message))return;
        writer.StartMessage((byte)GameDataTypes.RpcFlag);
        writer.WritePacked(source.NetId);
        writer.Write((byte)RpcCalls.SendChat);
        writer.Write(message);
        writer.EndMessage();
        msgCount++;
    }

    public void FinishBatch()
    {
        writer.EndMessage();
        if (msgCount > 0)
            AmongUsClient.Instance.SendOrDisconnect(writer);
        writer.Recycle();
    }
}
