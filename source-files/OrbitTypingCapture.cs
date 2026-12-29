using HarmonyLib;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    internal static bool CapturesKeyboard()=>Current is { } current&&current.Open&&(current.focusedInput>=0||current.recordingKey>=0);
    internal static bool ConsumesGameKeys()
    {
        if(CapturesKeyboard())return true;
        var current=Current;if(current==null||current.NativeChatTyping())return false;
        for(var i=0;i<current.bindingKeys.Length;i++)
            if(current.bindingKeys[i]!=KeyCode.None&&Input.GetKeyDown(current.bindingKeys[i])&&InputModifiers()==current.bindingMods[i])return true;
        return false;
    }
    private bool NativeChatTyping(){var hud=ExistingHud();return hud&&hud.Chat&&hud.Chat.IsOpenOrOpening&&hud.Chat.freeChatField&&hud.Chat.freeChatField.textArea&&hud.Chat.freeChatField.textArea.hasFocus;}
}
[HarmonyPatch(typeof(KeyboardJoystick),nameof(KeyboardJoystick.Update))]
internal static class IsolateOrbitTypingMovement
{
    private static bool Prefix(KeyboardJoystick __instance)
    {if(!OrbitOverlay.ConsumesGameKeys())return true;__instance.del=Vector2.zero;return false;}
}
[HarmonyPatch(typeof(KeyboardJoystick),nameof(KeyboardJoystick.HandleHud))]
internal static class IsolateOrbitTypingActions
{private static bool Prefix()=>!OrbitOverlay.ConsumesGameKeys();}
