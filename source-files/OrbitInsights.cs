using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using Object=UnityEngine.Object;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool revealVotes,showGhostMessages,showProtections,assignRoleAtStart;
    private string startRoleName="Crewmate";
    private readonly StartRoleGate startRoleGate=new();
    private readonly HostRoundStartObserver roundStartObserver=new();
    private int startRoleGameId;
    private sealed record ReceivedVote(byte Voter,string Name,string Target,Color Color);
    private sealed record GhostMessage(string Name,string Text,float Time,Color Color);
    private sealed record ProtectionEvent(PlayerControl Player,string Name,string Guardian,float Time,float Expires);
    private sealed class ProtectionLabel
    {
        internal readonly TextMeshPro Source,Label;
        internal readonly Material Material;
        internal ProtectionLabel(TextMeshPro source,TextMeshPro label,Material material){Source=source;Label=label;Material=material;}
    }
    private sealed record ProtectionVisual(RoleEffectAnimation Effect,int Mask,PlayerControl? Owner);
    private readonly List<ReceivedVote> receivedVotes=new(64);
    private readonly List<GhostMessage> receivedGhostMessages=new(40);
    private readonly Dictionary<byte,ProtectionEvent> activeProtections=new();
    private readonly Dictionary<IntPtr,ProtectionLabel> protectionLabels=new();
    private readonly Dictionary<IntPtr,ProtectionVisual> protectionVisuals=new();
    private readonly List<IntPtr> staleProtectionLabels=new(64),staleProtectionVisuals=new(64);
    private readonly List<byte> staleProtections=new(64);
    private IntPtr voteMeeting;
    private string lastInsight="",roleAssignmentStatus="Enable this before you start a round as host.";
    private bool lastInsightGhost;
    private float insightToastUntil,nextInsightWarning;
    private readonly Dictionary<IntPtr,(SpriteRenderer Icon,int Color)> nativeVoteIcons=new();
    private bool? appliedVoteReveal;

    [HideFromIl2Cpp]
    internal bool VoteRevealEnabled()=>revealVotes&&SessionScope();

    [HideFromIl2Cpp]
    internal void ObserveVoteResults(MeetingHud meeting,Il2CppStructArray<MeetingHud.VoterState> states)
    {
        try
        {
            if(!SessionScope()||!meeting||states==null)return;
            receivedVotes.Clear();voteMeeting=meeting.Pointer;
            nativeVoteIcons.Clear();appliedVoteReveal=null;
            var data=GameData.Instance;
            for(var i=0;i<states.Length&&i<64;i++)
            {
                var state=states[i];if(state.AmDead)continue;
                var voter=data?data.GetPlayerById(state.VoterId):null;
                var name=voter==null?"Player "+state.VoterId:Clean(voter.PlayerName,30);
                var target=state.VotedForId==PlayerVoteArea.SkippedVote?"Skip":
                    state.VotedForId==PlayerVoteArea.MissedVote||state.VotedForId==PlayerVoteArea.HasNotVoted?"No ballot":
                    state.VotedForId==PlayerVoteArea.DeadVote?"Dead":PlayerName(state.VotedForId);
                receivedVotes.Add(new ReceivedVote(state.VoterId,name,target,ReadableColor(voter?.Color??Color.white)));
            }
        }
        catch(Exception ex){InsightError("Received votes",ex);}
    }
    [HideFromIl2Cpp]
    internal void ObserveReceivedGhostMessage(PlayerControl sourcePlayer,string chatText)
    {
        try
        {
            var local=PlayerControl.LocalPlayer;var source=sourcePlayer?sourcePlayer.Data:null;
            if(source==null||!local||local.Data==null||!InsightRules.GhostMessageVisible(showGhostMessages,source.IsDead,local.Data.IsDead,SessionScope()))return;
            var entry=new GhostMessage(Clean(source.PlayerName,30),Clean(chatText,260),Time.unscaledTime,ReadableColor(source.Color));
            if(entry.Text.Length==0)return;
            receivedGhostMessages.Insert(0,entry);if(receivedGhostMessages.Count>40)receivedGhostMessages.RemoveAt(40);
            lastInsight="Ghost / "+entry.Name+"\n"+Clean(entry.Text,105);lastInsightGhost=true;insightToastUntil=Time.unscaledTime+7;
        }
        catch(Exception ex){InsightError("Received ghost chat",ex);}
    }
    [HideFromIl2Cpp]
    internal void RecordShield(PlayerControl target,float duration){
        try{
            if(!target||!ShipStatus.Instance)return;
            if(!float.IsFinite(duration)||duration<=0)duration=10;
            var now=Time.unscaledTime;
            shieldWindows[target.PlayerId]=(ShipStatus.Instance.Pointer,target.OwnerId,target.NetId,now+Mathf.Clamp(duration,.1f,300));
        }catch(Exception ex){InsightError("Shield tracking",ex);}
    }
    private readonly Dictionary<byte,(IntPtr Ship,int Owner,uint Net,float Until)> shieldWindows=new();
    [HideFromIl2Cpp]
    internal void ObserveProtection(PlayerControl player,int guardianId)
    {
        try
        {
            if(!player||!ShipStatus.Instance||player.Data?.IsDead==true)return;
            var duration=10f;var manager=GameManager.Instance;
            if(manager&&manager.LogicOptions!=null)
            {
                float nativeDuration=10;try{nativeDuration=manager.LogicOptions.GetRoleFloat(FloatOptionNames.ProtectionDurationSeconds);}catch{}
                if(float.IsFinite(nativeDuration)&&nativeDuration>0)duration=Mathf.Clamp(nativeDuration,.1f,300);
            }
            RecordShield(player,duration);
            if(player.Data==null)return;
            var guardian="Guardian angel";
            try{if(guardianId>=0&&guardianId<byte.MaxValue)guardian=PlayerName((byte)guardianId);}catch{}
            var entry=new ProtectionEvent(player,Clean(player.Data.PlayerName,30),guardian,Time.unscaledTime,Time.unscaledTime+duration);
            activeProtections[player.PlayerId]=entry;
            if(showProtections){lastInsight=entry.Name+" protected\nGuardian / "+guardian;lastInsightGhost=false;insightToastUntil=Time.unscaledTime+5;}
        }
        catch(Exception ex){InsightError("Guardian protection",ex);}
    }
    [HideFromIl2Cpp]
    internal void ObserveProtectionRemoved(PlayerControl player)
    {
        try{
            if(!player)return;
            if(shieldWindows.TryGetValue(player.PlayerId,out var marker)&&marker.Net==player.NetId)shieldWindows.Remove(player.PlayerId);
            if(activeProtections.TryGetValue(player.PlayerId,out var tracked)&&tracked.Player==player)activeProtections.Remove(player.PlayerId);
        }
        catch(Exception ex){InsightError("Protection ended",ex);}
    }
    private static string PlayerName(byte id)
    {var data=GameData.Instance;var player=data?data.GetPlayerById(id):null;return player==null?"Player "+id:Clean(player.PlayerName,30);}

    private void ObserveRoundStart()
    {
        // Poll native state rather than detouring OnGameStart. IL2CPP may fold
        // empty lifecycle methods into one shared native address.
        var client=AmongUsClient.Instance;
        if(roundStartObserver.Observe(client&&client.AmConnected,client?client.GameId:0,
            client&&client.IsGameStarted,client&&client.AmHost))
        {
            startRoleGate.Cancel();
            ArmStartRole();
        }
    }
    [HideFromIl2Cpp]
    internal void ArmStartRole()
    {
        try
        {
            var client=AmongUsClient.Instance;
            if(NativeStartupRoleHandled())return;
            startRoleName=InsightRules.NormalizeStartRole(startRoleName);
            startRoleGate.Arm(assignRoleAtStart,client&&client.AmConnected,client&&client.AmHost,
                client&&client.NetworkMode==NetworkModes.FreePlay,NormalRoleMode(),startRoleName,Time.unscaledTime);
            if(startRoleGate.Pending){startRoleGameId=client.GameId;roleAssignmentStatus="Waiting for native role selection / "+Pretty(startRoleName);}
        }
        catch(Exception ex){startRoleGate.Cancel();InsightError("Start role",ex);}
    }
    private static bool NormalRoleMode()
    {
        var manager=GameManager.Instance;if(manager)return manager.IsNormal();
        var options=GameOptionsManager.Instance?.CurrentGameOptions;
        return options!=null&&(options.GameMode==GameModes.Normal||options.GameMode==GameModes.NormalFools);
    }
    private void ApplyStartRole()
    {
        ConfirmNativeStartupRole();
        if(NativeStartupRoleHandled()){startRoleGate.Cancel();return;}
        if(!startRoleGate.Pending)return;
        // A late role change can create another impostor. All overrides now
        // belong to the balanced native selection batch, before the intro.
        if(!assignRoleAtStart||Time.unscaledTime>=nativeSelectedAt+20)
        {startRoleGate.Cancel();roleAssignmentStatus="Waiting for the next native role-selection batch. No late role request sent.";}
    }

    private void UpdateInsights()
    {
        MaintainNativeGhostChat();
        ApplyStartRole();
        if(!SessionScope()){RestoreProtectionPresentation();return;}
        try
        {
            var meeting=MeetingHud.Instance;
            if(meeting&&meeting.gameObject.activeInHierarchy){shieldWindows.Clear();activeProtections.Clear();}
            if(meeting&&voteMeeting!=IntPtr.Zero&&voteMeeting!=meeting.Pointer){receivedVotes.Clear();nativeVoteIcons.Clear();appliedVoteReveal=null;voteMeeting=IntPtr.Zero;}
            UpdateNativeVoteIcons();
            staleProtections.Clear();
            foreach(var pair in activeProtections)
            {
                var p=pair.Value.Player;
                if(!p||p.Data==null||p.Data.Disconnected||
                    !InsightRules.ProtectionVisible(true,true,!p.Data.IsDead,false,Time.unscaledTime,pair.Value.Expires))staleProtections.Add(pair.Key);
            }
            foreach(var id in staleProtections)activeProtections.Remove(id);
            if(!showProtections&&!Opt(AdvancedFeature.ProtectedHighlight)&&!immortality){RestoreProtectionPresentation();return;}
            UpdateProtectionPresentation();
        }
        catch(Exception ex){RestoreProtectionPresentation();InsightError("Information display",ex);}
    }
    [HideFromIl2Cpp]
    internal void RememberNativeVoteIcon(SpriteRenderer icon,int color)
    {
        if(!icon||nativeVoteIcons.Count>=128)return;
        nativeVoteIcons[icon.Pointer]=(icon,color);
        if(revealVotes)PlayerMaterial.SetColors(color,icon);
        appliedVoteReveal=null;
    }
    private void UpdateNativeVoteIcons()
    {
        if(appliedVoteReveal==revealVotes)return;
        var options=GameOptionsManager.Instance?.CurrentGameOptions;
        var anonymous=options!=null&&options.GetBool(BoolOptionNames.AnonymousVotes);
        foreach(var value in nativeVoteIcons.Values)if(value.Icon)
        {if(revealVotes||!anonymous)PlayerMaterial.SetColors(value.Color,value.Icon);else PlayerMaterial.SetColors(Palette.DisabledGrey,value.Icon);}
        appliedVoteReveal=revealVotes;
    }
    [HideFromIl2Cpp]
    private void UpdateProtectionPresentation()
    {
        staleProtectionVisuals.Clear();
        foreach(var pair in protectionVisuals)
        {
            var visual=pair.Value;
            if(!visual.Effect){staleProtectionVisuals.Add(pair.Key);continue;}
            if(NativeProtectionEnabled()||(visual.Owner&&OwnImmortality(visual.Owner!,true)))UnmaskProtection(visual.Effect);
            else {RestoreProtectionVisual(visual);staleProtectionVisuals.Add(pair.Key);}
        }
        foreach(var key in staleProtectionVisuals)protectionVisuals.Remove(key);
        foreach(var entry in crew)
        {
            var player=entry.Player;if(!player||player.Data==null||player.Data.IsDead)continue;
            var animations=player.currentRoleAnimations;if(animations==null)continue;
            for(var i=0;i<animations.Count&&i<24;i++)RevealNativeProtection(animations[i],player);
        }
    }
    [HideFromIl2Cpp]
    internal bool NativeProtectionEnabled()=>ProtectionRules.RevealMask(showProtections||Opt(AdvancedFeature.ProtectedHighlight),SessionScope(),PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.Data?.IsDead==false);
    [HideFromIl2Cpp]
    private static bool GuardianEffect(RoleEffectAnimation effect)
    {
        if(!effect)return false;
        if(effect.effectType==RoleEffectAnimation.EffectType.ProtectLoop)return true;
        // The broken-glass prefab is EffectType.Default, also used by other
        // effects. Match the original guardian clip instead of revealing all.
        var manager=RoleManager.Instance;
        return effect.effectType==RoleEffectAnimation.EffectType.Default&&manager&&manager.protectAnim&&effect.Clip&&effect.Clip==manager.protectAnim.Clip;
    }
    [HideFromIl2Cpp]
    internal void RevealNativeProtection(RoleEffectAnimation effect,PlayerControl? owner=null)
    {
        if(!(NativeProtectionEnabled()||(owner&&OwnImmortality(owner!,true)))||!GuardianEffect(effect)||!effect.Renderer)return;
        var material=effect.Renderer.material;if(!material)return;
        if(!protectionVisuals.ContainsKey(effect.Pointer))protectionVisuals.Add(effect.Pointer,new ProtectionVisual(effect,material.GetInt(PlayerMaterial.MaskLayer),owner));
        else if(owner)protectionVisuals[effect.Pointer]=protectionVisuals[effect.Pointer] with {Owner=owner};
        UnmaskProtection(effect);
    }
    [HideFromIl2Cpp]
    private static void UnmaskProtection(RoleEffectAnimation effect)
    {
        if(!effect||!effect.Renderer)return;
        // Native world effects use 1 for hidden and 2 for visible. MaskType.None
        // is a UI enum value, not the world renderer's visibility mask.
        PlayerMaterial.SetMaskLayerBasedOnLocalPlayer(effect.Renderer,true);
    }
    [HideFromIl2Cpp]
    private static void DestroyProtectionLabel(ProtectionLabel label)
    {if(label.Label){label.Label.gameObject.SetActive(false);Object.Destroy(label.Label.gameObject);}if(label.Material)Object.Destroy(label.Material);}
    [HideFromIl2Cpp]
    private static void RestoreProtectionVisual(ProtectionVisual visual)
    {
        if(!visual.Effect||!visual.Effect.Renderer)return;
        var material=visual.Effect.Renderer.material;
        // Restore only the mask we own. Ghosts retain native visible masking,
        // and animation lifecycle alone controls renderer enable/disable.
        if(material&&material.GetInt(PlayerMaterial.MaskLayer)==2)
            material.SetInt(PlayerMaterial.MaskLayer,ProtectionRules.RestoreMask(visual.Mask,PlayerControl.LocalPlayer&&PlayerControl.LocalPlayer.Data?.IsDead==true));
    }
    private void RestoreProtectionPresentation()
    {
        foreach(var label in protectionLabels.Values)
            try{DestroyProtectionLabel(label);}catch(Exception ex){InsightError("Restore protection label",ex);}
        protectionLabels.Clear();
        foreach(var visual in protectionVisuals.Values)
            try{RestoreProtectionVisual(visual);}catch(Exception ex){InsightError("Restore protection effect",ex);}
        protectionVisuals.Clear();
    }
    private void RestoreInsights(bool preserveStartRole=false)
    {
        RestoreNativeGhostChat();
        RestoreProtectionPresentation();
        var client=AmongUsClient.Instance;
        if(!preserveStartRole||!client||client.GameId!=startRoleGameId||!client.AmConnected||!client.AmHost||client.NetworkMode==NetworkModes.FreePlay)
            startRoleGate.Cancel();
        activeProtections.Clear();receivedVotes.Clear();receivedGhostMessages.Clear();
        nativeVoteIcons.Clear();appliedVoteReveal=null;
        voteMeeting=IntPtr.Zero;lastInsight="";insightToastUntil=0;
    }
    [HideFromIl2Cpp]
    private void InsightError(string feature,Exception ex)
    {
        notice=feature+" unavailable: "+Clean(ex.Message,90);
        if(Time.unscaledTime<nextInsightWarning)return;
        nextInsightWarning=Time.unscaledTime+10;Plugin.Instance.Log.LogWarning(feature+": "+ex);
    }

    private float InsightsPanel()
    {
        revealVotes=Toggle(0,"Show Vote Colors","Show each voter's actual color on the game's meeting-result icons, including results already displayed. Only your view changes; the lobby option stays unchanged.",revealVotes);
        showGhostMessages=Toggle(42,"Show Ghost Chat","Show the native game chat while alive and display received ghost messages as original chat bubbles with names and cosmetics. No change to your death state. Messages withheld by a server cannot be recovered.",showGhostMessages);
        showProtections=Toggle(84,"Show Guardian Shields","See the original protection cast, looping shield and blocked-kill glass shatter on protected players while alive. Native animation lifetime and removal still apply. Turning this off restores the original visibility mask.",showProtections);
        liveVotes=Toggle(126,"Show Live Votes","Show the original colored vote-result icons beside each chosen player while voting is still open, including skips. Each icon identifies its voter by their native color. Only received ballots can be shown; does not end voting or change votes. Native final results take over when voting ends.",liveVotes);
        var markers=Toggle(168,"Show Judge Votes","Show a Judge overrule as the Judge's normal colored live ballot beside its target, with a hammer badge. The overrule is displayed alongside ordinary received votes and does not add a vote.",Opt(AdvancedFeature.JudgeVoteMarkers));
        if(markers!=Opt(AdvancedFeature.JudgeVoteMarkers)){Put(AdvancedFeature.JudgeVoteMarkers,markers);PersistFeaturePreferences(true);}
        revealPhantoms=Toggle(210,"Show Hidden Phantoms","See remote invisible Phantoms with the game's original half-transparent body and cosmetics, even as a crewmate. A local presentation change only; their native invisibility, role and ability remain active. Vent and fade transitions are respected.",revealPhantoms);
        return 252;
    }
    private void DrawInsightNotifications(float scale)
    {
        if(lastInsight.Length==0||Time.unscaledTime>=insightToastUntil||!SessionScope()||(lastInsightGhost?!showGhostMessages:!showProtections))return;
        IndicatorStyles();var width=Mathf.Min(320,Screen.width/scale-24);var x=Mathf.Max(12,Screen.width/scale-width-18);
        var rect=new Rect(x,20,width,77);GUI.Box(rect,"",indicatorGlass);GUI.Label(new Rect(x+13,28,width-26,17),"RECEIVED INFORMATION",badge);
        GUI.Label(new Rect(x+13,50,width-26,40),lastInsight,muted);
    }
}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.PopulateResults))]
internal static class CaptureReceivedVoteResults
{
    private static void Prefix(MeetingHud __instance,Il2CppStructArray<MeetingHud.VoterState> __0)=>OrbitOverlay.Current?.ObserveVoteResults(__instance,__0);
}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.BloopAVoteIcon))]
internal static class LocalVoteIconContext
{
    [ThreadStatic] private static int depth;
    internal static bool Active=>depth>0;
    internal readonly struct State
    {
        internal readonly bool Active;
        internal readonly int Children;
        internal State(bool active,int children){Active=active;Children=children;}
    }
    private static void Prefix(Transform __2,out State __state)
    {
        var active=OrbitOverlay.Current?.VoteRevealEnabled()==true;
        __state=new State(active,__2?__2.childCount:0);if(active)depth++;
    }
    private static void Postfix(NetworkedPlayerInfo __0,Transform __2,State __state)
    {
        if(__0==null||!__2)return;
        try
        {
            // Some game versions query the options object directly instead of LogicOptions.
            // Recolor only the freshly created icon; leave earlier ballots untouched.
            for(var i=__state.Children;i<__2.childCount&&i<128;i++)
            {var icon=__2.GetChild(i).GetComponent<SpriteRenderer>();if(icon)OrbitOverlay.Current?.RememberNativeVoteIcon(icon,__0.DefaultOutfit.ColorId);}
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Local voter color: "+ex.Message);}
    }
    private static Exception? Finalizer(Exception? __exception,State __state)
    {if(__state.Active)depth=Math.Max(0,depth-1);return __exception;}
}

[HarmonyPatch(typeof(LogicOptions),nameof(LogicOptions.GetAnonymousVotes))]
internal static class ShowReceivedVoterColors
{
    private static void Postfix(ref bool __result){if(LocalVoteIconContext.Active)__result=false;}
}

[HarmonyPatch(typeof(ChatController),nameof(ChatController.AddChat))]
internal static class CaptureReceivedGhostChat
{
    private static bool Prefix(ChatController __instance,PlayerControl __0,string __1,bool __2)
        =>OrbitOverlay.Current?.RenderReceivedGhostChat(__instance,__0,__1,__2)!=true;
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.ProtectPlayer))]
internal static class CaptureReceivedShield
{
    private static void Postfix(PlayerControl __instance,PlayerControl __0)
    {
        if(__instance&&__0&&__0.Data?.IsDead==false)
            OrbitOverlay.Current?.ObserveProtection(__0,__instance.PlayerId);
    }
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.TurnOnProtection))]
internal static class CaptureGuardianProtection
{
    private static void Prefix(ref bool __0){if(OrbitOverlay.Current?.NativeProtectionEnabled()==true)__0=true;}
    private static void Postfix(PlayerControl __instance,int __2)=>OrbitOverlay.Current?.ObserveProtection(__instance,__2);
}

[HarmonyPatch(typeof(RoleEffectAnimation),nameof(RoleEffectAnimation.SetMaskLayerBasedOnWhoShouldSee))]
internal static class RevealNativeGuardianEffect
{
    private static void Postfix(RoleEffectAnimation __instance)=>OrbitOverlay.Current?.RevealNativeProtection(__instance);
}

[HarmonyPatch(typeof(NormalGameOptionsV12),nameof(NormalGameOptionsV12.GetBool))]
internal static class NativeAnonymousVoteOption
{
    private static void Postfix(BoolOptionNames __0,ref bool __result)
    {if(__0==BoolOptionNames.AnonymousVotes&&LocalVoteIconContext.Active)__result=false;}
}

[HarmonyPatch(typeof(PlayerControl),nameof(PlayerControl.RemoveProtection))]
internal static class CaptureGuardianProtectionEnd
{
    private static void Postfix(PlayerControl __instance)=>OrbitOverlay.Current?.ObserveProtectionRemoved(__instance);
}
