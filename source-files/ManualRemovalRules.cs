namespace OrbitMenu;

internal sealed class ManualRemovalRules
{
    private readonly Dictionary<(int,int),float> permits=new();private readonly object sync=new();
    internal void Authorize(int game,int target,float now){lock(sync){permits[(game,target)]=now+2;}}
    internal bool Consume(int game,int target,float now)
        {lock(sync){return permits.Remove((game,target),out var expires)&&now<=expires;}}
}
