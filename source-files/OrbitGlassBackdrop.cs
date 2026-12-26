using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace OrbitMenu;

// Screen capture, exact pixel crop and a low-resolution blur remain on the GPU.
// A one-time pixel comparison verifies orientation before accepting the image.
internal sealed class OrbitGlassBackdrop
{
    private readonly OrbitCpuGlassBackdrop fallback=new();
    private RenderTexture? frame,region,quarter,soft,finished;
    private Texture2D? display,probe;
    private GUIStyle? style;
    private Rect physicalPanel;
    private (int X,int Y,int Width,int Height) crop;
    private float radius;
    private int screenWidth,screenHeight,capturedFrame=-1;
    private bool failed,calibrated,flipY;
    private static RenderTexture Create(int width,int height,string name)
    {
        var result=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default){name=name,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        if(!result.Create()){Object.Destroy(result);throw new InvalidOperationException("Blur render texture allocation failed.");}return result;
    }
    internal void Maintain(Camera? camera,Rect panel,bool visible,float cornerRadius)
    {
        physicalPanel=panel;radius=cornerRadius;
        if(!visible||Screen.width<=0||Screen.height<=0){Release();return;}
        if(failed){fallback.Maintain(camera,panel,true,cornerRadius);return;}
        var next=GlassLayoutRules.PixelCrop(panel.x,panel.y,panel.width,panel.height,Screen.width,Screen.height);
        try
        {
            if((SystemInfo.copyTextureSupport&CopyTextureSupport.RTToTexture)==0)throw new InvalidOperationException("GPU texture copies unsupported.");
            if(frame&&screenWidth==Screen.width&&screenHeight==Screen.height&&crop.Width==next.Width&&crop.Height==next.Height){crop=next;return;}
            ReleaseGpu();crop=next;screenWidth=Screen.width;screenHeight=Screen.height;
            frame=Create(screenWidth,screenHeight,"Orbit screen capture");region=Create(crop.Width,crop.Height,"Orbit exact screen region");
            quarter=Create(Math.Max(2,crop.Width/4),Math.Max(2,crop.Height/4),"Orbit blur reduction");
            soft=Create(Math.Max(2,crop.Width/24),Math.Max(2,crop.Height/24),"Orbit strong blur");
            finished=Create(Math.Max(2,crop.Width/12),Math.Max(2,crop.Height/12),"Orbit blur smoothing");
            display=new Texture2D(finished.width,finished.height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            display.SetPixels(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(new Color[display.width*display.height]));display.Apply(false,true);
            probe=new Texture2D(1,1,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            style??=new GUIStyle{border=new RectOffset(),padding=new RectOffset()};style.normal.background=display;
        }
        catch(Exception ex){UseFallback(ex);}
    }
    private Color Sample(RenderTexture? target,int x,int y)
    {RenderTexture.active=target;probe!.ReadPixels(new Rect(x,y,1,1),0,0,false);return probe.GetPixel(0,0);}
    private static float Difference(Color a,Color b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);
    private void Calibrate()
    {
        float normal=0,flipped=0;
        foreach(var point in new[]{(.2f,.2f),(.8f,.2f),(.2f,.8f),(.8f,.8f),(.5f,.5f)})
        {
            var x=crop.X+(int)((crop.Width-1)*point.Item1);var y=crop.Y+(int)((crop.Height-1)*point.Item2);
            var actual=Sample(null,x,y);normal+=Difference(actual,Sample(frame,x,y));flipped+=Difference(actual,Sample(frame,x,screenHeight-1-y));
        }
        if(Mathf.Min(normal,flipped)>1.2f)throw new InvalidOperationException("GPU screen capture does not match the displayed region.");
        flipY=flipped+.01f<normal;calibrated=true;
        Object.Destroy(probe);probe=null;
    }
    internal void Capture()
    {
        if(failed){fallback.Capture();return;}
        if(Event.current.type!=EventType.Repaint||!frame||capturedFrame==Time.frameCount)return;
        var previous=RenderTexture.active;GL.PushMatrix();
        try
        {
            RenderTexture.active=null;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(frame!);
            if(!calibrated)Calibrate();
            var sourceY=flipY?screenHeight-crop.Y-crop.Height:crop.Y;
            Graphics.CopyTexture(frame!,0,0,crop.X,sourceY,crop.Width,crop.Height,region!,0,0,0,0);
            if(flipY)Graphics.Blit(region!,quarter!,new Vector2(1,-1),new Vector2(0,1));else Graphics.Blit(region!,quarter!);
            Graphics.Blit(quarter!,soft!);Graphics.Blit(soft!,finished!);
            var width=display!.width;var height=display.height;
            var corner=Math.Min(Math.Max(1,(int)Math.Ceiling(radius*width/crop.Width)),Math.Min(width,height)/2);
            Copy(0,corner,width,height-2*corner);
            for(var y=0;y<corner;y++)
            {var dy=corner-y-.5f;var inset=(int)Math.Ceiling(corner-Math.Sqrt(corner*corner-dy*dy));Copy(inset,y,width-2*inset,1);Copy(inset,height-y-1,width-2*inset,1);}
            capturedFrame=Time.frameCount;
        }
        catch(Exception ex){RenderTexture.active=previous;UseFallback(ex);}
        finally{RenderTexture.active=previous;GL.PopMatrix();GL.Viewport(new Rect(0,0,Screen.width,Screen.height));}
        if(failed)fallback.Capture();
    }
    private void Copy(int x,int y,int width,int height)
    {if(width>0&&height>0)Graphics.CopyTexture(finished!,0,0,x,y,width,height,display!,0,0,x,y);}
    private void UseFallback(Exception ex)
    {
        ReleaseGpu();failed=true;fallback.Maintain(null,physicalPanel,true,radius);
        Plugin.Instance.Log.LogWarning("GPU blur uses verified screen-region fallback: "+ex.Message);
    }
    internal void Draw(Rect panel,float opacity,float scale)
    {
        if(failed){fallback.Draw(panel,opacity,scale);return;}
        style??=new GUIStyle{border=new RectOffset(),padding=new RectOffset()};var saved=GUI.color;
        GUI.color=new Color(1,1,1,opacity);try{GUI.Box(panel,"",style);}finally{GUI.color=saved;}
    }
    private void ReleaseGpu()
    {
        foreach(var texture in new[]{frame,region,quarter,soft,finished})if(texture){texture!.Release();Object.Destroy(texture);}
        if(display)Object.Destroy(display);if(probe)Object.Destroy(probe);display=probe=null;frame=region=quarter=soft=finished=null;
        if(style!=null)style.normal.background=null;capturedFrame=-1;calibrated=false;flipY=false;
    }
    internal void Release(){ReleaseGpu();fallback.Release();}
}
