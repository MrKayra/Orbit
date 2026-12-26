namespace OrbitMenu;

internal enum VentCleaningProgress { Waiting, Complete, TimedOut }
internal sealed class VentCleaningRequest
{
    private float expires,releaseAfter;
    private bool observed;
    internal void Begin(float now){expires=now+4;releaseAfter=0;observed=false;}
    internal VentCleaningProgress Observe(float now,bool cleaning,bool occupied)
    {
        if(cleaning&&!observed){observed=true;releaseAfter=now+.6f;}
        if(observed&&!occupied&&now>=releaseAfter)return VentCleaningProgress.Complete;
        return now>=expires?VentCleaningProgress.TimedOut:VentCleaningProgress.Waiting;
    }
}
