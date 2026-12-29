using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    [HideFromIl2Cpp]
    private Texture2D VoteControlTexture(int kind)
    {
        const int side=96;var texture=new Texture2D(side,side,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color[side*side];
        for(var y=0;y<side;y++)for(var x=0;x<side;x++)
        {
            var sample=Color.clear;
            for(var sy=0;sy<2;sy++)for(var sx=0;sx<2;sx++)
            {
                var px=x+.25f+sx*.5f;var py=y+.25f+sy*.5f;
                var inside=VoteIconRules.Inside(kind,px,py);var outline=false;
                if(!inside)for(var i=0;i<8;i++){var angle=i*Mathf.PI/4;if(VoteIconRules.Inside(kind,px+Mathf.Cos(angle)*1.8f,py+Mathf.Sin(angle)*1.8f)){outline=true;break;}}
                var c=inside?Color.Lerp(new Color(.78f,.88f,.95f),Color.white,py/96):outline?new Color(.015f,.025f,.035f,1):Color.clear;
                sample+=c*.25f;
            }
            pixels[y*side+x]=sample;
        }
        texture.SetPixels(new Il2CppStructArray<Color>(pixels));texture.Apply();textures.Add(texture);return texture;
    }
}
