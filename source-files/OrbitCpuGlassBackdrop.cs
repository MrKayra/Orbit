using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

// Read the actual backbuffer rectangle: no camera target, shader UV or world projection.
internal sealed class OrbitCpuGlassBackdrop
{
    private Texture2D? pixels,blur;
    private GUIStyle? style;
    private (int X,int Y,int Width,int Height) crop;
    private Color[] colors=Array.Empty<Color>();
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>? upload;
    private float nextCapture,radius;
    internal void Maintain(Camera? camera,Rect panel,bool visible,float cornerRadius)
    {
        if(!visible||Screen.width<=0||Screen.height<=0){Release();return;}
        var next=GlassLayoutRules.PixelCrop(panel.x,panel.y,panel.width,panel.height,Screen.width,Screen.height);
        if(next!=crop)nextCapture=0;crop=next;radius=cornerRadius;
        if(pixels&&pixels!.width==crop.Width&&pixels.height==crop.Height)return;
        Release();crop=next;
        pixels=new Texture2D(crop.Width,crop.Height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
        blur=new Texture2D(Math.Max(2,crop.Width/24),Math.Max(2,crop.Height/24),TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        colors=new Color[blur.width*blur.height];upload=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(colors.Length);
        style??=new GUIStyle{border=new RectOffset(),padding=new RectOffset()};style.normal.background=blur;
    }
    internal void Capture()
    {
        if(Event.current.type!=EventType.Repaint||!pixels||!blur||Time.unscaledTime<nextCapture)return;
        if(nextCapture<=0||Time.unscaledTime-nextCapture>.2f)nextCapture=Time.unscaledTime;
        nextCapture+=1f/30f;var previous=RenderTexture.active;
        try
        {
            RenderTexture.active=null;
            pixels!.ReadPixels(new Rect(crop.X,crop.Y,crop.Width,crop.Height),0,0,false);
            var data=pixels.GetPixels32().AsSpan();var width=blur!.width;var height=blur.height;
            for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            {
                var left=x*crop.Width/width;var right=(x+1)*crop.Width/width;
                var bottom=y*crop.Height/height;var top=(y+1)*crop.Height/height;
                float r=0,g=0,b=0;var count=0;
                for(var sy=bottom;sy<top;sy+=2)for(var sx=left;sx<right;sx+=2)
                {var c=data[sy*crop.Width+sx];r+=c.r;g+=c.g;b+=c.b;count++;}
                var px=(x+.5f)*crop.Width/width;var py=(y+.5f)*crop.Height/height;
                var dx=Math.Max(radius-px,Math.Max(0,px-(crop.Width-radius)));
                var dy=Math.Max(radius-py,Math.Max(0,py-(crop.Height-radius)));
                var alpha=dx*dx+dy*dy>radius*radius?0:1;
                colors[y*width+x]=new Color(r/(255*count),g/(255*count),b/(255*count),alpha);
            }
            colors.AsSpan().CopyTo(upload!.AsSpan());blur.SetPixels(upload);blur.Apply(false,false);
        }
        catch(Exception ex){nextCapture=Time.unscaledTime+5;Plugin.Instance.Log.LogWarning("Screen-region blur: "+ex.Message);}
        finally{RenderTexture.active=previous;}
    }
    internal void Draw(Rect panel,float opacity,float scale)
    {
        style??=new GUIStyle{border=new RectOffset(),padding=new RectOffset()};var saved=GUI.color;
        GUI.color=new Color(1,1,1,opacity);try{GUI.Box(panel,"",style);}finally{GUI.color=saved;}
    }
    internal void Release()
    {if(pixels)Object.Destroy(pixels);if(blur)Object.Destroy(blur);pixels=blur=null;colors=Array.Empty<Color>();upload=null;if(style!=null)style.normal.background=null;nextCapture=0;}
}
