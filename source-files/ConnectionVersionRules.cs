namespace OrbitMenu;
internal sealed class ConnectionVersionRules
{
    internal static bool OnlineHosting(string mode,bool hostingIntent)=>mode=="OnlineGame"&&hostingIntent;
    private bool frozen,registered;
    internal bool Resolve(bool desired)=>frozen?registered:desired;
    internal void Begin(bool desired){if(frozen)return;registered=desired;frozen=true;}
    internal void End(){frozen=false;registered=false;}
}
