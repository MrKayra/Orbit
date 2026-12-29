using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private string inlineName="";
    private FeatureEntry? focusFeature;
    private float focusUntil;
    private Rect focusBounds;
    private bool focusVisible;
    private bool focusCenter,focusMeasured;
    private float CenteredScroll(float y)=>Mathf.Max(0,y-(panel.height-ContentTop-65)*.5f);
    private void FocusRow(string name,float y,bool measured=true)
    {
        if(focusFeature?.Name!=name||Time.unscaledTime>=focusUntil||Event.current.type!=EventType.Repaint)return;
        if(measured)focusMeasured=true;
        if(focusCenter)
        {
            pendingContentScroll=CenteredScroll(sectionYOffset+y+18);
            if(measured)focusCenter=false;
        }
        focusBounds=new Rect(sectionXOffset,sectionYOffset+y,contentWidth,36);
        focusVisible=true;
    }
    private void PaintFocus()
    {
        if(!focusVisible||Event.current.type!=EventType.Repaint)return;
        focusCenter=false;
        for(int inset=0;inset<4;inset++)
        {
            var rect=focusBounds;
            var gold=new Color(1,.83f,.16f,inset==2?.98f:inset==1?.48f:.18f);
            DrawSolidRect(new Rect(rect.x+inset,rect.y+inset,rect.width-2*inset,1),gold);
            DrawSolidRect(new Rect(rect.x+inset,rect.yMax-1-inset,rect.width-2*inset,1),gold);
            DrawSolidRect(new Rect(rect.x+inset,rect.y+inset,1,rect.height-2*inset),gold);
            DrawSolidRect(new Rect(rect.xMax-1-inset,rect.y+inset,1,rect.height-2*inset),gold);
        }
    }
    [HideFromIl2Cpp]
    private float DrawFeatureResult(float y,FeatureEntry feature)
    {
        var name=feature.Name;
        Card(y,40);
        GUI.Label(new Rect(8,y+7,contentWidth-285,28),name,text);
        if(name!="Device Spoofer"&&TryFavoriteValue(name,out var selected))
        {
            var next=Switch(new Rect(contentWidth-278,y+7,48,24),selected);
            if(next!=selected)SetFavoriteValue(name,next);
        }
        if(name!="Favorites"&&Button(contentWidth-225,y+5,68,inlineName==name?"Close":"Controls"))
            inlineName=inlineName==name?"":name;
        InfoButton(new Rect(contentWidth-149,y+8,20,20),name,feature.Detail);
        if(Button(contentWidth-118,y+5,36,favoriteNames.Contains(name)?"★":"☆"))ToggleFavorite(name);
        if(Button(contentWidth-76,y+5,70,"Open")){Navigate(FeatureTab(feature.Tab));OpenFeatureGroup(feature);}
        y+=46;
        return inlineName==name?InlinePanel(y,()=>InlineControls(feature)):y;
    }
    [HideFromIl2Cpp]
    private float InlineControls(FeatureEntry f)
    {
        if((f.Group=="roster"||f.Name.StartsWith("Kick",StringComparison.Ordinal))&&!HasFeatureAuthority(FeatureAuthority.Host))
        {
            if(f.Name is "Kick All Players" or "Kick All Impostors" or "Kick Player" or "Player Movement" or "Player Speed" or "Freeze Movement" or "Restore Speed"){
                GUI.Label(new Rect(6,0,contentWidth-12,30),"Host controls are available while hosting.",small);
                return 36;
            }
        }
        if(f.Name=="Whisper Mode")return WhisperSettings(0);
        if(f.Name=="Match Settings")return MatchSettingsPanel();
        if(f.Name=="Anti-Bot CAPTCHA")return AntiBotCaptchaPanel();
        if(f.Name=="Pause Features"){if(Button(0,0,contentWidth,"Pause Features"))ToggleFeaturePause();return 36;}
        if(f.Name.StartsWith("Kick All",StringComparison.Ordinal))return KickAllPanel();
        if(f.Name=="Kick Player")return PeoplePanel();
        if(f.Name=="Clear Local Penalties")return PerformanceSettings();
        return f.Group switch {
            "zoom"=>CameraSettings(),"players"=>PlayerDisplaySettings(),"camera"=>CameraControlsPanel(),
            "mapsettings"=>MapSettings(),"mapfilter"=>MapFilters(),"info"=>InsightsPanel(),"chat"=>ChatSettings(),
            "alerts"=>NotificationSettings(),"people"=>UnifiedPeoplePanel(),"roster"=>PeopleRosterPanel(),"moderation"=>ModerationPanel(),
            "faketasks"=>NativeAnimationsPanel(),"shipactions"=>ExtendedNativeShipPanel(),"automation"=>ShipAutomationPanel(),
            "sabotagerules"=>SabotageRulesPanel(),"shipcontrol"=>ShipControlPanel(),"lobby"=>LobbySettings(),
            "movement"=>MovementPanel(),"shiprules"=>ShipOverridePanel(),"extendedroles"=>ExtendedRoleSettings(),"combat"=>CombatSettings(),
            "appearance"=>AppearancePreferences(),"account"=>EquipmentPreferences(),"performance"=>PerformanceSettings(),
            "shortcuts"=>ShortcutPreferences(),"profiles"=>ProfilesPanel(),_=>0
        };
    }
}
