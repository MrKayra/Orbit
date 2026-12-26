using BepInEx;
using BepInEx.Configuration;
using Il2CppInterop.Runtime.Attributes;
using System.Text.Json;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class Plugin
{
    internal ConfigEntry<string> Favorites=null!;
    internal ConfigEntry<bool> FreeCamera=null!,FollowCamera=null!,PictureInPicture=null!,CameraUsers=null!,CompactChat=null!,DimMap=null!,PlayerLevels=null!;
    internal ConfigEntry<float> FreeCameraSpeed=null!,PipWidth=null!,ChatCompactness=null!,ChatWindowSize=null!,MapDarkness=null!;
    private void BindWorkspacePreferences()
    {
        ReportedDevice=Config.Bind("Appearance","ReportedDevice","Native","Reported platform on the next connection. Native keeps actual platform; does not alter hardware or authentication.");
        Favorites=Config.Bind("Workspace","Favorites","[]","Ordered feature names pinned to Favorites.");
        FreeCamera=Config.Bind("Camera","FreeCamera",false,"Move your view independently with WASD or arrows while your own player stays still.");
        FollowCamera=Config.Bind("Camera","FollowCamera",false,"Follow the selected current-session player. Select a player again after leaving a session.");
        PictureInPicture=Config.Bind("Camera","PictureInPicture",false,"Show a second view of a selected current-session player.");
        CameraUsers=Config.Bind("Camera","CameraUsers",false,"Show received security-camera viewers above the map camera objects.");
        FreeCameraSpeed=Config.Bind("Camera","FreeCameraSpeed",6f,"Free camera units per second.");
        PipWidth=Config.Bind("Camera","PictureInPictureWidth",320f,"Picture-in-picture width in screen pixels.");
        CompactChat=Config.Bind("Chat","CompactChat",false,"Enable separate window-size and message-content size controls for native chat.");
        ChatWindowSize=Config.Bind("Chat","WindowSize",1f,"Native chat window size, independent from message content size.");
        ChatCompactness=Config.Bind("Chat","Compactness",.5f,"Compactness from 0 (native size) to 1 (smallest).");
        DimMap=Config.Bind("Appearance","DimMap",false,"Darken the map environment while retaining player colors.");
        MapDarkness=Config.Bind("Appearance","MapDarkness",.5f,"Map environment darkening from 0 to 0.9.");
        PlayerLevels=Config.Bind("Appearance","PlayerLevels",false,"Append client-known levels to native player names, for example Bob - 50.");
    }
}

