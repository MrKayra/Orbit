using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    internal void ExplainAction(string message,float cooldown=1)=>notice=message;
    private string HostToolReason(string action,bool prematch=false)
    {
        var c=AmongUsClient.Instance;
        if(!c||!c.AmConnected)return action+": join a lobby first.";
        if(prematch&&c.IsGameStarted)return action+": choose roles before the match starts.";
        if(!prematch&&!c.IsGameStarted)return action+": start a round first.";
        return action+": the current meeting, player or game state does not permit this action.";
    }
}
