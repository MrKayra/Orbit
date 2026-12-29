namespace OrbitMenu;
internal static class TaskRules
{
    internal static int StepLimit(int maxStep) => Math.Clamp(maxStep,0,127)+1;
    internal static float Progress(int step,int max,bool complete) => complete?1:Math.Clamp((float)step/Math.Max(1,max),0,1);
    internal static string CleanLabel(string value,int max)
    {
        var clean=new string((value??"").Where(c=>!char.IsControl(c) && c!='<' && c!='>').Take(Math.Max(0,max)).ToArray());
        if(clean.Length>0 && char.IsHighSurrogate(clean[^1]))clean=clean[..^1];
        return string.IsNullOrWhiteSpace(clean)?"Unnamed":clean;
    }
}
