using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private float Content()
    {
        if(tab==8)return FavoritesPanel();
        if(tab==7)return Preferences();var enabled=GUI.enabled;GUI.enabled=!failed;
        try{return tab switch{0=>DisplayPanel(),1=>InformationPanel(),2=>PeoplePanel(),3=>AnimationsPanel(),4=>ShipPanel(),5=>AbilitiesPanel(),6=>HostOnlyPanel(),_=>0};}finally{GUI.enabled=enabled;}
    }


    private bool Matches(string value)=>search.Length==0||value.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;
    private void Portrait(Rect rect,Color color,bool dead)
    {
        var center=rect.center;var size=Mathf.Min(rect.width,rect.height);
        Dot(center,size,Color.Lerp(color,Color.white,.4f));
        Dot(center,size-3,dead?Color.Lerp(color,Surface,.55f):color);
        Dot(center+new Vector2(-size*.16f,-size*.17f),size*.24f,new Color(1,1,1,.30f));
    }

    private float TaskPanel()
    {
        autoTask=Toggle(0,"Auto-Complete Tasks","Complete your assigned normal task after its window opens, then close the finished window automatically. Repairs use their separate toggle.",autoTask);
        autoDelay=DenseSlider(42,"Task Delay","Delay before completing an opened normal task. Sabotage repair has its own delay.",autoDelay,.25f,2," s");return 110;
    }
    private float MovementPanel()
    {
        speed=Slider(0,"Movement Speed","Choose a movement speed to use while alive. Your choice carries into later sessions. Reset tools restores the normal multiplier; servers may correct movement changes.",speed,.25f,4);
        if(ThirdButton(0,90,"0.5×",speed==.5f))speed=.5f;if(ThirdButton(1,90,"Normal",speed==1))speed=1;if(ThirdButton(2,90,"2×",speed==2))speed=2;
        noclip=Toggle(128,"Noclip Walls","Disable your movement collider while alive. The setting stays selected between sessions. Switch it off before using normal collisions again.",noclip);
        var y=170f;
        y=Option(y,"No Ladder Cooldown","Remove your local ladder reuse delay. Climb animations and the occupied-ladder checks remain. Disable to restore the unelapsed native timer.",AdvancedFeature.NoLadderCooldown);
        y=Option(y,"No Zipline Cooldown","Remove your local zipline reuse delay on The Fungle. Travel and occupancy rules remain. Disable to restore the unelapsed native timer.",AdvancedFeature.NoZiplineCooldown);
        return y;
    }
    private float KillFeedPanel()
    {
        killNotifications=Toggle(0,"Kill Alerts","A quiet on-screen alert for successful kills observed by your client. Blocked attempts are ignored. The last 40 events clear when the session changes.",killNotifications);
        if(Button(contentWidth-98,62,98,"Clear History"))kills.Clear();
        GUI.Label(new Rect(2,68,contentWidth-120,20),kills.Count+" confirmed events / newest first",small);var y=104f;
        var eventNameLength=Mathf.Clamp((int)((contentWidth-70)/15),12,27);
        foreach(var kill in kills)
        {
            Card(y,59);Dot(new Vector2(16,y+21),6,kill.KillerColor);Dot(new Vector2(29,y+21),6,kill.VictimColor);
            GUI.Label(new Rect(41,y+10,contentWidth-54,23),Clean(kill.Killer,eventNameLength)+" killed "+Clean(kill.Victim,eventNameLength),text);
            GUI.Label(new Rect(41,y+34,contentWidth-54,20),kill.Role+" / "+Clean(kill.Location,18)+" / "+Mathf.Max(0,Time.unscaledTime-kill.Time).ToString("0")+" s ago",muted);y+=67;
        }
        if(kills.Count==0){Card(y,69);Caption(y+10,"No events yet","Successful kills received by your client appear here.");y+=79;}return y+8;
    }
    private float AppearancePreferences()
    {
        uiScale=InterfaceScaleSlider(0,"Menu Scale","Uniform menu scale; applies on release.",uiScale,OverlayRules.MinimumScale,OverlayRules.MaximumScale);
        if(ThirdButton(0,72,"50%"))uiScale=.5f;if(ThirdButton(1,72,"100%"))uiScale=1;if(ThirdButton(2,72,"150%"))uiScale=1.5f;
        var transparency=DenseSlider(110,"Menu Transparency","Background transparency; labels stay readable.",(1-menuOpacity)*100,0,100,"%");
        menuOpacity=1-Mathf.Round(transparency/5)*.05f;
        GUI.Label(new Rect(12,182,contentWidth-24,24),"Interface Theme",text);
        if(ThirdButton(0,212,"Orbit Dark",themeChoice==0))themeChoice=0;
        if(ThirdButton(1,212,"Midnight",themeChoice==1))themeChoice=1;
        if(ThirdButton(2,212,"Light",themeChoice==2))themeChoice=2;
        GUI.Label(new Rect(12,248,contentWidth-24,24),"Accent Color",text);
        var presets=new[]{("Cyan","#2EC9F5"),("Violet","#AA9FFF"),("Rose","#FF668F"),("Gold","#FFC857"),("Mint","#49D6A3")};
        for(var i=0;i<presets.Length;i++)
        {
            var x=i%3*(contentWidth+8)/3;var row=278+i/3*34;var width=(contentWidth-16)/3;
            if(Button(x,row,width,presets[i].Item1,StringComparer.OrdinalIgnoreCase.Equals(accentHex,presets[i].Item2))){accentChoice=i;accentHex=accentInput=presets[i].Item2;appliedTheme=-1;EditColor(0);}
        }
        GUI.Label(new Rect(4,349,105,24),"Custom Hex",small);
        accentInput=Edit(new Rect(112,345,contentWidth-112,31),304,accentInput,7,"#RRGGBB");
        if(TryParseAccent(accentInput,out var parsed)&&parsed!=Accent)
        {
            accentHex="#"+ColorUtility.ToHtmlStringRGB(parsed);
            accentChoice=5;
            appliedTheme=-1;
            EditColor(0);
        }
        if(Button(0,386,contentWidth,"Center menu")){panel.x=Mathf.Max(8,(Screen.width/CurrentScale()-panel.width)/2);panel.y=Mathf.Max(8,(Screen.height/CurrentScale()-panel.height)/2);}
        return ColorPicker(428);
    }
}
