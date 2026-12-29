using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using TMPro;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool wheelZoom=true,mapMarkers=true,sabotageMapMarkers=true,mapNames=true,seeGhosts,sabotageInsteadOfMap;
    private string mapRoleFilter="*";
    private sealed record NativeMapMarker(GameObject Root,SpriteRenderer Dot,TextMeshPro? Name,Material BodyMaterial,Material? FontMaterial)
    {
        internal Color Color=Color.clear;
        internal bool PositionReady;
        internal Vector3 Position;
    }
    private readonly Dictionary<byte,NativeMapMarker> nativeMapMarkers=new();
    private readonly List<byte> staleMapMarkers=new(64);
    private readonly Dictionary<IntPtr,(PlayerControl Player,bool Visible,bool ViewerDead,bool NameVisible)> ghostVisibility=new();
    private readonly List<IntPtr> staleGhosts=new(64);
    private IntPtr markerMap;
    private IntPtr markerShip;
    private Vector3 nativeMapOrigin;
    private bool mapOriginReady;
    private float markerScale,markerMirror;
    private string parsedMapRoleFilter="";
    private readonly HashSet<AmongUs.GameOptions.RoleTypes> selectedMapRoles=new();
    private bool mapOverlayFailed;
    private float mapRetryAt,nextMapWarning;

    private void HandleWheelZoom()
    {
        if(!wheelZoom||!ViewAllowed()||ActiveNativeMenuCamera()||Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen)return;
        var hud=ExistingHud();
        if(hud&&(hud.Chat&&hud.Chat.IsOpenOrOpening||hud.GameMenu&&hud.GameMenu.gameObject.activeInHierarchy))return;
        if(recordingKey>=0||Open&&(focusedInput>=0||dragging||resizeEdges!=0))return;
        var scale=CurrentScale();var pos=Input.mousePosition;
        var pointer=new Vector2(pos.x/scale,(Screen.height-pos.y)/scale);
        if(Open&&(panel.Contains(pointer)||infoMessage.Length>0&&infoPopup.Contains(pointer)))return;
        var delta=Input.mouseScrollDelta.y;
        if(Mathf.Abs(delta)>.0001f)zoom=MapRoleRules.WheelZoom(zoom,delta);
    }
    private float MapPanel()=>FeatureCards(("mapsettings","Map Markers",MapSettings),("mapfilter","Role Filter",MapFilters));
    private float MapSettings()
    {
        mapMarkers=Toggle(0,"Show Players on Map","Show filtered player dots and names on the game's own map. Markers smoothly follow live player positions, snapping immediately after a teleport. Roles are the information this client knows.",mapMarkers);
        sabotageMapMarkers=Toggle(42,"Show Players on Sabotage Map","Use the same role filter on the native sabotage map.",sabotageMapMarkers);
        mapNames=Toggle(84,"Show Map Names","Add compact native name labels to player dots. Dead markers show a cross and a muted color.",mapNames);
        showDead=Toggle(126,"Include Dead Players","Include dead players in native map markers, player arrows, the Players list and role labels. Show Ghosts in Display reveals their characters separately.",showDead);
        sabotageInsteadOfMap=Toggle(168,"Open Sabotage Map","The game's normal map button opens the sabotage view with any role. Your role stays unchanged. Turn this off to restore the normal map; ship requests still depend on native host validation.",sabotageInsteadOfMap);
        if(HalfButton(0,216,"Open mini-map"))OpenNativeMap(false);
        if(HalfButton(1,216,"Open sabotage map"))OpenNativeMap(true);
        return 252;
    }
    private float MapFilters()
    {
        Card(0,49);GUI.Label(new Rect(13,12,contentWidth-65,23),mapRoleFilter=="*"?"Role Filter: All Roles":"Role Filter: Selected Roles",text);
        InfoButton(new Rect(contentWidth-35,12,21,21),"Role Filter","Everyone is the default. Choose a role to switch to a specific selection, then select as many roles as you want. Everyone restores the full roster; None hides all markers. Selections save automatically.");
        if(HalfButton(0,54,"Everyone",mapRoleFilter=="*"))mapRoleFilter="*";
        if(HalfButton(1,54,"None",mapRoleFilter.Length==0))mapRoleFilter="";
        var names=Enum.GetNames<AmongUs.GameOptions.RoleTypes>();var y=94f;
        foreach(var role in names)
        {
            var selected=mapRoleFilter!="*"&&MapRoleRules.Includes(mapRoleFilter,role,false,true);
            var count=0;foreach(var entry in crew)if((showDead||!entry.Dead)&&entry.Player.Data?.Role?.Role.ToString()==role)count++;
            Card(y,38);GUI.Label(new Rect(13,y+10,contentWidth-126,21),Pretty(role)+" ("+count+")",text);
            if(Button(contentWidth-102,y+5,89,selected?"Selected":"Select",selected))mapRoleFilter=MapRoleRules.Toggle(mapRoleFilter,role,names);
            y+=44;
        }
        return y+8;
    }
    [HideFromIl2Cpp]
    internal bool ReplaceNormalMap()=>sabotageInsteadOfMap&&SessionScope()&&!MeetingHud.Instance&&!Minigame.Instance&&(bool)ShipStatus.Instance;
    [HideFromIl2Cpp]
    internal void CaptureNativeMapOrigin(MapBehaviour map)
    {
        // HerePoint is written by native FixedUpdate. Sampling its calibration in
        // the same phase prevents the local player's later movement shifting the
        // entire roster between physics ticks. Keep that origin fixed while open.
        if(Time.unscaledTime<mapRetryAt)return;
        try
        {
            var ship=ShipStatus.Instance;var local=PlayerControl.LocalPlayer;
            if(!SessionScope()||!map||!ship||!map.IsOpen||!map.HerePoint||!local)
            {mapOriginReady=false;return;}
            var scale=Mathf.Max(.001f,Mathf.Abs(ship.MapScale));var mirror=ship.transform.localScale.x<0?-1f:1f;
            if(markerMap!=map.Pointer||markerShip!=ship.Pointer||markerScale!=scale||markerMirror!=mirror)
            {ClearNativeMapMarkers();markerMap=map.Pointer;markerShip=ship.Pointer;markerScale=scale;markerMirror=mirror;}
            if(mapOriginReady)return;
            var localPosition=local.GetTruePosition();var here=map.HerePoint.transform.localPosition;
            // During a meeting native maps may use the saved pre-meeting point.
            // Those maps use the game's normal world/MapScale origin convention.
            nativeMapOrigin=MeetingHud.Instance?Vector3.zero:here-new Vector3(localPosition.x/scale*mirror,localPosition.y/scale,0);
            nativeMapOrigin.z=here.z-.05f;mapOriginReady=true;
        }
        catch(Exception ex)
        {
            mapOriginReady=false;mapRetryAt=Time.unscaledTime+2;
            if(Time.unscaledTime>=nextMapWarning){nextMapWarning=Time.unscaledTime+10;FeatureError("Map calibration",ex);}
        }
    }
    private void OpenNativeMap(bool sabotage)
    {
        try
        {
            var hud=ExistingHud();if(!hud||!SessionScope()||MeetingBlocksFeatures()||Minigame.Instance){ExplainAction("Map: wait for the loaded round and close the meeting.");return;}
            hud.InitMap();var map=MapBehaviour.Instance;if(!map)return;
            map.Show(new MapOptions{Mode=sabotage?MapOptions.Modes.Sabotage:MapOptions.Modes.Normal,AllowMovementWhileMapOpen=true,ShowLivePlayerPosition=true,IncludeDeadBodies=showDead});
            Open=false;DismissInfo();notice=sabotage?"Sabotage map opened. Use Ship for role-free requests.":"Mini-map opened.";
        }
        catch(Exception ex){FeatureError("Open map",ex);}
    }
    [HideFromIl2Cpp]
    private void UpdateNativeMapMarkers()
    {
        if(Time.unscaledTime<mapRetryAt)return;
        try
        {
            var map=MapBehaviour.Instance;var ship=ShipStatus.Instance;
            if(!SessionScope()||!map||!ship||!map.IsOpen||!map.HerePoint||MeetingBlocksFeatures())
            {HideNativeMapMarkers();return;}
            var sabotage=map.infectedOverlay&&map.infectedOverlay.gameObject.activeInHierarchy;
            if(!(sabotage?sabotageMapMarkers:mapMarkers)){HideNativeMapMarkers();return;}
            if(markerMap!=map.Pointer||markerShip!=ship.Pointer||!mapOriginReady){HideNativeMapMarkers();return;}
            if(parsedMapRoleFilter!=mapRoleFilter)
            {
                parsedMapRoleFilter=mapRoleFilter;selectedMapRoles.Clear();
                foreach(var token in mapRoleFilter.Split('|'))if(Enum.TryParse<AmongUs.GameOptions.RoleTypes>(token,out var role))selectedMapRoles.Add(role);
            }
            var template=map.HerePoint;var local=PlayerControl.LocalPlayer;
            var scale=markerScale;var mirror=markerMirror;
            staleMapMarkers.Clear();staleMapMarkers.AddRange(nativeMapMarkers.Keys);
            foreach(var entry in crew)
            {
                var player=entry.Player;var data=player?player.Data:null;
                if(!player||data==null||data.Disconnected||player==local||HideOtherGhost(player)||data.IsDead&&!showDead||mapRoleFilter!="*"&&(data.Role==null||!selectedMapRoles.Contains(data.Role.Role)))continue;
                staleMapMarkers.Remove(entry.Id);
                if(!nativeMapMarkers.TryGetValue(entry.Id,out var marker))
                {
                    var root=new GameObject("Orbit map / "+entry.Id);root.layer=template.gameObject.layer;root.transform.SetParent(template.transform.parent,false);
                    var dot=root.AddComponent<SpriteRenderer>();dot.sprite=template.sprite;
                    var bodyMaterial=new Material(template.sharedMaterial){hideFlags=HideFlags.DontSave};dot.sharedMaterial=bodyMaterial;
                    dot.sortingLayerID=template.sortingLayerID;dot.sortingOrder=template.sortingOrder+2;
                    root.transform.localScale=template.transform.localScale*.82f;
                    TextMeshPro? name=null;Material? fontMaterial=null;var source=local.cosmetics?local.cosmetics.nameText:null;
                    if(source)
                    {
                        var label=Object.Instantiate(source!.gameObject,root.transform);label.name="Orbit map name";label.layer=root.layer;
                        // The copied native name has no gameplay components; it is a presentation child.
                        name=label.GetComponent<TextMeshPro>();if(name)
                        {
                            fontMaterial=new Material(source.fontSharedMaterial){hideFlags=HideFlags.DontSave};name!.fontSharedMaterial=fontMaterial;
                            name.richText=false;name.enableWordWrapping=false;name.enableAutoSizing=false;name.fontSize=1.6f;name.alignment=TextAlignmentOptions.Center;
                            name.sortingLayerID=template.sortingLayerID;name.sortingOrder=template.sortingOrder+3;
                            name.rectTransform.anchorMin=name.rectTransform.anchorMax=name.rectTransform.pivot=new Vector2(.5f,.5f);
                            name.rectTransform.sizeDelta=new Vector2(5,.5f);name.transform.localPosition=new Vector3(0,.34f,-.05f);name.transform.localScale=Vector3.one;
                        }
                    }
                    marker=new NativeMapMarker(root,dot,name,bodyMaterial,fontMaterial);nativeMapMarkers.Add(entry.Id,marker);
                }
                var position=player.GetTruePosition();
                var target=new Vector3(position.x/scale*mirror+nativeMapOrigin.x,position.y/scale+nativeMapOrigin.y,nativeMapOrigin.z);
                if(!marker.Root.activeSelf){marker.PositionReady=false;marker.Root.SetActive(true);}
                if(!marker.PositionReady||MapMotionRules.ShouldSnap((marker.Position-target).sqrMagnitude,scale))marker.Position=target;
                else marker.Position=Vector3.Lerp(marker.Position,target,MapMotionRules.SmoothAlpha(Time.unscaledDeltaTime));
                marker.PositionReady=true;marker.Root.transform.localPosition=marker.Position;
                var color=data.IsDead?new Color(.60f,.65f,.73f):entry.Color;
                if(marker.Color!=color){PlayerMaterial.SetColors(color,marker.BodyMaterial);marker.Color=color;}
                marker.Dot.color=data.IsDead?new Color(1,1,1,.8f):Color.white;
                if(marker.Name){marker.Name!.gameObject.SetActive(mapNames);marker.Name.text=(data.IsDead?"× ":"")+Clean(entry.Name,15);marker.Name.color=data.IsDead?new Color(.75f,.78f,.83f):Color.white;}
            }
            foreach(var id in staleMapMarkers){DestroyMapMarker(nativeMapMarkers[id]);nativeMapMarkers.Remove(id);}
            mapOverlayFailed=false;
        }
        catch(Exception ex)
        {ClearNativeMapMarkers();mapRetryAt=Time.unscaledTime+2;if(!mapOverlayFailed||Time.unscaledTime>=nextMapWarning){mapOverlayFailed=true;nextMapWarning=Time.unscaledTime+10;FeatureError("Map Markers",ex);}}
    }
    private void HideNativeMapMarkers(){foreach(var marker in nativeMapMarkers.Values)if(marker.Root){marker.Root.SetActive(false);marker.PositionReady=false;}if(!MapBehaviour.Instance||!MapBehaviour.Instance.IsOpen)mapOriginReady=false;}
    [HideFromIl2Cpp]
    private static void DestroyMapMarker(NativeMapMarker marker)
    {if(marker.Root){marker.Root.SetActive(false);Object.Destroy(marker.Root);}if(marker.BodyMaterial)Object.Destroy(marker.BodyMaterial);if(marker.FontMaterial)Object.Destroy(marker.FontMaterial);}
    private void ClearNativeMapMarkers(){foreach(var marker in nativeMapMarkers.Values)DestroyMapMarker(marker);nativeMapMarkers.Clear();staleMapMarkers.Clear();markerMap=markerShip=IntPtr.Zero;mapOriginReady=false;nativeMapOrigin=Vector3.zero;}
    private void ApplyGhostVisibility()
    {
        try
        {
            var local=PlayerControl.LocalPlayer;var viewerDead=local&&local.Data?.IsDead==true;
            if((!seeGhosts&&!(hideOtherGhosts&&viewerDead))||!SessionScope()||MeetingBlocksFeatures()){RestoreGhostVisibility();return;}
            staleGhosts.Clear();staleGhosts.AddRange(ghostVisibility.Keys);
            foreach(var entry in crew)
            {
                var player=entry.Player;if(!player||player==PlayerControl.LocalPlayer||player.Data==null||!player.Data.IsDead||player.Data.Disconnected)continue;
                staleGhosts.Remove(player.Pointer);
                if(!ghostVisibility.ContainsKey(player.Pointer))ghostVisibility.Add(player.Pointer,(player,player.Visible,viewerDead,player.cosmetics&&player.cosmetics.isNameVisible));
                var visible=GhostToolsRules.Visible(seeGhosts,hideOtherGhosts,viewerDead,true,true);
                player.Visible=visible;if(player.cosmetics)player.cosmetics.ToggleNameVisible(visible);
            }
            foreach(var id in staleGhosts){RestoreGhostEntry(ghostVisibility[id],viewerDead);ghostVisibility.Remove(id);}
        }
        catch(Exception ex){seeGhosts=false;RestoreGhostVisibility();FeatureError("Ghost visibility",ex);}
    }
    [HideFromIl2Cpp]
    private static void RestoreGhostEntry((PlayerControl Player,bool Visible,bool ViewerDead,bool NameVisible) saved,bool viewerDead)
    {
        if(!saved.Player||saved.Player.Data?.IsDead!=true)return;
        saved.Player.Visible=viewerDead||(!saved.ViewerDead&&saved.Visible);
        if(saved.Player.cosmetics)saved.Player.cosmetics.ToggleNameVisible(viewerDead||(!saved.ViewerDead&&saved.NameVisible));
    }
    private void RestoreGhostVisibility()
    {
        var local=PlayerControl.LocalPlayer;var ghostsNormallyVisible=local&&local.Data?.IsDead==true;
        foreach(var saved in ghostVisibility.Values)RestoreGhostEntry(saved,ghostsNormallyVisible);
        ghostVisibility.Clear();staleGhosts.Clear();
    }
}

[HarmonyPatch(typeof(MapBehaviour),nameof(MapBehaviour.FixedUpdate))]
internal static class StableNativeMapOrigin
{
    private static void Postfix(MapBehaviour __instance)=>OrbitOverlay.Current?.CaptureNativeMapOrigin(__instance);
}

[HarmonyPatch(typeof(MapBehaviour),nameof(MapBehaviour.Show))]
internal static class ChooseNativeMapView
{
    private static void Prefix(ref MapOptions __0)
    {var current=OrbitOverlay.Current;current?.PrepareNativeMapProjection();if(__0.Mode==MapOptions.Modes.Normal&&current?.ReplaceNormalMap()==true)__0.Mode=MapOptions.Modes.Sabotage;}
}
