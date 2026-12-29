namespace OrbitMenu;

internal static class ShipControlRules
{
    internal static bool RequestAuthority(bool connected,bool practice,bool loaded,bool started,bool intro,bool meeting)
        =>loaded&&(practice||connected&&started)&&!intro&&!meeting;
    internal static bool ShouldRepair(bool wasActive,bool requested,int owners,bool active)
        =>!wasActive&&requested&&owners==0&&active;
    internal const float DoorSyncSeconds=5f;
    internal const float VentScanSeconds=.5f;
    internal const float SabotageActionSeconds=1f;
    internal static bool Authority(bool connected,bool host,bool practice,bool loaded,bool started,bool intro,bool meeting)
        =>loaded&&(practice||connected&&host&&started)&&!intro&&!meeting;
    internal static bool Due(float now,float next)=>float.IsFinite(now)&&float.IsFinite(next)&&now>=next;
    internal static bool RealVent(int id,IEnumerable<int> available)=>id>=0&&id<=255&&available.Contains(id);
    internal static bool CanBoot(bool enabled,bool authority,bool connectedPlayer,bool inside,int vent,IEnumerable<int> available)
        =>enabled&&authority&&connectedPlayer&&inside&&RealVent(vent,available);
    internal static float Remaining(float original,float since,float now)
        =>Math.Max(0,float.IsFinite(original)&&float.IsFinite(since)&&float.IsFinite(now)?original-Math.Max(0,now-since):0);
    // Native SwitchSystem XORs the low bits into ActualSwitches. Send a
    // nonzero mask whose resulting switch state differs from ExpectedSwitches.
    internal static byte LightDamage(byte actual,byte expected)
        =>(byte)(128|(((actual^1)&31)!=(expected&31)?1:2));
    internal static bool OpeningDoor(byte amount,byte actionMask,byte openOp)=>(amount&actionMask)==openOp;
}
