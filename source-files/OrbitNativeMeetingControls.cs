using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed class NativeVoteControls
    {
        internal PlayerVoteArea Row=null!;
        internal GameObject Root=null!;
        internal TextMeshPro Counter=null!;
        internal PassiveButton Minus=null!,Plus=null!,Lead=null!;
        internal SpriteRenderer MinusImage=null!,PlusImage=null!,LeadImage=null!;
        internal readonly List<Material> Materials=new();
        internal bool[] Hover=new bool[3];
        internal float[] PressedUntil=new float[3],IconScale=new[]{1f,1f,1f};
        internal byte Id;internal uint Net;
    }
    private readonly Dictionary<byte,NativeVoteControls> nativeVoteControls=new();
    private IntPtr nativeVoteMeeting;
    private float voteWidgetRetry;
    private GameObject? pendingVoteRoot;
    private List<Material>? pendingVoteMaterials;
    private Sprite? voteMinusSprite,votePlusSprite,voteCrownSprite,voteJudgeSprite;
    private Shader? voteSpriteShader;
    private void EnsureVoteArtwork()
    {
        if(voteMinusSprite)return;
        Sprite Make(int kind)=>Sprite.Create(VoteControlTexture(kind),new Rect(0,0,96,96),new Vector2(.5f,.5f),96);
        voteMinusSprite=Make(0);votePlusSprite=Make(1);voteCrownSprite=Make(2);voteJudgeSprite=Make(3);
        voteSpriteShader=Shader.Find("Sprites/Default");
    }

    private void UpdateNativeMeetingControls()
    {
        var meeting=MeetingHud.Instance;
        if(!MeetingControlsReady()||!meeting||MeetingRoaming()||meeting.state==MeetingHud.MeetingStates.Animating||meeting.state>=MeetingHud.MeetingStates.Results)
        {ClearNativeMeetingControls();return;}
        if(Time.unscaledTime<voteWidgetRetry)return;
        try
        {
            if(nativeVoteMeeting!=meeting.Pointer){ClearNativeMeetingControls();nativeVoteMeeting=meeting.Pointer;}
            MaintainHostMeetingChoice();
            var seen=new HashSet<byte>();
            if(meeting.playerStates==null)return;
            foreach(var row in meeting.playerStates)
                if(row&&row.NameText&&row.gameObject.activeInHierarchy){seen.Add(row.PlayerId.Value);RefreshNativeVoteControls(row,row.PlayerId.Value,false);}
            if(meeting.SkipVoteButton)
            {seen.Add(PlayerVoteArea.SkippedVote);RefreshNativeVoteControls(meeting.SkipVoteButton,PlayerVoteArea.SkippedVote,true);}
            foreach(var id in nativeVoteControls.Keys.ToArray())
                if(!seen.Contains(id)){DestroyNativeVoteControls(nativeVoteControls[id]);nativeVoteControls.Remove(id);}
        }
        catch(Exception ex)
        {ClearNativeMeetingControls();voteWidgetRetry=Time.unscaledTime+3;Plugin.Instance.Log.LogWarning("Native meeting controls: "+ex);}
    }

    [HideFromIl2Cpp]
    private void RefreshNativeVoteControls(PlayerVoteArea row,byte id,bool skip)
    {
        var player=skip?null:FindHostPlayer(id);
        var source=row.NameText?row.NameText:MeetingHud.Instance.playerStates.FirstOrDefault(x=>x&&x.NameText)?.NameText;
        if(!source||!source!.font||!source.fontSharedMaterial)return;
        if(!nativeVoteControls.TryGetValue(id,out var item)||!item.Root||item.Row!=row)
        {
            if(item!=null)DestroyNativeVoteControls(item);
            var template=row.ConfirmButton?row.ConfirmButton.GetComponentInChildren<SpriteRenderer>(true):row.Background;
            if(!template||!template.sprite)return;
            EnsureVoteArtwork();
            var root=new GameObject("Orbit.VoteControls."+id){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
            root.transform.SetParent(skip&&MeetingHud.Instance?MeetingHud.Instance.transform:row.transform,false);
            pendingVoteRoot=root;
            if(skip)CopyVoteRowPose(root.transform,row.transform);
            var materials=new List<Material>();pendingVoteMaterials=materials;
            var counter=VoteWidgetText(root.transform,source!,"0",new Vector3(1.16f,-.22f,-.3f),.56f,materials);
            var hover=new bool[3];var pressedUntil=new float[3];
            (PassiveButton Button,SpriteRenderer Image) Create(string name,string label,float x,Action click)
            {
                var go=new GameObject(name){hideFlags=HideFlags.DontSave,layer=row.gameObject.layer};
                go.SetActive(false);
                go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(x,-.22f,-.3f);
                var icon=new GameObject("Icon"){layer=go.layer,hideFlags=HideFlags.DontSave};icon.transform.SetParent(go.transform,false);
                var image=icon.AddComponent<SpriteRenderer>();image.sprite=name=="Minus"?voteMinusSprite:name=="Plus"?votePlusSprite:voteCrownSprite;
                var material=voteSpriteShader?new Material(voteSpriteShader!):new Material(template.sharedMaterial);material.hideFlags=HideFlags.DontSave;materials.Add(material);image.sharedMaterial=material;
                image.sortingLayerID=row.Background?row.Background.sortingLayerID:template.sortingLayerID;image.sortingOrder=Math.Max(template.sortingOrder,row.Background?row.Background.sortingOrder:0)+20;image.maskInteraction=SpriteMaskInteraction.None;
                go.transform.localScale=Vector3.one*.26f;
                var collider=go.AddComponent<CircleCollider2D>();collider.radius=.5f;
                var button=go.AddComponent<PassiveButton>();button.Colliders=new Il2CppReferenceArray<Collider2D>(new Collider2D[]{collider});
                button.OnClick=new UnityEngine.UI.Button.ButtonClickedEvent();button.OnClick.AddListener((UnityAction)(()=>{pressedUntil[name=="Minus"?0:name=="Plus"?1:2]=Time.unscaledTime+.12f;click();}));button.OnDown=true;button.OnUp=false;
                button.OnMouseOver=new UnityEvent();button.OnMouseOut=new UnityEvent();
                var hoverIndex=name=="Minus"?0:name=="Plus"?1:2;
                button.OnMouseOver.AddListener((UnityAction)(()=>hover[hoverIndex]=true));
                button.OnMouseOut.AddListener((UnityAction)(()=>hover[hoverIndex]=false));
                // OnEnable requires populated events/colliders. TMP requires an
                // active hierarchy so Awake has initialized its renderer first.
                go.SetActive(true);
                return(button,image);
            }
            NativeVoteControls? captured=null;
            var minus=Create("Minus","-",.77f,()=>{if(captured!=null)QueueMeetingVote(captured.Id,captured.Net,-1);});
            var plus=Create("Plus","+",1.55f,()=>{if(captured!=null)QueueMeetingVote(captured.Id,captured.Net,1);});
            var lead=Create("Lead","",1.87f,()=>
            {
                if(captured!=null)ToggleVoteLead(captured);
            });
            item=captured=new NativeVoteControls{Row=row,Root=root,Counter=counter,Minus=minus.Button,Plus=plus.Button,Lead=lead.Button,
                MinusImage=minus.Image,PlusImage=plus.Image,LeadImage=lead.Image,Hover=hover,PressedUntil=pressedUntil,Id=id};
            item.Materials.AddRange(materials);nativeVoteControls[id]=item;root.SetActive(true);
            pendingVoteRoot=null;pendingVoteMaterials=null;
            Plugin.Instance.Log.LogInfo("Attached native meeting controls to "+(skip?"Skip":id.ToString()));
        }
        if(row.Background)
        {
            if(skip)CopyVoteRowPose(item.Root.transform,row.transform);
            var bounds=row.Background.bounds;var min=row.transform.InverseTransformPoint(bounds.min);var max=row.transform.InverseTransformPoint(bounds.max);
            var width=Mathf.Abs(max.x-min.x);var left=Mathf.Min(min.x,max.x);var bottom=Mathf.Min(min.y,max.y);
            if(width>.6f)
            {
                var layout=MeetingWidgetRules.Layout(left,width,bottom,Mathf.Abs(max.y-min.y));
                var controlsY=VoteControlsY(row,skip,layout.Y,layout.Size,bottom,Mathf.Max(min.y,max.y));
                item.Minus.transform.localPosition=new Vector3(layout.Minus,controlsY,-.3f);item.Counter.transform.localPosition=new Vector3(layout.Counter,controlsY,-.3f);
                item.Plus.transform.localPosition=new Vector3(layout.Plus,controlsY,-.3f);item.Lead.transform.localPosition=new Vector3(layout.Crown,controlsY,-.3f);
                item.Minus.transform.localScale=item.Plus.transform.localScale=item.Lead.transform.localScale=Vector3.one*layout.Size;
                item.Counter.transform.localScale=Vector3.one*(layout.Size/.26f*.56f);
            }
        }
        item.Net=player?player!.NetId:0;
        var eligible=skip||player&&player!.Data!=null&&!player.Data.IsDead&&!player.Data.Disconnected&&!row.AmDead;
        var enabled=eligible&&CanChooseHostOutcome()&&!hostOutcomeSent;
        item.Root.SetActive(meetingVoteControls&&(!ExistingHud()||!ExistingHud().Chat||!ExistingHud().Chat.IsOpenOrOpening));
        var nativeInput=enabled&&!DeadHostVoteInput();
        item.Minus.SetButtonEnableState(nativeInput);item.Plus.SetButtonEnableState(nativeInput);item.Lead.SetButtonEnableState(nativeInput);
        var delta=hostVoteChanges.GetValueOrDefault(id);var amount=delta!=null&&(skip||delta.NetId==item.Net)?delta.Delta:0;
        item.Counter.text=VoteQueueRules.Signed(amount);item.Counter.color=amount>0?new Color(.55f,1,.7f):amount<0?new Color(1,.6f,.6f):Color.white;
        var alpha=enabled?1f:.55f;
        if(!enabled)Array.Clear(item.Hover,0,item.Hover.Length);
        var selectedCrown=hostLeadTarget==id&&hostLeadNetId==item.Net;
        for(var index=0;index<3;index++)
        {
            var image=index==0?item.MinusImage:index==1?item.PlusImage:item.LeadImage;
            item.IconScale[index]=VoteIconRules.Scale(item.IconScale[index],enabled&&item.Hover[index],enabled&&Time.unscaledTime<item.PressedUntil[index],Time.unscaledDeltaTime);
            var selected=index==2&&selectedCrown;
            var pulse=selected?1+.025f*Mathf.Sin(Time.unscaledTime*4):1;
            image.transform.localScale=Vector3.one*item.IconScale[index]*pulse;
            image.color=selected?new Color(.16f,.87f,1,alpha):item.Hover[index]?new Color(.5f,.92f,1,alpha):new Color(1,1,1,alpha);
        }
    }

    [HideFromIl2Cpp]
    private TextMeshPro VoteWidgetText(Transform parent,TextMeshPro source,string value,Vector3 position,float scale,List<Material> materials)
    {
        var go=new GameObject("Label"){hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};go.transform.SetParent(parent,false);
        go.transform.localPosition=position;go.transform.localScale=Vector3.one*scale;
        var text=go.AddComponent<TextMeshPro>();
        // A live row is active before TMP is added, so Awake initializes the
        // renderer. Own a font material; row masks must not silently clip the
        // signed counter or its +/- labels as native voting changes masks.
        var material=new Material(source.fontSharedMaterial){hideFlags=HideFlags.DontSave};materials.Add(material);
        if(material.HasProperty("_StencilComp"))material.SetInt("_StencilComp",8);
        text.fontSharedMaterial=material;text.font=source.font;text.fontSharedMaterial=material;
        text.fontSize=source.fontSize;text.fontStyle=FontStyles.Bold;text.alignment=TextAlignmentOptions.Center;text.color=Color.white;
        text.enableAutoSizing=false;text.enableWordWrapping=false;text.overflowMode=TextOverflowModes.Overflow;text.raycastTarget=false;
        text.rectTransform.sizeDelta=new Vector2(2,.6f);text.sortingLayerID=source.sortingLayerID;text.sortingOrder=source.sortingOrder+30;text.text=value;
        text.ForceMeshUpdate(false,false);
        if(parent.GetComponent<PassiveButton>())
        {
            // The native row's font units are much smaller than our circle's
            // local units. Normalize actual glyph height, rather than shrink
            // + and - again through the button's .1-.26 scale.
            var height=text.textBounds.size.y;
            if(height>.0001f)text.transform.localScale=Vector3.one*(scale*Mathf.Clamp(.62f/height,.1f,12));
        }
        return text;
    }
    [HideFromIl2Cpp]
    private static void CopyVoteRowPose(Transform target,Transform source)
    {
        target.SetPositionAndRotation(source.position,source.rotation);
        var parent=target.parent;var scale=parent?parent.lossyScale:Vector3.one;
        var actual=source.lossyScale;
        target.localScale=new Vector3(actual.x/Mathf.Max(Mathf.Abs(scale.x),.0001f),actual.y/Mathf.Max(Mathf.Abs(scale.y),.0001f),actual.z/Mathf.Max(Mathf.Abs(scale.z),.0001f));
    }
    [HideFromIl2Cpp]
    private static void DestroyNativeVoteControls(NativeVoteControls item)
    {if(item.Root){item.Root.SetActive(false);Object.Destroy(item.Root);}foreach(var material in item.Materials)if(material)Object.Destroy(material);}
    private void ClearNativeMeetingControls()
    {if(pendingVoteRoot)Object.Destroy(pendingVoteRoot);pendingVoteRoot=null;if(pendingVoteMaterials!=null)foreach(var material in pendingVoteMaterials)if(material)Object.Destroy(material);pendingVoteMaterials=null;foreach(var item in nativeVoteControls.Values)DestroyNativeVoteControls(item);nativeVoteControls.Clear();nativeVoteMeeting=IntPtr.Zero;}
    private void ReleaseVoteArtwork()
    {if(voteMinusSprite)Object.Destroy(voteMinusSprite);if(votePlusSprite)Object.Destroy(votePlusSprite);if(voteCrownSprite)Object.Destroy(voteCrownSprite);if(voteJudgeSprite)Object.Destroy(voteJudgeSprite);voteMinusSprite=votePlusSprite=voteCrownSprite=voteJudgeSprite=null;}
}

