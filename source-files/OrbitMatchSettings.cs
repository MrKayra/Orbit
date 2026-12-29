using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.Events;
using Object=UnityEngine.Object;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private GameObject? settingsCacheRoot,settingsTemplate,matchSettingsPanel;
    private Vector3 settingsPanelScale=Vector3.one;
    private float nextSettingsCache;
    private Vector3 settingsFittedScale;
    private int settingsScreenWidth,settingsScreenHeight;
    private void CacheLobbySettings()
    {
        if(settingsTemplate||Time.unscaledTime<nextSettingsCache)return;nextSettingsCache=Time.unscaledTime+1;
        if(!GameStartManager.InstanceExists)return;
        var manager=GameStartManager.Instance;if(manager&&manager.RulesViewPanel)CacheSettingsTemplate(manager.RulesViewPanel);
    }
    [HideFromIl2Cpp]
    private void CacheSettingsTemplate(GameObject original)
    {
        if(!original||settingsTemplate)return;
        try
        {
            settingsCacheRoot=new GameObject("Orbit Settings Cache"){hideFlags=HideFlags.HideAndDontSave};
            settingsCacheRoot.SetActive(false);Object.DontDestroyOnLoad(settingsCacheRoot);
            settingsTemplate=Object.Instantiate(original,settingsCacheRoot.transform,false);settingsTemplate.name="Orbit.SettingsTemplate";
            settingsTemplate.SetActive(false);settingsPanelScale=original.transform.lossyScale;settingsTemplate.transform.localScale=settingsPanelScale;
        }
        catch(Exception ex){DestroySettingsTemplate();Plugin.Instance.Log.LogWarning("Settings cache: "+ex.Message);}
    }
    private void OpenMatchSettings()
    {
        if(featuresPaused||!SessionScope()){notice="Join a lobby or match to view its settings.";return;}
        CacheLobbySettings();
        if(!settingsTemplate)
        {
            foreach(var candidate in Resources.FindObjectsOfTypeAll<LobbyViewSettingsPane>())
                if(candidate&&candidate.infoPanelOrigin&&candidate.scrollBar){CacheSettingsTemplate(candidate.gameObject);break;}
        }
        if(!settingsTemplate){notice="Native settings panel is not loaded yet. Visit a lobby once before opening it in a match.";return;}
        var hud=ExistingHud();if(!hud)return;
        CloseMatchSettings();PrepareNativeMapProjection();
        try
        {
            matchSettingsPanel=Object.Instantiate(settingsTemplate!,hud.transform,false);
            matchSettingsPanel.name="Orbit.MatchSettings";matchSettingsPanel.transform.localPosition=new Vector3(0,0,-50);matchSettingsPanel.transform.localScale=settingsPanelScale;
            var pane=matchSettingsPanel.GetComponentInChildren<LobbyViewSettingsPane>(true);
            if(!pane)throw new InvalidOperationException("Native read-only settings pane is missing.");
            if(pane.backButton)
            {pane.backButton.OnClick=new UnityEngine.UI.Button.ButtonClickedEvent();pane.backButton.OnClick.AddListener((UnityAction)CloseMatchSettings);}
            RegisterUiMenu(matchSettingsPanel.transform);matchSettingsPanel.SetActive(true);pane.RefreshTab();
            settingsScreenWidth=settingsScreenHeight=0;FitMatchSettings();
            focusedInput=-1;DismissInfo();
        }
        catch(Exception ex){CloseMatchSettings();FeatureError("Match Settings",ex);}
    }
    private void CloseMatchSettings()
    {if(matchSettingsPanel){matchSettingsPanel!.SetActive(false);Object.Destroy(matchSettingsPanel);}matchSettingsPanel=null;}
    private void DestroySettingsTemplate()
    {CloseMatchSettings();if(settingsCacheRoot)Object.Destroy(settingsCacheRoot);settingsCacheRoot=settingsTemplate=null;}
    private void FitMatchSettings()
    {
        if(!matchSettingsPanel||!matchSettingsPanel!.activeInHierarchy)return;
        var hud=ExistingHud();if(!hud||!hud.UICamera)return;
        if(settingsScreenWidth==Screen.width&&settingsScreenHeight==Screen.height)return;
        var root=matchSettingsPanel.transform;root.localScale=settingsPanelScale;
        var pane=matchSettingsPanel.GetComponentInChildren<LobbyViewSettingsPane>(true);
        var content=pane?pane!.settingsContainer:null;
        var renderers=matchSettingsPanel.GetComponentsInChildren<SpriteRenderer>(false).Where(r=>r&&r.enabled&&r.sprite&&r.color.a>.01f&&
            (!content||r.transform!=content&&!r.transform.IsChildOf(content))).ToArray();
        if(renderers.Length==0)return;
        var frame=pane&&pane!.backgroundMask?pane.backgroundMask:renderers.OrderByDescending(v=>v.bounds.size.x*v.bounds.size.y).First();
        var bounds=frame.bounds;
        var view=hud.UICamera;var available=new Vector2(view.orthographicSize*2*view.aspect*.82f,view.orthographicSize*2*.78f);
        var factor=Mathf.Min(available.x/Mathf.Max(.01f,bounds.size.x),available.y/Mathf.Max(.01f,bounds.size.y));
        root.localScale*=factor;settingsFittedScale=root.localScale;
        bounds=frame.bounds;
        var center=view.ViewportToWorldPoint(new Vector3(.5f,.5f,view.WorldToViewportPoint(bounds.center).z));
        root.position+=new Vector3(center.x-bounds.center.x,center.y-bounds.center.y,0);
        settingsScreenWidth=Screen.width;settingsScreenHeight=Screen.height;Physics2D.SyncTransforms();
    }
    private float MatchSettingsPanel()
    {
        if(Button(0,0,contentWidth,"View Match Settings"))OpenMatchSettings();
        return 36;
    }
}
