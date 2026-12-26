using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    internal bool OrbitOwnsPoint(Vector2 screenPoint)
    {
        if(!Open)return startupPopup&&StartupBox().Contains(screenPoint/CurrentScale());
        var scale=CurrentScale();var point=screenPoint/scale;
        return dragging||resizeEdges!=0||new Rect(panel.x-8,panel.y-8,panel.width+16,panel.height+16).Contains(point)||
            infoMessage.Length>0&&infoPopup.Contains(point);
    }
    internal bool OrbitOwnsPointer()=>OrbitOwnsPoint(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y));
    private void DefocusNativeChat()
    {var hud=ExistingHud();if(hud&&hud.Chat&&hud.Chat.freeChatField)hud.Chat.freeChatField.Unfocus();}
}
