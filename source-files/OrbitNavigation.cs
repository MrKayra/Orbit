using UnityEngine;
using Il2CppInterop.Runtime.Attributes;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private const string DefaultTabs="801234567";
    private string navKey="";
    private int[] navList=Array.Empty<int>();
    [HideFromIl2Cpp]
    private static string Order()=>new string((Plugin.Instance.TabOrder.Value+DefaultTabs).Where(c=>DefaultTabs.Contains(c)).Distinct().ToArray());
    [HideFromIl2Cpp]
    private int[] VisibleNav(){
        var p=Plugin.Instance;
        var key=p.TabOrder.Value+"|"+p.HiddenTabs.Value;
        if(navKey!=key){
            navList=Order().Where(c=>c=='7'||!p.HiddenTabs.Value.Contains(c)).Select(c=>c-'0').ToArray();
            navKey=key;if(!editingNav)navScroll=Vector2.zero;
        }
        return navList;
    }
    private bool editingNav,updateOpen;
    private Vector2 releaseScroll;
    private GUIStyle? releaseText;
    private void DrawSidebarEditor(float height){
        var p=Plugin.Instance;var ids=Order().ToCharArray();var hidden=p.HiddenTabs.Value;bool save=false;
        navScroll=GUI.BeginScrollView(new Rect(7,84,SidebarWidth-10,height),navScroll,new Rect(0,0,SidebarWidth-29,ids.Length*66+86));
        try{
            if(GUI.Button(new Rect(2,0,154,30),p.IconsOnly.Value?"Icons only":"Icons and text",p.IconsOnly.Value?activeButton:button)){
                p.IconsOnly.Value=!p.IconsOnly.Value;save=true;
            }
            for(int j=0;j<ids.Length;j++){
                int i=ids[j]-'0';string key=ids[j].ToString();bool shown=i==7||!hidden.Contains(key);
                float y=37+j*66;
                GUI.Label(new Rect(5,y,150,23),tabs[i],shown?text:muted);
                if(i!=7&&GUI.Button(new Rect(2,y+25,60,26),shown?"Hide":"Show",button)){
                    hidden=shown?hidden+key:hidden.Replace(key,"");save=true;
                }
                int move=j>0&&GUI.Button(new Rect(66,y+25,37,26),"Up",button)?-1:j+1<ids.Length&&GUI.Button(new Rect(107,y+25,49,26),"Down",button)?1:0;
                if(move!=0){(ids[j],ids[j+move])=(ids[j+move],ids[j]);save=true;}
                Fill(new Rect(4,y+58,150,1),Line);
            }
            if(GUI.Button(new Rect(2,ids.Length*66+40,154,30),"Reset Sidebar",button)){
                ids=DefaultTabs.ToCharArray();hidden="";p.IconsOnly.Value=false;save=true;
            }
            if(save){p.TabOrder.Value=new string(ids);p.HiddenTabs.Value=hidden;p.Config.Save();}
        }finally{GUI.EndScrollView();}
    }
    private static string OrbitPluginFile=>string.IsNullOrEmpty(typeof(Plugin).Assembly.Location)?System.IO.Path.Combine(BepInEx.Paths.PluginPath,"OrbitMenu","OrbitMenu.dll"):typeof(Plugin).Assembly.Location;
    private bool releaseChecked,startupPopup;
    private float nextMenuCheck;
    private GUIStyle? updateStatus;
    private void CheckReleaseAtStartup(){
        if(!releaseChecked){
            if(Time.unscaledTime<nextMenuCheck)return;
            nextMenuCheck=Time.unscaledTime+.5f;
            if(!UnityEngine.Object.FindObjectOfType<MainMenuManager>())return;
            releaseChecked=true;
            if(!OrbitRelease.HasChecked)OrbitRelease.Start(OrbitPluginFile,Plugin.Instance.ReleaseUpdates.Value,true);
        }
        if(OrbitRelease.TakePopup()){
            if(Open)updateOpen=true;
            else startupPopup=true;
        }
        if(startupPopup&&OrbitRelease.Unchanged)startupPopup=false;
        if(startupPopup&&Open){startupPopup=false;updateOpen=true;}
    }
    private Rect StartupBox(){
        var scale=CurrentScale();
        var sw=Screen.width/scale;var sh=Screen.height/scale;
        var w=Mathf.Min(560,sw-16);var h=Mathf.Min(446,sh-16);
        return new Rect((sw-w)/2,(sh-h)/2,w,h);
    }
    private void DrawUpdateWindow(bool startup=false){
        var p=Plugin.Instance;
        var w=Mathf.Min(560,panel.width-28);var h=Mathf.Min(446,panel.height-28);
        var box=new Rect((panel.width-w)/2,(panel.height-h)/2,w,h);
        if(startup){box=StartupBox();w=box.width;h=box.height;}
        else Fill(new Rect(0,0,panel.width,panel.height),new Color(.01f,.02f,.04f,.64f));
        Fill(box,new Color(.035f,.055f,.075f,.96f));
        GUI.Box(box,"",infoPopupStyle);GUI.BeginGroup(box);
        try{
            GUI.Label(new Rect(21,12,w-80,30),startup?"Orbit Update":"Orbit Updates",heading);
            if(GUI.Button(new Rect(w-50,12,36,36),"",infoButtonStyle)){updateOpen=false;startupPopup=false;}
            DrawIcon(9,new Rect(w-44,18,24,24),Ink);
            Fill(new Rect(20,55,w-40,1),Line);
            var auto=p.ReleaseUpdates.Value;
            GUI.Label(new Rect(21,64,w-140,28),"Automatic updates on launch",text);
            if(GUI.Button(new Rect(w-99,64,78,28),auto?"On":"Off",auto?activeButton:button)){
                p.ReleaseUpdates.Value=!auto;p.Config.Save();if(!auto)OrbitRelease.Start(OrbitPluginFile,true);
            }
            GUI.Label(new Rect(21,100,w-42,24),"Release notes    "+OrbitRelease.NotesVersion,heading);
            var viewport=new Rect(17,130,w-34,Mathf.Max(1,h-252));
            releaseText??=new GUIStyle(text){wordWrap=true,richText=false,alignment=TextAnchor.UpperLeft,fontSize=14,fixedHeight=0};
            releaseText.normal.textColor=Ink;
            var notes=OrbitRelease.Notes;
            float width=viewport.width-28;
            float size=Mathf.Max(viewport.height,releaseText.CalcHeight(new GUIContent(notes),width)+10);
            releaseScroll=GUI.BeginScrollView(viewport,releaseScroll,new Rect(0,0,width+6,size));
            try{GUI.Label(new Rect(5,2,width,size),notes,releaseText);}finally{GUI.EndScrollView();}
            int progress=OrbitRelease.Progress;
            Fill(new Rect(20,h-116,w-40,progress>=0?7:1),Line);
            if(progress>=0)Fill(new Rect(20,h-116,(w-40)*progress/100f,7),Accent);
            updateStatus??=Label(17,Ink,FontStyle.Bold);
            updateStatus.wordWrap=true;updateStatus.richText=false;
            updateStatus.alignment=TextAnchor.MiddleCenter;
            updateStatus.normal.textColor=Ink;
            var status=OrbitRelease.LauncherWarning&&!OrbitRelease.Busy ? "Launcher refresh failed. Restart to retry or use Repair." : OrbitRelease.Status;
            if(status.Length>96)status=status.Substring(0,93)+"...";
            GUI.Label(new Rect(16,h-106,w-32,52),status+(progress>=0?"   "+progress+"%":""),updateStatus);
            var enabled=GUI.enabled;GUI.enabled=enabled&&!OrbitRelease.Busy;
            if(GUI.Button(new Rect(20,h-51,(w-52)/2,34),"Check for Updates",button))OrbitRelease.Start(OrbitPluginFile,false);
            if(GUI.Button(new Rect(w/2+6,h-51,(w-52)/2,34),"Update Now",activeButton))OrbitRelease.Start(OrbitPluginFile,true);
            GUI.enabled=enabled;
        }finally{GUI.EndGroup();}
    }
}
