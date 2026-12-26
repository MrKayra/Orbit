using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using BepInEx.Configuration;

namespace OrbitMenu;

[BepInPlugin("local.orbit.practice", "Orbit Menu", "3.47.40")]
public sealed partial class Plugin : BasePlugin
{
    internal static Plugin Instance = null!;
    private Harmony? patches;
    internal ConfigEntry<bool> IconsOnly=null!,ReleaseUpdates=null!;
    internal ConfigEntry<string> AlertChatTerms=null!;
    internal ConfigEntry<string> TabOrder=null!,HiddenTabs=null!;
    internal ConfigEntry<float> UiScale=null!,MenuOpacity=null!,RepairDelay=null!;
    internal ConfigEntry<bool> PeopleListExpanded=null!;
    internal ConfigEntry<bool> EarlyEmergencyKick=null!,AutoKickLowLevel=null!;
    internal ConfigEntry<int> MinimumAutoKickLevel=null!;
    internal ConfigEntry<int> VoteAmount=null!;
    internal ConfigEntry<bool> PhantomKills=null!,MeetingVoteControls=null!,InfinitePhantom=null!,InstantShapeshift=null!;
    internal ConfigEntry<bool> ShareHostTools=null!;
    internal ConfigEntry<float> PanelWidth=null!,PanelHeight=null!;
    internal ConfigEntry<float> RoleHighlightThickness=null!,RoleHighlightOpacity=null!,RoleHighlightIconSize=null!;
    internal ConfigEntry<string>[] Keys=null!;
    internal ConfigEntry<string> Accent=null!;
    internal ConfigEntry<string> AccentHex=null!,ThemeHex=null!;
    internal ConfigEntry<int> UiTheme=null!;
    internal ConfigEntry<bool> MeetingRoles=null!, KillNotifications=null!;
    internal ConfigEntry<bool> HeadRoles=null!,VisionSelf=null!,VisionCrew=null!,VisionImpostors=null!;
    internal ConfigEntry<float> WorldZoom=null!,MoveSpeed=null!,TaskDelay=null!,PanelX=null!,PanelY=null!;
    internal ConfigEntry<bool> BrightMode=null!,DarknessMode=null!,WalkThroughWalls=null!,AutoTasks=null!,IncludeDead=null!;
    internal ConfigEntry<bool> WheelZoom=null!,MapMarkers=null!,SabotageMapMarkers=null!,MapNames=null!,UnlockVents=null!,MeetingRoam=null!,SeeGhosts=null!,HideOtherGhosts=null!,NoAngelCooldown=null!,NoSpiritCooldown=null!;
    internal ConfigEntry<string> MapRoleFilter=null!;
    internal ConfigEntry<bool> ReplaceMiniMap=null!;
    internal ConfigEntry<bool> RevealVotes=null!,GhostMessages=null!,GuardianProtections=null!,LiveVotes=null!,RevealPhantoms=null!,AssignStartRole=null!;
    internal ConfigEntry<string> StartRole=null!;
    internal ConfigEntry<bool> AbilitiesDuringComms=null!,Immortality=null!,NoKillCooldown=null!,NoSabotageCooldown=null!,OverlapSabotages=null!,CatalogCosmetics=null!;
    internal ConfigEntry<uint> SessionLevel=null!;
    internal ConfigEntry<string> AdvancedFlags=null!;
    internal ConfigEntry<int> RequestedFps=null!,OwnReach=null!,SnipedColor=null!;
    internal ConfigEntry<string> ExpandedGroups=null!;
    internal ConfigEntry<bool> AutoRepair=null!,VentNames=null!,VentCleaning=null!;
    internal ConfigEntry<bool> AssignRosterRoles=null!,AssignDeathRole=null!,AllowExtraImpostors=null!;
    internal ConfigEntry<string> OtherCrewRole=null!,DeathRole=null!;
    public override void Load()
    {
        Instance = this;
        IconsOnly=Config.Bind("Navigation","IconsOnly",false);
        AlertChatTerms=Config.Bind("Cheat Alerts","ChatTerms","","Optional local chat alert phrases separated by |. No chat content is logged.");
        TabOrder=Config.Bind("Navigation","TabOrder","801234567");
        HiddenTabs=Config.Bind("Navigation","HiddenTabs","");
        ReleaseUpdates=Config.Bind("Updates","Automatic",true,"Install verified MrKayra/Orbit plugin releases for the next launch.");
        AdvancedFlags=Config.Bind("Features","AdvancedFlags","0","Saved advanced feature selection.");
        RequestedFps=Config.Bind("Performance","TargetFps",120,"Requested Unity frame rate, 30–1000.");
        OwnReach=Config.Bind("Features","OwnKillReach",-1,"Personal kill distance: -1 lobby, 0 short, 1 medium, 2 long.");
        SnipedColor=Config.Bind("Features","SnipedColor",0,"Preferred lobby color index.");
        Config.SaveOnConfigSet=false;
        UiScale=Config.Bind("Appearance","Scale",1f,"Uniform interface scale from 0.25 to 2.0. Independent of world zoom.");
        MenuOpacity=Config.Bind("Appearance","MenuOpacity",1f,"Menu background opacity from 0 to 1; text remains readable.");
        RoleHighlightThickness=Config.Bind("Appearance","RoleHighlightThickness",.055f,"Priority role bracket thickness from 0.02 to 0.12 world units.");
        RoleHighlightOpacity=Config.Bind("Appearance","RoleHighlightOpacity",.95f,"Priority role bracket opacity from 0.25 to 1.");
        RoleHighlightIconSize=Config.Bind("Appearance","RoleHighlightIconSize",1f,"Priority role marker size from 0.5 to 1.5.");
        PeopleListExpanded=Config.Bind("Appearance","PeopleListExpanded",true,"Expand or collapse the shared people roster.");
        InfinitePhantom=Config.Bind("Features","InfinitePhantom",false,"Pause your accepted Phantom invisibility duration; manual appearance, death, meetings and host corrections remain native.");
        InstantShapeshift=Config.Bind("Features","InstantShapeshift",false,"Request and show your own shapeshifts without the native transformation animation. Role/target/host checks remain.");
        PhantomKills=Config.Bind("Features","KillWhileInvisible",false,"Use the native Kill button as your invisible Phantom; normal distance, cooldown, walls, targets, protections and remote host approval remain.");
        MeetingVoteControls=Config.Bind("Appearance","MeetingVoteControls",true,"Show host-only queued vote controls directly on meeting rows, including Skip. Automatic lead selects only one target.");
        VoteAmount=Config.Bind("Appearance","VoteAmount",1,"Quantity for manual vote additions/removals from 1 to 30.");
        RepairDelay=Config.Bind("Features","RepairDelay",.65f,"Delay from 0.25 to 5 seconds before acting on an opened repair panel.");
        ShareHostTools=Config.Bind("Host","ShareOrbitTools",false,"Grant compatible Orbit peers host-mediated tools. Enable before creating a modded-host lobby.");
        EarlyEmergencyKick=Config.Bind("Host Moderation","KickEarlyEmergency",false,"Host-only: kick (not ban) a player who calls an emergency meeting during the first 30 seconds. Body reports are excluded.");
        AutoKickLowLevel=Config.Bind("Host Moderation","AutoKickLowLevel",false,"Host-only: kick (not ban) players below the selected received level after their data settles.");
        MinimumAutoKickLevel=Config.Bind("Host Moderation","MinimumAutoKickLevel",5,"Received level threshold for the separate opt-in low-level kick rule.");
        MeetingRoles=Config.Bind("Appearance","MeetingRoles",false,"Show client-known roles above native discussion-row names.");
        KillNotifications=Config.Bind("Appearance","KillNotifications",true,"Show notifications for successful kills observed by this client.");
        VisionSelf=Config.Bind("Appearance","VisionSelf",false,"Show my server-configured vision radius.");
        VisionCrew=Config.Bind("Appearance","VisionCrew",false,"Show other living crew vision radii.");
        VisionImpostors=Config.Bind("Appearance","VisionImpostors",false,"Show other living impostor vision radii.");
        HeadRoles=Config.Bind("Appearance","HeadRoles",false,"Show client-known roles above native player name text.");
        Accent=Config.Bind("Appearance","Accent","Cyan","Saved accent palette.");
        ThemeHex=Config.Bind("Appearance","ThemeHex","#233A52","Custom menu surface color.");
        AccentHex=Config.Bind("Appearance","AccentHex","#2EC9F5","Custom UI accent color in #RRGGBB format.");
        UiTheme=Config.Bind("Appearance","Theme",0,"UI theme: 0 Orbit Dark, 1 Midnight, 2 Light.");
        PanelWidth=Config.Bind("Appearance","PanelWidth",OrbitOverlay.DefaultMenuWidth,"Menu width in logical screen units; drag its edges to resize.");
        PanelHeight=Config.Bind("Appearance","PanelHeight",OrbitOverlay.DefaultMenuHeight,"Menu height in logical screen units; drag its edges to resize.");
        PanelX=Config.Bind("Appearance","PanelX",48f,"Saved menu X position in logical screen units.");
        PanelY=Config.Bind("Appearance","PanelY",54f,"Saved menu Y position in logical screen units.");
        WorldZoom=Config.Bind("Features","WorldZoom",1f,"Saved world zoom from 0.02 to 2; active while alive or dead.");
        MoveSpeed=Config.Bind("Features","MovementSpeed",1f,"Saved movement multiplier from 0.25 to 4.");
        AutoRepair=Config.Bind("Features","AutoRepairWhenOpened",false,"Repair only an opened sabotage panel after its separate delay. Paired repairs retain their other-panel requirement.");
        VentNames=Config.Bind("Features","VentOccupantNames",false,"Show native-style client-known vent occupant names.");
        VentCleaning=Config.Bind("Features","CleanVentOnClick",false,"Click a nearby occupied vent to request a short native cleaning operation without a task.");
        TaskDelay=Config.Bind("Features","TaskDelay",.65f,"Saved automatic task delay from 0.25 to 2 seconds.");
        BrightMode=Config.Bind("Features","MaximumLight",false,"Keep maximum map light enabled across sessions.");
        DarknessMode=Config.Bind("Features","RemoveDarkness",false,"Keep vision darkness removal enabled across sessions.");
        WalkThroughWalls=Config.Bind("Features","WalkThroughWalls",false,"Saved movement collider override for living players.");
        AutoTasks=Config.Bind("Features","AutoTask",false,"Saved automation for eligible owned normal task windows, including ghosts.");
        IncludeDead=Config.Bind("Features","IncludeDeadPlayers",true,"Include dead people in display filters.");
        WheelZoom=Config.Bind("Features","WheelZoom",true,"Use the scroll wheel for world zoom outside interactive UI.");
        MapMarkers=Config.Bind("Features","MapMarkers",true,"Show filtered people on the native mini-map.");
        SabotageMapMarkers=Config.Bind("Features","SabotageMapMarkers",true,"Show filtered people on the native sabotage map.");
        MapNames=Config.Bind("Features","MapNames",true,"Show compact names beside native map markers.");
        MapRoleFilter=Config.Bind("Features","MapRoleFilter","*","* means everyone; otherwise pipe-separated native role names.");
        ReplaceMiniMap=Config.Bind("Features","SabotageInsteadOfMap",false,"Open the native sabotage view from the ordinary map control with any role.");
        UnlockVents=Config.Bind("Features","UnlockVents",false,"Allow local nearby vent controls without changing role.");
        MeetingRoam=Config.Bind("Features","MeetingRoam",false,"Hide the local meeting and allow movement during discussion/voting.");
        HideOtherGhosts=Config.Bind("Features","HideOtherGhostsWhenDead",false,"Hide other ghost characters, their world names, arrows and map dots while you are dead. Takes priority over SeeGhosts.");
        NoAngelCooldown=Config.Bind("Features","NoAngelCooldown",false,"Remove only your own Guardian Angel protection cooldown while playing that ghost role.");
        NoSpiritCooldown=Config.Bind("Features","NoSpiritGuideCooldown",false,"Remove only your own Spirit Guide/Influencer message and refresh cooldowns while playing that ghost role.");
        SeeGhosts=Config.Bind("Features","SeeGhosts",false,"Reveal dead players locally without reviving them.");
        RevealVotes=Config.Bind("Features","RevealAnonymousVotes",false,"Reveal received voter identities locally without changing lobby anonymous-vote settings.");
        GhostMessages=Config.Bind("Features","ShowGhostMessages",false,"Show received ghost messages in the native game chat while alive.");
        LiveVotes=Config.Bind("Features","LiveVotes",false,"Display received live ballots with original colored vote-result artwork, without ending voting.");
        RevealPhantoms=Config.Bind("Features","RevealPhantoms",false,"Locally reveal invisible remote Phantoms using the native half-transparent presentation. Their role and network invisibility remain unchanged.");
        GuardianProtections=Config.Bind("Features","ShowGuardianProtections",false,"Reveal native protection cast, shield and glass shatter locally while alive.");
        AssignStartRole=Config.Bind("Host","AssignRoleAtRoundStart",false,"Assign the chosen living role to yourself once at the start of a normal round, only when hosting.");
        StartRole=Config.Bind("Host","StartRole","Crewmate","Chosen native living role for host-only round-start assignment.");
        AbilitiesDuringComms=Config.Bind("Features","AbilitiesDuringComms",false,"Ignore communications restrictions only for your own current role abilities. Native cooldowns, targets and remote authority remain.");
        Immortality=Config.Bind("Features","Immortality",false,"Host only: block successful kill attempts against your own player with the native protected result. Does not prevent ejection or critical sabotage losses.");
        NoKillCooldown=Config.Bind("Features","NoKillCooldown",false,"Keep the local native kill timer ready for a living killing role; native target validation remains.");
        NoSabotageCooldown=Config.Bind("Features","NoSabotageCooldown",false,"Bypass only your own sabotage requests. Other players retain native timing; a remote host can reject your requests.");
        OverlapSabotages=Config.Bind("Features","OverlapSabotages",false,"Permit only your own additional requests while another system is active. Other players retain normal overlap restrictions.");
        CatalogCosmetics=Config.Bind("Features","CatalogCosmetics",false,"Expose shipped cosmetics through native equipment menus; does not grant permanent account ownership.");
        SessionLevel=Config.Bind("Features","SessionLevel",10u,"Requested session player level; applying sends the native player message without granting XP.");
        ExpandedGroups=Config.Bind("Appearance","ExpandedGroups","people|zoom|shiprules|appearance","Expanded feature groups, separated by pipes.");
        AssignRosterRoles=Config.Bind("Host","AssignRosterRoles",false,"Apply prematch individual choices and the bulk crew role during balanced native host selection.");
        AllowExtraImpostors=Config.Bind("Host","AllowExtraImpostors",false,"Apply exact individual role choices without balancing to the lobby impostor limit. At least one player must remain on each team; native win conditions remain.");
        OtherCrewRole=Config.Bind("Host","OtherCrewRole","Automatic","Default living crew role for other players' crew slots; individual choices take priority.");
        AssignDeathRole=Config.Bind("Host","AssignDeathRole",false,"Choose only your own native ghost role on death when hosting a normal match.");
        DeathRole=Config.Bind("Host","DeathRole","CrewmateGhost","Selected native ghost role; applies on the next death, without reviving the player.");
        var layoutRevision=Config.Bind("Appearance","LayoutRevision",0,"Interface layout migration revision; updated automatically.");
        if(layoutRevision.Value<37)
        {
            if(layoutRevision.Value<35)
            {
                PanelWidth.Value=OrbitOverlay.DefaultMenuWidth;PanelHeight.Value=OrbitOverlay.DefaultMenuHeight;
                PanelX.Value=PanelY.Value=-1;Accent.Value="Cyan";
            }
            ExpandedGroups.Value=string.Join("|",(ExpandedGroups.Value??"").Split('|').Concat(new[]{"zoom","players","people","roster","extendedroles","shiprules","shipactions","automation","combat","movement","lobby","chat","info","mapsettings","mapfilter","faketasks","appearance","account","performance","voting","shortcuts","sabotagerules"}).Distinct());
            layoutRevision.Value=37;Config.Save();
        }
        Keys=OrbitOverlay.BindingNames.Select((name,i)=>Config.Bind("Keys",name,OrbitOverlay.DefaultBindings[i],"Keyboard shortcut. Supports Ctrl, Alt and Shift; None disables optional actions.")).ToArray();
        BindWorkspacePreferences();
        patches = new Harmony("local.orbit.practice");
        try
        {
            Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<OrbitWorldRender>();
            patches.PatchAll();
            AddComponent<OrbitOverlay>();
        }
        catch
        {
            patches.UnpatchSelf();
            throw;
        }
        if (OperatingSystem.IsWindows())
        {
            var game = BepInEx.Paths.GameRootPath;
            var plugin = Path.Combine(BepInEx.Paths.PluginPath,"OrbitMenu","OrbitMenu.dll");
            Task.Run(() => {
                try
                {
                    if (!OperatingSystem.IsWindows()) return;
                    LauncherRefresh.Apply(game,
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitLauncher"),
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), plugin);
                }
                catch(Exception error)
                {
                    Log.LogWarning("Launcher refresh will retry next start. " + error.GetBaseException().Message);
                    OrbitRelease.LauncherWarning = true;
                }
            });
        }
        Log.LogInfo("Orbit 3.47.40 ready for Among Us 2026.12.1; installer accepts later game versions.");
    }
    public override bool Unload()
    {
        OrbitOverlay.Current?.PersistFeaturePreferences(true);
        OrbitOverlay.Current?.ResetSession();
        if (OrbitOverlay.Current) UnityEngine.Object.Destroy(OrbitOverlay.Current);
        patches?.UnpatchSelf();
        return true;
    }
}

