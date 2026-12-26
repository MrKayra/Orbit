using Il2CppInterop.Runtime.Attributes;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool showVentOccupants,cleanVentsOnClick;
    private float nextVentNames,nextVentClean,nextVentError;
    private readonly VentCleaningRequest ventCleaningRequest=new();
    private VentilationSystem? cleaningSystem;
    private int cleaningVent=-1,cleaningGame;
    private float nextVentStateSweep;
    private uint cleaningPlayerNet;
    private sealed record VentLabel(Vent Vent,TextMeshPro Text,Material Material);
    private readonly Dictionary<IntPtr,VentLabel> ventLabels=new();
    private readonly HashSet<byte> staleMeetingVentPeople=new();
    private bool ventMeetingSeen;
    private bool shortcutVentCleaning;
    private void EjectNearbyVentByKey()
    {
        if(!SessionAllowed()){ExplainAction("Vent eject: load a round and close blocking screens first.");return;}
        if(cleaningVent>=0||Time.unscaledTime<nextVentClean){ExplainAction("Vent eject: wait for the current cleaning request to finish.");return;}
        var previous=cleanVentsOnClick;cleanVentsOnClick=true;
        try
        {
            Vent? selected=null;var closest=float.MaxValue;
            foreach(var vent in ShipStatus.Instance.AllVents)
                if(vent&&CleaningVentUsable(vent,out var distance)&&distance<closest){selected=vent;closest=distance;}
            if(!selected){ExplainAction("Vent eject: no nearby occupied vent is clear and usable.");return;}
            TryCleanClickedVent(selected,true);shortcutVentCleaning=cleaningVent>=0;
            ExplainAction(notice);
        }
        finally{cleanVentsOnClick=previous;}
    }
    [HideFromIl2Cpp]
    internal void ObserveNativeVentEntry(PlayerPhysics physics)
    {if(physics&&physics.myPlayer)staleMeetingVentPeople.Remove(physics.myPlayer.PlayerId);}
    [HideFromIl2Cpp]
    private VentilationSystem? VentSystem()
    {var ship=ShipStatus.Instance;return ship&&ship.Systems!=null&&ship.Systems.ContainsKey(SystemTypes.Ventilation)?ship.Systems[SystemTypes.Ventilation].TryCast<VentilationSystem>():null;}
    [HideFromIl2Cpp]
    internal bool CleaningVentUsable(Vent vent,out float distance)
    {
        distance=float.MaxValue;var p=PlayerControl.LocalPlayer;
        if(!cleanVentsOnClick||!SessionAllowed()||!p||!vent||p.inVent||p.walkingToVent||p.onLadder||p.inMovingPlat||p.isKilling||!p.CanMove)return false;
        var system=VentSystem();if(system==null||system.PlayersInsideVents==null||system.PlayersCleaningVents==null||vent.Id<0||vent.Id>255)return false;
        if(system.IsVentCurrentlyBeingCleaned(vent.Id))return false;
        var occupied=false;foreach(var pair in system.PlayersInsideVents)if(pair.Value==vent.Id){occupied=true;break;}
        if(!occupied)return false;
        var from=p.GetTruePosition();var to=(Vector2)vent.transform.position;distance=Vector2.Distance(from,to);
        return distance<=vent.UsableDistance&&!PhysicsHelpers.AnythingBetween(p.Collider,from,to,Constants.ShipOnlyMask,false);
    }
    [HideFromIl2Cpp]
    internal bool TryCleanClickedVent(Vent? vent,bool fromOverlay=false)
    {
        if(!cleanVentsOnClick||!vent)return false;
        if(!CleaningVentUsable(vent!,out _))return false;
        if(!fromOverlay&&BlocksGameClick()||Time.unscaledTime<nextVentClean||cleaningVent>=0)return true;
        var p=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;var system=VentSystem();if(!p||!client||system==null)return true;
        if(system.PlayersCleaningVents.ContainsKey(p.PlayerId))return true;
        try
        {
            if(MeetingHud.Instance)
            {
                if(!ventMeetingSeen){foreach(var player in StableHostRoster())if(player&&player.inVent)staleMeetingVentPeople.Add(player.PlayerId);ventMeetingSeen=true;}
            }
            else
            {
                ventMeetingSeen=false;
                foreach(var id in staleMeetingVentPeople.ToArray()){var player=FindHostPlayer(id);if(!player||!player!.inVent)staleMeetingVentPeople.Remove(id);}
                if(!SessionScope())staleMeetingVentPeople.Clear();
            }
            cleaningSystem=system;cleaningVent=vent!.Id;cleaningGame=client.GameId;cleaningPlayerNet=p.NetId;
            ventCleaningRequest.Begin(Time.unscaledTime);
            VentilationSystem.Update(VentilationSystem.Operation.StartCleaning,cleaningVent);
            nextVentClean=Time.unscaledTime+2;
            notice="Vent cleaning requested; waiting for the cleaning state and occupants to exit.";
        }
        catch(Exception ex){StopVentCleaning();FeatureError("Vent cleaning",ex);}
        return true;
    }
    private void StopVentCleaning()
    {
        var p=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;var prior=cleaningSystem;var id=cleaningVent;
        cleaningVent=-1;cleaningSystem=null;shortcutVentCleaning=false;
        if(id<0||prior==null||!p||!client||!ShipStatus.Instance)return;
        // Never release a different cleaning operation owned by a native task.
        var active=prior.PlayersCleaningVents!=null&&prior.PlayersCleaningVents.TryGetValue(p.PlayerId,out var vent)?(int?)vent:null;
        if(RepairAutomationRules.CanReleaseCleaning(cleaningGame,client.GameId,cleaningPlayerNet,p.NetId,prior.Pointer,VentSystem()?.Pointer??IntPtr.Zero,id,active))
            VentilationSystem.Update(VentilationSystem.Operation.StopCleaning,id);
    }
    private void UpdateVentTools()
    {
        try
        {
            MaintainVentCleaningRequest();
            MaintainVentOccupantState();
            if(!showVentOccupants||!SessionScope()||!ShipStatus.Instance||MeetingHud.Instance){ClearVentLabels();return;}
            if(Time.unscaledTime<nextVentNames)return;nextVentNames=Time.unscaledTime+.2f;
            RefreshVentLabels();
        }
        catch(Exception ex){ClearVentLabels();if(Time.unscaledTime>=nextVentError){nextVentError=Time.unscaledTime+5;FeatureError("Vent display",ex);}}
    }
    private void MaintainVentOccupantState()
    {
        var meeting=(bool)MeetingHud.Instance;
        if(!meeting)ventMeetingSeen=false;
        if(Time.unscaledTime<nextVentStateSweep)return;nextVentStateSweep=Time.unscaledTime+.5f;
        foreach(var id in staleMeetingVentPeople.ToArray())
        {
            var player=FindHostPlayer(id);
            if(!player||player!.Data==null||player.Data.Disconnected||player.Data.IsDead||!player.inVent)
                staleMeetingVentPeople.Remove(id);
        }
    }
    private void MaintainVentCleaningRequest()
    {
        if(cleaningVent<0)return;
        var player=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;var system=VentSystem();
        if(!cleanVentsOnClick&&!shortcutVentCleaning||!SessionScope()||MeetingHud.Instance||!player||!client||
            client.GameId!=cleaningGame||player.NetId!=cleaningPlayerNet||system==null||cleaningSystem==null||system.Pointer!=cleaningSystem.Pointer)
        {StopVentCleaning();return;}
        var cleaning=system.PlayersCleaningVents!=null&&system.PlayersCleaningVents.TryGetValue(player.PlayerId,out var active)&&active==cleaningVent;
        var occupied=false;
        if(system.PlayersInsideVents!=null)foreach(var entry in system.PlayersInsideVents)
        {
            if(entry.Value!=cleaningVent||staleMeetingVentPeople.Contains(entry.Key))continue;
            var occupant=FindHostPlayer(entry.Key);
            if(occupant&&occupant!.inVent){occupied=true;break;}
        }
        var progress=ventCleaningRequest.Observe(Time.unscaledTime,cleaning,occupied);
        if(progress==VentCleaningProgress.Waiting)return;
        StopVentCleaning();nextVentClean=Mathf.Max(nextVentClean,Time.unscaledTime+.5f);
        notice=progress==VentCleaningProgress.Complete?"Vent occupants exited; native cleaning released.":
            "Vent-ejection request timed out without a confirmed exit. The host/server may have rejected it.";
    }
    private void RefreshVentLabels()
    {
        var system=VentSystem();var p=PlayerControl.LocalPlayer;var source=p&&p.cosmetics?p.cosmetics.nameText:null;
        var vents=ShipStatus.Instance.AllVents;
        if(system?.PlayersInsideVents==null||!source||!source!.font||!source!.fontSharedMaterial||vents==null){ClearVentLabels();return;}
        var seen=new HashSet<IntPtr>();
        foreach(var vent in vents)
        {
            if(!vent)continue;var names=new List<(byte Id,string Text)>();
            foreach(var pair in system.PlayersInsideVents)
            {
                if(pair.Value!=vent.Id||staleMeetingVentPeople.Contains(pair.Key))continue;var person=FindHostPlayer(pair.Key);if(!person||person!.Data.IsDead||person.Data.Disconnected||!person.inVent)continue;
                var color=ReadableColor(person.Data.Color);var marker=rolesAboveHeads&&person.Data.Role?.IsImpostor==true?" <color=#FF4141>◆</color>":"";
                names.Add((pair.Key,"<color=#"+ColorUtility.ToHtmlStringRGB(color)+">"+Clean(person.Data.PlayerName,24)+"</color>"+marker));
            }
            if(names.Count==0)continue;seen.Add(vent.Pointer);
            if(!ventLabels.TryGetValue(vent.Pointer,out var label)||!label.Text)
            {
                var go=new GameObject("Orbit.VentOccupants"){hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};
                go.transform.SetParent(vent.transform,false);go.transform.localPosition=new Vector3(0,.55f,-.05f);
                var text=go.AddComponent<TextMeshPro>();var material=new Material(source.fontSharedMaterial){hideFlags=HideFlags.DontSave};
                label=new VentLabel(vent,text,material);ventLabels[vent.Pointer]=label;
                text.fontSharedMaterial=material;text.font=source.font;text.fontStyle=source.fontStyle;text.fontWeight=source.fontWeight;
                text.fontSize=source.fontSize*.8f;text.enableAutoSizing=false;text.enableWordWrapping=false;text.richText=true;
                text.alignment=TextAlignmentOptions.Center;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;
                text.outlineWidth=source.outlineWidth;text.rectTransform.sizeDelta=new Vector2(4,1.6f);
                text.sortingLayerID=source.sortingLayerID;text.sortingOrder=source.sortingOrder+1;text.isOrthographic=source.isOrthographic;
            }
            label.Text.text=string.Join("\n",names.OrderBy(n=>n.Id).Select(n=>n.Text));
            label.Text.color=Color.white;label.Text.gameObject.SetActive(vent.gameObject.activeInHierarchy);
        }
        foreach(var pair in ventLabels.ToArray())if(!seen.Contains(pair.Key)){DestroyVentLabel(pair.Value);ventLabels.Remove(pair.Key);}
    }
    [HideFromIl2Cpp]
    private static void DestroyVentLabel(VentLabel entry){if(entry.Text)Object.Destroy(entry.Text.gameObject);if(entry.Material)Object.Destroy(entry.Material);}
    private void ClearVentLabels(){foreach(var label in ventLabels.Values)DestroyVentLabel(label);ventLabels.Clear();}
    private readonly List<(Vent Vent,Rect Bounds)> ventClickTargets=new();
    private int ventClickFrame=-1;
    private void BuildVentClickTargets(float scale)
    {
        if(ventClickFrame==Time.frameCount)return;ventClickFrame=Time.frameCount;ventClickTargets.Clear();
        if(!cleanVentsOnClick||!SessionAllowed()||MeetingHud.Instance||Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen||!WorldProjection)return;
        var vents=ShipStatus.Instance?ShipStatus.Instance.AllVents:null;if(vents==null)return;
        foreach(var vent in vents)
        {
            if(!vent||!vent.myRend||!CleaningVentUsable(vent,out _))continue;
            var bounds=vent.myRend.bounds;var center=WorldProjection!.WorldToScreenPoint(bounds.center);if(center.z<0)continue;
            var lo=WorldProjection.WorldToScreenPoint(bounds.min);var hi=WorldProjection.WorldToScreenPoint(bounds.max);
            var width=Mathf.Max(18,Mathf.Abs(hi.x-lo.x)/scale);var height=Mathf.Max(18,Mathf.Abs(hi.y-lo.y)/scale);
            ventClickTargets.Add((vent,new Rect(center.x/scale-width/2,(Screen.height-center.y)/scale-height/2,width,height)));
        }
    }
    private bool VentOverlayBlocksPointer(Vector2 point)
    {BuildVentClickTargets(CurrentScale());foreach(var target in ventClickTargets)if(target.Bounds.Contains(point))return true;return false;}
    private void DrawVentClickZones(float scale)
    {
        BuildVentClickTargets(scale);
        foreach(var target in ventClickTargets)
            if(!OrbitOwnsPointer()&&GUI.Button(target.Bounds,"",GUIStyle.none)){TryCleanClickedVent(target.Vent,true);break;}
    }

}

[HarmonyPatch(typeof(PlayerPhysics),nameof(PlayerPhysics.CoEnterVent))]
internal static class FreshNativeVentOccupancy
{private static void Prefix(PlayerPhysics __instance)=>OrbitOverlay.Current?.ObserveNativeVentEntry(__instance);}
