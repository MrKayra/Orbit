using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

[Flags]
internal enum AdvancedFeature:ulong
{
    VentMap=1UL<<0,CriticalRescue=1UL<<2,ChatRate=1UL<<3,
    ChatCharacters=1UL<<4,ChatTimestamp=1UL<<5,ChatUrls=1UL<<6,ChatClipboard=1UL<<7,
    ChatLog=1UL<<8,UnlimitedMeetings=1UL<<9,ShiftCooldown=1UL<<10,ShiftDuration=1UL<<11,
    AngelCrewOnly=1UL<<12,JudgeNoTasks=1UL<<13,HnsSeeker=1UL<<14,UnrestrictedKill=1UL<<15,
    ColorSniper=1UL<<16,NoGameEnd=1UL<<17,FpsUnlock=1UL<<18,DisconnectDetails=1UL<<19,
    CheatDetection=1UL<<20,RetiredLowLevelSlot=1UL<<21,SkipDeathAnimation=1UL<<22,
    LockDoors=1UL<<23,DisableVents=1UL<<24,DisableCams=1UL<<25,SabotageAll=1UL<<26,VoteImmunity=1UL<<27,BypassPenalties=1UL<<28,VoteKickAlerts=1UL<<29,
    InstantDoors=1UL<<30,NoLadderCooldown=1UL<<31,NoZiplineCooldown=1UL<<32,
    PhantomCooldown=1UL<<33,InstantViper=1UL<<34,NoPhantomAnimation=1UL<<35,
    RoundStartShield=1UL<<36,JudgeHighlight=1UL<<38,NoisemakerHighlight=1UL<<39,BracketPulse=1UL<<40,
    AntiBotCaptcha=1UL<<41,AntiCrashTaskRpc=1UL<<42,AntiCrashMeetings=1UL<<43,
    AntiCrashTaskVictory=1UL<<44,AntiCrashDiagnostics=1UL<<45,JudgeVoteMarkers=1UL<<46,ProtectedHighlight=1UL<<47
}
public sealed partial class OrbitOverlay
{
    private ulong advancedFlags;
    private int requestedFps=120,ownReach=-1,snipeColor;
    private string fpsInput="120",levelInput="10";
    private bool Opt(AdvancedFeature feature)=>(advancedFlags&(ulong)feature)!=0;
    private void Put(AdvancedFeature feature,bool enabled)
    {if(enabled)advancedFlags|=(ulong)feature;else advancedFlags&=~(ulong)feature;}
    private float Option(float y,string name,string hint,AdvancedFeature feature)
    {Put(feature,Toggle(y,name,hint,Opt(feature)));return y+42;}

