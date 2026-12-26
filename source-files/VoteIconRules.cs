namespace OrbitMenu;
internal static class VoteIconRules
{
    private static readonly (float X,float Y)[] Crown={(19,65),(35,51),(48,77),(61,51),(77,65),(70,31),(26,31)};
    internal static bool Inside(int kind,float x,float y)
    {
        if(kind==5){
            float d=MathF.Abs(x-48);
            return y>6&&y<90-d*.35f&&d<MathF.Min(34,(y-6)*.92f)&&!(d<5&&y>28&&y<68||d<18&&y>43&&y<53);
        }
        if(kind==4){
            float dx=MathF.Abs(x-48);
            return y>=9&&y<=88&&dx<=(89-y)*.54f && !(dx<=4&&(y>=33&&y<=60||y>=19&&y<=26));
        }
        if(kind==3)
        {
            // A broad angled hammer head with end caps, a long handle,
            // and a separate stepped sounding block. Texture Y points up.
            var along=(x-49)*.8660254f+(y-65)*.5f;
            var across=-(x-49)*.5f+(y-65)*.8660254f;
            var head=MathF.Abs(along)<=24&&MathF.Abs(across)<=10;
            var caps=MathF.Abs(along)>=18&&MathF.Abs(along)<=26&&MathF.Abs(across)<=13;
            var handle=MathF.Abs(along)<=5&&across>=-42&&across<=-8;
            var grip=MathF.Abs(along)<=7&&across>=-43&&across<=-34;
            var block=x>=16&&x<=80&&y>=9&&y<=17||x>=22&&x<=74&&y>17&&y<=21;
            return head||caps||handle||grip||block;
        }
        if(kind<2)return x>=20&&x<=76&&y>=43&&y<=53||kind==1&&x>=43&&x<=53&&y>=20&&y<=76;
        if(x>=26&&x<=70&&y>=20&&y<=27)return true;
        var inside=false;
        for(int i=0,j=Crown.Length-1;i<Crown.Length;j=i++)
            if((Crown[i].Y>y)!=(Crown[j].Y>y)&&x<(Crown[j].X-Crown[i].X)*(y-Crown[i].Y)/(Crown[j].Y-Crown[i].Y)+Crown[i].X)inside=!inside;
        return inside;
    }
    internal static float Scale(float current,bool hover,bool pressed,float delta)
    {var target=pressed?.88f:hover?1.12f:1;return current+(target-current)*(1-MathF.Exp(-18*Math.Clamp(delta,0,.1f)));}
}
