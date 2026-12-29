using HarmonyLib;
using InnerNet;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace OrbitMenu;

// Freeze the advertised protocol and local native authority checks together.
// A settings change cannot change a connection's identity halfway through loading.
internal static class OrbitNetworkVersion
{
    private static readonly ConnectionVersionRules state=new();
    private static bool hostingIntent;
    internal static bool Enabled
    {
        get
        {
            var client=AmongUsClient.Instance;
            return client&&ConnectionVersionRules.OnlineHosting(client.NetworkMode.ToString(),hostingIntent)&&state.Resolve(Desired());
        }
    }
    private static bool Desired()=>OrbitOverlay.Current?.RegisterModdedHosting()??
        (Plugin.Instance!=null&&Plugin.Instance.ShareHostTools.Value);
    internal static void PrepareHosting(){hostingIntent=true;state.End();state.Begin(Desired());}
    internal static void PrepareJoining(){hostingIntent=false;state.End();state.Begin(false);}
    internal static void BeginConnection(bool hosting)
    {
        var client=AmongUsClient.Instance;
        if(!client||!ConnectionVersionRules.OnlineHosting(client.NetworkMode.ToString(),hostingIntent)){state.End();state.Begin(false);return;}
        state.Begin(hosting&&Desired());
    }
    internal static void EndConnection(){state.End();hostingIntent=false;}
    internal static int Apply(int version)=>OrbitPeerRules.ModdedVersion(version,Enabled,version%50);
}

[HarmonyPatch(typeof(AmongUsClient),nameof(AmongUsClient.CoCreateOnlineGame))]
internal static class OrbitHostingIntent
{private static void Prefix()=>OrbitNetworkVersion.PrepareHosting();}

[HarmonyPatch]
internal static class OrbitJoiningIntent
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>AccessTools.GetDeclaredMethods(typeof(AmongUsClient)).Where(m=>
        m.Name==nameof(AmongUsClient.CoJoinOnlineGameFromCode)||m.Name==nameof(AmongUsClient.CoJoinOnlineGameFromListing)||m.Name==nameof(AmongUsClient.CoJoinOnlinePublicGame));
    private static void Prefix()=>OrbitNetworkVersion.PrepareJoining();
}

[HarmonyPatch(typeof(Constants),nameof(Constants.GetBroadcastVersion))]
internal static class OrbitModdedHostVersion
{private static void Postfix(ref int __result)=>__result=OrbitNetworkVersion.Apply(__result);}

[HarmonyPatch(typeof(Constants),nameof(Constants.GetBroadcastVersionBytes))]
internal static class OrbitModdedHostVersionBytes
{
    private static void Postfix(ref Il2CppStructArray<byte> __result)
    {
        var bytes=BitConverter.GetBytes(Constants.GetBroadcastVersion());
        if(!BitConverter.IsLittleEndian)Array.Reverse(bytes);
        __result=new Il2CppStructArray<byte>(bytes);
    }
}

[HarmonyPatch]
internal static class OrbitConnectionVersion
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>
        AccessTools.GetDeclaredMethods(typeof(InnerNetClient)).Where(m=>
            (m.Name==nameof(InnerNetClient.Connect)||m.Name==nameof(InnerNetClient.CoConnect))&&
            m.GetParameters().Length==2&&m.GetParameters()[0].ParameterType==typeof(MatchMakerModes));
    private static void Prefix(MatchMakerModes __0)=>OrbitNetworkVersion.BeginConnection(__0==MatchMakerModes.HostAndClient);
}

[HarmonyPatch(typeof(AmongUsClient),nameof(AmongUsClient.OnDisconnected))]
internal static class OrbitConnectionVersionReset
{private static void Postfix()=>OrbitNetworkVersion.EndConnection();}
