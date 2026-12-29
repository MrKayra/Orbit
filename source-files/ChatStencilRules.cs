namespace OrbitMenu;

// Native ChatBubble.SetCosmetics uses PoolIndex + 51 as the stencil reference.
// The native chat mask shader renders references only through 200, even though
// an 8-bit stencil can represent 255. Keep retained rows in the verified shader range.
internal static class ChatStencilRules
{
    internal const int First=51,Count=150,Last=First+Count-1;
    internal static int Normalize(int reference,int poolIndex)
    {
        var offset=reference>=First?(long)reference-First:poolIndex;
        return First+(int)((offset%Count+Count)%Count);
    }
    internal static int Available(int preferred,HashSet<int> used)
    {
        for(var i=0;i<Count;i++){
            var slot=First+(preferred-First+i)%Count;
            if(used.Add(slot))return slot;
        }
        return preferred;
    }
}
