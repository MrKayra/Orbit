namespace OrbitMenu;

internal sealed class JudgeVoteTracker
{
    internal readonly record struct Vote(byte Judge,byte Target,ushort Nonce);
    private readonly Dictionary<byte,Vote> votes=new();
    private long meeting;
    internal IReadOnlyCollection<Vote> Votes=>votes.Values;
    internal void Begin(long id)
    {if(id==meeting)return;votes.Clear();meeting=id;}
    internal void Observe(byte judge,byte target,ushort nonce){
        if(judge>=250||target>=250)return;
        votes[judge]=new(judge,target,nonce);
    }
    internal void Reset(){votes.Clear();meeting=0;}
}

internal static class MeetingSlot
{
    internal static (float X,float Scale) Place(float left,float right,int slot,int count,int capacity,float width){
        var span=MathF.Abs(right-left);
        if(!float.IsFinite(span)||span<.01f){left=-.75f;right=.75f;span=1.5f;}
        var intervals=Math.Max(1,Math.Max(count,capacity)-1);
        float x=left+(right-left)*(slot/(float)intervals);
        float scale=count<2?1f:MathF.Min(1f,.9f*span/intervals/MathF.Max(.01f,width));
        return (x,scale);
    }
}
