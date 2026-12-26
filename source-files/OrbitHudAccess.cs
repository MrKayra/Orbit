namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    // Instance creates a HUD singleton if none exists. Menu-time reads must not
    // create a HUD with missing serialized Chat and other gameplay references.
    internal static HudManager ExistingHud()=>HudManager.InstanceExists?HudManager.Instance:null!;
}
