using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    // Native VoteBanSystem state is observed only for notices; the protocol
    // anti-cheat does not inspect, suppress, or mutate ordinary kick votes.
    private readonly HashSet<(int,int)> observedKickVotes=new();
    private int observedKickGame;
    private IntPtr observedKickSystem;
    [HideFromIl2Cpp]
    internal void PrimeVoteKickState(VoteBanSystem system)
    {
        var c=AmongUsClient.Instance;if(!Opt(AdvancedFeature.VoteKickAlerts)||!c||!system||system.Votes==null)return;
        if(observedKickGame!=c.GameId||observedKickSystem!=system.Pointer)
        {observedKickVotes.Clear();observedKickGame=c.GameId;observedKickSystem=system.Pointer;}
        foreach(var entry in system.Votes)if(entry.Value!=null)foreach(var source in entry.Value)if(VoteKickNoticeRules.RealVote(source,entry.Key))observedKickVotes.Add((source,entry.Key));
    }
    [HideFromIl2Cpp]
    internal void ObserveVoteKickState(VoteBanSystem system)
    {
        try
        {
            var c=AmongUsClient.Instance;
            if(!Opt(AdvancedFeature.VoteKickAlerts)||!c||!c.AmConnected||!system||system.Votes==null)return;
            if(observedKickGame!=c.GameId||observedKickSystem!=system.Pointer)
            {observedKickVotes.Clear();observedKickGame=c.GameId;observedKickSystem=system.Pointer;}
            foreach(var entry in system.Votes)
            {
                var target=entry.Key;if(target<=0||entry.Value==null)continue;
                foreach(var source in entry.Value)
                {
                    if(!VoteKickNoticeRules.RealVote(source,target))continue;
                    var voter=c.FindClientById(source);var subject=c.FindClientById(target);
                    // Do not label unresolved IDs as observed real clients.
                    if(voter==null||subject==null||!observedKickVotes.Add((source,target)))continue;
                    var from=Clean(voter.Character?.Data?.PlayerName??voter.PlayerName,32);
                    if(string.IsNullOrWhiteSpace(from))from="Player "+source;
                    var to=target==c.ClientId?"you":Clean(subject.Character?.Data?.PlayerName??subject.PlayerName,32);
                    if(string.IsNullOrWhiteSpace(to))to="Player "+target;
                    PublishOrbitNotice(from+" voted to kick "+to+".",target==c.ClientId?OrbitNoticeKind.Warning:OrbitNoticeKind.VoteKick,target==c.ClientId?"VOTE TO KICK YOU":"VOTE-KICK OBSERVED",target==c.ClientId?9:6,"votekick:"+c.GameId+":"+source+":"+target,.5f);
                }
            }
            // Entries removed by native clearing/host migration may be voted on again.
            observedKickVotes.RemoveWhere(pair=>!system.Votes.TryGetValue(pair.Item2,out var votes)||votes==null||!votes.Contains(pair.Item1));
        }
        catch(Exception ex){Plugin.Instance.Log.LogWarning("Vote-kick observation: "+ex.Message);}
    }
}
[HarmonyPatch(typeof(VoteBanSystem),nameof(VoteBanSystem.AddVote))]
internal static class OrbitObserveVoteKick
{private static void Prefix(VoteBanSystem __instance)=>OrbitOverlay.Current?.PrimeVoteKickState(__instance);private static void Postfix(VoteBanSystem __instance)=>OrbitOverlay.Current?.ObserveVoteKickState(__instance);}
[HarmonyPatch(typeof(VoteBanSystem),nameof(VoteBanSystem.Deserialize))]
internal static class OrbitObserveVoteKickSnapshot
{private static void Prefix(VoteBanSystem __instance)=>OrbitOverlay.Current?.PrimeVoteKickState(__instance);private static void Postfix(VoteBanSystem __instance,bool __1){if(__1)OrbitOverlay.Current?.PrimeVoteKickState(__instance);else OrbitOverlay.Current?.ObserveVoteKickState(__instance);}}
