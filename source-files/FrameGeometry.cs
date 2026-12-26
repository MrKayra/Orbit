namespace OrbitMenu;
internal static class FrameGeometry
{
    internal static float Pixels(int height,float viewport,float ortho)=>height*viewport/(2*MathF.Max(.01f,ortho));
    internal static float Axis(float center,float value,float camera,float scale)=>center+(value-camera)*scale;
    internal static bool Current(IntPtr ship,int owner,uint net,float until,IntPtr current,int client,uint target,float now)
        =>ship==current&&owner==client&&net==target&&now<until;
}
