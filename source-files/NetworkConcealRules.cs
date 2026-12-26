namespace OrbitMenu;
internal static class NetworkConcealRules
{
    internal static bool HasAuthority(bool host,bool practice)=>host||practice;
    internal static float AnimationWindow(float charge,float poof,float ping)
    {
        static float Finite(float v,float fallback)=>float.IsFinite(v)?Math.Clamp(v,0,10):fallback;
        return Math.Max(3,Finite(charge,1)+Finite(poof,1)+.5f)+Math.Clamp(Finite(ping,0)*2,0,3);
    }
}
