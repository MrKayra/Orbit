namespace OrbitMenu;

internal static class IntelligenceRules
{
    internal static bool Ballot(byte target,byte pending,byte missed,byte dead)
        =>target!=pending&&target!=missed&&target!=dead;
    internal static float Advance(float remaining,float elapsed,bool paused)
        =>float.IsFinite(remaining)&&float.IsFinite(elapsed)?Math.Max(0,remaining-(paused?0:Math.Clamp(elapsed,0,1))):0;
    internal static bool Phantom(bool enabled,bool session,bool remote,bool alive,bool disconnected,bool invisible,bool fading,bool vent)
        =>enabled&&session&&remote&&alive&&!disconnected&&invisible&&!fading&&!vent;
}
