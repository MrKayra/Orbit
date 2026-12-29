using UnityEngine;
namespace OrbitMenu;

// Rasterize a small, consistent line-icon set once. These textures are never game-world objects.
internal static class OrbitGlassArtwork
{
    private static float Segment(float x,float y,float ax,float ay,float bx,float by)
    {var dx=bx-ax;var dy=by-ay;var t=Math.Clamp(((x-ax)*dx+(y-ay)*dy)/Math.Max(.001f,dx*dx+dy*dy),0,1);return MathF.Sqrt(MathF.Pow(x-ax-t*dx,2)+MathF.Pow(y-ay-t*dy,2));}
    private static float Ring(float x,float y,float cx,float cy,float r)=>Math.Abs(MathF.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy))-r);
    private static float Outline(float x,float y,float ax,float ay,float bx,float by)=>Math.Min(Math.Min(Segment(x,y,ax,ay,bx,ay),Segment(x,y,bx,ay,bx,by)),Math.Min(Segment(x,y,bx,by,ax,by),Segment(x,y,ax,by,ax,ay)));
    private static float Distance(int icon,float x,float y)
    {
        var d=100f;
        void L(float ax,float ay,float bx,float by)=>d=Math.Min(d,Segment(x,y,ax,ay,bx,by));
        void R(float cx,float cy,float r)=>d=Math.Min(d,Ring(x,y,cx,cy,r));
        void B(float ax,float ay,float bx,float by)=>d=Math.Min(d,Outline(x,y,ax,ay,bx,by));
        switch(icon)
        {
            case 0:B(9,10,39,31);L(24,31,24,38);L(16,39,32,39);break;
            case 1:L(8,12,18,8);L(18,8,30,13);L(30,13,40,8);L(8,12,8,39);L(8,39,18,34);L(18,34,30,39);L(30,39,40,34);L(40,34,40,8);L(18,8,18,34);L(30,13,30,39);break;
            case 2:R(24,24,17);L(24,22,24,34);R(24,15,1.2f);break;
            case 3:R(18,15,6);R(33,18,5);L(7,35,7,31);L(7,31,10,26);L(10,26,17,24);L(17,24,25,27);L(25,27,28,31);L(28,31,28,35);L(7,35,28,35);L(33,26,39,29);L(39,29,41,36);break;
            case 4:B(11,7,37,41);L(17,16,31,16);L(17,23,31,23);L(17,30,27,30);break;
            case 5:R(24,24,8);for(var n=0;n<8;n++){var a=n*MathF.PI/4;var xx=MathF.Cos(a);var yy=MathF.Sin(a);L(24+xx*12,24+yy*12,24+xx*17,24+yy*17);}R(24,24,14);break;
            case 6:R(24,24,7);for(var n=0;n<8;n++){var a=n*MathF.PI/4;var xx=MathF.Cos(a);var yy=MathF.Sin(a);L(24+xx*12,24+yy*12,24+xx*17,24+yy*17);}R(24,24,14);break;
            case 11:L(27,7,14,26);L(14,26,24,26);L(24,26,20,41);L(20,41,36,20);L(36,20,26,20);L(26,20,27,7);break;
            case 7:R(24,24,14);for(var n=0;n<64;n++){var a=n*MathF.PI*2/64;var b=(n+1)*MathF.PI*2/64;L(24+21*MathF.Cos(a)*.866f+6*MathF.Sin(a)*.5f,24-21*MathF.Cos(a)*.5f+6*MathF.Sin(a)*.866f,24+21*MathF.Cos(b)*.866f+6*MathF.Sin(b)*.5f,24-21*MathF.Cos(b)*.5f+6*MathF.Sin(b)*.866f);}break;
            case 8:R(20,20,11);L(28,28,39,39);break;
            case 9:L(12,12,36,36);L(36,12,12,36);break;
            case 10:L(13,18,24,29);L(24,29,35,18);break;
            case 12:
                for(var n=0;n<10;n++)
                {
                    var a=-MathF.PI/2+n*MathF.PI/5;var b=-MathF.PI/2+(n+1)*MathF.PI/5;
                    var radius=n%2==0?18:8;var nextRadius=n%2==0?8:18;
                    L(24+radius*MathF.Cos(a),24+radius*MathF.Sin(a),24+nextRadius*MathF.Cos(b),24+nextRadius*MathF.Sin(b));
                }
                break;
            case 13:
                L(34,7,15,27);L(15,27,22,34);L(22,34,41,15);L(34,7,41,15);
                L(18,31,12,37);L(12,37,20,45);L(20,45,27,39);L(18,31,27,39);
                break;
            case 14: // Rocket
                L(17,29,17,21);L(17,21,20,12);L(20,12,24,6);L(24,6,28,12);L(28,12,31,21);L(31,21,31,29);L(31,29,17,29);
                R(24,19,3);L(17,22,10,32);L(10,32,17,29);L(31,22,38,32);L(38,32,31,29);
                L(20,33,24,42);L(24,42,28,33);break;
            case 15: // Crown
                L(7,15,16,23);L(16,23,24,10);L(24,10,32,23);L(32,23,41,15);
                L(41,15,36,35);L(36,35,12,35);L(12,35,7,15);L(13,30,35,30);break;
            case 17:
                L(8,40,11,30);L(11,30,34,7);L(34,7,41,14);L(41,14,18,37);L(18,37,8,40);L(29,12,36,19);L(11,30,18,37);break;
            case 16: // Visual effects
                L(24,5,27,18);L(27,18,39,12);L(32,22,44,24);L(32,27,39,37);
                L(25,31,26,44);L(20,31,10,38);L(16,26,5,23);L(17,20,11,11);
                R(24,24,3);
                break;
        }
        return d;
    }
    internal static Texture2D Create(int icon)
    {
        const int size=48;var pixels=new Color[size*size];var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[(size-1-y)*size+x]=new Color(1,1,1,Math.Clamp(2.1f-Distance(icon,x+.5f,y+.5f),0,1));
        texture.SetPixels(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(pixels));texture.Apply();return texture;
    }
}
