using HarmonyLib;
using BepInEx.Configuration;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

internal static class DeviceSpoofRules
{
    internal static readonly (string Value,string Label)[] Choices={
        ("Native","Actual Device"),("Android","Android"),("IPhone","iPhone / iPad"),("StandaloneSteamPC","Steam PC"),
        ("StandaloneEpicPC","Epic PC"),("StandaloneItch","Itch PC"),("StandaloneMac","Mac")};
    internal static string Normalize(string? value)=>Choices.Any(x=>x.Value==value)?value!:"Native";
}
public sealed partial class Plugin
{
    internal ConfigEntry<string> ReportedDevice=null!;
}
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]internal string ReportedDevice()=>featuresPaused?"Native":DeviceSpoofRules.Normalize(Plugin.Instance.ReportedDevice.Value);
    private float DeviceSpooferPanel()
    {
        GUI.Label(new Rect(4,0,contentWidth-8,26),"Device Spoofer",sectionTitle);
        GUI.Label(new Rect(4,30,contentWidth-8,48),"Reports the selected platform on your next connection. Does not change hardware, accounts or authentication.",small);var y=84f;
        foreach(var choice in DeviceSpoofRules.Choices){if(choice.Value!="Native"&&!Enum.TryParse<Platforms>(choice.Value,out _))continue;if(Button(0,y,contentWidth,choice.Label,Plugin.Instance.ReportedDevice.Value==choice.Value))Plugin.Instance.ReportedDevice.Value=choice.Value;y+=34;}
        GUI.Label(new Rect(4,y,contentWidth-8,45),"Applies when joining again; servers may reject or normalize a reported platform.",small);return y+50;
    }
}

// Scope the replacement to our connection handshake, never host serialization of other clients.
[HarmonyPatch(typeof(InnerNet.InnerNetClient),nameof(InnerNet.InnerNetClient.GetConnectionData))]
internal static class OwnDeviceHandshake
{
    [ThreadStatic]internal static int Depth;
    private static void Prefix()=>Depth++;
    private static Exception? Finalizer(Exception? __exception){Depth=Math.Max(0,Depth-1);return __exception;}
}
[HarmonyPatch(typeof(Constants),nameof(Constants.GetPlatformData))]
internal static class ReportDeviceInHandshake
{
    private static void Postfix(ref PlatformSpecificData __result)
    {
        if(OwnDeviceHandshake.Depth<=0||__result==null)return;
        var selected=OrbitOverlay.Current?.ReportedDevice()??"Native";
        if(selected=="Native"||!Enum.TryParse<Platforms>(selected,out var platform))return;
        __result=new PlatformSpecificData{Platform=platform,PlatformName="TESTNAME",XboxPlatformId=0,PsnPlatformId=0};
    }
}
