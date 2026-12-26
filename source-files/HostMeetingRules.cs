namespace OrbitMenu;
internal readonly record struct HostBallot(byte Voter,byte Target);
internal static class HostMeetingRules
{
    internal const int MaxBallots=240;
    internal static bool CanChoose(bool connected,bool host,bool started,int state,bool failed,bool intro,bool exile)
        =>connected&&host&&started&&state>=1&&state<=3&&!failed&&!intro&&!exile;
    internal static bool Ready(IReadOnlyList<(bool Dead,bool Voted)> rows)
        =>rows.Count>0&&rows.All(row=>row.Dead||row.Voted);
    internal static bool TryAdjust(IReadOnlyList<HostBallot> original,IReadOnlyDictionary<byte,int> changes,
        byte? lead,byte bonusVoter,IReadOnlySet<byte> targets,byte ignored,out HostBallot[] result,out byte? winner,out bool tie)
    {
        result=original.ToArray();winner=null;tie=false;
        if(original.Count>MaxBallots||changes.Keys.Any(id=>!targets.Contains(id))||lead.HasValue&&!targets.Contains(lead.Value))return false;
        var ballots=original.ToList();
        foreach(var change in changes.OrderBy(p=>p.Key))
        {
            var amount=Math.Clamp(change.Value,-30,30);
            if(amount<0)
                for(var i=ballots.Count-1;i>=0&&amount<0;i--)
                    if(ballots[i].Target==change.Key){ballots[i]=ballots[i] with {Target=ignored};amount++;}
            if(amount>0)
                for(var i=0;i<amount;i++)ballots.Add(new HostBallot(bonusVoter,change.Key));
        }
        if(lead.HasValue)
        {
            var other=ballots.Where(b=>targets.Contains(b.Target)&&b.Target!=lead.Value)
                .GroupBy(b=>b.Target).Select(g=>g.Count()).DefaultIfEmpty(0).Max();
            var own=ballots.Count(b=>b.Target==lead.Value);
            if(own<=other)
                for(;own<other+1;own++)ballots.Add(new HostBallot(bonusVoter,lead.Value));
        }
        if(ballots.Count>MaxBallots)return false;
        var tally=ballots.Where(b=>targets.Contains(b.Target)).GroupBy(b=>b.Target)
            .Select(g=>(Target:g.Key,Count:g.Count())).OrderByDescending(t=>t.Count).ToArray();
        tie=tally.Length==0||tally.Length>1&&tally[0].Count==tally[1].Count;
        if(!tie)winner=tally[0].Target;
        result=ballots.ToArray();return true;
    }
}
