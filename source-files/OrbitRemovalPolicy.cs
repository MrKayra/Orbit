using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using InnerNet;
using UnityEngine;
namespace OrbitMenu;

internal static class ManualRemovalScope
{
    [ThreadStatic]internal static int Depth;
    internal static readonly ManualRemovalRules ServerPermits=new();
    internal static long Blocked;internal static int GameKey;
    private static readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
    internal static float Now=>(float)Clock.Elapsed.TotalSeconds;
    internal static readonly System.Collections.Concurrent.ConcurrentQueue<(int Target,string Kind)> Pending=new();
    internal static void Block(int target,string kind){System.Threading.Interlocked.Increment(ref Blocked);if(Pending.Count<128)Pending.Enqueue((target,kind));}
}
public sealed partial class OrbitOverlay
{
    private void DrainAutomaticRemovals(){for(var i=0;i<8&&ManualRemovalScope.Pending.TryDequeue(out var pending);i++)AutomaticRemovalNotice(pending.Target,pending.Kind);}
    [HideFromIl2Cpp]
    internal void AutomaticRemovalNotice(int target,string kind)
    {
        var c=AmongUsClient.Instance;var data=c?c.FindClientById(target):null;
        var name=Clean(data?.Character?.Data?.PlayerName??data?.PlayerName??("client "+target),36);
        PublishOrbitNotice("Blocked a local automatic "+kind+" request for "+name+". Orbit is notification-only. Independent server enforcement cannot be blocked here.",OrbitNoticeKind.Warning,"AUTOMATIC REMOVAL BLOCKED",10,"auto-removal:"+(c?c.GameId:0)+":"+target,10);
        Plugin.Instance.Log.LogWarning("Automatic local removal blocked: target="+target+", kind="+kind);
    }
}

[HarmonyPatch(typeof(InnerNetClient),nameof(InnerNetClient.KickPlayer))]
internal static class PreventAutomaticClientKick
{
    [HarmonyPriority(Priority.First)]private static bool Prefix(int __0)
    {
        if(ManualRemovalScope.Depth>0){var c=AmongUsClient.Instance;ManualRemovalScope.GameKey=c?c.GameId:0;ManualRemovalScope.ServerPermits.Authorize(ManualRemovalScope.GameKey,__0,ManualRemovalScope.Now);return true;}
        ManualRemovalScope.Block(__0,"kick/ban");return false;
    }
}
[HarmonyPatch(typeof(InnerNetClient),nameof(InnerNetClient.SendLateRejection))]
internal static class PreventAutomaticLateRejection
{
    [HarmonyPriority(Priority.First)]private static bool Prefix(int __0)
    {ManualRemovalScope.Block(__0,"late-rejection");return false;}
}
[HarmonyPatch(typeof(InnerNetServer),nameof(InnerNetServer.KickPlayer))]
internal static class PreventAutomaticLocalServerKick
{
    [HarmonyPriority(Priority.First)]private static bool Prefix(int __0)
    {
        if(ManualRemovalScope.Depth>0||ManualRemovalScope.ServerPermits.Consume(ManualRemovalScope.GameKey,__0,ManualRemovalScope.Now))return true;
        ManualRemovalScope.Block(__0,"local-server removal");return false;
    }
}
[HarmonyPatch(typeof(BanMenu),nameof(BanMenu.Kick))]
internal static class NativeManualRemovalScope
{
    private static void Prefix()=>ManualRemovalScope.Depth++;
    private static Exception? Finalizer(Exception? __exception){ManualRemovalScope.Depth=Math.Max(0,ManualRemovalScope.Depth-1);return __exception;}
}
