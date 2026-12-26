using HarmonyLib;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private bool liveVotes,revealPhantoms;
    private readonly Dictionary<IntPtr,PlayerControl> revealedPhantoms=new();
    private sealed class LiveBallotIcon
    {
        internal readonly SpriteRenderer Icon;
        internal readonly Material Material;
        internal LiveBallotIcon(SpriteRenderer icon,Material material){Icon=icon;Material=material;}
    }
    private readonly Dictionary<byte,LiveBallotIcon> liveBallotIcons=new();
    private readonly Dictionary<byte,int> liveTallies=new();
    private readonly Dictionary<byte,int> liveVoteSlots=new();
    private readonly HashSet<byte> seenLiveVoters=new();
    private readonly List<IntPtr> staleIntelligence=new(64);
    private GameObject? liveSkipGroup;
    private TextMeshPro? liveSkipText;
    private Material? liveSkipTextMaterial;
    private IntPtr intelligenceMeeting;
    private float nextIntelligenceLabels;

    private void UpdateIntelligence()
    {
        if(!SessionScope()){RestoreIntelligence();return;}
        var meeting=MeetingHud.Instance;var current=meeting?meeting.Pointer:IntPtr.Zero;
        // Meeting exits can reset native timers. Never keep a stale estimate
        // across that reset or across a replacement meeting instance.
        if(current!=intelligenceMeeting)
        {ClearLiveBallotIcons();ClearLiveJudgeIcons();intelligenceMeeting=current;}
        if(!liveVotes){ClearLiveBallotIcons();liveVoteSlots.Clear();liveTallies.Clear();}
        if(Time.unscaledTime<nextIntelligenceLabels)return;
        nextIntelligenceLabels=Time.unscaledTime+.2f;
        try{UpdateLiveVoteLabels(meeting);}
        catch(Exception ex){ClearLiveBallotIcons();InsightError("Live vote labels",ex);}
        try{UpdateLiveJudgeIcons(meeting);}
        catch(Exception ex){InsightError("Judge vote markers",ex);}
    }
    [HideFromIl2Cpp]
    private void UpdateLiveVoteLabels(MeetingHud? meeting)
    {
        if(!liveVotes||!meeting||meeting!.playerStates==null||meeting.state==MeetingHud.MeetingStates.Animating||
            meeting.state>=MeetingHud.MeetingStates.Results||MeetingRoaming())
        {ClearLiveBallotIcons();return;}
        if(!meeting.PlayerVotePrefab){ClearLiveBallotIcons();return;}
        liveTallies.Clear();liveVoteSlots.Clear();seenLiveVoters.Clear();
        var judgeCounts=LiveJudgeTargetCounts(meeting);
        foreach(var voter in meeting.playerStates)
        {
            if(!voter||voter.AmDead)continue;
            var target=voter.VotedForId.Value;
            if(IntelligenceRules.Ballot(target,PlayerVoteArea.HasNotVoted,PlayerVoteArea.MissedVote,PlayerVoteArea.DeadVote))
                liveTallies[target]=liveTallies.GetValueOrDefault(target)+1;
        }
        if(liveTallies.GetValueOrDefault(PlayerVoteArea.SkippedVote)==0)ClearLiveSkipGroup();
        foreach(var voter in meeting.playerStates)
        {
            if(!voter||voter.AmDead)continue;
            var target=voter.VotedForId.Value;
            if(!IntelligenceRules.Ballot(target,PlayerVoteArea.HasNotVoted,PlayerVoteArea.MissedVote,PlayerVoteArea.DeadVote))continue;
            var data=GameData.Instance?.GetPlayerById(voter.PlayerId.Value);
            if(data==null||data.Disconnected)continue;
            var skipped=target==PlayerVoteArea.SkippedVote;
            PlayerVoteArea? destination=null;
            foreach(var row in meeting.playerStates)
                if(row&&(skipped||row.PlayerId.Value==target)){destination=row;break;}
            if(!destination||!destination!.NameText||!NameIsVisible(destination.NameText))continue;
            var source=destination.NameText;
            var parent=destination.transform;
            VoteSpreader? spreader=destination.GetComponent<VoteSpreader>();
            if(skipped)
            {
                EnsureLiveSkipGroup(meeting,source);
                if(!liveSkipGroup||!liveSkipText)continue;
                parent=liveSkipGroup!.transform;source=liveSkipText!;
                spreader=meeting.SkippedVoting?meeting.SkippedVoting.GetComponent<VoteSpreader>():null;
            }
            var id=voter.PlayerId.Value;
            if(!seenLiveVoters.Add(id))continue;
            if(!liveBallotIcons.TryGetValue(id,out var entry)||!entry.Icon)
            {
                if(entry!=null)DestroyLiveBallotIcon(entry);
                // Copy only the game's result artwork and material. Do not call
                // PopulateResults/ClearForResults or duplicate voting controls.
                var prefab=meeting.PlayerVotePrefab;
                var go=new GameObject("Orbit.LiveVote."+id){hideFlags=HideFlags.DontSave,layer=destination.gameObject.layer};
                var icon=go.AddComponent<SpriteRenderer>();
                var material=new Material(prefab.sharedMaterial){hideFlags=HideFlags.DontSave};
                entry=new LiveBallotIcon(icon,material);liveBallotIcons[id]=entry;
                icon.sprite=prefab.sprite;icon.sharedMaterial=material;
                icon.sortingLayerID=prefab.sortingLayerID;icon.sortingOrder=prefab.sortingOrder;
                icon.maskInteraction=prefab.maskInteraction;
            }
            entry.Icon.transform.SetParent(parent,false);
            entry.Icon.transform.localRotation=Quaternion.identity;
            PlayerMaterial.SetColors(data.DefaultOutfit.ColorId,entry.Material);
            if(skipped)entry.Material.SetInt(PlayerMaterial.MaskLayer,meeting.PlayerVotePrefab.sharedMaterial.GetInt(PlayerMaterial.MaskLayer));
            else PlayerMaterial.SetMaskLayer(entry.Material,destination.MaskLayer);
            var slot=liveVoteSlots.GetValueOrDefault(target);
            liveVoteSlots[target]=slot+1;
            var origin=parent.InverseTransformPoint(source.transform.TransformPoint(
                new Vector3(source.textBounds.min.x,source.textBounds.min.y,0)));
            // Use the same row range and vertical anchor as the native result
            // spreader, without registering previews in its final-results list.
            var left=spreader?.VoteRange?.min??(skipped?-.3f:origin.x);
            var right=spreader?.VoteRange?.max??(left+1.5f);
            var scale=meeting.PlayerVotePrefab.transform.localScale;
            if(scale.sqrMagnitude<=.0001f)scale=Vector3.one;
            var layout=MeetingSlot.Place(left,right,slot,liveTallies[target]+judgeCounts.GetValueOrDefault(target),
                spreader?spreader!.maxVotesBeforeSmoosh:0,Mathf.Abs(scale.x)*meeting.PlayerVotePrefab.sprite.bounds.size.x);
            entry.Icon.transform.localScale=scale*layout.Scale;
            var position=layout.X;
            var y=spreader?spreader!.CounterY:skipped?-.12f:origin.y-.12f;
            entry.Icon.transform.localPosition=new Vector3(position,y,-.04f);
            var color=Color.white;color.a=source.color.a;entry.Icon.color=color;
        }
        foreach(var id in liveBallotIcons.Keys.ToArray())
            if(!seenLiveVoters.Contains(id)){DestroyLiveBallotIcon(liveBallotIcons[id]);liveBallotIcons.Remove(id);}
    }
    [HideFromIl2Cpp]
    private void EnsureLiveSkipGroup(MeetingHud meeting,TextMeshPro fallback)
    {
        var native=meeting.SkippedVoting;
        var template=native?native.GetComponentInChildren<TextMeshPro>(true):null;
        var style=template?template!:fallback;
        if(!liveSkipGroup||!liveSkipText)
        {
            ClearLiveSkipGroup();
            liveSkipGroup=new GameObject("Orbit.LiveSkippedVoting"){hideFlags=HideFlags.DontSave,layer=style.gameObject.layer};
            var textObject=new GameObject("Label"){hideFlags=HideFlags.DontSave,layer=style.gameObject.layer};
            textObject.transform.SetParent(liveSkipGroup.transform,false);
            liveSkipText=textObject.AddComponent<TextMeshPro>();
            liveSkipTextMaterial=new Material(style.fontSharedMaterial){hideFlags=HideFlags.DontSave};
            liveSkipText.fontSharedMaterial=liveSkipTextMaterial;
            liveSkipText.font=style.font;liveSkipText.fontSharedMaterial=liveSkipTextMaterial;
            liveSkipText.raycastTarget=false;liveSkipText.enableWordWrapping=false;
            liveSkipText.enableAutoSizing=false;liveSkipText.overflowMode=TextOverflowModes.Overflow;
        }
        // Native SkippedVoting and SkipVoteButton may both be inactive after
        // casting a vote. Our sibling stays visible without enabling controls.
        if(native)
        {
            liveSkipGroup!.transform.SetParent(native.transform.parent,false);
            liveSkipGroup.transform.localPosition=native.transform.localPosition;
            liveSkipGroup.transform.localRotation=native.transform.localRotation;
            liveSkipGroup.transform.localScale=native.transform.localScale;
        }
        else
        {
            liveSkipGroup!.transform.SetParent(meeting.transform,false);
            liveSkipGroup.transform.localPosition=meeting.SkipVoteButton?
                meeting.transform.InverseTransformPoint(meeting.SkipVoteButton.transform.position):new Vector3(-1.5f,-2.3f,-.04f);
        }
        liveSkipText!.text=""; // Result headings belong only to native final results.
        liveSkipText.fontSize=style.fontSize;liveSkipText.fontStyle=style.fontStyle;
        liveSkipText.color=Color.white;liveSkipText.alignment=style.alignment;
        var rect=liveSkipText.rectTransform;var nativeRect=style.rectTransform;
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
        rect.pivot=nativeRect.pivot;rect.sizeDelta=nativeRect.sizeDelta;
        rect.localScale=template?template!.transform.localScale:Vector3.one;
        liveSkipText.sortingLayerID=style.sortingLayerID;liveSkipText.sortingOrder=style.sortingOrder+1;
        liveSkipText.transform.localPosition=template?
            liveSkipGroup.transform.InverseTransformPoint(template!.transform.position):new Vector3(-1.5f,.07f,-.01f);
        liveSkipText.ForceMeshUpdate(false,false);
    }
    private void ClearLiveSkipGroup()
    {
        if(liveSkipGroup){liveSkipGroup!.SetActive(false);UnityEngine.Object.Destroy(liveSkipGroup);}
        if(liveSkipTextMaterial)UnityEngine.Object.Destroy(liveSkipTextMaterial);
        liveSkipGroup=null;liveSkipText=null;liveSkipTextMaterial=null;
    }
    [HideFromIl2Cpp]
    private static void DestroyLiveBallotIcon(LiveBallotIcon entry)
    {
        if(entry.Icon){entry.Icon.gameObject.SetActive(false);UnityEngine.Object.Destroy(entry.Icon.gameObject);}
        if(entry.Material)UnityEngine.Object.Destroy(entry.Material);
    }
    private void ClearLiveBallotIcons()
    {
        foreach(var entry in liveBallotIcons.Values)DestroyLiveBallotIcon(entry);
        liveBallotIcons.Clear();seenLiveVoters.Clear();liveTallies.Clear();liveVoteSlots.Clear();ClearLiveSkipGroup();
    }
    [HideFromIl2Cpp]
    internal void BeforeNativeVoteResults(MeetingHud meeting)
    {ObserveNativeJudgeQueue(meeting);ClearLiveBallotIcons();ClearLiveJudgeIcons();ClearNativeMeetingControls();}
    private void ClearIntelligenceLabels()
    {ClearLiveBallotIcons();ClearLiveJudgeIcons();}
    private void MaintainPhantomReveal()
    {
        try
        {
            if(!revealPhantoms||!SessionScope()||AmongUsClient.Instance?.IsGameStarted!=true||IntroCutscene.Instance)
            {RestorePhantoms();return;}
            staleIntelligence.Clear();staleIntelligence.AddRange(revealedPhantoms.Keys);
            var players=PlayerControl.AllPlayerControls;
            for(var i=0;i<players.Count&&i<64;i++)
            {
                var player=players[i];if(!player||player.Data==null)continue;
                var role=player.Data.Role?.TryCast<PhantomRole>();
                if(!role||!IntelligenceRules.Phantom(revealPhantoms,SessionScope()&&!MeetingBlocksFeatures(),
                    player!=PlayerControl.LocalPlayer,!player.Data.IsDead,player.Data.Disconnected,role!.IsInvisible,role.IsFading,player.inVent||player.walkingToVent))continue;
                staleIntelligence.Remove(player.Pointer);revealedPhantoms[player.Pointer]=player;
                // SetInvisibility is the native local presentation helper. The
                // Phantom's IsInvisible/role/cooldown and all RPCs remain untouched.
                player.SetInvisibility(false);player.invisibilityAlpha=.5f;
                if(player.cosmetics)player.cosmetics.SetPhantomRoleAlpha(.5f);
            }
            foreach(var key in staleIntelligence)
            {RestorePhantom(revealedPhantoms[key]);revealedPhantoms.Remove(key);}
        }
        catch(Exception ex){RestorePhantoms();InsightError("Phantom display",ex);}
    }
    [HideFromIl2Cpp]
    private static void RestorePhantom(PlayerControl player)
    {
        if(!player||player.Data==null)return;
        var role=player.Data.Role?.TryCast<PhantomRole>();
        if(role&&!role!.IsFading&&!player.Data.IsDead)player.SetInvisibility(role.IsInvisible);
        // During fade/death native animations own alpha; do not rewind them.
    }
    private void RestorePhantoms()
    {foreach(var player in revealedPhantoms.Values)RestorePhantom(player);revealedPhantoms.Clear();}
    private void RestoreIntelligence()
    {RestorePhantoms();ClearIntelligenceLabels();judgeVoteTracker.Reset();liveTallies.Clear();intelligenceMeeting=IntPtr.Zero;nextIntelligenceLabels=0;}
}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.PopulateResults))]
internal static class ClearLiveVotePreviewForResults
{
    private static void Prefix(MeetingHud __instance)=>OrbitOverlay.Current?.BeforeNativeVoteResults(__instance);
    private static void Postfix(MeetingHud __instance)=>OrbitOverlay.Current?.RefreshJudgeVotePreview(__instance);
}

