using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private static readonly string[] groupKeys={"people","zoom","players","shiprules","shipactions","automation","movement","roster","moderation","extendedroles","combat","lobby","chat","info","mapsettings","mapfilter","faketasks","appearance","account","performance","shortcuts","sabotagerules","shipcontrol","alerts","camera","profiles","history","matchsettings","hostkick"};
    private readonly HashSet<string> expandedGroups=new(StringComparer.Ordinal);
    [HideFromIl2Cpp]
    private string SerializedGroups()=>string.Join("|",groupKeys.Where(expandedGroups.Contains));
    private float sectionYOffset,pendingFeatureOffset;
    private string pendingGroup="";
    [HideFromIl2Cpp]
    private void Disclosure(ref float y,string key,string label,Func<float> body)
    {
        var open=expandedGroups.Contains(key);
        if(GUI.Button(new Rect(0,y,contentWidth,31),label,glassHeader))
        {if(open)expandedGroups.Remove(key);else OpenOnlyFeatureGroup(key);DismissInfo();focusedInput=-1;}
        if(pendingGroup==key){pendingContentScroll=y+37+pendingFeatureOffset;pendingGroup="";pendingFeatureOffset=0;}
        DrawDisclosureArrow(new Rect(contentWidth-28,y+8,17,17),open);y+=37;if(!expandedGroups.Contains(key))return;
        var previous=sectionYOffset;var previousEnabled=GUI.enabled;sectionYOffset+=y;
        GUI.BeginGroup(new Rect(0,y,contentWidth,100000));
        try{y+=body()+8;}finally{GUI.EndGroup();sectionYOffset=previous;GUI.enabled=previousEnabled;}
    }
    private float PeoplePanel()
    {
        var top=KickAllPanel();
        if(kickClientId>=0||practiceKickPending)
        {
            Card(top,96);GUI.Label(new Rect(12,top+8,contentWidth-24,40),hostToolStatus,small);
            if(Button(12,top+56,(contentWidth-32)/2,"Confirm Kick"))ConfirmKick();
            if(Button((contentWidth+8)/2,top+56,(contentWidth-32)/2,"Cancel"))CancelKick();top+=106;
        }
        top=WhisperSettings(top);
        return InlinePanel(top,()=>FeatureCards(("people","Role Setup",UnifiedPeoplePanel),("roster","Players",PeopleRosterPanel),("moderation","Lobby Moderation",ModerationPanel)));
    }
    private float ShipPanel()=>FeatureCards(("sabotagerules","Sabotage Settings",SabotageRulesPanel),("shipactions","Vents and Meetings",ExtendedNativeShipPanel),("automation","Automation",ShipAutomationPanel),("lobby","Lobby Settings",LobbySettings),("shipcontrol","Ship Controls",ShipControlPanel));
    private float AbilitiesPanel()=>FeatureCards(("shiprules","Personal Abilities",ShipOverridePanel),("extendedroles","Role Abilities",ExtendedRoleSettings),("combat","Kill Targeting",CombatSettings),("movement","Movement",MovementPanel));
    private float SabotageRulesPanel()
    {
        var sab=Toggle(0,"No Sabotage Cooldown","Bypass the timer only for your own native sabotage requests. Other players retain native timers. Remote host approval remains.",noSabotageCooldown);
        if(!sab)overlapSabotages=false;noSabotageCooldown=sab;
        overlapSabotages=Toggle(42,"Allow Multiple Sabotages","Request doors during major sabotages. Other hosts can reject requests.",overlapSabotages);
        if(overlapSabotages)noSabotageCooldown=true;return 84;
    }
    private float ExtendedNativeShipPanel(){var y=InlinePanel(0,LegacyShipPanel);return InlinePanel(y,ExtendedShipSettings);}
    private float ShipOverridePanel()
    {
        noKillCooldown=Toggle(0,"No Kill Cooldown","Host/Practice: remove your native kill cooldown. As a guest, the button becomes ready after 70% of the lobby cooldown. The host validates each request. Target, range, walls and protection checks remain.",noKillCooldown);
        immortality=Toggle(42,"Immortality","Register your own virtual vent state while retaining your local movement; resend after meetings and release it on disable. Ordinary vent enter/exit/move messages are blocked while enabled, so disable before normal vent use. Remote servers may reject this method. Native host protection remains a fallback. Does not prevent ejection or sabotage defeat.",immortality);
        var ghostBefore=noAngelCooldown&&noSpiritCooldown;
        var ghostAfter=Toggle(84,"No Ghost Ability Cooldowns","Host/Practice: remove your local Guardian Angel or Spirit Guide cooldown. As a non-host the game still enforces its timer, so Orbit leaves the native cooldown visible and avoids repeated rejected ability requests.",ghostBefore);
        if(ghostAfter!=ghostBefore)noAngelCooldown=noSpiritCooldown=ghostAfter;
        abilitiesDuringComms=Toggle(126,"Abilities During Comms","Ignore the Comms restriction on your own role abilities, including Scientist, Engineer and ghost abilities. Native cooldowns, uses, movement and target validation remain. Other players and the actual sabotage are unchanged. A remote host may reject requests. Saves across sessions.",abilitiesDuringComms);
        var actionEnabled=GUI.enabled;GUI.enabled=true;
        if(Button(0,168,contentWidth-32,"Kill Yourself"))KillSelf();GUI.enabled=actionEnabled;
        InfoButton(new Rect(contentWidth-24,172,22,22),"Kill Yourself","Request native self-death for your own player without menu eligibility or host-permission requirements.");
        phantomKills=Toggle(210,"Kill During Phantom","Host only: keep the native Kill button usable while your Phantom is invisible, after its fade finishes. Normal cooldown, walls, distance, targets and Guardian protection remain. Uses the original kill request; a remote host/server can reject it. Saves automatically.",phantomKills);
        infinitePhantom=Toggle(252,"Unlimited Phantom Duration","Pause the duration of your own accepted Phantom vanish. Use Vanish normally first; manual appearance, death, meetings and host corrections still work. Disable to restore the original elapsed expiry. Remote hosts may force appearance.",infinitePhantom);
        instantShapeshift=Toggle(294,"No Shapeshift Animations","Use the native no-animation flag for your own shifts and reverts. Normal role, target, cooldown and host approval remain. Remote hosts may override the request.",instantShapeshift);
        Option(336,"Skip Death Animation","Skip your own full-screen kill overlay. Native death, body creation and ghost roles still occur; other players keep their animations.",AdvancedFeature.SkipDeathAnimation);
        return 378;
    }
    private float Preferences()=>FeatureCards(("appearance","Appearance",AppearancePreferences),("account","Cosmetics and Profile",EquipmentPreferences),("performance","Performance",PerformanceSettings),("profiles","Profiles",ProfilesPanel),("shortcuts","Keyboard Shortcuts",ShortcutPreferences));
    private float EquipmentPreferences(){var y=InlinePanel(0,CosmeticSettings);y=InlinePanel(y,SessionLevelSettings);y=InlinePanel(y,DeviceSpooferPanel);y=InlinePanel(y,SharingSettings);return y;}
    [HideFromIl2Cpp]
    private float InlinePanel(float y,Func<float> body)
    {var previous=sectionYOffset;var enabled=GUI.enabled;sectionYOffset+=y;GUI.BeginGroup(new Rect(0,y,contentWidth,100000));try{return y+body()+8;}finally{GUI.EndGroup();sectionYOffset=previous;GUI.enabled=enabled;}}
    private float CosmeticSettings()
    {
        catalogCosmetics=Toggle(0,"Unlock Cosmetics","Expose shipped hats, skins, visors, pets and nameplates in the native customization menu. Equip uses the game's original outfit messages, rather than a preview. This changes local equipment eligibility, not permanent account entitlements or currency. Remote approval and available assets determine what others see.",catalogCosmetics);
        return 42;
    }
    private float SessionLevelSettings()
    {
        GUI.Label(new Rect(4,0,contentWidth-32,26),"Displayed Player Level",text);
        InfoButton(new Rect(contentWidth-24,0,22,22),"Displayed Player Level","Accepts 0–4294967295. Requests only your displayed session level; host/server validation may reject it. No account XP or rewards are granted.");
        levelInput=Edit(new Rect(0,34,contentWidth,32),203,levelInput,10,"0–4294967295");
        if(AdvancedControlRules.Level(levelInput,out var level))selectedSessionLevel=level;
        else GUI.Label(new Rect(4,70,contentWidth-8,24),"Enter a whole number from 0 to 4294967295.",small);
        return 100;
    }
    private float DisplayPanel()=>FeatureCards(("zoom","Camera and Lighting",CameraSettings),("players","Player Display",PlayerDisplaySettings),("camera","Camera Controls",CameraControlsPanel));
    private void DrawDisclosureArrow(Rect rect,bool open)
    {
        var matrix=GUI.matrix;try{if(!open)GUIUtility.RotateAroundPivot(-90,rect.center);DrawIcon(10,rect,Dim);}finally{GUI.matrix=matrix;}
    }
    private float CameraSettings(){var y=InlinePanel(0,ZoomSettings);return InlinePanel(y,LightingSettings);}
    private float ZoomSettings()
    {
        Card(0,80);GUI.Label(new Rect(14,12,contentWidth-157,24),"World camera zoom",text);
        InfoButton(new Rect(Mathf.Min(contentWidth-142,20+text!.CalcSize(new GUIContent("World camera zoom")).x),12,21,21),"World camera zoom","Zoom only while the world renders, from 50× wider to 2× closer. Native UI keeps its normal camera and geometry. The saved view returns after the role intro.");
        GUI.Label(new Rect(contentWidth-109,8,94,28),zoom<1?$"{1/zoom:0.#}× wider":$"{zoom:0.00}×",valueText);
        zoom=OverlayRules.ZoomFromSlider(AccentSlider(new Rect(17,51,contentWidth-34,17),OverlayRules.SliderFromZoom(zoom),0,1));
        if(ThirdButton(0,90,"50× wider"))zoom=.02f;if(ThirdButton(1,90,"5× wider"))zoom=.2f;if(ThirdButton(2,90,"Normal"))zoom=1;
        wheelZoom=Toggle(128,"Mouse-Wheel Zoom","Scroll up to zoom in and down to zoom out. Native menus and Orbit controls keep their own scrolling.",wheelZoom);return 174;
    }
    private float LightingSettings()
    {
        Bright=Toggle(0,"Maximum Vision Range","Use the loaded map's maximum light radius while alive or dead.",Bright);
        NoDarkness=Toggle(42,"Remove Vision Shadows","Hide the vision darkness overlay and dim screen edges while alive or dead.",NoDarkness);
        dimMap=Toggle(84,"Dim Map","Darken map scenery while leaving player sprites and native text unchanged. Adjust the amount below.",dimMap);
        mapDarkness=DenseSlider(126,"Map Darkness","Amount of environmental dimming. Players retain their normal colors.",mapDarkness*100,0,90,"%")/100;return 198;
    }
    private float PlayerDisplaySettings()
    {
        meetingRoles=rolesAboveHeads=Toggle(0,"Show Player Roles","Show received roles above players and beside meeting cards. Known impostor names appear red.",rolesAboveHeads);
        Option(42,"Highlight Protected Players","Mark players with active Guardian Angel protection.",AdvancedFeature.ProtectedHighlight);
        seeGhosts=Toggle(84,"Show Ghosts","Reveal dead characters locally without changing their death state.",seeGhosts);
        hideOtherGhosts=Toggle(126,"Hide Other Ghosts","Hide other ghosts and map dots while dead. Takes priority over Show Ghosts.",hideOtherGhosts);
        showVentOccupants=Toggle(168,"Show Vent Occupants","Show client-known vent occupants above each vent using the native player-name font and their colors.",showVentOccupants);
        visionSelf=Toggle(210,"Show My Vision Range","Estimate my visible screen as a cyan rectangle using lobby vision, electrical lights and the normal camera viewport. Its normal world footprint is projected at the current zoom. Walls still occlude sight.",visionSelf);
        visionCrew=Toggle(252,"Show Crew Vision","Estimate living crewmates screen views as green rectangles using crew vision and electrical lights. Normal world footprints scale with the current zoom. Remote screen dimensions are unknown, so the local normal viewport is assumed. Walls still occlude sight.",visionCrew);
        visionImpostors=Toggle(294,"Show Impostor Vision","Estimate living client-known impostors screen views as red rectangles using impostor vision. Normal world footprints scale with the current zoom; lights do not reduce impostor range. Assumes the local normal viewport because remote screen dimensions are unknown.",visionImpostors);
        showCameraUsers=Toggle(336,"Camera Users","Show the client-received list of camera users above security camera objects, using the game player-name font. A user is watching the camera system; individual selected feeds are not sent by the game.",showCameraUsers);
        showPlayerLevels=Toggle(378,"Show Player Levels","Append received player levels to native world names, meeting names and chat names, for example Bob - 50.",showPlayerLevels);
        Option(420,"Judge Highlight","Draw hazard corner brackets and a gavel marker around client-known Judges. This is a local highlight and only uses role data your client received.",AdvancedFeature.JudgeHighlight);
        Option(462,"Noisemaker Highlight","Draw yellow hazard brackets and a warning marker around client-known Noisemakers. This is a local highlight and only uses role data your client received.",AdvancedFeature.NoisemakerHighlight);
        Option(504,"Pulsing Highlight","Add a subtle pulse to the role brackets and markers.",AdvancedFeature.BracketPulse);
        var p=Plugin.Instance;
        var thickness=DenseSlider(546,"Bracket Thickness","Set the corner-line width in world units.",p.RoleHighlightThickness.Value,.02f,.12f);
        if(Mathf.Abs(thickness-p.RoleHighlightThickness.Value)>.0005f){p.RoleHighlightThickness.Value=thickness;p.Config.Save();}
        var opacity=DenseSlider(612,"Bracket Opacity","Set the transparency of brackets and role markers.",p.RoleHighlightOpacity.Value*100,25,100,"%")/100;
        if(Mathf.Abs(opacity-p.RoleHighlightOpacity.Value)>.001f){p.RoleHighlightOpacity.Value=opacity;p.Config.Save();}
        var iconSize=DenseSlider(678,"Icon Size","Set the size of gavel and warning markers.",p.RoleHighlightIconSize.Value,.5f,1.5f,"×");
        if(Mathf.Abs(iconSize-p.RoleHighlightIconSize.Value)>.005f){p.RoleHighlightIconSize.Value=iconSize;p.Config.Save();}
        return 744;
    }


    private static string GroupFamily(string key)=>key switch {"people"=>"people","zoom" or "players"=>"display","shiprules" or "shipactions" or "automation" or "movement" or "shipcontrol"=>"ship",_=>key};
    private void OpenOnlyFeatureGroup(string key)
    {if(groupKeys.Contains(key))expandedGroups.Add(key);}
    [HideFromIl2Cpp]
    private void OpenFeatureGroup(FeatureEntry feature)
    {
        focusFeature=feature;focusUntil=Time.unscaledTime+3;focusCenter=true;focusMeasured=false;
        if(feature.Name=="Anti-Bot CAPTCHA"){pendingGroup="";pendingFeatureOffset=0;pendingContentScroll=0;return;}
        if(feature.Name is "Kick All Players" or "Kick All Impostors"){pendingGroup="";pendingFeatureOffset=0;pendingContentScroll=0;return;}
        if(FeatureTab(feature.Tab)==2&&feature.Name is "Player List" or "Kick Player")
        {peopleListExpanded=true;peopleListScroll=true;}
        pendingGroup=feature.Group;pendingFeatureOffset=feature.Position;
        if(pendingGroup.Length>0)OpenOnlyFeatureGroup(pendingGroup);else pendingContentScroll=feature.Position;
    }
}
