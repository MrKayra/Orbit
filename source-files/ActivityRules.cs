namespace OrbitMenu;
internal sealed class KillLedger
{
    private readonly HashSet<byte> dead=new();
    internal bool Confirm(byte victim,bool aliveBefore,bool deadAfter) => aliveBefore && deadAfter && dead.Add(victim);
    internal void MarkAlive(byte victim)=>dead.Remove(victim);
    internal void Clear()=>dead.Clear();
}
