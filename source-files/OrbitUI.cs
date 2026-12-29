using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    internal const float MinimumMenuWidth=560,MinimumMenuHeight=360,DefaultMenuWidth=1080,DefaultMenuHeight=640;
    private bool MiniNav=>!editingNav&&Plugin.Instance.IconsOnly.Value;
    private float SidebarWidth=>MiniNav?80:188;
    private float ContentLeft=>SidebarWidth+20;
    private const float ContentTop=84;
    private readonly string[] tabs={"Display","Information","Players","Visual Effects","Ship","Abilities","Host-Only","Settings","Favorites"};
    private Rect panel=new(48,54,DefaultMenuWidth,DefaultMenuHeight),resizeStart;
    private Vector2 contentScroll,navScroll,dragOffset,resizePointer;
    private int tab,accentChoice,themeChoice,resizeEdges,focusedInput=-1;
    private string accentHex="#2EC9F5",accentInput="#2EC9F5";
    private int appliedTheme=-1;
    private bool dragging,replaceText;
    private float contentWidth=612,bodyHeight=600,pendingContentScroll=-1;
    private string featureSearch="",infoTitle="",infoMessage="";
    private Rect infoAnchor,infoPopup;
    private GUIStyle? text,muted,heading,title,button,activeButton,navButton,navActive,card,shell,badge,sliderRail,sliderThumb,small,dotStyle;
    private GUIStyle? sectionTitle,personName,valueText,switchOff,switchOn,switchKnob,roundStyle,inputText,inputPlaceholder,actionCard,infoButtonStyle,sidebarStyle,shadowStyle,infoPopupStyle,infoCloseStyle;
    private readonly List<Texture2D> textures=new();
    private readonly Dictionary<(Color,Color),Texture2D> framedTextures=new();
    private readonly Dictionary<int,GUIStyle> glassIcons=new();
    private readonly OrbitGlassBackdrop glassBackdrop=new();
    private GUIStyle? glassSection,glassHeader,footerStyle;
    private bool insideGlassSection,inPlayerDisplay;
    private float displayPlayerStep=42;
    private float sectionXOffset;
    private readonly Dictionary<Color,GUIStyle> fills=new();
    private readonly Dictionary<Color,Texture2D> flatTextures=new(),capsuleTextures=new();
    private static bool TryParseAccent(string value,out Color color)
    {var candidate=(value??"").Trim();if(candidate.Length==6&&!candidate.StartsWith("#",StringComparison.Ordinal))candidate="#"+candidate;return ColorUtility.TryParseHtmlString(candidate,out color);}
    private Color Accent=>TryParseAccent(accentHex,out var parsed)?parsed:Color.HSVToRGB((accentChoice*.18f+.53f)%1,.72f,.96f);
    private bool LightTheme=>themeChoice==2||themeChoice==3&&customSurface.grayscale>.58f;
    private Color Ink=>LightTheme?new Color(.10f,.15f,.21f):new Color(.94f,.97f,1);
    private Color Dim=>LightTheme?new Color(.30f,.38f,.46f):new Color(.67f,.76f,.83f);
    private Color Surface=>themeChoice==3?new Color(customSurface.r,customSurface.g,customSurface.b,.58f):themeChoice==2?new Color(.91f,.95f,.98f,.94f):themeChoice==1?new Color(.065f,.09f,.16f,.76f):new Color(.105f,.18f,.24f,.58f);
    private Color Line=>themeChoice==2?new Color(.38f,.49f,.58f,.55f):themeChoice==1?new Color(.28f,.39f,.58f,.48f):new Color(.36f,.49f,.59f,.38f);
    private Color Canvas=>themeChoice==3?new Color(customSurface.r*.88f,customSurface.g*.88f,customSurface.b*.88f,.76f):themeChoice==2?new Color(.83f,.89f,.94f,.96f):themeChoice==1?new Color(.035f,.05f,.10f,.86f):new Color(.095f,.17f,.23f,.76f);
    private Texture2D Flat(Color color)
    {
        if(flatTextures.TryGetValue(color,out var existing))return existing;
        const int size=24;const float radius=8;
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {var dx=Mathf.Max(radius-x,0,x-(size-1-radius));var dy=Mathf.Max(radius-y,0,y-(size-1-radius));var alpha=Mathf.Clamp01(radius-Mathf.Sqrt(dx*dx+dy*dy)+.55f);texture.SetPixel(x,y,new Color(color.r,color.g,color.b,color.a*alpha));}
        texture.Apply();textures.Add(texture);flatTextures[color]=texture;return texture;
    }
    private Texture2D Capsule(Color color)
    {
        if(capsuleTextures.TryGetValue(color,out var existing))return existing;
        const int width=96,height=48;var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {var dx=x<24?23.5f-x:x>=width-24?x-(width-24.5f):0;var dy=y-23.5f;var edge=23.5f-Mathf.Sqrt(dx*dx+dy*dy);texture.SetPixel(x,y,new Color(color.r,color.g,color.b,color.a*Mathf.Clamp01(edge+.75f)));}
        texture.Apply();textures.Add(texture);capsuleTextures[color]=texture;return texture;
    }
    private Texture2D CircleTexture()
    {
        const int size=64;var pixels=new Color[size*size];
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(var y=0;y<size;y++)for(var x=0;x<size;x++)
        {var dx=x+.5f-size*.5f;var dy=y+.5f-size*.5f;pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(size*.5f-1-Mathf.Sqrt(dx*dx+dy*dy)));}
        texture.SetPixels(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(pixels));texture.Apply();textures.Add(texture);return texture;
    }
    private static GUIStyle ArtworkStyle(Texture2D texture)
    {var style=new GUIStyle{border=new RectOffset(),padding=new RectOffset(),margin=new RectOffset(),overflow=new RectOffset(),stretchWidth=true,stretchHeight=true};SetArtwork(style,texture,texture);return style;}
    private static void SetArtwork(GUIStyle style,Texture2D normal,Texture2D hover)
    {
        style.normal.background=style.onNormal.background=normal;
        style.hover.background=style.onHover.background=hover;
        style.active.background=style.onActive.background=hover;
        style.focused.background=style.onFocused.background=normal;
    }
    private GUIStyle Label(int size,Color color,FontStyle weight=FontStyle.Normal)
    {var style=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=weight,wordWrap=true,richText=false};style.normal.textColor=color;return style;}
    private Texture2D Framed(Color color,Color border)
    {
        var key=(color,border);if(framedTextures.TryGetValue(key,out var existing))return existing;
        const int size=48;const float radius=12;var pixels=new Color[size*size];
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            var qx=Mathf.Abs(x+.5f-size*.5f)-(size*.5f-radius);var qy=Mathf.Abs(y+.5f-size*.5f)-(size*.5f-radius);
            var distance=Mathf.Sqrt(Mathf.Pow(Mathf.Max(qx,0),2)+Mathf.Pow(Mathf.Max(qy,0),2))+Mathf.Min(Mathf.Max(qx,qy),0)-radius;
            var edge=Mathf.Clamp01(-distance+.5f);var rim=1-Mathf.Clamp01(-distance-1);
            var fill=Color.Lerp(color,new Color(color.r+.025f,color.g+.035f,color.b+.045f,color.a),y/(float)size);
            var pixel=Color.Lerp(fill,border,rim);pixel.a*=edge;pixels[y*size+x]=pixel;
        }
        texture.SetPixels(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(pixels));texture.Apply();textures.Add(texture);framedTextures[key]=texture;return texture;
    }
    private Texture2D GlassFrame(Color color)
    {var opacity=Mathf.Round(menuOpacity*20)/20;color.a*=opacity;var border=Line;border.a*=opacity;return Framed(color,border);}
    private GUIStyle SurfaceStyle(Color color)
    {var style=new GUIStyle(GUI.skin.box){border=new RectOffset{left=12,right=12,top=12,bottom=12},padding=new RectOffset()};style.normal.background=GlassFrame(color);return style;}
    private void DrawIcon(int id,Rect rect,Color color)
    {
        if(!glassIcons.TryGetValue(id,out var style))
        {var texture=OrbitGlassArtwork.Create(id);textures.Add(texture);style=new GUIStyle{border=new RectOffset(),padding=new RectOffset()};style.normal.background=texture;glassIcons[id]=style;}
        var saved=GUI.color;GUI.color=color;try{GUI.Box(rect,"",style);}finally{GUI.color=saved;}
    }
    private void Styles()
    {
        if(text!=null)return;
        text=Label(13,Ink);muted=Label(11,Dim);small=Label(11,Dim);heading=Label(21,Ink,FontStyle.Bold);title=Label(26,Ink,FontStyle.Bold);badge=Label(11,Dim);
        sectionTitle=Label(15,Ink,FontStyle.Bold);personName=Label(14,Ink,FontStyle.Bold);valueText=Label(13,Ink);valueText.alignment=TextAnchor.MiddleRight;
        inputText=Label(13,Ink);inputText.wordWrap=false;inputText.alignment=TextAnchor.MiddleLeft;
        inputPlaceholder=new GUIStyle(inputText);inputPlaceholder.normal.textColor=Dim;
        button=new GUIStyle(GUI.skin.button){fontSize=12,alignment=TextAnchor.MiddleCenter,richText=false,border=new RectOffset{left=12,right=12,top=12,bottom=12},padding=new RectOffset{left=8,right=8,top=3,bottom=3}};
        button.normal.textColor=Ink;button.hover.textColor=Color.white;button.active.textColor=Ink;
        activeButton=new GUIStyle(button);
        navButton=new GUIStyle(button){alignment=TextAnchor.MiddleLeft,padding=new RectOffset{left=46,right=8,top=5,bottom=5},fontSize=14};navButton.normal.textColor=Ink;
        navActive=new GUIStyle(navButton);
        card=SurfaceStyle(Surface);actionCard=new GUIStyle(button);
        shell=SurfaceStyle(Canvas);sidebarStyle=SurfaceStyle(new Color(.07f,.15f,.21f,.25f));shadowStyle=SurfaceStyle(new Color(0,0,0,.22f));
        glassSection=SurfaceStyle(Surface);glassHeader=new GUIStyle(button){alignment=TextAnchor.MiddleLeft,fontSize=15,fontStyle=FontStyle.Bold,padding=new RectOffset{left=15,right=35,top=8,bottom=8}};
        footerStyle=SurfaceStyle(new Color(.09f,.18f,.25f,.35f));
        sliderRail=new GUIStyle(GUI.skin.horizontalSlider){fixedHeight=5,border=new RectOffset{left=3,right=3,top=3,bottom=3}};sliderRail.normal.background=Flat(Color.clear);
        // A full circular image has no nine-slice borders or inherited skin art.
        var circle=CircleTexture();
        sliderThumb=ArtworkStyle(Flat(Color.clear));sliderThumb.fixedWidth=18;sliderThumb.fixedHeight=18;
        SetArtwork(sliderRail,Flat(Color.clear),Flat(Color.clear));
        switchOff=ArtworkStyle(Capsule(new Color(.36f,.45f,.53f)));
        SetArtwork(switchOff,Capsule(new Color(.36f,.45f,.53f)),Capsule(new Color(.43f,.52f,.61f)));
        switchOn=ArtworkStyle(Capsule(Accent));switchKnob=ArtworkStyle(circle);roundStyle=ArtworkStyle(circle);
        infoButtonStyle=new GUIStyle(button){fontSize=12,fontStyle=FontStyle.Bold,padding=new RectOffset()};infoButtonStyle.normal.textColor=Dim;
        infoPopupStyle=new GUIStyle(GUI.skin.box){border=new RectOffset{left=12,right=12,top=12,bottom=12},padding=new RectOffset()};
        infoPopupStyle.normal.background=Framed(new Color(.035f,.055f,.075f,.78f),new Color(.48f,.66f,.78f,.76f));
        infoPopupStyle.hover.background=infoPopupStyle.active.background=infoPopupStyle.normal.background;
        infoCloseStyle=new GUIStyle(button){fontSize=21,fontStyle=FontStyle.Bold,padding=new RectOffset(),border=new RectOffset{left=12,right=12,top=12,bottom=12}};
        infoCloseStyle.normal.background=Framed(new Color(.12f,.2f,.27f,.86f),new Color(.4f,.57f,.68f,.76f));
        infoCloseStyle.hover.background=Framed(new Color(.19f,.32f,.4f,.93f),new Color(.72f,.85f,.91f,.95f));
        infoCloseStyle.active.background=infoCloseStyle.hover.background;
        infoCloseStyle.normal.textColor=infoCloseStyle.hover.textColor=Color.white;
        CreateIndicatorDotTexture();ApplyAccent();
    }
    private float menuOpacity=1,appliedMenuOpacity=-1;
    private Texture2D MenuFlat(Color color)
    {color.a*=Mathf.Round(menuOpacity*20)/20;return Flat(color);}
    private void ApplyMenuSurfaces()
    {
        var opacity=Mathf.Round(menuOpacity*20)/20;if(opacity==appliedMenuOpacity&&themeChoice==appliedTheme)return;appliedMenuOpacity=opacity;appliedTheme=themeChoice;
        var light=LightTheme;var themeBase=themeChoice==3?customSurface:light?new Color(.70f,.79f,.86f):themeChoice==1?new Color(.10f,.16f,.27f):new Color(.16f,.25f,.33f);
        button!.normal.background=GlassFrame(new Color(themeBase.r,themeBase.g,themeBase.b,.82f));button.hover.background=GlassFrame(new Color(Mathf.Min(themeBase.r+.09f,1),Mathf.Min(themeBase.g+.11f,1),Mathf.Min(themeBase.b+.12f,1),.90f));button.active.background=GlassFrame(new Color(Accent.r*.25f+themeBase.r*.75f,Accent.g*.25f+themeBase.g*.75f,Accent.b*.25f+themeBase.b*.75f,.94f));
        navButton!.normal.background=Flat(Color.clear);navButton.hover.background=MenuFlat(light?new Color(.32f,.49f,.59f,.24f):new Color(.20f,.37f,.45f,.24f));navButton.active.background=navButton.hover.background;
        card!.normal.background=GlassFrame(Surface);glassSection!.normal.background=card.normal.background;actionCard!.normal.background=card.normal.background;
        shell!.normal.background=GlassFrame(Canvas);sidebarStyle!.normal.background=MenuFlat(new Color(.07f,.15f,.21f,.16f));
        shadowStyle!.normal.background=Flat(new Color(0,0,0,.24f*opacity));footerStyle!.normal.background=MenuFlat(light?new Color(.56f,.68f,.77f,.32f):new Color(.11f,.21f,.28f,.27f));
        glassHeader!.normal.background=Flat(Color.clear);glassHeader.hover.background=MenuFlat(light?new Color(.42f,.57f,.66f,.22f):new Color(.24f,.37f,.47f,.18f));glassHeader.active.background=glassHeader.hover.background;
        infoButtonStyle!.normal.background=Flat(Color.clear);infoButtonStyle.hover.background=MenuFlat(light?new Color(.38f,.55f,.65f,.28f):new Color(.30f,.48f,.59f,.25f));infoButtonStyle.active.background=infoButtonStyle.hover.background;
        text!.normal.textColor=heading!.normal.textColor=title!.normal.textColor=personName!.normal.textColor=inputText!.normal.textColor=button.normal.textColor=navButton.normal.textColor=Ink;
        muted!.normal.textColor=small!.normal.textColor=badge!.normal.textColor=Dim;inputPlaceholder!.normal.textColor=Dim;
        infoPopupStyle!.normal.background=Framed(light?new Color(.85f,.91f,.96f,.96f):new Color(.035f,.055f,.075f,.90f),Line);
        ApplyAccent();
    }
    private void Fill(Rect rect,Color color)
    {
        if(!fills.TryGetValue(color,out var style))
        {var texture=new Texture2D(1,1,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};texture.SetPixel(0,0,color);texture.Apply();textures.Add(texture);style=new GUIStyle(GUI.skin.box){border=new RectOffset()};style.normal.background=texture;fills[color]=style;}
        GUI.Box(rect,"",style);
    }
    private void RoundFill(Rect rect,Color color)
    {var saved=GUI.color;GUI.color=color;try{GUI.Box(rect,"",roundStyle);}finally{GUI.color=saved;}}
    private float nextUiErrorLog;
    private void OnGUI()
    {
        var enabled=GUI.enabled;var color=GUI.color;var matrix=GUI.matrix;
        var depth=GUI.depth;
        try
        {
            try{DrawPictureInPicture();}catch(Exception ex){ReleasePipCamera();FeatureError("Picture-in-Picture",ex);}
            DrawPriorityRoleHighlights();Draw();DrawNotifications();
#if ORBIT_RUNTIME_TEST
            RuntimeProbeGui();
            if(probePresentationStart>=0&&Event.current.type==EventType.Repaint)Plugin.Instance.Log.LogInfo("ORBIT_NOTIFICATION_PAINT "+Screen.width+"x"+Screen.height+" cards="+notificationCenter.Active.Count);
#endif
            // Meeting controls live in the native meeting row hierarchy, next
            // to the vote previews, rather than a separate GUI projection.

        }
        catch(Exception ex){RecoverMenuDrawing(ex);}
        finally{GUI.depth=depth;GUI.enabled=enabled;GUI.color=color;GUI.matrix=matrix;if(scaleDragLock>0&&(Event.current.rawType==EventType.MouseUp||Event.current.type==EventType.Repaint&&!Input.GetMouseButton(0)))scaleDragLock=0;}
    }
    [HideFromIl2Cpp]
    private void RecoverMenuDrawing(Exception ex)
    {
        // Drawing failures must not latch the runtime failure flag or close the menu.
        if(Time.unscaledTime>=nextUiErrorLog)
        {Plugin.Instance.Log.LogError("Menu drawing recovered: "+ex);nextUiErrorLog=Time.unscaledTime+5;}
        updateOpen=editingNav=false;Navigate(0);dragging=false;resizeEdges=0;sectionYOffset=sectionXOffset=0;insideGlassSection=inPlayerDisplay=false;displayPlayerStep=42;
        notice="Menu recovered from a drawing error. Reopen the tab to retry.";
    }
    private float scaleDragLock;
    private float CurrentScale()=>scaleDragLock>0?scaleDragLock:OverlayRules.Scale(Screen.width,Screen.height,uiScale);
    private void Draw()
    {
        // Orbit overlays native chat and other panels; pointer ownership protects both interfaces.
        Styles();ApplyMenuSurfaces();var scale=CurrentScale();var original=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(scale,scale,1));
        try
        {
            if(!Open)
            {
                updateOpen=false;glassBackdrop.Release();DismissInfo();
                if(startupPopup){DrawUpdateWindow(true);return;}
                if(SessionScope())
                {DrawVisionRanges(scale);DrawVentClickZones(scale);}
                return;
            }
            RecordShortcut();var sw=Screen.width/scale;var sh=Screen.height/scale;
            panel.width=Mathf.Clamp(panel.width,Mathf.Min(MinimumMenuWidth,sw-16),sw-16);panel.height=Mathf.Clamp(panel.height,Mathf.Min(MinimumMenuHeight,sh-16),sh-16);
            panel.x=Mathf.Clamp(panel.x,8,Mathf.Max(8,sw-panel.width-8));panel.y=Mathf.Clamp(panel.y,8,Mathf.Max(8,sh-panel.height-8));if(!updateOpen)ResizeMenu(Event.current,scale);
            if(updateOpen&&Event.current.type!=EventType.Repaint){
                GUI.BeginGroup(panel);try{DrawUpdateWindow();}finally{GUI.EndGroup();}return;
            }
            var e=Event.current;var pointer=new Vector2(Input.mousePosition.x/scale,(Screen.height-Input.mousePosition.y)/scale);
            if(infoMessage.Length>0)
            {
                // Consume popup and dismissal clicks before any covered controls see them.
                if(e.type==EventType.MouseDown)
                {
                    if(infoPopup.Contains(pointer))
                    {if(InfoCloseRect(infoPopup).Contains(pointer))DismissInfo();
                     else if(new Rect(infoPopup.x+15,infoPopup.yMax-39,infoPopup.width-30,28).Contains(pointer)&&ResolveFavorite(infoTitle) is {} favorite)ToggleFavorite(favorite.Name);
                     e.Use();}
                    else if(!infoAnchor.Contains(pointer)){DismissInfo();e.Use();}
                }
                else if((e.type==EventType.MouseUp||e.type==EventType.MouseDrag||e.type==EventType.ScrollWheel)&&infoPopup.Contains(pointer))e.Use();
                else if(e.type==EventType.ScrollWheel)DismissInfo();
            }
            if(e.type==EventType.MouseDown&&e.button==0&&new Rect(panel.x+10,panel.y+9,ContentLeft-20,51).Contains(pointer)){dragging=true;dragOffset=pointer-new Vector2(panel.x,panel.y);focusedInput=-1;DismissInfo();e.Use();}
            if(dragging&&e.type==EventType.MouseDrag){var point=pointer-dragOffset;panel.x=point.x;panel.y=point.y;e.Use();}if(e.type==EventType.MouseUp)dragging=false;
            var physicalPanel=new Rect(panel.x*scale,panel.y*scale,panel.width*scale,panel.height*scale);
            var glassCamera=camera?camera:Camera.main;
            if(uiCamera&&uiCamera!.enabled&&(!glassCamera||uiCamera.depth>=glassCamera!.depth))glassCamera=uiCamera;
            glassBackdrop.Maintain(glassCamera,physicalPanel,menuOpacity>0,12*scale);
            glassBackdrop.Capture();
            GUI.Box(new Rect(panel.x+3,panel.y+5,panel.width,panel.height),"",shadowStyle);glassBackdrop.Draw(panel,menuOpacity,scale);GUI.Box(panel,"",shell);GUI.BeginGroup(panel);
            try
            {
                DrawIcon(7,new Rect(17,18,38,38),Accent);if(!MiniNav){GUI.Label(new Rect(61,19,112,36),"ORBIT",title);GUI.Label(new Rect(158,30,58,18),"3.47.40",badge);}
                var previousSearch=featureSearch;var searchRect=new Rect(ContentLeft,19,GlassLayoutRules.SearchWidth(panel.width,ContentLeft),38);
                var clearRect=new Rect(searchRect.xMax-30,searchRect.y+8,22,22);
                if(featureSearch.Length>0&&e.type==EventType.MouseDown&&clearRect.Contains(e.mousePosition)){featureSearch="";focusedInput=-1;replaceText=false;e.Use();}
                featureSearch=Edit(searchRect,102,featureSearch,96,"Find a feature",36);
                DrawIcon(8,new Rect(searchRect.x+10,searchRect.y+8,22,22),Dim);
                if(featureSearch.Length>0&&GUI.Button(new Rect(searchRect.xMax-30,searchRect.y+8,22,22),"×",infoButtonStyle)){featureSearch="";focusedInput=-1;}
                if(e.type==EventType.KeyDown&&e.control&&e.keyCode==KeyCode.F){focusedInput=102;replaceText=true;e.Use();}
                if(previousSearch!=featureSearch){focusFeature=null;inlineName="";contentScroll=Vector2.zero;pendingContentScroll=-1;bodyHeight=1200;DismissInfo();}
                if(GUI.Button(new Rect(panel.width-48,20,30,34),"",infoButtonStyle)){Open=false;recordingKey=-1;focusedInput=-1;DismissInfo();glassBackdrop.Release();}
                DrawIcon(9,new Rect(panel.width-44,25,24,24),Ink);
                Fill(new Rect(16,72,panel.width-32,1),Line);
                GUI.Box(new Rect(1,74,SidebarWidth-1,panel.height-131),"",sidebarStyle);
                Fill(new Rect(SidebarWidth,84,1,panel.height-154),Line);
                string navHint="";var nav=VisibleNav();var nh=Mathf.Max(80,panel.height-190);
                if(editingNav)DrawSidebarEditor(nh);
                else{
                navScroll=GUI.BeginScrollView(new Rect(7,84,SidebarWidth-10,nh),navScroll,new Rect(0,0,SidebarWidth-29,nav.Length*51));
                try
                {
                    for(int rowIndex=0;rowIndex<nav.Length;rowIndex++)
                    {
                        var i=nav[rowIndex];
                        var selected=tab==i&&featureSearch.Length==0;var row=new Rect(0,rowIndex*51,SidebarWidth-29,44);
                        if(GUI.Button(row,MiniNav?"":tabs[i],selected?navActive:navButton))Navigate(i);
                        var icon=i switch{8=>12,1=>2,2=>3,3=>16,4=>14,5=>11,6=>15,7=>5,_=>0};
                        DrawIcon(icon,new Rect(12,row.y+10,24,24),selected?Ink:Dim);
                        if(MiniNav&&row.Contains(Event.current.mousePosition))navHint=tabs[i];if(selected)Fill(new Rect(0,row.y+6,3,row.height-12),Accent);
                    }
                }
                finally{GUI.EndScrollView();}
                }
                var penRect=new Rect(12,panel.height-97,SidebarWidth-24,32);
                if(GUI.Button(penRect,editingNav?"Done":MiniNav?"":"Edit Sidebar",editingNav?activeButton:button)){
                    editingNav=!editingNav;navScroll=Vector2.zero;focusedInput=-1;DismissInfo();
                }
                if(!editingNav)DrawIcon(17,new Rect(MiniNav?penRect.center.x-10:penRect.x+9,penRect.y+6,20,20),Accent);
                var finding=featureSearch.Length>0;contentWidth=Mathf.Max(620,panel.width-ContentLeft-34);
                var viewport=new Rect(ContentLeft,ContentTop,panel.width-ContentLeft-17,panel.height-ContentTop-65);
                var scrollHeight=Mathf.Max(bodyHeight,viewport.height-2);var requestedScroll=pendingContentScroll;
                if(requestedScroll>=0){contentScroll=new Vector2(0,Mathf.Clamp(requestedScroll,0,Mathf.Max(0,scrollHeight-viewport.height)));pendingContentScroll=-1;}
                contentScroll=GUI.BeginScrollView(viewport,contentScroll,new Rect(0,0,contentWidth,scrollHeight));
                try{focusVisible=false;bodyHeight=featuresPaused?PausedPanel():finding?FeatureResults():Content();PaintFocus();}finally{GUI.EndScrollView();}
                if(requestedScroll>=0)contentScroll.y=Mathf.Min(requestedScroll,Mathf.Max(0,bodyHeight-viewport.height));
                GUI.Box(new Rect(1,panel.height-56,panel.width-2,55),"",footerStyle);Fill(new Rect(16,panel.height-56,panel.width-32,1),Line);
                Dot(new Vector2(25,panel.height-29),8,SessionScope()?new Color(.20f,.91f,.40f):Dim);
                GUI.Label(new Rect(38,panel.height-40,98,23),navHint.Length>0?navHint:featuresPaused?"Paused":SessionScope()?"Connected":"Ready",text);
                var noticeWidth=Mathf.Max(20,panel.width-(panel.width>750?548:472));var noticeLength=Mathf.Clamp((int)(noticeWidth/5)*2,16,160);
                if(!notice.StartsWith("Join a lobby",StringComparison.Ordinal))GUI.Label(new Rect(151,panel.height-40,noticeWidth,32),Clean(notice,noticeLength),small);
                if(panel.width>750)GUI.Label(new Rect(panel.width-385,panel.height-39,75,23),Clean(KeyText(0),12)+" Menu",small);
                if(GUI.Button(new Rect(panel.width-309,panel.height-44,84,31),"Update",button)){
                    updateOpen=true;releaseScroll=Vector2.zero;focusedInput=-1;DismissInfo();
                    if(!OrbitRelease.HasChecked)OrbitRelease.Start(OrbitPluginFile,false);
                }
                if(GUI.Button(new Rect(panel.width-217,panel.height-44,84,31),featuresPaused?"Resume":"Pause",featuresPaused?activeButton:button))ToggleFeaturePause();
                if(GUI.Button(new Rect(panel.width-125,panel.height-44,105,31),"Reset Features",button))ResetAdjustments();
                Fill(new Rect(panel.width-13,panel.height-8,7,1),Dim);Fill(new Rect(panel.width-9,panel.height-11,3,1),Dim);
                if(updateOpen)DrawUpdateWindow();
            }
            finally{GUI.EndGroup();}
            DrawInfo(sw,sh);
        }
        finally{GUI.matrix=original;}
    }
    private void Navigate(int index){scaleDragLock=0;tab=index;inlineName="";focusFeature=null;pendingGroup="";search="";featureSearch="";contentScroll=Vector2.zero;pendingContentScroll=-1;focusedInput=-1;recordingKey=-1;bodyHeight=1200;DismissInfo();}
    private static int FeatureTab(int oldTab)=>oldTab switch{0=>0,1 or 2=>1,3=>2,4=>3,5=>4,6=>5,10=>6,_=>oldTab};
    private void ResizeMenu(Event e,float scale)
    {
        const float margin=8;
        var pointer=new Vector2(Input.mousePosition.x/scale,(Screen.height-Input.mousePosition.y)/scale);
        if(e.type==EventType.MouseDown&&e.button==0)
        {var p=pointer;var outer=new Rect(panel.x-margin,panel.y-margin,panel.width+margin*2,panel.height+margin*2);if(outer.Contains(p)){resizeEdges=(Mathf.Abs(p.x-panel.x)<margin?1:0)|(Mathf.Abs(p.x-panel.xMax)<margin?2:0)|(Mathf.Abs(p.y-panel.y)<margin?4:0)|(Mathf.Abs(p.y-panel.yMax)<margin?8:0);if(resizeEdges!=0){resizeStart=panel;resizePointer=p;dragging=false;focusedInput=-1;DismissInfo();e.Use();}}}
        if(resizeEdges!=0&&e.type==EventType.MouseDrag)
        {
            var d=pointer-resizePointer;var minW=Mathf.Min(MinimumMenuWidth,Screen.width/scale-16);var minH=Mathf.Min(MinimumMenuHeight,Screen.height/scale-16);var left=resizeStart.x;var right=resizeStart.xMax;var top=resizeStart.y;var bottom=resizeStart.yMax;
            if((resizeEdges&1)!=0)left=Mathf.Clamp(left+d.x,8,right-minW);if((resizeEdges&2)!=0)right=Mathf.Clamp(right+d.x,left+minW,Screen.width/scale-8);if((resizeEdges&4)!=0)top=Mathf.Clamp(top+d.y,8,bottom-minH);if((resizeEdges&8)!=0)bottom=Mathf.Clamp(bottom+d.y,top+minH,Screen.height/scale-8);
            panel=new Rect(left,top,right-left,bottom-top);e.Use();
        }
        if(resizeEdges!=0&&e.type==EventType.MouseUp){resizeEdges=0;Plugin.Instance.PanelWidth.Value=panel.width;Plugin.Instance.PanelHeight.Value=panel.height;Plugin.Instance.Config.Save();e.Use();}
    }
    private void Card(float y,float height){if(!insideGlassSection)GUI.Box(new Rect(0,y,contentWidth,height),"",card);}
    private void Caption(float y,string primary,string secondary){GUI.Label(new Rect(13,y,contentWidth-26,22),primary,sectionTitle);GUI.Label(new Rect(13,y+27,contentWidth-26,44),secondary,muted);}
    private bool Switch(Rect rect,bool value)
    {
        if(GUI.Button(rect,"",value?switchOn:switchOff))value=!value;
        var saved=GUI.color;GUI.color=GUI.enabled?new Color(.97f,.99f,1):Dim;
        try{GUI.Box(new Rect(rect.x+(value?rect.width-22:2),rect.y+2,20,20),"",switchKnob);}finally{GUI.color=saved;}
        return value;
    }
    private bool Toggle(float y,string primary,string explanation,bool value)
    {
        if(insideGlassSection&&inPlayerDisplay)y*=displayPlayerStep/42;
        if(insideGlassSection)Fill(new Rect(0,y+39,contentWidth,1),Line);else Card(y,36);
        var authority=FeatureAuthorityRules.For(primary);var host=FeatureNeedsHost(primary);var reserved=host?116:92;var labelWidth=contentWidth-reserved-12;
        if(host){HostFrame(new Rect(0,y,contentWidth,36));HostIcon(new Rect(contentWidth-88,y+8,20,20),authority);}
        var measured=text!.CalcSize(new GUIContent(primary)).x;
        GUI.Label(new Rect(12,y+(measured>labelWidth?2:8),labelWidth,measured>labelWidth?32:24),primary,text);var infoX=Mathf.Min(labelWidth+8,12+measured+6);
        InfoButton(new Rect(infoX,y+8,20,20),primary,explanation+(authority==FeatureAuthority.Local?"":"\n\n"+FeatureAuthorityRules.Explanation(authority)));
        var prior=GUI.enabled;
        try
        {
            GUI.enabled=prior;
            var next=Switch(new Rect(contentWidth-54,y+6,48,24),value);
            return next;
        }
        finally{GUI.enabled=prior;}
    }
    private bool CompactToggle(Rect rect,string primary,bool value,string explanation)
    {GUI.Box(rect,"",card);GUI.Label(new Rect(rect.x+12,rect.y+14,rect.width-110,22),primary,text);InfoButton(new Rect(rect.xMax-87,rect.y+14,18,18),primary,explanation);return Switch(new Rect(rect.xMax-63,rect.y+12,50,24),value);}
    private float AccentSlider(Rect rect,float value,float min,float max)
    {
        value=GUI.HorizontalSlider(rect,value,min,max,sliderRail!,sliderThumb!);
        var progress=Mathf.InverseLerp(min,max,value);var trackWidth=Mathf.Max(1,rect.width-18);
        var centerY=rect.y+rect.height*.5f;var startX=rect.x+9;
        Fill(new Rect(startX,centerY-2.5f,trackWidth,5),new Color(.32f,.43f,.51f,.65f));
        Fill(new Rect(startX,centerY-2.5f,trackWidth*progress,5),Accent);
        var saved=GUI.color;GUI.color=GUI.enabled?Color.white:Dim;
        try{GUI.Box(new Rect(startX+trackWidth*progress-9,centerY-9,18,18),"",switchKnob);}finally{GUI.color=saved;}
        return value;
    }
    private float Slider(float y,string primary,string explanation,float value,float min,float max,string suffix="×")
    {Card(y,80);GUI.Label(new Rect(14,y+12,contentWidth-171,24),primary,text);InfoButton(new Rect(contentWidth-142,y+12,21,21),primary,explanation);GUI.Label(new Rect(contentWidth-109,y+8,94,28),$"{value:0.00}{suffix}",valueText);value=AccentSlider(new Rect(17,y+51,contentWidth-34,17),value,min,max);return value;}
    private float DenseSlider(float y,string primary,string explanation,float value,float min,float max,string suffix="×")
    {Card(y,64);GUI.Label(new Rect(12,y+7,contentWidth-142,24),primary,text);InfoButton(new Rect(contentWidth-129,y+8,20,20),primary,explanation);GUI.Label(new Rect(contentWidth-105,y+5,94,26),$"{value:0.00}{suffix}",valueText);return AccentSlider(new Rect(15,y+42,contentWidth-30,16),value,min,max);}
    private bool Button(float x,float y,float width,string label,bool selected=false){FocusRow(label switch{"View Match Settings"=>"Match Settings","Return to Yourself"=>"Return Camera",_=>label},y);return GUI.Button(new Rect(x,y,width,28),label,selected?activeButton:button);}
    private bool HalfButton(int index,float y,string label,bool selected=false)=>Button(index*(contentWidth+8)/2,y,(contentWidth-8)/2,label,selected);
    private bool ThirdButton(int index,float y,string label,bool selected=false)=>Button(index*(contentWidth+8)/3,y,(contentWidth-16)/3,label,selected);
    private void Progress(Rect rect,float value){Fill(rect,Line);if(value>0)Fill(new Rect(rect.x,rect.y,rect.width*Mathf.Clamp01(value),rect.height),Accent);}
    private string Edit(Rect rect,int id,string value,int max,string placeholder,float inset=10)
    {
        var e=Event.current;
        if(e.type==EventType.MouseDown&&focusedInput==id&&!rect.Contains(e.mousePosition))focusedInput=-1;
        if(GUI.enabled&&e.type==EventType.MouseDown&&rect.Contains(e.mousePosition)){focusedInput=id;replaceText=false;e.Use();}
        if(GUI.enabled&&focusedInput==id&&e.type==EventType.KeyDown)
        {if(e.control&&e.keyCode==KeyCode.A)replaceText=true;else if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){focusedInput=-1;replaceText=false;}else if(e.keyCode==KeyCode.Backspace){if(replaceText)value="";else if(value.Length>0)value=value[..Mathf.Max(0,value.Length-(char.IsLowSurrogate(value[^1])?2:1))];replaceText=false;}else if(!e.control&&e.character!='\0'&&!char.IsControl(e.character)){if(replaceText)value="";replaceText=false;if(value.Length<max)value+=e.character;}e.Use();}
        GUI.Box(rect,"",card);if(focusedInput==id)Fill(new Rect(rect.x+8,rect.yMax-1,rect.width-16,1),Accent);
        var shown=value.Length==0?placeholder:value;if(focusedInput==id&&Time.unscaledTime%1<.5f)shown+=" |";
        GUI.Label(new Rect(rect.x+inset,rect.y+3,rect.width-inset-26,rect.height-6),shown,value.Length==0?inputPlaceholder:inputText);return value;
    }
    private void InfoButton(Rect rect,string primary,string explanation)
    {
        var enabled=GUI.enabled;GUI.enabled=true;
        try
        {
            FocusRow(primary,Mathf.Max(0,rect.y-8));
            var clicked=GUI.Button(rect,"",infoButtonStyle);DrawIcon(2,rect,Dim);if(!clicked)return;
            if(infoTitle==primary&&infoMessage.Length>0){DismissInfo();return;}
            infoTitle=primary;infoMessage=explanation;focusedInput=-1;
            infoAnchor=new Rect(panel.x+ContentLeft+sectionXOffset+rect.x-contentScroll.x,panel.y+ContentTop+rect.y+sectionYOffset-contentScroll.y,rect.width,rect.height);
        }
        finally{GUI.enabled=enabled;}
    }
    private bool DismissInfo(){if(infoMessage.Length==0)return false;infoTitle=infoMessage="";return true;}
    private static int InfoLines(string value,int width)
    {
        var count=1;var used=0;var capacity=Math.Max(20,width/6);
        foreach(var word in value.Split(' ')){if(used>0&&used+word.Length+1>capacity){count++;used=0;}used+=word.Length+(used>0?1:0);}return Math.Min(20,count);
    }
    private static Rect InfoCloseRect(Rect popup)=>new Rect(popup.xMax-47,popup.y+5,36,36);
    private void DrawInfo(float sw,float sh)
    {
        if(infoMessage.Length==0)return;
        var width=Mathf.Min(440,sw-24);var height=Mathf.Min(sh-24,112+InfoLines(infoMessage,(int)(width-32))*20);
        var x=Mathf.Clamp(infoAnchor.xMax-width,12,Mathf.Max(12,sw-width-12));var y=infoAnchor.yMax+8;
        if(y+height>sh-12)y=infoAnchor.y-height-8;
        y=Mathf.Clamp(y,12,Mathf.Max(12,sh-height-12));infoPopup=new Rect(x,y,width,height);
        GUI.Box(new Rect(x+3,y+5,width,height),"",shadowStyle);GUI.Box(infoPopup,"",infoPopupStyle);
        Fill(new Rect(x+15,y+39,width-30,1),new Color(.48f,.66f,.78f,.75f));
        GUI.Label(new Rect(x+14,y+11,width-67,24),infoTitle,sectionTitle);
        if(GUI.Button(InfoCloseRect(infoPopup),"×",infoCloseStyle)){DismissInfo();return;}
        var infoText=new GUIStyle(muted!){fontSize=14,wordWrap=true};infoText.normal.textColor=Color.white;
        GUI.Label(new Rect(x+15,y+48,width-30,height-96),infoMessage,infoText);
        var pinnable=ResolveFavorite(infoTitle);
        if(pinnable!=null&&GUI.Button(new Rect(x+15,y+height-39,width-30,28),favoriteNames.Contains(pinnable.Name)?"Unpin Favorite":"Pin Favorite",button))ToggleFavorite(pinnable.Name);
    }
    private void ApplyAccent()
    {
        badge!.normal.textColor=Dim;valueText!.normal.textColor=Ink;
        activeButton!.normal.textColor=Accent;activeButton.normal.background=GlassFrame(new Color(Accent.r*.55f,Accent.g*.55f,Accent.b*.55f,.64f));activeButton.hover.background=GlassFrame(new Color(Accent.r*.7f,Accent.g*.7f,Accent.b*.7f,.72f));activeButton.active.background=activeButton.hover.background;
        navActive!.normal.background=activeButton.normal.background;navActive.hover.background=activeButton.hover.background;navActive.active.background=activeButton.active.background;navActive.normal.textColor=Ink;
        SetArtwork(switchOn!,Capsule(Accent),Capsule(Color.Lerp(Accent,Color.white,.12f)));
        actionCard!.hover.background=MenuFlat(Color.Lerp(Surface,Accent,.08f));actionCard.active.background=activeButton.normal.background;
    }
    private float FeatureResults()
    {
        var y=0f;var matches=FeatureCatalog.Search(featureSearch);
        foreach(var feature in matches)
        {
            y=DrawFeatureResult(y,feature);
        }
        if(matches.Length==0){Card(0,60);Caption(8,"No matching tools","Try comms, kill myself, votes, zoom or roles.");return 68;}
        return y+4;
    }
}

