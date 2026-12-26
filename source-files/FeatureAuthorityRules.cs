namespace OrbitMenu;
internal enum FeatureAuthority { Local, NativeRequest, Host, HostOrGrant }
internal static class FeatureAuthorityRules
{
    internal static FeatureAuthority For(string name)=>name switch
    {
        "Assign Player Roles" or "Allow Extra Impostors" or "Select Meeting Winner" or "Force End" or "Force Round End" or
        "Kick Early Emergency Calls" or "Kick Below Level" or
        "Critical Rescue" or "Emergency Sabotage Repair" or "Prevent Game End" or "No Kill Restrictions" or
        "Force Start" or "Minimum Player Level" or "Vote Protection" or "Meeting Vote Controls" or "Disable Cameras" or "Kill During Phantom" or
        "Reduced Shapeshifter Cooldown" or "No Ghost Ability Cooldowns" or "Round Start Shield" or "Anti-Bot CAPTCHA" or
        "Validate Task Completions" or "Validate Meeting Requests" or "Startup Task-Win Guard" or "AntiCrash Diagnostics" or
        "Player Movement" or "Player Speed" or "Apply Speed" or "Freeze Movement" or "Restore Speed" or
        "Invisibility" or "Enable Invisibility" or "Disable Invisibility" or "No Phantom Animations" or "Fast Viper Dissolve" => FeatureAuthority.Host,
        "Allow Multiple Sabotages" or
        "Set Starting Role" or "Set Ghost Role" => FeatureAuthority.HostOrGrant,
        "Keep Doors Closed" or "Disable Vents" or "Activate All Sabotages" or
        "No Kill Cooldown" or "No Sabotage Cooldown" or "Immortality" or "Auto-Repair Sabotage" or "Unlimited Emergency Meetings" or "Ignore Judge Task Requirement" or
        "Sabotage While Vented" or "Eject Vent Occupants" or "Kick" or "Confirm Kick" => FeatureAuthority.NativeRequest,
        _ => FeatureAuthority.Local
    };
    internal static bool Available(FeatureAuthority authority,bool host,bool grant,bool freeplay)
        =>authority is FeatureAuthority.Local or FeatureAuthority.NativeRequest||freeplay||host||authority==FeatureAuthority.HostOrGrant&&grant;
    internal static string Explanation(FeatureAuthority authority)=>authority switch
    {
        FeatureAuthority.Host=>"Requires the lobby host. These changes cannot be authorized by a normal remote client.",
        FeatureAuthority.HostOrGrant=>"Requires hosting, Practice, or permission from a compatible Orbit host with tool sharing enabled. A normal non-Orbit host cannot grant this.",
        FeatureAuthority.NativeRequest=>"Uses your own native client request. It can be tried without hosting; the remote host/server may still reject it.",
        _=>"Changes your local presentation or controls."
    };
}
