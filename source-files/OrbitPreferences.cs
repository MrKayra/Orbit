using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private readonly record struct PreferenceSnapshot(float Scale,int Accent,int Theme,string AccentHex,float Width,float Height,float X,float Y,float Zoom,float Speed,float Delay,bool Meeting,bool Notices,bool Heads,bool Bright,bool Darkness,bool Noclip,bool Auto,bool Dead,bool Wheel,bool Maps,bool SabotageMap,bool MapNames,bool Vents,bool Roam,bool Ghosts,string RoleFilter,bool Votes,bool GhostMessages,bool Protections,bool AssignRole,string StartRole,bool ReplaceMap,bool KillCooldown,bool SabotageCooldown,bool Overlap,bool Cosmetics,uint Level,string Groups,bool RosterRoles,string CrewDefault,bool DeathRole,string GhostChoice,bool Immortality,bool LiveVotes,bool Phantoms,bool HideGhosts,bool AngelCooldown,bool SpiritCooldown,bool ExtraImpostors,bool CommsAbilities,bool Repair,bool VentNames,bool VentCleaning,float Opacity,float RepairWait,bool PeopleExpanded,int VotesAmount,bool Sharing,bool VisionSelf,bool VisionCrew,bool VisionImpostors,bool PhantomKills,bool MeetingVoteControls,bool InfinitePhantom,bool InstantShapeshift,ulong Advanced,int Fps,int Reach,int Color,string Workspace);
    private PreferenceSnapshot observedPreferences;
    private bool preferencesLoaded,preferencesDirty;
    private float preferenceSaveAt,nextPreferenceWarning;
    private void LoadFeaturePreferences()
    {
        var p=Plugin.Instance;
        infinitePhantom=p.InfinitePhantom.Value;instantShapeshift=p.InstantShapeshift.Value;
        phantomKills=p.PhantomKills.Value;meetingVoteControls=p.MeetingVoteControls.Value;
        visionSelf=p.VisionSelf.Value;visionCrew=p.VisionCrew.Value;visionImpostors=p.VisionImpostors.Value;
        uiScale=PreferenceRules.Finite(p.UiScale.Value,.25f,2,1);accentChoice=p.Accent.Value=="Violet"?1:0;themeChoice=Math.Clamp(p.UiTheme.Value,0,3);customSurface=TryParseAccent(p.ThemeHex.Value,out var surface)?surface:new Color(.14f,.23f,.32f);pickerTarget=-1;accentHex=TryParseAccent(p.AccentHex.Value,out _)?(accentChoice==1&&p.AccentHex.Value=="#2EC9F5"?"#AA9FFF":p.AccentHex.Value):(accentChoice==1?"#AA9FFF":"#2EC9F5");accentInput=accentHex;
        var width=PreferenceRules.Finite(p.PanelWidth.Value,MinimumMenuWidth,1800,DefaultMenuWidth);var height=PreferenceRules.Finite(p.PanelHeight.Value,MinimumMenuHeight,1400,DefaultMenuHeight);
        var scale=OverlayRules.Scale(Screen.width,Screen.height,uiScale);var savedX=PreferenceRules.Finite(p.PanelX.Value,-1,100000,-1);var savedY=PreferenceRules.Finite(p.PanelY.Value,-1,100000,-1);
        panel=new Rect(savedX<0?Mathf.Max(8,(Screen.width/scale-width)/2):savedX,savedY<0?Mathf.Max(8,(Screen.height/scale-height)/2):savedY,width,height);
        zoom=PreferenceRules.Finite(p.WorldZoom.Value,.02f,2,1);speed=PreferenceRules.Finite(p.MoveSpeed.Value,.25f,4,1);autoDelay=PreferenceRules.Finite(p.TaskDelay.Value,.25f,2,.65f);
        meetingRoles=p.MeetingRoles.Value;killNotifications=p.KillNotifications.Value;
        meetingRoles=rolesAboveHeads=p.HeadRoles.Value||p.MeetingRoles.Value;Bright=p.BrightMode.Value;NoDarkness=p.DarknessMode.Value;noclip=p.WalkThroughWalls.Value;
        autoTask=p.AutoTasks.Value;
        showDead=p.IncludeDead.Value;
        wheelZoom=p.WheelZoom.Value;mapMarkers=p.MapMarkers.Value;sabotageMapMarkers=p.SabotageMapMarkers.Value;mapNames=p.MapNames.Value;
        hideOtherGhosts=p.HideOtherGhosts.Value;noAngelCooldown=p.NoAngelCooldown.Value;noSpiritCooldown=p.NoSpiritCooldown.Value;
        unlockVents=p.UnlockVents.Value;meetingRoam=p.MeetingRoam.Value;seeGhosts=p.SeeGhosts.Value;
        mapRoleFilter=MapRoleRules.Normalize(p.MapRoleFilter.Value,Enum.GetNames<AmongUs.GameOptions.RoleTypes>());
        liveVotes=p.LiveVotes.Value;revealPhantoms=p.RevealPhantoms.Value;
        revealVotes=p.RevealVotes.Value;showGhostMessages=p.GhostMessages.Value;showProtections=p.GuardianProtections.Value;
        assignRoleAtStart=p.AssignStartRole.Value;startRoleName=InsightRules.NormalizeStartRole(p.StartRole.Value);
        sabotageInsteadOfMap=p.ReplaceMiniMap.Value;
        autoRepair=p.AutoRepair.Value;showVentOccupants=p.VentNames.Value;cleanVentsOnClick=p.VentCleaning.Value;
        immortality=p.Immortality.Value;abilitiesDuringComms=p.AbilitiesDuringComms.Value;
        noKillCooldown=p.NoKillCooldown.Value;noSabotageCooldown=p.NoSabotageCooldown.Value;overlapSabotages=p.OverlapSabotages.Value;
        if(overlapSabotages)noSabotageCooldown=true;
        catalogCosmetics=p.CatalogCosmetics.Value;selectedSessionLevel=p.SessionLevel.Value;levelInput=selectedSessionLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ulong.TryParse(p.AdvancedFlags.Value,out advancedFlags);advancedFlags&=((1UL<<48)-1)&~((1UL<<1)|(1UL<<0)|(1UL<<13)|(1UL<<21));
        requestedFps=Math.Clamp(p.RequestedFps.Value,30,1000);fpsInput=requestedFps.ToString();
        ownReach=Math.Clamp(p.OwnReach.Value,-1,2);snipeColor=Math.Clamp(p.SnipedColor.Value,0,Palette.PlayerColors.Length-1);
        allowExtraImpostors=p.AllowExtraImpostors.Value;
        assignRosterRoles=p.AssignRosterRoles.Value;otherCrewRole=InsightRules.NormalizeCrewRole(p.OtherCrewRole.Value);
        assignDeathRole=p.AssignDeathRole.Value;deathRoleName=InsightRules.NormalizeDeathRole(p.DeathRole.Value);
        expandedGroups.Clear();foreach(var key in (p.ExpandedGroups.Value??"").Split('|'))if(groupKeys.Contains(key))OpenOnlyFeatureGroup(key);
        menuOpacity=PreferenceRules.Finite(p.MenuOpacity.Value,0,1,1);
        repairDelay=PreferenceRules.Finite(p.RepairDelay.Value,.25f,5,.65f);
        peopleListExpanded=p.PeopleListExpanded.Value;voteAmount=Math.Clamp(p.VoteAmount.Value,1,30);
        shareHostTools=p.ShareHostTools.Value;
        LoadWorkspacePreferences();
        observedPreferences=CapturePreferences();preferencesLoaded=true;
        // Persist normalized values without delaying the first successful load.
        preferencesDirty=true;PersistFeaturePreferences(true);
    }
    [HideFromIl2Cpp]
    private PreferenceSnapshot CapturePreferences()=>new(uiScale,accentChoice,themeChoice,accentHex,panel.width,panel.height,panel.x,panel.y,zoom,speed,autoDelay,meetingRoles,killNotifications,rolesAboveHeads,Bright,NoDarkness,noclip,autoTask,showDead,wheelZoom,mapMarkers,sabotageMapMarkers,mapNames,unlockVents,meetingRoam,seeGhosts,mapRoleFilter,revealVotes,showGhostMessages,showProtections,assignRoleAtStart,startRoleName,sabotageInsteadOfMap,noKillCooldown,noSabotageCooldown,overlapSabotages,catalogCosmetics,selectedSessionLevel,SerializedGroups(),assignRosterRoles,otherCrewRole,assignDeathRole,deathRoleName,immortality,liveVotes,revealPhantoms,hideOtherGhosts,noAngelCooldown,noSpiritCooldown,allowExtraImpostors,abilitiesDuringComms,autoRepair,showVentOccupants,cleanVentsOnClick,menuOpacity,repairDelay,peopleListExpanded,voteAmount,shareHostTools,visionSelf,visionCrew,visionImpostors,phantomKills,meetingVoteControls,infinitePhantom,instantShapeshift,advancedFlags,requestedFps,ownReach,snipeColor,CaptureWorkspaceState());
    internal void PersistFeaturePreferences(bool force=false)
    {
        if(!preferencesLoaded||featuresPaused)return;
        try
        {
            var snapshot=CapturePreferences();
            if(snapshot!=observedPreferences){observedPreferences=snapshot;preferencesDirty=true;preferenceSaveAt=Time.unscaledTime+PreferenceRules.SaveDelay;}
            if(!force&&(!preferencesDirty||Time.unscaledTime<preferenceSaveAt))return;
            WritePreferences();Plugin.Instance.Config.Save();preferencesDirty=false;
        }
        catch(Exception ex)
        {
            preferencesDirty=true;preferenceSaveAt=Time.unscaledTime+2;
            if(Time.unscaledTime>=nextPreferenceWarning){nextPreferenceWarning=Time.unscaledTime+10;Plugin.Instance.Log.LogWarning("Preferences could not save: "+ex.Message);}
        }
    }
    private void WritePreferences()
    {
        var p=Plugin.Instance;
        WriteWorkspacePreferences();
        p.AdvancedFlags.Value=advancedFlags.ToString();p.RequestedFps.Value=requestedFps;p.OwnReach.Value=ownReach;p.SnipedColor.Value=snipeColor;
        p.VisionSelf.Value=visionSelf;p.VisionCrew.Value=visionCrew;p.VisionImpostors.Value=visionImpostors;
        p.ShareHostTools.Value=shareHostTools;
        p.UiScale.Value=uiScale;p.MenuOpacity.Value=menuOpacity;p.RepairDelay.Value=repairDelay;
        p.PeopleListExpanded.Value=peopleListExpanded;p.VoteAmount.Value=voteAmount;
        p.Accent.Value=accentChoice switch{1=>"Violet",2=>"Rose",3=>"Gold",4=>"Mint",_=>"Cyan"};p.AccentHex.Value=accentHex;p.UiTheme.Value=themeChoice;
        p.PanelWidth.Value=panel.width;
        p.PanelHeight.Value=panel.height;
        p.PanelX.Value=panel.x;
        p.PanelY.Value=panel.y;
        p.WorldZoom.Value=zoom;
        p.MoveSpeed.Value=speed;
        p.TaskDelay.Value=autoDelay;
        p.MeetingRoles.Value=meetingRoles;
        p.KillNotifications.Value=killNotifications;
        p.HeadRoles.Value=rolesAboveHeads;
        p.BrightMode.Value=Bright;
        p.DarknessMode.Value=NoDarkness;
        p.WalkThroughWalls.Value=noclip;
        p.AutoTasks.Value=autoTask;
        p.IncludeDead.Value=showDead;
        p.WheelZoom.Value=wheelZoom;
        p.MapMarkers.Value=mapMarkers;
        p.SabotageMapMarkers.Value=sabotageMapMarkers;
        p.MapNames.Value=mapNames;
        p.UnlockVents.Value=unlockVents;
        p.MeetingRoam.Value=meetingRoam;
        p.SeeGhosts.Value=seeGhosts;
        p.HideOtherGhosts.Value=hideOtherGhosts;p.NoAngelCooldown.Value=noAngelCooldown;p.NoSpiritCooldown.Value=noSpiritCooldown;
        p.MapRoleFilter.Value=mapRoleFilter;
        p.LiveVotes.Value=liveVotes;p.RevealPhantoms.Value=revealPhantoms;
        p.RevealVotes.Value=revealVotes;p.GhostMessages.Value=showGhostMessages;p.GuardianProtections.Value=showProtections;
        p.AssignStartRole.Value=assignRoleAtStart;p.StartRole.Value=startRoleName;
        p.ReplaceMiniMap.Value=sabotageInsteadOfMap;
        p.Immortality.Value=immortality;p.AbilitiesDuringComms.Value=abilitiesDuringComms;
        p.InfinitePhantom.Value=infinitePhantom;p.InstantShapeshift.Value=instantShapeshift;
        p.PhantomKills.Value=phantomKills;p.MeetingVoteControls.Value=meetingVoteControls;
        p.NoKillCooldown.Value=noKillCooldown;p.NoSabotageCooldown.Value=noSabotageCooldown;p.OverlapSabotages.Value=overlapSabotages;
        p.CatalogCosmetics.Value=catalogCosmetics;p.SessionLevel.Value=selectedSessionLevel;p.ExpandedGroups.Value=SerializedGroups();
        p.AllowExtraImpostors.Value=allowExtraImpostors;
        p.AssignRosterRoles.Value=assignRosterRoles;p.OtherCrewRole.Value=otherCrewRole;
        p.AutoRepair.Value=autoRepair;p.VentNames.Value=showVentOccupants;p.VentCleaning.Value=cleanVentsOnClick;
        p.AssignDeathRole.Value=assignDeathRole;p.DeathRole.Value=deathRoleName;
    }
}
