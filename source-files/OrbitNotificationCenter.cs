namespace OrbitMenu;
internal enum OrbitNoticeKind { Info, Success, Warning, Kill, Protection, VoteKick }
internal sealed class OrbitNotice
{
    internal int Id,Count=1;
    internal string Title="",Body="",Key="";
    internal OrbitNoticeKind Kind;
    internal float Created,Updated,Expires,Duration;
}
internal sealed class OrbitNotificationCenter
{
    private readonly List<OrbitNotice> active=new(),history=new();
    private int sequence;
    internal IReadOnlyList<OrbitNotice> Active=>active;
    internal IReadOnlyList<OrbitNotice> History=>history;
    internal static int Priority(OrbitNoticeKind kind)=>kind is OrbitNoticeKind.Warning or OrbitNoticeKind.Protection?2:kind is OrbitNoticeKind.VoteKick or OrbitNoticeKind.Kill?1:0;
    internal void Tick(float now){active.RemoveAll(n=>now>=n.Expires);}
    internal OrbitNotice? Publish(OrbitNoticeKind kind,string title,string body,float now,float duration=5,string key="",float cooldown=1)
    {
        if(!float.IsFinite(now)||string.IsNullOrWhiteSpace(body))return null;
        duration=float.IsFinite(duration)?Math.Clamp(duration,2,15):5;
        duration=Math.Max(duration,kind switch{OrbitNoticeKind.Protection=>10,OrbitNoticeKind.Warning=>9,OrbitNoticeKind.Kill=>8,OrbitNoticeKind.VoteKick=>8,_=>2});
        duration=Math.Min(15,duration);cooldown=float.IsFinite(cooldown)?Math.Clamp(cooldown,.1f,15):1;
        title=title.Length>36?title[..36]:title;body=body.Length>240?body[..240]:body;
        Tick(now);key=key.Length==0?kind+":"+body:key;
        var existing=active.FirstOrDefault(n=>n.Key==key);
        if(existing!=null)
        {
            if(now-existing.Updated<cooldown)return existing;
            existing.Count=Math.Min(99,existing.Count+1);existing.Updated=now;existing.Expires=now+duration;existing.Duration=duration;existing.Body=body;return existing;
        }
        var recent=history.FirstOrDefault(n=>n.Key==key);
        if(recent!=null&&now-recent.Updated<cooldown)return null;
        var item=new OrbitNotice{Id=++sequence,Kind=kind,Title=title,Body=body,Key=key,Created=now,Updated=now,Duration=duration,Expires=now+duration};
        history.Insert(0,item);if(history.Count>40)history.RemoveAt(history.Count-1);
        if(active.Count>=6)
        {
            var oldest=active.OrderBy(n=>Priority(n.Kind)).ThenBy(n=>n.Updated).First();
            if(Priority(oldest.Kind)>Priority(kind))return item;
            active.Remove(oldest);
        }
        active.Add(item);return item;
    }
    internal void Dismiss(int id)=>active.RemoveAll(n=>n.Id==id);
    internal void Clear(){active.Clear();history.Clear();}
    internal static float Opacity(OrbitNotice n,float now)=>Math.Clamp((now-n.Created)/.18f,0,1)*Math.Clamp((n.Expires-now)/.35f,0,1);
}
