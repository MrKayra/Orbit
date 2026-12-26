namespace OrbitMenu;
internal static class PhantomKillRules
{
    internal static float ResumeDuration(float initial,float elapsed)=>Math.Max(.001f,initial-Math.Max(0,elapsed));
    internal static bool Active(bool enabled,bool started,bool phantom,bool invisible,bool fading,bool meeting,bool intro)
        =>enabled&&started&&phantom&&invisible&&!fading&&!meeting&&!intro;
}
