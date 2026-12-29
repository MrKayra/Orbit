namespace OrbitMenu;
internal static class VoteQueueRules
{
    internal static int Added(IEnumerable<int> deltas)=>deltas.Sum(d=>Math.Max(0,d));
    internal static int Removed(IEnumerable<int> deltas)=>deltas.Sum(d=>Math.Max(0,-d));
    internal static string Signed(int delta)=>delta>0?"+"+delta:delta.ToString();
}
