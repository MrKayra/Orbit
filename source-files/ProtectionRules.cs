namespace OrbitMenu;

internal static class ProtectionRules
{
    internal static bool BlockKill(bool enabled,bool host,bool started,bool normal,bool ownTarget,bool alive,bool ready,bool intro,bool validKill)
        =>enabled&&host&&started&&normal&&ownTarget&&alive&&ready&&!intro&&validKill;
    internal static bool ValidRequest(bool active,bool killerAlive,bool impostor,bool outsideMeeting,bool targetStationary,bool animationsReady)
        =>active&&killerAlive&&impostor&&outsideMeeting&&targetStationary&&animationsReady;
    internal static bool RevealMask(bool enabled,bool session,bool viewerAlive)=>enabled&&session&&viewerAlive;
    internal static int RestoreMask(int baseline,bool deadViewer)=>deadViewer?2:baseline;
    internal static bool ProtectedResult(int flags,int guardian)
        =>(flags&2)==0&&((flags&4)!=0||((flags&8)!=0&&guardian>=0));
    internal static bool NeedsLocalEffect(bool reveal,bool protectedResult,bool killerOwn,bool guardianViewer)
        =>reveal&&protectedResult&&!killerOwn&&!guardianViewer;
}
