namespace OrbitMenu;

/// <summary>Pure rules shared by the local information views and host startup action.</summary>
public static class InsightRules
{
    private static readonly string[] livingRoles={"Crewmate","Impostor","Scientist","Engineer","Shapeshifter","Noisemaker","Phantom","Tracker","Detective","Viper","Judge"};
    public static IReadOnlyList<string> GhostRoles {get;}=Array.AsReadOnly(new[]{"CrewmateGhost","ImpostorGhost","GuardianAngel","SpiritGuide"});
    public static IReadOnlyList<string> CrewRoleChoices {get;}=Array.AsReadOnly(new[]{"Automatic","Crewmate","Scientist","Engineer","Noisemaker","Tracker","Detective","Judge"});
    public static string NormalizeDeathRole(string? value)=>GhostRoles.FirstOrDefault(x=>string.Equals(x,value,StringComparison.OrdinalIgnoreCase))??"CrewmateGhost";
    public static string NormalizeCrewRole(string? value)=>CrewRoleChoices.FirstOrDefault(x=>string.Equals(x,value,StringComparison.OrdinalIgnoreCase))??"Automatic";
    public static IReadOnlyList<string> LivingRoles {get;}=Array.AsReadOnly(livingRoles);

    public static string NormalizeStartRole(string? value)
    {
        foreach(var role in livingRoles)if(string.Equals(role,value,StringComparison.OrdinalIgnoreCase))return role;
        return "Crewmate";
    }
    public static bool IsLivingRole(string? value)=>livingRoles.Contains(value,StringComparer.Ordinal);
    public static bool CanAssignAtStart(bool enabled,bool connected,bool host,bool freePlay,bool normalMode,
        bool started,bool roleAssigned,bool alive)
        =>enabled&&connected&&host&&!freePlay&&normalMode&&started&&roleAssigned&&alive;
    public static bool GhostMessageVisible(bool enabled,bool senderDead,bool localDead,bool connected)
        =>enabled&&senderDead&&!localDead&&connected;
    public static bool CanOverrideSelectedRole(bool enabled,bool connected,bool host,bool freePlay,bool normalMode,
        bool localPlayer,bool inSelection,bool livingRole)
        =>enabled&&connected&&host&&!freePlay&&normalMode&&localPlayer&&inSelection&&livingRole;
    public static bool ProtectionVisible(bool enabled,bool connected,bool playerAlive,bool removed,float now,float expires)
        =>enabled&&connected&&playerAlive&&!removed&&float.IsFinite(now)&&float.IsFinite(expires)&&now<expires;
}

/// <summary>Arms on a detected host round start, never on a toggle change mid-round.</summary>
public sealed class StartRoleGate
{
    private bool pending,armed;
    private float expires;
    private string role="Crewmate";
    public bool Pending=>pending;

    public void Arm(bool enabled,bool connected,bool host,bool freePlay,bool normalMode,string selected,float now)
    {
        if(armed)return;
        armed=true;
        pending=enabled&&connected&&host&&!freePlay&&normalMode&&float.IsFinite(now)&&InsightRules.IsLivingRole(selected);
        role=InsightRules.NormalizeStartRole(selected);expires=now+20;
    }
    public bool TryBegin(bool enabled,bool connected,bool host,bool freePlay,bool normalMode,bool started,
        bool roleAssigned,bool alive,float now,out string selected)
    {
        selected=role;
        if(!pending)return false;
        if(!float.IsFinite(now)||now>=expires||!enabled||!connected||!host||freePlay||!normalMode||!alive){pending=false;return false;}
        if(!InsightRules.CanAssignAtStart(enabled,connected,host,freePlay,normalMode,started,roleAssigned,alive))return false;
        // Consume before the RPC. An exception or rejected request must not spam role changes.
        pending=false;return true;
    }
    public void Cancel(){pending=false;armed=false;}
}

/// <summary>Detects a round only after observing this host in its lobby.</summary>
public sealed class HostRoundStartObserver
{
    private bool observed,wasStarted,wasHost;
    private int gameId;
    public bool Observe(bool connected,int currentGameId,bool started,bool host)
    {
        if(!connected){observed=false;wasStarted=false;wasHost=false;return false;}
        var begins=observed&&gameId==currentGameId&&!wasStarted&&started&&wasHost&&host;
        observed=true;gameId=currentGameId;wasStarted=started;wasHost=host;
        return begins;
    }
}
