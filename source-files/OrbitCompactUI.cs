using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private bool hostDefaultsOpen,peopleListExpanded=true,peopleListScroll;
    private static bool PeopleInteractionReady()
    {var c=AmongUsClient.Instance;return c&&PeopleInteractionRules.Enabled(c.AmConnected,c.NetworkMode==NetworkModes.FreePlay,(bool)ShipStatus.Instance);}
    private int voteAmount=1,peopleRoleEditor;
    private static bool FeatureNeedsHost(string name)=>FeatureAuthorityRules.For(name) is FeatureAuthority.Host or FeatureAuthority.HostOrGrant;
    private bool HasFeatureAuthority(FeatureAuthority authority)
    {var client=AmongUsClient.Instance;return FeatureAuthorityRules.Available(authority,client&&client.AmHost,HasSharedHostPermission(),client&&client.NetworkMode==NetworkModes.FreePlay);}
    private GUIStyle? hostFrameStyle;
    private void HostFrame(Rect rect)
    {
        hostFrameStyle??=new GUIStyle{border=new RectOffset{left=12,right=12,top=12,bottom=12},padding=new RectOffset()};
        hostFrameStyle.normal.background=Framed(Color.clear,new Color(.91f,.33f,.38f,.65f));GUI.Box(rect,"",hostFrameStyle);
    }
    private void HostIcon(Rect rect,FeatureAuthority authority=FeatureAuthority.Host)
    {
        var enabled=GUI.enabled;GUI.enabled=true;
        try{if(GUI.Button(rect,"",infoButtonStyle)){infoTitle=authority==FeatureAuthority.Host?"Host required":"Host or Orbit grant required";infoMessage=FeatureAuthorityRules.Explanation(authority);infoAnchor=new Rect(panel.x+ContentLeft+sectionXOffset+rect.x-contentScroll.x,panel.y+ContentTop+sectionYOffset+rect.y-contentScroll.y,rect.width,rect.height);}}
        finally{GUI.enabled=enabled;}
        var gold=new Color(.95f,.73f,.33f);
        Fill(new Rect(rect.x+4,rect.y+10,12,5),gold);Fill(new Rect(rect.x+4,rect.y+6,3,5),gold);
        Fill(new Rect(rect.x+9,rect.y+4,3,8),gold);Fill(new Rect(rect.x+14,rect.y+6,3,5),gold);
    }
    private bool HostButton(float x,float y,float width,string label,bool selected=false)
    {
        var declared=FeatureAuthorityRules.For(label);
        var authority=declared==FeatureAuthority.Host?FeatureAuthority.Host:FeatureAuthority.HostOrGrant;
        var badge=26;var prior=GUI.enabled;bool result;
        try{GUI.enabled=prior;result=GUI.Button(new Rect(x,y,width-badge,28),label,selected?activeButton:button);}
        finally{GUI.enabled=prior;}
        HostFrame(new Rect(x,y,width,28));HostIcon(new Rect(x+width-badge+2,y+4,20,20),authority);
        return result;
    }
    private float InterfaceScaleSlider(float y,string primary,string explanation,float value,float min,float max,string suffix="×")
    {
        var rail=new Rect(15,y+42,contentWidth-30,16);var e=Event.current;
        if(e.type==EventType.MouseDown&&e.button==0&&rail.Contains(e.mousePosition))scaleDragLock=CurrentScale();
        return DenseSlider(y,primary,explanation+" The menu stays steady while dragging; the new scale applies on release.",value,min,max,suffix);
    }
    private float ShipAutomationPanel()
    {
        var y=InlinePanel(0,TaskPanel);
        autoRepair=Toggle(y,"Auto-Repair Sabotage","Operate only the repair panel you opened after its own delay. Oxygen completes only that console; reactor/seismic holds your panel and waits for another player on the other side. Paired Comms and crash-course requests apply only to the opened console. Confirmed repairs close automatically; remote hosts may reject requests.",autoRepair);y+=42;
        repairDelay=DenseSlider(y,"Repair Delay","Seconds to wait after opening a repair panel. Separate from normal-task automation; no repair attempts are made for unopened panels.",repairDelay,.25f,5," s");return y+68;
    }
    private float InformationPanel()=>InlinePanel(MatchSettingsPanel(),()=>FeatureCards(("mapsettings","Map Markers",MapSettings),("mapfilter","Role Filter",MapFilters),("info","Voting and Visibility",NativeInformationPanel),("chat","Chat Tools",ChatSettings),("alerts","Notifications",NotificationSettings)));
    private float HostOnlyPanel()
    {
        var y=0f;var client=AmongUsClient.Instance;
        Card(y,58);GUI.Label(new Rect(12,y+8,contentWidth-24,22),"Host Controls",sectionTitle);
        GUI.Label(new Rect(12,y+32,contentWidth-24,18),client&&client.AmHost?"Host-authorized actions are configured here.":"Host actions are disabled until you host a lobby.",small);y+=66;
        // Protection logic runs independently of the host panel.
        var hostPanel=GUI.enabled;GUI.enabled=hostPanel&&client&&client.AmHost;
        y=InlinePanel(y,HostKickAllPanel);GUI.enabled=hostPanel;
        y=InlinePanel(y,HostModerationSettings);
        y=InlinePanel(y,AntiBotCaptchaPanel);
        y=InlinePanel(y,HostLobbyControls);
        y=InlinePanel(y,HostPlayerMovementPanel);
        y=InlinePanel(y,HostFeatureToggles);
        return y+4;
    }

    private float HostModerationSettings()
    {
        var p=Plugin.Instance;var y=0f;var client=AmongUsClient.Instance;var enabled=GUI.enabled;
        GUI.enabled=enabled&&client&&client.AmHost;
        var early=Toggle(y,"Kick Early Emergency Calls","Kick without banning only an emergency-button call during the first 30 seconds. Body reports are allowed.",p.EarlyEmergencyKick.Value);y+=42;
        if(early!=p.EarlyEmergencyKick.Value){p.EarlyEmergencyKick.Value=early;p.Config.Save();}
        var low=Toggle(y,"Kick Below Level","After an 8-second join grace period, kick without banning players below your selected received-level threshold.",p.AutoKickLowLevel.Value);y+=42;
        if(low!=p.AutoKickLowLevel.Value){p.AutoKickLowLevel.Value=low;p.Config.Save();}
        GUI.enabled=enabled;
        var threshold=Mathf.RoundToInt(DenseSlider(y,"Minimum Level","Received player-level threshold for the separate Kick Below Level rule.",p.MinimumAutoKickLevel.Value,0,100,""));y+=66;
        if(threshold!=p.MinimumAutoKickLevel.Value){p.MinimumAutoKickLevel.Value=threshold;p.Config.Save();}
        return y;
    }

    private float HostLobbyControls()
    {
        var y=Option(0,"Round Start Shield","During the first 15 seconds of a hosted round, reject game-end RPCs. Legitimate wins are delayed only during this window.",AdvancedFeature.RoundStartShield);
        y=Option(y,"Prevent Game End","Host only: suppress native win checks. If an exile would trigger a vanilla black screen while the round is being kept open, that player stays alive and the hold is announced publicly; other votes proceed normally. Turning this off restores native end checks.",AdvancedFeature.NoGameEnd);
        var enabled=GUI.enabled;var client=AmongUsClient.Instance;GUI.enabled=enabled&&client&&client.AmHost&&!client.IsGameStarted;
        if(HostButton(0,y,contentWidth,"Force Start"))ForceStartRound();y+=36;
        GUI.enabled=enabled&&client&&client.AmHost&&client.IsGameStarted;
        if(ThirdButton(0,y,"Crewmates Win",forceCrewWinner))forceCrewWinner=true;
        if(ThirdButton(1,y,"Impostors Win",!forceCrewWinner))forceCrewWinner=false;
        if(ThirdButton(2,y,"Force End"))ForceRoundEnd();y+=36;GUI.enabled=enabled;
        return y;
    }

    private float HostPlayerMovementPanel()
    {
        var y=0f;var client=AmongUsClient.Instance;var host=client&&client.AmHost;
        Card(y,38);GUI.Label(new Rect(12,y+8,contentWidth-24,22),"Player Movement",sectionTitle);y+=44;
        var selected=movementTarget==null?null:StableHostRoster().FirstOrDefault(player=>MatchesMovementTarget(player,movementTarget!));
        if(selected)
        {y+=PlayerMovementEditor(selected!,y);return y;}
        GUI.Label(new Rect(4,y,contentWidth-8,28),"Choose a living player to adjust their movement speed.",small);y+=32;
        foreach(var player in StableHostRoster())
        {
            if(!player||player==PlayerControl.LocalPlayer||player.Data==null||player.Data.IsDead||player.Data.Disconnected)continue;
            var enabled=GUI.enabled;GUI.enabled=enabled&&host&&player.OwnerId!=client!.HostId;
            if(Button(0,y,contentWidth-32,"Select  "+Clean(player.Data.PlayerName,28)))OpenPlayerMovement(player);
            GUI.enabled=enabled;y+=34;
        }
        if(y==76){Caption(y,"No eligible players","A living remote player will appear here when they join.");y+=48;}
        return y;
    }

    private float HostFeatureToggles()
    {
        var excluded=new HashSet<string>(StringComparer.Ordinal){"Set Starting Role","Assign Player Roles","Allow Extra Impostors","Set Ghost Role","Role Setup","Anti-Bot CAPTCHA","Round Start Shield","Prevent Game End","Force Round End","Kick Early Emergency Calls","Kick Below Level","Player Movement","Player Speed","Freeze Movement","Restore Speed","Apply Speed"};
        var entries=FeatureCatalog.Entries.Where(feature=>!excluded.Contains(feature.Name)&&FeatureAuthorityRules.For(feature.Name)==FeatureAuthority.Host&&TryFavoriteValue(feature.Name,out _))
            .OrderBy(feature=>feature.Name,StringComparer.OrdinalIgnoreCase).ToArray();
        if(entries.Length==0)return 0;
        Card(0,38);GUI.Label(new Rect(12,8,contentWidth-24,22),"Host-Only Feature Toggles",sectionTitle);var y=44f;
        foreach(var feature in entries)
        {
            if(!TryFavoriteValue(feature.Name,out var current))continue;
            var enabled=GUI.enabled;var client=AmongUsClient.Instance;GUI.enabled=enabled&&client&&client.AmHost;
            var next=Toggle(y,feature.Name,feature.Detail,current);
            GUI.enabled=enabled;
            if(next!=current)SetFavoriteValue(feature.Name,next);
            y+=42;
        }
        return y;
    }
    private float HostKickAllPanel()=>InlinePanel(0,KickAllPanel);
    private float NativeInformationPanel()=>InsightsPanel();
    private float UnifiedPeoplePanel()
    {
        MaintainHostMeetingChoice();var y=0f;
        assignRoleAtStart=Toggle(y,"Set Starting Role","Apply your selected living role during native round-start selection. You can save this without a grant; applying native role changes still needs game authority.",assignRoleAtStart);y+=42;
        assignRosterRoles=Toggle(y,"Assign Player Roles","Apply the default crew role and individual choices before the normal round starts. Save preferences freely; native assignment is applied when the game authorizes role selection.",assignRosterRoles);y+=42;
        allowExtraImpostors=Toggle(y,"Allow Extra Impostors","Exact role choices can exceed native limits. Keep at least one player per team; native victory checks remain.",allowExtraImpostors);y+=42;
        assignDeathRole=Toggle(y,"Set Ghost Role","Apply the selected native ghost role on your next death. You can save this without a grant; applying native role changes still needs game authority.",assignDeathRole);y+=42;
        if(Button(0,y,contentWidth,(hostDefaultsOpen?"▾  ":"▸  ")+"Role Setup: "+Pretty(startRoleName)))hostDefaultsOpen=!hostDefaultsOpen;y+=36;
        if(hostDefaultsOpen)
        {
            if(ThirdButton(0,y,"Starting Role",peopleRoleEditor==0))peopleRoleEditor=0;
            if(ThirdButton(1,y,"Crew Roles",peopleRoleEditor==1))peopleRoleEditor=1;
            if(ThirdButton(2,y,"Ghost Role",peopleRoleEditor==2))peopleRoleEditor=2;y+=36;
            var choice=peopleRoleEditor==0?startRoleName:peopleRoleEditor==1?otherCrewRole:deathRoleName;
            GUI.Label(new Rect(4,y,contentWidth-8,24),"Selected: "+Pretty(choice),small);y+=28;
            if(peopleRoleEditor==0)y=RoleGrid(y,InsightRules.LivingRoles,startRoleName,name=>startRoleName=name)+8;
            else if(peopleRoleEditor==1)y=RoleGrid(y,InsightRules.CrewRoleChoices,otherCrewRole,name=>otherCrewRole=name)+8;
            else y=RoleGrid(y,InsightRules.GhostRoles,deathRoleName,name=>deathRoleName=name)+8;
        }
        return y+4;
    }
    private float PeopleRosterPanel()
    {
        var y=InlinePanel(0,VoteControlPanel);
        y=Option(y,"Vote Protection","Host/Practice: ordinary meeting votes against you become Skip before native voting completes. Does not stop vote-kicks, Judge overrules or explicit host result overrides.",AdvancedFeature.VoteImmunity);
        showDead=Toggle(y,"Include Dead Players","Show dead players alongside the living. Dead players are also shown automatically while you are dead and hosting, so moderation targets remain available.",showDead);y+=42;
        if(peopleListScroll){pendingContentScroll=sectionYOffset+y;peopleListScroll=false;}
        if(Button(0,y,contentWidth,(peopleListExpanded?"▾  Hide":"▸  Show")+" Player List"))peopleListExpanded=!peopleListExpanded;y+=36;
        if(!peopleListExpanded)return y;
        search=Edit(new Rect(0,y,contentWidth,32),100,search,40,"Search a player or role");y+=40;
        var local=PlayerControl.LocalPlayer;var client=AmongUsClient.Instance;
        var includeDead=showDead||client&&client.AmHost&&local&&local.Data?.IsDead==true;
        var players=StableHostRoster().Where(player=>player&&player.Data!=null&&(includeDead||!player.Data.IsDead)&&Matches(player.Data.PlayerName+" "+(player.Data.Role==null?"Unassigned":Pretty(player.Data.Role.Role.ToString())))).ToArray();
        var columns=CompactLayoutRules.PeopleColumns(contentWidth);var width=(contentWidth-(columns-1)*8)/columns;
        var oldWidth=contentWidth;var oldX=sectionXOffset;var oldY=sectionYOffset;
        for(var i=0;i<players.Length;i++)
        {
            var x=i%columns*(width+8);var top=y+i/columns*120;
            contentWidth=width;sectionXOffset=oldX+x;sectionYOffset=oldY+top;
            GUI.BeginGroup(new Rect(x,top,width,112));
            try{UnifiedPlayerRow(players[i],players[i].Data.Role==null?"Unassigned":Pretty(players[i].Data.Role.Role.ToString()),0);}
            finally{GUI.EndGroup();contentWidth=oldWidth;sectionXOffset=oldX;sectionYOffset=oldY;}
        }
        y+=((players.Length+columns-1)/columns)*120;
        if(players.Length==0){Card(y,44);GUI.Label(new Rect(12,y+10,contentWidth-24,22),"No matching players in this lobby.",muted);y+=50;}
        if(editingRolePlayer.HasValue)
        {
            var chosen=players.FirstOrDefault(player=>player.PlayerId==editingRolePlayer.Value);
            if(chosen)y=PlayerRoleEditor(chosen!,y);else editingRolePlayer=null;
        }
        if(movementTarget!=null)
        {
            var selected=players.FirstOrDefault(p=>MatchesMovementTarget(p,movementTarget));
            if(selected)y=PlayerMovementEditor(selected!,y);else movementTarget=null;
        }
        return y+4;
    }
    private bool peopleEditorJump;
    [HideFromIl2Cpp]
    private float UnifiedPlayerRow(PlayerControl player,string role,float y)
    {
        var self=player==PlayerControl.LocalPlayer;var data=player.Data;
        var id=data.DefaultOutfit.ColorId;var color=id>=0&&id<Palette.PlayerColors.Length?(Color)Palette.PlayerColors[id]:Color.gray;
        Card(y,112);Portrait(new Rect(8,y+9,23,23),color,data.IsDead);
        GUI.Label(new Rect(40,y+5,contentWidth-48,20),Clean(data.PlayerName,CompactLayoutRules.NameLimit(contentWidth))+(self?" (You)":""),personName);
        GUI.Label(new Rect(40,y+25,contentWidth-48,19),Clean(role,18)+" · "+PlayerPlatform(player)+(data.IsDead?" · Dead":""),small);
        var w=(contentWidth-28)/2;var old=GUI.enabled;
        try
        {
            GUI.enabled=old;
            GUI.enabled=old&&PeopleInteractionReady();
            if(Button(10,y+47,w,"Kick")){PrepareKick(player);if(kickClientId>=0||practiceKickPending)pendingContentScroll=0;}
            GUI.enabled=old;
            if(HostButton(w+18,y+47,w,"Role…")){editingRolePlayer=editingRolePlayer==player.PlayerId?null:player.PlayerId;peopleEditorJump=editingRolePlayer.HasValue;movementTarget=null;}
            GUI.enabled=old&&PeopleInteractionReady()&&player!=PlayerControl.LocalPlayer;
            if(Button(10,y+81,contentWidth-20,"Movement"))OpenPlayerMovement(player);
        }finally{GUI.enabled=old;}
        return y+120;
    }
    [HideFromIl2Cpp]
    private float PlayerRoleEditor(PlayerControl player,float y)
    {
        if(peopleEditorJump){pendingContentScroll=sectionYOffset+y;peopleEditorJump=false;}
        GUI.Label(new Rect(3,y,contentWidth-110,24),"Role for "+Clean(player.Data.PlayerName,28),sectionTitle);
        if(Button(contentWidth-95,y,95,"Close"))editingRolePlayer=null;y+=34;
        var self=player==PlayerControl.LocalPlayer;
        var pick=self?startRoleName:rosterRoles.TryGetValue(player.OwnerId,out var choice)&&MatchesRoleChoice(player,choice)?choice.Role:"Automatic";
        if(!self){if(HostButton(0,y,contentWidth,"Automatic Role"))ChooseRosterRole(player,"Automatic");y+=36;}
        var options=HideAndSeekMode()?new[]{"Crewmate","Impostor"}:InsightRules.LivingRoles;
        y=RoleGrid(y,options,pick,name=>{if(self){startRoleName=name;editingRolePlayer=null;}else ChooseRosterRole(player,name);})+8;
        return y;
    }
    private float VoteControlPanel()
    {
        meetingVoteControls=Toggle(0,"Meeting Vote Controls","Show +, −, a signed queued-vote counter and a crown switch on each meeting row and Skip. Host only: one vote per click; the crown selects one automatic winner and adds nothing if that target already wins. Adjustments apply only when voting normally completes. Queues clear each meeting.",meetingVoteControls);
        return 42;
    }
}
