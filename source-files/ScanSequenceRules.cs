namespace OrbitMenu;
public enum ScanStep { None,Waiting,Walking,Scanning,Finishing,Complete,Cancelled }
public enum ScanAction { None,Walk,StartScan,StopScan,Restore }
/// <summary>One-shot native scanner actions with bounded queue and approach waits.</summary>
public sealed class ScanSequenceClock
{
    public ScanStep Step{get;private set;}
    private float deadline,duration;
    public void Begin(float now,float scanDuration)
    {
        Step=float.IsFinite(now)?ScanStep.Waiting:ScanStep.Cancelled;
        duration=float.IsFinite(scanDuration)?Math.Clamp(scanDuration,1,60):10;
        deadline=now+3;
    }
    public float Remaining(float now)=>float.IsFinite(now)?Math.Max(0,deadline-now):0;
    public ScanAction Tick(float now,bool ownsPad,bool onPad)
    {
        if(Step is ScanStep.None or ScanStep.Complete or ScanStep.Cancelled)return ScanAction.None;
        if(!float.IsFinite(now)||Step is ScanStep.Walking or ScanStep.Scanning&&!ownsPad)
        {Step=ScanStep.Cancelled;return ScanAction.Restore;}
        switch(Step)
        {
            case ScanStep.Waiting:
                if(ownsPad){Step=ScanStep.Walking;deadline=now+8;return ScanAction.Walk;}
                if(now>=deadline){Step=ScanStep.Cancelled;return ScanAction.Restore;}
                break;
            case ScanStep.Walking:
                if(onPad){Step=ScanStep.Scanning;deadline=now+duration;return ScanAction.StartScan;}
                if(now>=deadline){Step=ScanStep.Cancelled;return ScanAction.Restore;}
                break;
            case ScanStep.Scanning:
                if(now>=deadline){Step=ScanStep.Finishing;deadline=now+.35f;return ScanAction.StopScan;}
                break;
            case ScanStep.Finishing:
                if(now>=deadline){Step=ScanStep.Complete;return ScanAction.Restore;}
                break;
        }
        return ScanAction.None;
    }
    public void Cancel(){Step=ScanStep.Cancelled;}
}