public sealed partial class OrbitOverlay
{
    private readonly List<string> favoriteNames=new();
    private bool featuresPaused,showCameraUsers,compactChat,dimMap,showPlayerLevels,pausedInvisibility,pausedChatHistory;
    private float freeCameraSpeed=6,pipWidth=320,chatCompactness=.5f,chatWindowSize=1,mapDarkness=.5f;
    private Dictionary<string,string>? pausedPreferences;
    private string profileName="",profileStatus="";
    private readonly Dictionary<string,Dictionary<string,string>> profiles=new(StringComparer.OrdinalIgnoreCase);
    private bool profilesLoaded;
    private static string ProfilePath=>System.IO.Path.Combine(Paths.ConfigPath,"OrbitMenu","profiles.json");
    private void LoadWorkspacePreferences()
    {
        var p=Plugin.Instance;
        freeCamera=p.FreeCamera.Value;followCamera=p.FollowCamera.Value;pictureInPicture=p.PictureInPicture.Value;
        showCameraUsers=p.CameraUsers.Value;compactChat=p.CompactChat.Value;dimMap=p.DimMap.Value;showPlayerLevels=p.PlayerLevels.Value;
        freeCameraSpeed=PreferenceRules.Finite(p.FreeCameraSpeed.Value,1,20,6);
        pipWidth=PreferenceRules.Finite(p.PipWidth.Value,200,640,320);
        chatCompactness=PreferenceRules.Finite(p.ChatCompactness.Value,0,1,.5f);
        chatWindowSize=PreferenceRules.Finite(p.ChatWindowSize.Value,.6f,1.25f,1);
        mapDarkness=PreferenceRules.Finite(p.MapDarkness.Value,0,.9f,.5f);
        if(freeCamera)followCamera=false;
        favoriteNames.Clear();
        try{foreach(var storedName in JsonSerializer.Deserialize<string[]>(p.Favorites.Value)??Array.Empty<string>())
        {var migratedName=storedName=="Automatic Cheat Moderation"?"Cheat Alerts":storedName=="Minimum Player Level"?"Low Level Alerts":storedName;var name=migratedName is "Resizable Chat" or "Chat Width" or "Chat Height" or "Message Area"?"Compact Chat":migratedName;
            name=name switch {
                "Judge Vote Markers"=>"Show Judge Votes",
                "Reveal Invisible Phantoms"=>"Show Hidden Phantoms",
                "Reveal Vote Colors"=>"Show Vote Colors",
                "Use Vents With Any Role"=>"Use Vents",
                "Move During Meetings"=>"Disable Meeting Screen",
                "Death Protection"=>"Immortality",
                "Skip Phantom Animations"=>"No Phantom Animations",
                "Kill While Invisible"=>"Kill During Phantom",
                "Skip Shapeshift Animations"=>"No Shapeshift Animations",
                "Guardian Crew Filter"=>"Angel Protection Filter",
                "Expanded Kill Targets"=>"No Kill Restrictions",
                "Walk Through Walls"=>"Noclip Walls",
                "Show Meeting Roles"=>"Show Player Roles",
                _=>name};
            if(FeatureCatalog.Entries.Any(e=>e.Name==name)&&!favoriteNames.Contains(name))favoriteNames.Add(name);}}
        catch{p.Favorites.Value="[]";}
        if(!profilesLoaded)
        {
            profilesLoaded=true;
            try{if(System.IO.File.Exists(ProfilePath))
                foreach(var pair in JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,string>>>(System.IO.File.ReadAllText(ProfilePath))??new())profiles[pair.Key]=pair.Value;}
            catch(Exception ex){profileStatus="Profiles could not be read: "+ex.Message;Plugin.Instance.Log.LogWarning(profileStatus);}
        }
    }
    private string CaptureWorkspaceState()=>string.Join(";",freeCamera,followCamera,pictureInPicture,showCameraUsers,compactChat,dimMap,showPlayerLevels,
        freeCameraSpeed,pipWidth,chatCompactness,chatWindowSize,mapDarkness,JsonSerializer.Serialize(favoriteNames));
    private void WriteWorkspacePreferences()
    {
        var p=Plugin.Instance;p.FreeCamera.Value=freeCamera;p.FollowCamera.Value=followCamera;p.PictureInPicture.Value=pictureInPicture;
        p.CameraUsers.Value=showCameraUsers;p.CompactChat.Value=compactChat;p.DimMap.Value=dimMap;p.PlayerLevels.Value=showPlayerLevels;p.FreeCameraSpeed.Value=freeCameraSpeed;
        p.PipWidth.Value=pipWidth;p.ChatCompactness.Value=chatCompactness;p.ChatWindowSize.Value=chatWindowSize;p.MapDarkness.Value=mapDarkness;
        p.Favorites.Value=JsonSerializer.Serialize(favoriteNames);
    }
    [HideFromIl2Cpp]
    private Dictionary<string,string> SnapshotConfig()
    {
        var snapshot=new Dictionary<string,string>();
        foreach(var definition in Plugin.Instance.Config.Keys)
            if(definition.Section!="Workspace"&&definition.Key!="LayoutRevision")
                snapshot[definition.Section+"\u001f"+definition.Key]=Plugin.Instance.Config[definition].GetSerializedValue();
        return snapshot;
    }
    [HideFromIl2Cpp]
    private void ApplyConfigSnapshot(Dictionary<string,string> values)
    {
        foreach(var definition in Plugin.Instance.Config.Keys)
            if(values.TryGetValue(definition.Section+"\u001f"+definition.Key,out var value))Plugin.Instance.Config[definition].SetSerializedValue(value);
        LoadFeaturePreferences();LoadBindings();appliedMenuOpacity=-1;freeCameraInitialized=false;
    }
    private void ToggleFeaturePause(){if(featuresPaused)ResumeFeatures();else PauseFeatures();}
    private void PauseFeatures()
    {
        PersistFeaturePreferences(true);pausedPreferences=SnapshotConfig();pausedInvisibility=manualNetworkInvisible;pausedChatHistory=Opt(AdvancedFeature.ChatLog);featuresPaused=true;
        SuspendFeatureSelections();ResetSession();
        notice="Features paused. Your selections are saved. Resume to restore them.";
    }
    private void SuspendFeatureSelections()
    {
        advancedFlags=0;ownReach=-1;speed=zoom=1;
        Bright=NoDarkness=noclip=autoTask=rolesAboveHeads=meetingRoles=killNotifications=false;
        autoRepair=showVentOccupants=cleanVentsOnClick=wheelZoom=mapMarkers=sabotageMapMarkers=mapNames=false;
        unlockVents=meetingRoam=seeGhosts=hideOtherGhosts=noAngelCooldown=noSpiritCooldown=false;
        liveVotes=revealPhantoms=revealVotes=showGhostMessages=showProtections=assignRoleAtStart=false;
        sabotageInsteadOfMap=immortality=abilitiesDuringComms=noKillCooldown=noSabotageCooldown=overlapSabotages=false;
        catalogCosmetics=allowExtraImpostors=assignRosterRoles=assignDeathRole=false;
        visionSelf=visionCrew=visionImpostors=phantomKills=meetingVoteControls=infinitePhantom=instantShapeshift=false;
        freeCamera=followCamera=pictureInPicture=showCameraUsers=compactChat=dimMap=showPlayerLevels=shareHostTools=false;
    }
    private void ResumeFeatures()
    {
        var snapshot=pausedPreferences;featuresPaused=false;pausedPreferences=null;
        if(snapshot!=null)ApplyConfigSnapshot(snapshot);
        if(pausedInvisibility){pausedInvisibility=false;ToggleInvisibility();}
        notice="Features resumed with your saved selections.";
    }
    private float PausedPanel()
    {
        Card(0,134);Caption(12,"Features Paused","Your feature selections, appearance and shortcuts are preserved. Native chat history remains available.");
        if(Button(12,92,contentWidth-24,"Resume Features"))ResumeFeatures();
        return 144;
    }
    [HideFromIl2Cpp]
    private FeatureEntry? ResolveFavorite(string title)
    {
        var exact=FeatureCatalog.Entries.FirstOrDefault(e=>e.Name.Equals(title,StringComparison.OrdinalIgnoreCase));
        if(exact!=null)return exact;
        var alias=title switch{"World camera zoom"=>"World Zoom","Toggle Menu"=>"Menu Shortcut","No Shapeshifter Cooldown"=>"Reduced Shapeshifter Cooldown",_=>title};
        return FeatureCatalog.Entries.FirstOrDefault(e=>e.Name==alias);
    }
    private void ToggleFavorite(string name)
    {
        if(!favoriteNames.Remove(name))favoriteNames.Add(name);
        PersistFeaturePreferences(true);
    }
    private float FavoritesPanel()
    {
        var y=0f;
        GUI.Label(new Rect(3,y,contentWidth-6,44),"Pin features from their information buttons or search results. Your favorites stay at the top of the sidebar.",small);y+=52;
        foreach(var name in favoriteNames.ToArray())
        {
            var feature=FeatureCatalog.Entries.FirstOrDefault(e=>e.Name==name);if(feature==null)continue;
            y=DrawFeatureResult(y,feature);
        }
        if(favoriteNames.Count==0){GUI.Label(new Rect(10,y,contentWidth-20,46),"No favorites yet. Search for a feature and click ☆ to pin it.",text);y+=54;}
        return y;
    }
    private void SaveProfile()
    {
        var name=profileName.Trim();if(name.Length==0){profileStatus="Enter a profile name.";return;}
        PersistFeaturePreferences(true);profiles[name]=SnapshotConfig();if(SaveProfilesFile())profileStatus="Saved "+name+".";
    }
    private bool SaveProfilesFile()
    {
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ProfilePath)!);
            var temp=ProfilePath+".tmp";System.IO.File.WriteAllText(temp,JsonSerializer.Serialize(profiles,new JsonSerializerOptions{WriteIndented=true}));
            System.IO.File.Move(temp,ProfilePath,true);
            return true;
        }
        catch(Exception ex){profileStatus="Profiles could not save: "+ex.Message;Plugin.Instance.Log.LogWarning(profileStatus);return false;}
    }
    private void LoadProfile(string name)
    {
        if(!profiles.TryGetValue(name,out var snapshot))return;
        PersistFeaturePreferences(true);var rollback=SnapshotConfig();
        try{ResetSession();ApplyConfigSnapshot(snapshot);Plugin.Instance.Config.Save();profileStatus="Loaded "+name+".";}
        catch(Exception ex){ApplyConfigSnapshot(rollback);profileStatus="Profile could not load: "+ex.Message;}
    }
    private float ProfilesPanel()
    {
        var y=0f;GUI.Label(new Rect(3,y,contentWidth-6,47),"Save feature selections, appearance and all shortcuts. Camera targets belong to the current session. Favorites and chat history are shared across profiles.",small);y+=54;
        profileName=Edit(new Rect(0,y,contentWidth,32),501,profileName,40,"Profile name");y+=40;
        if(Button(0,y,contentWidth,profiles.ContainsKey(profileName.Trim())?"Update Profile":"Save Profile"))SaveProfile();y+=36;
        foreach(var name in profiles.Keys.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray())
        {
            GUI.Label(new Rect(4,y+5,contentWidth-146,27),name,text);
            if(Button(contentWidth-136,y,65,"Load"))LoadProfile(name);
            if(Button(contentWidth-65,y,65,"Delete")){profiles.Remove(name);if(SaveProfilesFile())profileStatus="Deleted "+name+".";}y+=36;
        }
        GUI.Label(new Rect(3,y,contentWidth-6,55),profileStatus,small);return y+60;
    }
}
