namespace OrbitMenu;

// Layout helpers deliberately do not depend on Unity so edge placement can be tested offline.
internal static class MarkerRules
{
    internal const float RoomDiameter=76,RelayoutDelay=.18f;
    internal readonly record struct Bounds(float X,float Y,float Width,float Height);
    internal static float NameWidth(int nameLength,int distanceLength,bool pinned) =>
        Math.Clamp(38+Math.Clamp(nameLength,1,18)*6.4f+(distanceLength>0?18+Math.Clamp(distanceLength,1,8)*5.2f:0)+(pinned?7:0),78,208);
    internal static float TextWidth(string value)
    {
        var width=0f;
        foreach(var c in value)width+=GlyphWidth(c);
        return width;
    }
    private static float GlyphWidth(char c) =>c is 'W' or 'M'?10:c is 'i' or 'l' or 'I' or '!' or '.' or ',' or ':' or ' '?3.5f:char.IsUpper(c)?7.5f:c>255?11:6.2f;
    internal static string FitName(string value,float availableWidth)
    {
        if(TextWidth(value)<=availableWidth)return value;
        var limit=Math.Max(0,availableWidth-12);var end=0;var width=0f;
        foreach(var c in value){var next=GlyphWidth(c);if(width+next>limit)break;width+=next;end++;}
        if(end>0&&char.IsHighSurrogate(value[end-1]))end--;
        return value[..end]+"…";
    }

    internal static Bounds Candidate(float targetX,float targetY,float screenWidth,float screenHeight,float width,float height,bool outside,int attempt,int edgeAxis=-1)
    {
        const float margin=10;
        width=Math.Min(width,Math.Max(12,screenWidth-margin*2));height=Math.Min(height,Math.Max(12,screenHeight-margin*2));
        var edge=OverlayRules.EdgePoint(targetX,targetY,screenWidth,screenHeight,width/2+margin,height/2+42);
        var x=edge.X-width/2;var y=edge.Y-height/2-(outside?0:39);
        if(attempt>0)
        {
            var step=(attempt+1)/2;var sign=attempt%2==1?1:-1;
            var dx=targetX-screenWidth/2;var dy=targetY-screenHeight/2;
            // Slide along an edge rather than moving a left/right indicator into the play area.
            if(outside && (edgeAxis==0 || edgeAxis<0&&Math.Abs(dx)/Math.Max(1,screenWidth/2-width/2-margin)>Math.Abs(dy)/Math.Max(1,screenHeight/2-height/2-42)))y+=sign*step*(height+7);
            else if(outside)x+=sign*step*(width+9);
            else {y+=sign*step*(height+7);if(attempt>8)x+=(attempt%4<2?1:-1)*(width*.55f);}
        }
        return new Bounds(Math.Clamp(x,margin,Math.Max(margin,screenWidth-width-margin)),Math.Clamp(y,margin,Math.Max(margin,screenHeight-height-margin)),width,height);
    }

    internal static bool Contains(Bounds bounds,float x,float y) =>
        x>=bounds.X && x<bounds.X+bounds.Width && y>=bounds.Y && y<bounds.Y+bounds.Height;
    internal static bool Overlaps(Bounds a,Bounds b) =>
        a.X<b.X+b.Width && a.X+a.Width>b.X && a.Y<b.Y+b.Height && a.Y+a.Height>b.Y;
    internal static bool CircleContains(Bounds bounds,float x,float y)
    {
        var radius=Math.Min(bounds.Width,bounds.Height)/2;var dx=x-(bounds.X+bounds.Width/2);var dy=y-(bounds.Y+bounds.Height/2);
        return dx*dx+dy*dy<=radius*radius;
    }
    internal static float OverlapDepth(Bounds a,Bounds b) =>
        Math.Max(0,Math.Min(Math.Min(a.X+a.Width,b.X+b.Width)-Math.Max(a.X,b.X),Math.Min(a.Y+a.Height,b.Y+b.Height)-Math.Max(a.Y,b.Y)));
    internal static int StableSlot(int previous,bool blocked,float blockedFor,int alternative) =>
        blocked && blockedFor>=RelayoutDelay && alternative>=0?alternative:previous;
    internal static float LayoutBlend(float deltaSeconds) =>1-(float)Math.Exp(-18*Math.Max(0,deltaSeconds));
    internal static float SmoothOffset(float previous,float next,float deltaSeconds) =>previous+(next-previous)*LayoutBlend(deltaSeconds);
    internal static bool Outside(float x,float y,float width,float height,bool wasOutside)
    {
        var hysteresis=wasOutside?12:0;
        return x<14+hysteresis || x>width-14-hysteresis || y<32+hysteresis || y>height-48-hysteresis;
    }
    internal static int EdgeAxis(float x,float y,float width,float height,float labelWidth,float labelHeight,int previous)
    {
        var nx=Math.Abs(x-width/2)/Math.Max(1,width/2-labelWidth/2-10);var ny=Math.Abs(y-height/2)/Math.Max(1,height/2-labelHeight/2-42);
        if(previous==0)return ny>nx*1.16f?1:0;
        if(previous==1)return nx>ny*1.16f?0:1;
        return nx>ny?0:1;
    }
    internal static Bounds MoveBounds(Bounds bounds,float offsetX,float offsetY,float screenWidth,float screenHeight)
    {
        const float margin=10;
        return bounds with {X=Math.Clamp(bounds.X+offsetX,margin,Math.Max(margin,screenWidth-bounds.Width-margin)),Y=Math.Clamp(bounds.Y+offsetY,margin,Math.Max(margin,screenHeight-bounds.Height-margin))};
    }
    internal static Bounds RoomCandidate(float targetX,float targetY,float screenWidth,float screenHeight,float width,float height,int slot)
    {
        var baseBounds=new Bounds(targetX-width/2,targetY-height/2,width,height);var ox=0;var oy=0;
        if(slot>0)
        {
            var ring=1;while(slot>(ring*2+1)*(ring*2+1)-1)ring++;
            var index=slot-(ring*2-1)*(ring*2-1);var side=ring*2;var position=index%side;
            switch(index/side)
            {case 0:ox=ring;oy=-ring+position;break;case 1:ox=ring-position;oy=ring;break;case 2:ox=-ring;oy=ring-position;break;default:ox=-ring+position;oy=-ring;break;}
        }
        return MoveBounds(baseBounds,ox*(width+9),oy*(height+9),screenWidth,screenHeight);
    }
}
