namespace OrbitMenu;

internal readonly record struct NativeRoleSlot(byte Id,string Role,bool Impostor);
internal static class RoleAllocationRules
{
    internal static bool TryBuild(IReadOnlyList<NativeRoleSlot> native,IReadOnlyDictionary<byte,string> requests,
        IReadOnlyDictionary<string,bool> teams,out Dictionary<byte,string> roles,out string reason,bool allowExtraImpostors=false)
    {
        var result=native.ToDictionary(x=>x.Id,x=>x.Role);roles=result;reason="";
        var wanted=requests.Where(x=>result.ContainsKey(x.Key)).ToDictionary(x=>x.Key,x=>x.Value);
        if(wanted.Values.Any(x=>!teams.ContainsKey(x))){reason="A requested living role is unavailable.";return false;}
        if(allowExtraImpostors)
        {
            foreach(var pick in wanted)roles[pick.Key]=pick.Value;
            var impostors=roles.Count(x=>teams[x.Value]);
            if(impostors==0||impostors==native.Count)
            {reason="The custom plan needs at least one crewmate and one impostor.";return false;}
            PreserveRoleSlots(native,wanted,teams,roles,true);
            return true;
        }
        var budget=native.Count(x=>x.Impostor);
        var forcedImpostors=wanted.Count(x=>teams[x.Value]);
        var forcedCrew=wanted.Count(x=>!teams[x.Value]);
        if(forcedImpostors>budget||native.Count-forcedCrew<budget)
        {reason=$"This plan needs {budget} impostor slots. Leave enough players Automatic or choose an impostor role.";return false;}
        foreach(var pick in wanted)roles[pick.Key]=pick.Value;
        var lostCrew=native.Where(x=>!x.Impostor&&wanted.TryGetValue(x.Id,out var r)&&teams[r]).Select(x=>x.Role).ToList();
        var lostImpostors=native.Where(x=>x.Impostor&&wanted.TryGetValue(x.Id,out var r)&&!teams[r]).Select(x=>x.Role).ToList();
        var count=result.Count(x=>teams[x.Value]);
        foreach(var slot in native.Where(x=>!wanted.ContainsKey(x.Id)).OrderBy(x=>x.Role=="Impostor"?0:1).ThenBy(x=>x.Id))
        {
            if(count>budget&&teams[roles[slot.Id]])
            {roles[slot.Id]=lostCrew.Count>0?Take(lostCrew):"Crewmate";count--;}
            else if(count<budget&&!teams[roles[slot.Id]])
            {roles[slot.Id]=lostImpostors.Count>0?Take(lostImpostors):"Impostor";count++;}
        }
        if(count!=budget){reason="The requested team allocation could not be balanced.";return false;}
        PreserveRoleSlots(native,wanted,teams,roles,false);
        return true;
    }
    private static void PreserveRoleSlots(IReadOnlyList<NativeRoleSlot> native,IReadOnlyDictionary<byte,string> wanted,
        IReadOnlyDictionary<string,bool> teams,Dictionary<byte,string> roles,bool allowExtraImpostors)
    {
        var original=native.GroupBy(x=>x.Role).ToDictionary(x=>x.Key,x=>x.Count());
        var counts=roles.Values.GroupBy(x=>x).ToDictionary(x=>x.Key,x=>x.Count());
        foreach(var requested in wanted.Values.Distinct().OrderBy(x=>x,StringComparer.Ordinal))
        {
            if(allowExtraImpostors&&(teams[requested]||requested=="Crewmate"))continue;
            var permitted=Math.Max(original.GetValueOrDefault(requested),wanted.Count(x=>x.Value==requested));
            foreach(var donor in native.Where(x=>!wanted.ContainsKey(x.Id)).OrderBy(x=>x.Id))
            {
                if(counts.GetValueOrDefault(requested)<=permitted)break;
                if(roles[donor.Id]!=requested)continue;
                // Restore a displaced role of the same team, preferring the
                // original role of a player whose assignment was changed.
                var replacement=native.Where(x=>x.Role!=requested&&teams[x.Role]==teams[requested]&&
                        counts.GetValueOrDefault(x.Role)<original[x.Role])
                    .OrderBy(x=>wanted.ContainsKey(x.Id)?0:1).ThenBy(x=>x.Id).Select(x=>x.Role).FirstOrDefault();
                replacement??=teams[requested]?"Impostor":"Crewmate";
                if(replacement==requested)continue;
                roles[donor.Id]=replacement;counts[requested]--;
                counts[replacement]=counts.GetValueOrDefault(replacement)+1;
            }
        }
    }
    internal static void ApplyCrewDefault(Dictionary<byte,string> roles,byte localId,string crewRole,
        IReadOnlyDictionary<byte,string> requests,IReadOnlyDictionary<string,bool> teams)
    {
        if(!teams.TryGetValue(crewRole,out var isImpostor)||isImpostor)return;
        foreach(var id in roles.Keys.ToArray())
            if(id!=localId&&!requests.ContainsKey(id)&&teams.TryGetValue(roles[id],out var originalImpostor)&&!originalImpostor)roles[id]=crewRole;
    }
    private static string Take(List<string> roles){var role=roles[0];roles.RemoveAt(0);return role;}
}

internal static class HostToolsRules
{
    internal static bool CanSelect(bool connected,bool host,bool normal,bool started)=>connected&&host&&normal&&!started;
    internal static bool CanKick(bool connected,bool host,bool loaded,bool sameLobby,bool sameIdentity,bool own,bool valid,bool nativeAllows)
        =>connected&&host&&loaded&&sameLobby&&sameIdentity&&!own&&valid&&nativeAllows;
    internal static bool CanChooseDeath(bool enabled,bool connected,bool host,bool normal,bool own,bool started,bool dead,bool disconnected,bool consumed)
        =>enabled&&connected&&host&&normal&&own&&started&&dead&&!disconnected&&!consumed;
    internal static bool BypassOwnSabotage(bool enabled,bool own,bool host)=>enabled&&own&&host;
    internal static bool SabotageButton(bool enabled,bool ownAlive,bool noCooldown,bool overlap,float timer,bool active,bool blockedByDoors)
        =>enabled&&ownAlive&&!blockedByDoors&&(!active||overlap)&&(timer<=0||noCooldown);
}
