using HarmonyLib;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed class LiveJudgeIcon
    {
        internal GameObject Root=null!;
        internal SpriteRenderer Vote=null!,Hammer=null!,Glow=null!;
        internal Material VoteMaterial=null!,HammerMaterial=null!,GlowMaterial=null!;
    }
    private readonly Dictionary<byte,LiveJudgeIcon> liveJudgeIcons=new();
    private readonly HashSet<byte> visibleJudges=new();
    private readonly JudgeVoteTracker judgeVoteTracker=new();

    [HideFromIl2Cpp]
    internal void ObserveNativeJudgeQueue(MeetingHud meeting)
    {
        if(!meeting)return;
        judgeVoteTracker.Begin(meeting.Pointer.ToInt64());
        if(!Opt(AdvancedFeature.JudgeVoteMarkers))return;
        var queue=meeting.judgeOverrulesQueue;
        if(queue==null)return;
        for(int i=0;i<queue.Count&&i<64;i++){
            try{
                var v=queue[i];if(v==null)continue;
                var judge=v.JudgePlayerId.Value;var target=v.OverruledPlayerId.Value;
                var data=GameData.Instance;
                if(data&&(data.GetPlayerById(judge)?.Disconnected==true||data.GetPlayerById(target)?.Disconnected==true))continue;
                judgeVoteTracker.Observe(judge,target,v.OverruleNonce);
            }catch(Exception ex){InsightError("Judge ballot refresh",ex);}
        }
    }
    [HideFromIl2Cpp]
    internal void ResetJudgeQueue(MeetingHud meeting,bool refresh){
        if(!meeting||meeting!=MeetingHud.Instance)return;
        judgeVoteTracker.Reset();
        ClearLiveJudgeIcons();
        if(refresh)ObserveNativeJudgeQueue(meeting);
    }
    [HideFromIl2Cpp]
    internal void RefreshJudgeVotePreview(MeetingHud meeting)
    {ObserveNativeJudgeQueue(meeting);}
    [HideFromIl2Cpp]
    internal void ObserveJudgeOverrule(MeetingHud meeting,PlayerId judge,PlayerId target,ushort nonce)
    {
        if(!meeting)return;
        judgeVoteTracker.Begin(meeting.Pointer.ToInt64());
        judgeVoteTracker.Observe(judge.Value,target.Value,nonce);
        nextIntelligenceLabels=0;
    }
    [HideFromIl2Cpp]
    private static bool HasNativeJudgeOverrule(MeetingHud meeting)
    {
        try
        {
            var queue=meeting.judgeOverrulesQueue;var data=GameData.Instance;
            if(queue==null||!data)return false;
            for(var i=0;i<queue.Count&&i<64;i++)
            {
                try
                {
                    var vote=queue[i];if(vote==null)continue;
                    var judge=data!.GetPlayerById(vote.JudgePlayerId.Value);
                    var target=data.GetPlayerById(vote.OverruledPlayerId.Value);
                    if(judge!=null&&target!=null&&!judge.Disconnected&&!target.Disconnected)return true;
                }
                catch{ /* Ignore an incomplete queue entry until the native state settles. */ }
            }
        }
        catch{ }
        return false;
    }
    [HideFromIl2Cpp]
    private Dictionary<byte,int> LiveJudgeTargetCounts(MeetingHud meeting)
    {
        ObserveNativeJudgeQueue(meeting);
        var counts=new Dictionary<byte,int>();
        if(!Opt(AdvancedFeature.JudgeVoteMarkers)||!meeting||meeting!.playerStates==null)return counts;
        foreach(var vote in judgeVoteTracker.Votes)
            if(FindLiveJudgeRow(meeting,vote.Target))counts[vote.Target]=counts.GetValueOrDefault(vote.Target)+1;
        return counts;
    }
    [HideFromIl2Cpp]
    private static PlayerVoteArea? FindLiveJudgeRow(MeetingHud? meeting,byte target)
    {
        if(!meeting||meeting!.playerStates==null)return null;
        foreach(var row in meeting.playerStates)
        {
            try{if(row&&row!.Background&&row.PlayerId.Value==target)return row;}
            catch{ /* Rows can appear before the game assigns their player id. */ }
        }
        return null;
    }
    [HideFromIl2Cpp]
    private void UpdateLiveJudgeIcons(MeetingHud? meeting)
    {
        if(!Opt(AdvancedFeature.JudgeVoteMarkers)||!meeting||meeting!.playerStates==null||
           meeting.state==MeetingHud.MeetingStates.Animating||meeting.state>=MeetingHud.MeetingStates.Results||MeetingRoaming())
        {ClearLiveJudgeIcons();return;}
        ObserveNativeJudgeQueue(meeting);
        visibleJudges.Clear();
        var previews=new List<(byte Judge,byte Target,PlayerVoteArea Row)>();
        foreach(var overrule in judgeVoteTracker.Votes)
        {
            if(!visibleJudges.Add(overrule.Judge))continue;
            var row=FindLiveJudgeRow(meeting,overrule.Target);
            if(!row||!row!.Background){visibleJudges.Remove(overrule.Judge);continue;}
            previews.Add((overrule.Judge,overrule.Target,row));
        }
        var prefab=meeting.PlayerVotePrefab;
        if(!prefab||!prefab!.sprite||!prefab.sharedMaterial){ClearLiveJudgeIcons();return;}
        EnsureVoteArtwork();
        if(!voteJudgeSprite){ClearLiveJudgeIcons();return;}
        var shader=voteSpriteShader?voteSpriteShader:Shader.Find("Sprites/Default");
        if(!shader){ClearLiveJudgeIcons();return;}
        var targetCounts=new Dictionary<byte,int>();
        foreach(var preview in previews)targetCounts[preview.Target]=targetCounts.GetValueOrDefault(preview.Target)+1;
        var used=new Dictionary<byte,int>();
        foreach(var preview in previews)
        {
            var row=preview.Row;
            if(!liveJudgeIcons.TryGetValue(preview.Judge,out var item)||!item.Root)
            {
                if(item!=null)DestroyLiveJudgeIcon(item);
                var root=new GameObject("Orbit.LiveJudgeVote."+preview.Judge){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
                root.transform.SetParent(row.transform,false);
                var voteMaterial=new Material(prefab.sharedMaterial){hideFlags=HideFlags.DontSave};
                var hammerMaterial=new Material(shader!){hideFlags=HideFlags.DontSave};
                var glowMaterial=new Material(shader!){hideFlags=HideFlags.DontSave};
                var voteObject=new GameObject("Ballot"){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
                voteObject.transform.SetParent(root.transform,false);
                var vote=voteObject.AddComponent<SpriteRenderer>();vote.sprite=prefab.sprite;vote.sharedMaterial=voteMaterial;
                vote.maskInteraction=prefab.maskInteraction;vote.sortingLayerID=prefab.sortingLayerID;
                var hammerObject=new GameObject("Hammer"){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
                hammerObject.transform.SetParent(root.transform,false);
                var hammer=hammerObject.AddComponent<SpriteRenderer>();hammer.sprite=voteJudgeSprite;hammer.sharedMaterial=hammerMaterial;
                hammer.maskInteraction=SpriteMaskInteraction.None;hammer.sortingLayerID=prefab.sortingLayerID;
                var glowObject=new GameObject("HammerGlow"){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
                glowObject.transform.SetParent(root.transform,false);
                var glow=glowObject.AddComponent<SpriteRenderer>();glow.sprite=voteJudgeSprite;glow.sharedMaterial=glowMaterial;
                glow.maskInteraction=SpriteMaskInteraction.None;glow.sortingLayerID=prefab.sortingLayerID;
                item=new LiveJudgeIcon{Root=root,Vote=vote,Hammer=hammer,Glow=glow,VoteMaterial=voteMaterial,HammerMaterial=hammerMaterial,GlowMaterial=glowMaterial};
                liveJudgeIcons[preview.Judge]=item;
            }
            item.Root.transform.SetParent(row.transform,false);item.Root.transform.localRotation=Quaternion.identity;
            item.Root.transform.localScale=Vector3.one;
            var voterData=GameData.Instance?.GetPlayerById(preview.Judge);
            if(voterData!=null)
            {
                PlayerMaterial.SetColors(voterData.DefaultOutfit.ColorId,item.VoteMaterial);
                PlayerMaterial.SetMaskLayer(item.VoteMaterial,row.MaskLayer);
            }
            else PlayerMaterial.SetColors(Palette.DisabledGrey,item.VoteMaterial);
            item.Vote.sortingOrder=Math.Max(prefab.sortingOrder,row.Background.sortingOrder)+20;
            item.Glow.sortingOrder=item.Vote.sortingOrder+1;item.Hammer.sortingOrder=item.Vote.sortingOrder+2;
            var bounds=row.Background.bounds;
            var origin=row.NameText?row.transform.InverseTransformPoint(row.NameText.transform.TransformPoint(
                new Vector3(row.NameText.textBounds.min.x,row.NameText.textBounds.min.y,0))):
                row.transform.InverseTransformPoint(new Vector3(bounds.min.x,bounds.center.y,bounds.center.z));
            var spreader=row.GetComponent<VoteSpreader>();
            var left=spreader?.VoteRange?.min??origin.x;
            var right=spreader?.VoteRange?.max??left+1.5f;
            var slot=liveVoteSlots.GetValueOrDefault(preview.Target)+used.GetValueOrDefault(preview.Target);
            used[preview.Target]=used.GetValueOrDefault(preview.Target)+1;
            var total=liveTallies.GetValueOrDefault(preview.Target)+targetCounts.GetValueOrDefault(preview.Target);
            var baseScale=prefab.transform.localScale;
            if(baseScale.sqrMagnitude<=.0001f)baseScale=Vector3.one;
            var layout=MeetingSlot.Place(left,right,slot,total,spreader?spreader!.maxVotesBeforeSmoosh:0,
                Mathf.Abs(baseScale.x)*prefab.sprite.bounds.size.x);
            var position=layout.X;
            var y=spreader?spreader!.CounterY:origin.y-.12f;
            item.Vote.transform.localScale=baseScale*layout.Scale;
            item.Vote.transform.localPosition=new Vector3(position,y,-.045f);
            item.Vote.color=Color.white;
            var ballotWidth=Mathf.Abs(baseScale.x)*prefab.sprite.bounds.size.x*layout.Scale;
            var ballotHeight=Mathf.Abs(baseScale.y)*prefab.sprite.bounds.size.y*layout.Scale;
            var hammerHeight=ballotWidth*.73f/Mathf.Max(.01f,Mathf.Max(voteJudgeSprite!.bounds.size.x,voteJudgeSprite.bounds.size.y));
            item.Hammer.transform.localScale=Vector3.one*hammerHeight;
            item.Hammer.transform.localPosition=new Vector3(position,y+ballotHeight*.34f,-.055f);
            item.Hammer.color=new Color(1,.72f,.16f,1);
            var pulse=.91f+.09f*(.5f+.5f*Mathf.Sin(Time.unscaledTime*2.8f));
            item.Glow.transform.localScale=Vector3.one*hammerHeight*1.32f*pulse;
            item.Glow.transform.localPosition=item.Hammer.transform.localPosition+new Vector3(0,0,.002f);
            item.Glow.color=new Color(1,.53f,.09f,.18f+.14f*(.5f+.5f*Mathf.Sin(Time.unscaledTime*2.8f)));
            item.Root.SetActive(row.gameObject.activeInHierarchy);
        }
        foreach(var id in liveJudgeIcons.Keys.ToArray())
            if(!visibleJudges.Contains(id)){DestroyLiveJudgeIcon(liveJudgeIcons[id]);liveJudgeIcons.Remove(id);}
    }
    [HideFromIl2Cpp]
    private static void DestroyLiveJudgeIcon(LiveJudgeIcon item)
    {
        if(item.Root){item.Root.SetActive(false);Object.Destroy(item.Root);}
        if(item.VoteMaterial)Object.Destroy(item.VoteMaterial);
        if(item.HammerMaterial)Object.Destroy(item.HammerMaterial);
        if(item.GlowMaterial)Object.Destroy(item.GlowMaterial);
    }
    private void ClearLiveJudgeIcons()
    {foreach(var item in liveJudgeIcons.Values)DestroyLiveJudgeIcon(item);liveJudgeIcons.Clear();visibleJudges.Clear();}
}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.AddOrUpdateJudgeOverrule))]
internal static class CaptureNativeJudgeOverrule
{
    private static void Postfix(MeetingHud __instance,PlayerId __0,PlayerId __1,ushort __2)
        =>OrbitOverlay.Current?.ObserveJudgeOverrule(__instance,__0,__1,__2);
}
[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.SetJudgeOverrule))]
internal static class CaptureSetJudgeOverrule
{
    private static void Postfix(MeetingHud __instance,PlayerId __0,PlayerId __1,ushort __2)
        =>OrbitOverlay.Current?.ObserveJudgeOverrule(__instance,__0,__1,__2);
}

[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.ClearJudgeOverrule))]
internal static class ClearJudgePreview{
    private static void Postfix(MeetingHud __instance)=>OrbitOverlay.Current?.ResetJudgeQueue(__instance,false);
}
[HarmonyPatch(typeof(MeetingHud),nameof(MeetingHud.UpdateOverruleQueueFromDisconnection))]
internal static class RefreshJudgePreview{
    private static void Postfix(MeetingHud __instance)=>OrbitOverlay.Current?.ResetJudgeQueue(__instance,true);
}
