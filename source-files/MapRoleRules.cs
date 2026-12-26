namespace OrbitMenu;

internal static class MapRoleRules
{
    internal static string Normalize(string? value,IEnumerable<string> known)
    {
        if(value=="*")return "*";
        var valid=new HashSet<string>(known,StringComparer.Ordinal);
        return string.Join("|",(value??"").Split('|',StringSplitOptions.RemoveEmptyEntries)
            .Where(valid.Contains).Distinct().OrderBy(static s=>s,StringComparer.Ordinal));
    }
    internal static bool Includes(string filter,string role,bool dead,bool includeDead)=>
        (!dead||includeDead)&&(filter=="*"||filter.Split('|').Contains(role,StringComparer.Ordinal));
    internal static string Toggle(string filter,string role,IEnumerable<string> known)
    {
        var selected=new HashSet<string>(filter=="*"?Array.Empty<string>():filter.Split('|'),StringComparer.Ordinal);
        if(!selected.Add(role))selected.Remove(role);
        return Normalize(string.Join("|",selected),known);
    }
    internal static float WheelZoom(float zoom,float notches)
    {
        if(!float.IsFinite(zoom))zoom=1;
        if(!float.IsFinite(notches))return Math.Clamp(zoom,OverlayRules.MinimumZoom,OverlayRules.MaximumZoom);
        return Math.Clamp(zoom*(float)Math.Pow(1.18,Math.Clamp(notches,-32,32)),OverlayRules.MinimumZoom,OverlayRules.MaximumZoom);
    }
    internal static bool MeetingCanRoam(bool enabled,bool connected,int state,bool exile,bool intro)=>
        enabled&&connected&&!exile&&!intro&&state is >=1 and <=3;
}
