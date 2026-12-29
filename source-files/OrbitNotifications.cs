using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private readonly OrbitNotificationCenter notificationCenter=new();
    private readonly List<Rect> notificationDismissRects=new();
    private GUIStyle? notificationOuter,notificationInner,notificationTitle,notificationBody,notificationClose;
    private string noticeText="Join a lobby or open a solo map to connect Orbit.";
    private string notice{get=>noticeText;set=>noticeText=Clean(value,240);}
    private bool notificationHistoryOpen;
    private static readonly Vector2[] notificationStrokeOffsets={new(-1,0),new(1,0),new(0,-1),new(0,1)};
    [HideFromIl2Cpp]
    internal void PublishOrbitNotice(string message,OrbitNoticeKind kind=OrbitNoticeKind.Info,string title="ORBIT",float duration=5,string key="",float cooldown=1)
    {
        noticeText=Clean(message,240);
        if(kind==OrbitNoticeKind.Info&&(message.Contains("unavailable",StringComparison.OrdinalIgnoreCase)||message.Contains("failed",StringComparison.OrdinalIgnoreCase)||message.Contains("cancelled",StringComparison.OrdinalIgnoreCase)))kind=OrbitNoticeKind.Warning;
        notificationCenter.Publish(kind,title,noticeText,Time.unscaledTime,duration,key,cooldown);
    }
    private float NotificationScale()=>Mathf.Clamp(Screen.width/1920f,.72f,1.15f);
    private void NotificationStyles()
    {
        if(notificationOuter!=null)return;
        GUIStyle Frame(Color fill,Color rim){var s=new GUIStyle{border=new RectOffset{left=12,right=12,top=12,bottom=12}};s.normal.background=Framed(fill,rim);return s;}
        notificationOuter=Frame(new Color(.015f,.018f,.02f,1),Color.black);
        notificationInner=Frame(new Color(.24f,.27f,.29f,.99f),new Color(.81f,.85f,.85f,1));
        notificationTitle=Label(17,Color.white,FontStyle.Bold);notificationTitle.wordWrap=false;
        notificationBody=Label(15,Color.white,FontStyle.Bold);notificationBody.alignment=TextAnchor.UpperLeft;
        notificationClose=new GUIStyle(notificationTitle){alignment=TextAnchor.MiddleCenter,fontSize=22};
    }
    private static Color NoticeColor(OrbitNoticeKind kind)=>kind switch
    {OrbitNoticeKind.Warning=>new Color(1,.48f,.27f),OrbitNoticeKind.Kill=>new Color(1,.39f,.4f),OrbitNoticeKind.Protection=>new Color(.55f,.89f,1),OrbitNoticeKind.VoteKick=>new Color(1,.82f,.35f),OrbitNoticeKind.Success=>new Color(.54f,.92f,.6f),_=>new Color(.9f,.93f,.96f)};
    [HideFromIl2Cpp]
    private static void NotificationLabel(Rect rect,string value,GUIStyle style,Color color)
    {
        var prior=style.normal.textColor;style.normal.textColor=Color.black;
        foreach(var offset in notificationStrokeOffsets)GUI.Label(new Rect(rect.x+offset.x,rect.y+offset.y,rect.width,rect.height),value,style);
        style.normal.textColor=color;GUI.Label(rect,value,style);style.normal.textColor=prior;
    }
    private void DrawNotifications()
    {
        notificationCenter.Tick(Time.unscaledTime);notificationDismissRects.Clear();
        if(notificationCenter.Active.Count==0)return;
        NotificationStyles();var oldMatrix=GUI.matrix;var oldColor=GUI.color;var oldDepth=GUI.depth;var oldEnabled=GUI.enabled;
        var scale=NotificationScale();GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));GUI.depth=-160;GUI.enabled=true;
        try
        {
            var width=Mathf.Min(460,Screen.width/scale-24);var x=Screen.width/scale-width-18;var y=145f;
            foreach(var item in notificationCenter.Active.OrderByDescending(n=>OrbitNotificationCenter.Priority(n.Kind)).ThenByDescending(n=>n.Updated).Take(3).ToArray())
            {
                var alpha=OrbitNotificationCenter.Opacity(item,Time.unscaledTime);GUI.color=new Color(1,1,1,alpha);
                var textHeight=Mathf.Clamp(notificationBody!.CalcHeight(new GUIContent(item.Body),width-85),34,110);var height=textHeight+50;
                if(y+height>Screen.height/scale-12)break;
                var slide=(1-Mathf.Clamp01((Time.unscaledTime-item.Created)/.18f))*18;
                var rect=new Rect(x+slide,y,width,height);var color=NoticeColor(item.Kind);
                GUI.Box(new Rect(rect.x+3,rect.y+4,width,height),"",notificationOuter);
                GUI.Box(rect,"",notificationOuter);GUI.Box(new Rect(rect.x+3,rect.y+3,width-6,height-6),"",notificationInner);
                // Cartoon signal badge, heavy outline and opaque steel panel.
                Dot(new Vector2(rect.x+29,rect.y+32),34,Color.black);Dot(new Vector2(rect.x+29,rect.y+32),28,color);
                NotificationLabel(new Rect(rect.x+18,rect.y+19,22,26),item.Kind==OrbitNoticeKind.Kill?"×":item.Kind==OrbitNoticeKind.Success?"✓":item.Kind==OrbitNoticeKind.Info?"i":"!",notificationClose!,Color.white);
                NotificationLabel(new Rect(rect.x+54,rect.y+9,width-100,24),item.Title+(item.Count>1?"  ×"+item.Count:""),notificationTitle!,color);
                NotificationLabel(new Rect(rect.x+54,rect.y+35,width-76,textHeight),item.Body,notificationBody,Color.white);
                var close=new Rect(rect.xMax-33,rect.y+5,27,27);notificationDismissRects.Add(close);
                if(GUI.Button(close,"",notificationClose))notificationCenter.Dismiss(item.Id);
                NotificationLabel(close,"×",notificationClose!,Color.white);
                Fill(new Rect(rect.x+13,rect.yMax-10,width-26,3),new Color(.08f,.1f,.11f,1));
                Fill(new Rect(rect.x+13,rect.yMax-10,(width-26)*Mathf.Clamp01((item.Expires-Time.unscaledTime)/item.Duration),3),color);
                y+=height+10;
            }
        }
        finally{GUI.matrix=oldMatrix;GUI.color=oldColor;GUI.depth=oldDepth;GUI.enabled=oldEnabled;}
    }
    private bool NotificationBlocksPointer()
    {var scale=NotificationScale();var mouse=Input.mousePosition;var point=new Vector2(mouse.x/scale,(Screen.height-mouse.y)/scale);return notificationCenter.Active.Count>0&&notificationDismissRects.Any(r=>r.Contains(point));}
    private float NotificationSettings()
    {
        var y=0f;killNotifications=Toggle(y,"Kill Alerts","Show successful eliminations observed by your client through Orbit's shared alert system.",killNotifications);y+=42;
        y=Option(y,"Vote-Kick Alerts","Notify when a new vote to kick someone is observed, including votes against you. Duplicate/state-sync packets are merged; hidden server events cannot be recovered.",AdvancedFeature.VoteKickAlerts);
        if(HalfButton(0,y,notificationHistoryOpen?"Hide Alert History":"Show Alert History"))notificationHistoryOpen=!notificationHistoryOpen;
        if(HalfButton(1,y,"Clear Alerts"))notificationCenter.Clear();y+=36;
        if(notificationHistoryOpen)foreach(var item in notificationCenter.History.Take(40))
        {var height=Mathf.Max(42,text!.CalcHeight(new GUIContent(item.Body),contentWidth-20));Card(y,height+34);GUI.Label(new Rect(10,y+5,contentWidth-20,20),item.Title+(item.Count>1?" ×"+item.Count:""),sectionTitle);GUI.Label(new Rect(10,y+26,contentWidth-20,height),item.Body,text);y+=height+40;}
        return y;
    }
}
