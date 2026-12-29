using Hazel;
using InnerNet;
using AmongUs.InnerNet.GameDataMessages;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private sealed record CameraViewer(byte Player,uint Net,int Owner,float LastSent);
    private readonly Dictionary<int,CameraViewer> restrictedCameraViewers=new();
    private IntPtr cameraShip;
    private int cameraGame;
    private float nextCameraScan,nextCameraError;
    private bool cameraCommsWasActive,cameraUnsupportedNotice;
    // Adapt Hydra's per-viewer state update, without changing host/global Comms.
    private void UpdateCameraPolicy()
    {
        if(Time.unscaledTime<nextCameraScan)return;nextCameraScan=Time.unscaledTime+.1f;
        try
        {
            var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
            if(!c||!ship||!c.AmConnected||!c.AmHost)
            {restrictedCameraViewers.Clear();cameraShip=IntPtr.Zero;cameraUnsupportedNotice=false;return;}
            if(cameraShip!=ship.Pointer||cameraGame!=c.GameId)
            {restrictedCameraViewers.Clear();cameraShip=ship.Pointer;cameraGame=c.GameId;cameraCommsWasActive=false;cameraUnsupportedNotice=false;}
            var supported=ship.TryCast<FungleShipStatus>()==null&&HasSystem(SystemTypes.Security)&&HasSystem(SystemTypes.Comms);
            var cameras=supported?ship.Systems[SystemTypes.Security].TryCast<SecurityCameraSystemType>():null;
            var comms=supported?ship.Systems[SystemTypes.Comms].TryCast<HudOverrideSystemType>():null;
            if(cameras==null||comms==null)
            {if(Opt(AdvancedFeature.DisableCams)&&!cameraUnsupportedNotice){cameraUnsupportedNotice=true;ExplainAction("Camera blocking: this map's camera/communications system is unsupported (including The Fungle).");}return;}
            var realComms=comms.IsActive;
            var repaired=cameraCommsWasActive&&!realComms||!realComms&&comms.IsDirty;
            cameraCommsWasActive=realComms;
            // Flush canonical repairs first, so they cannot overwrite the private state.
            if(repaired)c.SendAllStreamedObjects();
            var enabled=Opt(AdvancedFeature.DisableCams)&&c.IsGameStarted&&!MeetingHud.Instance&&!IntroCutscene.Instance&&!ExileController.Instance;
            var present=new HashSet<int>();
            foreach(var p in StableHostRoster())
            {
                if(!TargetedCameraRules.Eligible(p.OwnerId,c.HostId,c.ClientId,p==PlayerControl.LocalPlayer,p.Data.Disconnected))continue;
                present.Add(p.OwnerId);
                var watching=enabled&&cameras.PlayersUsing!=null&&cameras.PlayersUsing.Contains(p.PlayerId);
                var tracked=restrictedCameraViewers.TryGetValue(p.OwnerId,out var old)&&old!.Player==p.PlayerId&&old.Net==p.NetId;
                if(!tracked&&old!=null)restrictedCameraViewers.Remove(p.OwnerId);
                if(!watching)
                {
                    if(tracked){SendTargetedCameraState(p.OwnerId,realComms);restrictedCameraViewers.Remove(p.OwnerId);}continue;
                }
                if(realComms)continue;
                if(!tracked||repaired||Time.unscaledTime-old!.LastSent>=2)
                {SendTargetedCameraState(p.OwnerId,true);restrictedCameraViewers[p.OwnerId]=new CameraViewer(p.PlayerId,p.NetId,p.OwnerId,Time.unscaledTime);}
            }
            foreach(var owner in restrictedCameraViewers.Keys.Where(x=>!present.Contains(x)).ToArray())restrictedCameraViewers.Remove(owner);
        }
        catch(Exception ex){if(Time.unscaledTime>=nextCameraError){nextCameraError=Time.unscaledTime+5;FeatureError("Targeted camera blocking",ex);}}
    }
    [HideFromIl2Cpp]
    internal static void WriteTargetedCameraState(MessageWriter writer,int game,int recipient,uint shipNet,bool active)
    {
        writer.StartMessage(Tags.GameDataTo);writer.Write(game);writer.WritePacked(recipient);
        writer.StartMessage((byte)GameDataTypes.DataFlag);writer.WritePacked(shipNet);
        writer.StartMessage((byte)SystemTypes.Comms);writer.Write(active);writer.EndMessage();
        writer.EndMessage();writer.EndMessage();
    }
    private void SendTargetedCameraState(int recipient,bool active)
    {
        var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;
        if(!c||!c.AmHost||!c.AmConnected||!ship||recipient<0||recipient==c.HostId||recipient==c.ClientId)return;
        var writer=MessageWriter.Get(SendOption.Reliable);
        try{WriteTargetedCameraState(writer,c.GameId,recipient,ship.NetId,active);c.SendOrDisconnect(writer);}
        finally{writer.Recycle();}
    }
}
