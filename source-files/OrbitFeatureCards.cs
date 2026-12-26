using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private readonly Dictionary<string,float> featureCardHeights=new();
    [HideFromIl2Cpp]
    private float FeatureCards(params (string Key,string Label,Func<float> Body)[] cards)
    {
        var columns=cards.Length>1&&GlassLayoutRules.Columns(contentWidth);var width=columns?GlassLayoutRules.ColumnWidth(contentWidth):contentWidth;
        var leftY=0f;var rightY=0f;
        for(var i=0;i<cards.Length;i++)
        {
            var right=columns&&i%2==1;var y=right?rightY:leftY;
            var height=FeatureCard(right?width+16:0,y,width,cards[i].Key,cards[i].Label,cards[i].Body);
            if(right)rightY+=height+10;else leftY+=height+10;
        }
        return Mathf.Max(leftY,rightY);
    }
    [HideFromIl2Cpp]
    private float FeatureCard(float x,float y,float width,string key,string label,Func<float> body)
    {
        var open=expandedGroups.Contains(key);var bodyHeight=featureCardHeights.GetValueOrDefault(key,420);
        var height=open?bodyHeight+62:42;
        GUI.Box(new Rect(x,y,width,height),"",glassSection);
        if(GUI.Button(new Rect(x,y,width,42),label,glassHeader))
        {if(open)expandedGroups.Remove(key);else expandedGroups.Add(key);DismissInfo();focusedInput=-1;}
        DrawDisclosureArrow(new Rect(x+width-28,y+12,18,18),open);
        if(!open)return height;
        Fill(new Rect(x+1,y+42,width-2,1),Line);
        if(pendingGroup==key){pendingContentScroll=CenteredScroll(sectionYOffset+y+52+pendingFeatureOffset+18);pendingGroup="";pendingFeatureOffset=0;}
        var oldWidth=contentWidth;var oldX=sectionXOffset;var oldY=sectionYOffset;var oldSection=insideGlassSection;var enabled=GUI.enabled;
        contentWidth=width-20;sectionXOffset+=x+10;sectionYOffset+=y+52;insideGlassSection=true;
        GUI.BeginGroup(new Rect(x+10,y+52,contentWidth,Mathf.Max(1,bodyHeight)));
        try{
            if(focusFeature?.Group==key&&!focusMeasured)
                FocusRow(focusFeature.Name,Mathf.Clamp(focusFeature.Position,0,Mathf.Max(0,bodyHeight-36)),false);
            featureCardHeights[key]=Mathf.Max(0,body());
        }
        finally{GUI.EndGroup();contentWidth=oldWidth;sectionXOffset=oldX;sectionYOffset=oldY;insideGlassSection=oldSection;GUI.enabled=enabled;}
        return featureCardHeights[key]+62;
    }
}