    private float ExtendedRoleSettings()
    {
        var y=0f;
        y=Option(y,"No Phantom Cooldown","Keep your own Phantom vanish timer ready using native vanish/appear messages. Requires Phantom; other players retain their timers. Remote hosts can correct the result.",AdvancedFeature.PhantomCooldown);
        y=Option(y,"No Phantom Animations","While hosting, keep your Phantom transition effects off-screen for other players and skip them locally. Other players do not need Orbit. Proximity actions may be limited briefly during the transition.",AdvancedFeature.NoPhantomAnimation);
        y=Option(y,"Fast Viper Dissolve","Host: set the shared dissolve time to 1 second for all new Viper kills, including unmodified players. This is the fastest native network setting; zero prevents cleanup. Disable to restore the previous time.",AdvancedFeature.InstantViper);
        if(HostButton(0,y,contentWidth-32,manualNetworkInvisible?"Disable Invisibility":"Enable Invisibility",manualNetworkInvisible))ToggleInvisibility();y+=36;
        GUI.Label(new Rect(4,y,contentWidth-8,28),"Shortcut: "+KeyText((int)ActionKey.Invisibility)+" (Settings > Keyboard Shortcuts)",small);y+=34;
        InfoButton(new Rect(contentWidth-24,y-64,22,22),"Invisibility","Requires hosting. Hide your avatar from other players while retaining your actual role, including Crewmate. Other players do not need Orbit. Your own character stays visible locally. Pauses during meetings, vents and traversal; restores your current position when disabled. The shortcut starts unbound. Non-host activation is blocked rather than reported as successful.");
        y=Option(y,"Reduced Shapeshifter Cooldown","Reduce your native Shapeshifter cooldown by 30%. The server's normal shift validation and remaining cooldown still apply.",AdvancedFeature.ShiftCooldown);
        y=Option(y,"Unlimited Shapeshift Duration","Pause your own active disguise duration until you revert. Meetings, death and server corrections remain native.",AdvancedFeature.ShiftDuration);
        y=Option(y,"Angel Protection Filter","Exclude known impostors from your own Guardian Angel target selection; does not change anyone's role or protection.",AdvancedFeature.AngelCrewOnly);
        y=Option(y,"Show the Seeker","Show a native-style SEEKER label only in Hide and Seek. Roles are what this client knows.",AdvancedFeature.HnsSeeker);
        return y;
    }
    private float ExtendedShipSettings()
    {
        var y=0f;
        y=Option(y,"Instant Door Opening","Press Use on a nearby manual door to send its native open operation without the Polus switch or Airship card panel. Native proximity, movement and host validation remain.",AdvancedFeature.InstantDoors);
        y=Option(y,"Emergency Sabotage Repair","Host only: send a critical-system clear operation once the remaining countdown is at most three seconds. Separate from opened-panel auto repair.",AdvancedFeature.CriticalRescue);
        y=Option(y,"Unlimited Emergency Meetings","Set your own emergency uses to 999999 when you open the emergency panel. Normal emergency cooldown and sabotage blocks remain. Disabling restores the lobby emergency quota; remote servers may reject additional calls.",AdvancedFeature.UnlimitedMeetings);
        if(Button(0,y,contentWidth,"Complete All Tasks"))CompleteOwnTasks();y+=36;
        return y;
    }
    private float CombatSettings()
    {
        var y=0f;
        y=Option(y,"No Kill Restrictions","Host required for guaranteed shared effects. Allow other impostors, protected targets and vent occupants for your own killing role. Already-dead ghosts cannot die again. Non-host requests remain subject to native approval.",AdvancedFeature.UnrestrictedKill);
        GUI.Label(new Rect(4,y,contentWidth-8,24),"Kill Range",sectionTitle);y+=30;
        if(Button(0,y,contentWidth,"Lobby default",ownReach<0))ownReach=-1;y+=36;
        foreach(var item in new[]{(0,"Short"),(1,"Medium"),(2,"Long")})
        {if(Button(0,y,contentWidth,item.Item2,ownReach==item.Item1))ownReach=item.Item1;y+=34;}
        return y;
    }
    private float LobbySettings()
    {
        var y=0f;
        y=Option(y,"Round Start Shield","Host only: reject end-game calls during the first 15 seconds of each hosted round. Protects against instant victory triggers; legitimate wins are delayed during this window. Does not prevent server disconnects.",AdvancedFeature.RoundStartShield);
        y=Option(y,"Prevent Game End","Host only: suppress native win checks. If an exile would trigger a vanilla black screen while the round is being kept open, that player stays alive and the hold is announced publicly; other votes proceed normally. Turning this off restores native end checks.",AdvancedFeature.NoGameEnd);
        if(HostButton(0,y,contentWidth,"Force Start"))ForceStartRound();y+=36;
        if(ThirdButton(0,y,"Crewmates Win",forceCrewWinner))forceCrewWinner=true;
        if(ThirdButton(1,y,"Impostors Win",!forceCrewWinner))forceCrewWinner=false;
        if(ThirdButton(2,y,"Force End"))ForceRoundEnd();y+=36;
        y=Option(y,"Auto-Select Color","When the selected color becomes free, submit one native color request and wait for host confirmation. Lobby only.",AdvancedFeature.ColorSniper);
        GUI.Label(new Rect(4,y,contentWidth-8,24),"Selected Color: "+Palette.ColorNames[Math.Clamp(snipeColor,0,Palette.ColorNames.Length-1)],text);y+=28;
        var columns=Math.Max(3,(int)(contentWidth/42));var cell=(contentWidth-(columns-1)*6)/columns;var top=y;
        for(var i=0;i<Palette.PlayerColors.Length;i++)
        {
            var x=i%columns*(cell+6);var row=top+i/columns*34;var selected=snipeColor==i;
            if(Button(x,row,cell,"",selected))snipeColor=i;
            Dot(new Vector2(x+cell*.5f,row+14),18,(Color)Palette.PlayerColors[i]);
        }
        y=top+((Palette.PlayerColors.Length+columns-1)/columns)*34;
        return y;
    }
    private float PerformanceSettings()
    {
        var y=0f;
        y=Option(y,"Custom Frame Rate","Set Unity's target frame rate and disable VSync while enabled. The actual frame rate depends on hardware; no global Windows/GPU settings change.",AdvancedFeature.FpsUnlock);
        GUI.Label(new Rect(4,y,contentWidth-8,24),"Frame Rate Limit (30–1000)",text);y+=30;
        fpsInput=Edit(new Rect(0,y,contentWidth,30),202,fpsInput,4,"120");y+=38;
        if(int.TryParse(fpsInput,out var fps)&&fps>=30&&fps<=1000)requestedFps=fps;
        y=Option(y,"Detailed Disconnect Messages","Show the native reason code and actual custom server detail. Does not invent a cause or override reconnect behavior.",AdvancedFeature.DisconnectDetails);
        y=Option(y,"Clear Local Penalties","Clear local disconnect penalty points and show zero remaining local penalty time while enabled. This does not remove server/account bans. Cleared points are not restored when disabling.",AdvancedFeature.BypassPenalties);
        return y;
    }
    private float ChatSettings()
    {
        var y=0f;
        y=Option(y,"Faster Chat","Reduce the local send wait by one second. Server-side limits still apply; this does not suppress kicks or flood chat.",AdvancedFeature.ChatRate);
        y=Option(y,"Extended Chat Characters","Enable symbols and up to 120 characters in the native free-chat field. Remote validation remains.",AdvancedFeature.ChatCharacters);
        y=Option(y,"Chat Timestamps","Add received-time timestamps to local native chat bubble names.",AdvancedFeature.ChatTimestamp);
        y=Option(y,"Chat Link Formatting","Send URL punctuation using visually distinct dots so the client's URL sanitizer does not strip it. URLs are displayed text, not clickable links; the server may still filter them.",AdvancedFeature.ChatUrls);
        y=Option(y,"Allow Chat Pasting","Allow clipboard pasting into the native free-chat field; clipboard contents are read only on your paste action.",AdvancedFeature.ChatClipboard);
        y=Option(y,"Chat History","Keep messages inside native chat across rounds and message limits until Among Us closes. Local separator messages mark each new round. Nothing is sent to other players.",AdvancedFeature.ChatLog);
        y=InlinePanel(y,CompactChatPanel);
        return y;
    }
}
