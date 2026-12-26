using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private GUIStyle? indicatorGlass,indicatorName,indicatorOutline,indicatorRing;
    private static readonly Color IndicatorShadow=new(.012f,.018f,.028f,.96f);
    private GUIStyle IndicatorSurface(Color background,Color edge,int radius=9)
    {
        const int size=32;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            var dx=Mathf.Max(radius-x-.5f,0,x+.5f-(size-radius));var dy=Mathf.Max(radius-y-.5f,0,y+.5f-(size-radius));
            var outside=Mathf.Sqrt(dx*dx+dy*dy)-radius;var alpha=Mathf.Clamp01(.5f-outside);
            var rim=x<1||y<1||x>=size-1||y>=size-1||outside>-1.3f;
            var color=rim?edge:background;color.a*=alpha;texture.SetPixel(x,y,color);
        }
        texture.Apply();textures.Add(texture);
        var style=new GUIStyle(GUI.skin.box){border=new RectOffset {left=radius+1,right=radius+1,top=radius+1,bottom=radius+1}};
        style.normal.background=texture;return style;
    }
    private void IndicatorStyles()
    {
        if(indicatorGlass!=null)return;
        indicatorGlass=IndicatorSurface(new Color(.025f,.034f,.05f,.84f),new Color(.60f,.70f,.84f,.25f));
        indicatorName=Label(12,Color.white,FontStyle.Bold);indicatorName.alignment=TextAnchor.MiddleLeft;indicatorName.wordWrap=false;
        indicatorOutline=new GUIStyle(indicatorName);indicatorOutline.normal.textColor=IndicatorShadow;
        var ring=new Texture2D(32,32,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<32;y++)for(int x=0;x<32;x++)
        {var d=Mathf.Sqrt((x-15.5f)*(x-15.5f)+(y-15.5f)*(y-15.5f));var alpha=Mathf.Clamp01(1.5f-Mathf.Abs(d-12.8f));ring.SetPixel(x,y,new Color(1,1,1,alpha));}
        ring.Apply();textures.Add(ring);
        indicatorRing=new GUIStyle(GUI.skin.box){border=new RectOffset()};indicatorRing.normal.background=ring;
    }

    private void CreateIndicatorDotTexture()
    {
        var dot=new Texture2D(24,24,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<24;y++)for(int x=0;x<24;x++)
        {var d=Mathf.Sqrt((x-11.5f)*(x-11.5f)+(y-11.5f)*(y-11.5f));dot.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(10.5f-d)));}
        dot.Apply();textures.Add(dot);dotStyle=new GUIStyle(GUI.skin.box){border=new RectOffset()};dotStyle.normal.background=dot;
    }
    private void Dot(Vector2 point,float size,Color color)
    {var saved=GUI.color;GUI.color=color;try{GUI.Box(new Rect(point.x-size/2,point.y-size/2,size,size),"",dotStyle);}finally{GUI.color=saved;}}
    private void Ring(Vector2 point,float size,Color color)
    {var saved=GUI.color;GUI.color=color;try{GUI.Box(new Rect(point.x-size/2,point.y-size/2,size,size),"",indicatorRing);}finally{GUI.color=saved;}}
    private void OutlinedName(Rect rect,string name)
    {
        const float outline=1.05f;
        GUI.Label(new Rect(rect.x-outline,rect.y,rect.width,rect.height),name,indicatorOutline);
        GUI.Label(new Rect(rect.x+outline,rect.y,rect.width,rect.height),name,indicatorOutline);
        GUI.Label(new Rect(rect.x,rect.y-outline,rect.width,rect.height),name,indicatorOutline);
        GUI.Label(new Rect(rect.x,rect.y+outline,rect.width,rect.height),name,indicatorOutline);
        GUI.Label(rect,name,indicatorName);
    }








}
