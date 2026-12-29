using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    private static DummyBehaviour? PracticeDummy(PlayerControl? player)
    {if(!player)return null;return Resources.FindObjectsOfTypeAll<DummyBehaviour>().FirstOrDefault(d=>d&&d.myPlayer==player&&d.gameObject.scene==player!.gameObject.scene);}
    [HideFromIl2Cpp]
    private void PreparePracticeKick(PlayerControl target)
    {
        var c=AmongUsClient.Instance;var dummy=PracticeDummy(target);
        if(!PeopleActionRules.PracticeRemoval(c&&c.NetworkMode==NetworkModes.FreePlay,(bool)ShipStatus.Instance&&(bool)GameData.Instance&&(bool)PlayerControl.LocalPlayer&&target&&target.Data!=null&&target.gameObject.scene==ShipStatus.Instance.gameObject.scene,(bool)dummy,target==PlayerControl.LocalPlayer,(bool)MeetingHud.Instance||(bool)IntroCutscene.Instance))
        {ExplainAction("Practice kick: choose an actual dummy outside a meeting or intro. Your own player is preserved.");return;}
        kickClientId=target.OwnerId;kickNetId=target.NetId;kickPlayerId=target.PlayerId;kickLobbyId=c!.GameId;
        kickPracticeShip=ShipStatus.Instance.Pointer;kickConfirmUntil=Time.unscaledTime+10;practiceKickPending=true;
        hostToolStatus="Confirm removal of Practice dummy "+Clean(target.Data!.PlayerName,30)+". This removes only that local dummy.";
    }
    [HideFromIl2Cpp]
    private void ConfirmPracticeKick(PlayerControl? target)
    {
        var c=AmongUsClient.Instance;var ship=ShipStatus.Instance;var dummy=PracticeDummy(target);
        var identity=target&&target!.PlayerId==kickPlayerId&&target.OwnerId==kickClientId&&target.NetId==kickNetId&&c&&c.GameId==kickLobbyId&&ship&&ship.Pointer==kickPracticeShip&&target.gameObject.scene==ship.gameObject.scene&&Time.unscaledTime<kickConfirmUntil;
        if(!identity||!PeopleActionRules.PracticeRemoval(c&&c.NetworkMode==NetworkModes.FreePlay,(bool)ship&&(bool)GameData.Instance&&(bool)PlayerControl.LocalPlayer,(bool)dummy,target==PlayerControl.LocalPlayer,(bool)MeetingHud.Instance||(bool)IntroCutscene.Instance))
        {CancelKick();ExplainAction("Practice removal cancelled: the map, dummy or screen changed.");return;}
        CancelKick();
        try
        {
            var info=target!.Data;var actor=target.gameObject;var controller=dummy!.gameObject;
            foreach(var body in Resources.FindObjectsOfTypeAll<DeadBody>())if(body&&body.ParentId==target.PlayerId&&body.gameObject.scene==actor.scene)UnityEngine.Object.Destroy(body.gameObject);
            if(GameData.Instance)GameData.Instance.RemovePlayer(target.PlayerId);
            if(target.MyPhysics)c.RemoveNetObject(target.MyPhysics);if(target.NetTransform)c.RemoveNetObject(target.NetTransform);
            c.RemoveNetObject(target);if(info)c.RemoveNetObject(info);
            actor.SetActive(false);UnityEngine.Object.Destroy(actor);if(controller!=actor)UnityEngine.Object.Destroy(controller);if(info)UnityEngine.Object.Destroy(info.gameObject);
            if(GameData.Instance)GameData.Instance.RecomputeTaskCounts();
            ExplainAction("Practice dummy removed locally.");
        }
        catch(Exception ex){FeatureError("Practice dummy removal",ex);}
    }
}
