using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private sealed class DimmedMapSprite
    {
        internal readonly SpriteRenderer Renderer;
        internal Color Original,Applied;
        internal bool HasApplied;
        internal DimmedMapSprite(SpriteRenderer renderer){Renderer=renderer;Original=renderer.color;}
    }
    private readonly Dictionary<IntPtr,DimmedMapSprite> dimmedMapSprites=new();
    private IntPtr dimmedShip;
    private float nextDimmingScan;
    private void MaintainMapDimming()
    {
        var ship=ShipStatus.Instance;
        if(!dimMap||featuresPaused||!SessionScope()||!ship){RestoreMapDimming();return;}
        if(dimmedShip!=ship.Pointer){RestoreMapDimming();dimmedShip=ship.Pointer;nextDimmingScan=0;}
        if(Time.unscaledTime>=nextDimmingScan)
        {
            nextDimmingScan=Time.unscaledTime+1;
            foreach(var renderer in ship.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if(!renderer||renderer.GetComponentInParent<PlayerControl>()||renderer.GetComponentInParent<DeadBody>())continue;
                if(!dimmedMapSprites.ContainsKey(renderer.Pointer))dimmedMapSprites.Add(renderer.Pointer,new DimmedMapSprite(renderer));
            }
            foreach(var key in dimmedMapSprites.Where(p=>!p.Value.Renderer).Select(p=>p.Key).ToArray())dimmedMapSprites.Remove(key);
        }
        var multiplier=1-Mathf.Clamp(mapDarkness,0,.9f);
        foreach(var item in dimmedMapSprites.Values)
        {
            if(!item.Renderer)continue;var value=item.Renderer.color;
            if(!item.HasApplied||value!=item.Applied)item.Original=value;
            item.Applied=new Color(item.Original.r*multiplier,item.Original.g*multiplier,item.Original.b*multiplier,item.Original.a);
            item.Renderer.color=item.Applied;item.HasApplied=true;
        }
    }
    private void RestoreMapDimming()
    {
        foreach(var item in dimmedMapSprites.Values)if(item.Renderer&&item.HasApplied&&item.Renderer.color==item.Applied)item.Renderer.color=item.Original;
        dimmedMapSprites.Clear();dimmedShip=IntPtr.Zero;
    }
}
