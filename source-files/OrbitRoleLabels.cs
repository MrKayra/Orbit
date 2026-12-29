using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed class NativeRoleLabel
    {
        internal readonly TextMeshPro Source;
        internal readonly TextMeshPro Label;
        internal int Seen;
        internal bool NeedsStyle=true;
        internal Material? Material;
        internal IntPtr SourceMaterial;
        internal NativeRoleLabel(TextMeshPro source,TextMeshPro label)
        {Source=source;Label=label;}
    }

    private readonly Dictionary<IntPtr,NativeRoleLabel> headRoleLabels=new();
    private readonly Dictionary<IntPtr,NativeRoleLabel> meetingRoleLabels=new();
    private readonly List<IntPtr> staleRoleLabels=new(64);
    private int roleLabelGeneration;
    private float nextRoleLabelStyle,nextRoleLabelRetry,nextRoleLabelWarning;

    // Run in LateUpdate after native visibility and ghost presentation. Meeting text
    // belongs to the meeting hierarchy and therefore uses its actual camera,
    // sorting and animation, without screen-coordinate or UI-scale conversions.
    [HideFromIl2Cpp]
    private void UpdateRoleLabels()
    {
        if(!SessionScope()) {ClearRoleLabels();return;}
        
        if(!rolesAboveHeads)ClearRoleLabelSet(headRoleLabels);
        if(!meetingRoles)ClearRoleLabelSet(meetingRoleLabels);
        if(Time.unscaledTime<nextRoleLabelRetry)return;
        try
        {
            roleLabelGeneration++;
            var refreshStyle=Time.unscaledTime>=nextRoleLabelStyle;
            if(refreshStyle)nextRoleLabelStyle=Time.unscaledTime+.2f;
            var meeting=MeetingHud.Instance;
            if(meeting&&!MeetingRoaming())
            {
                ClearRoleLabelSet(headRoleLabels);
                if(meetingRoles && meeting.playerStates!=null)
                {
                    var gameData=GameData.Instance;
                    for(var i=0;i<meeting.playerStates.Length && i<64;i++)
                    {
                        var row=meeting.playerStates[i];
                        if(!row || !row.NameText)continue;
                        var data=gameData ? gameData.GetPlayerById(row.PlayerId.Value) : null;
                        var source=row.NameText;
                        if(!NativeLabelRules.Visible(meetingRoles,NameIsVisible(source),
                            data!=null ? data.IsDead : row.AmDead,showDead,data?.Disconnected??false))continue;
                        UpdateNativeRoleLabel(meetingRoleLabels,source,data,row.PlayerId.Value,true,refreshStyle);
                    }
                }
                RemoveStaleRoleLabels(meetingRoleLabels);
            }
            else
            {
                ClearRoleLabelSet(meetingRoleLabels);
                if(rolesAboveHeads)
                {
                    var players=StableHostRoster();
                    for(var i=0;i<players.Length && i<64;i++)
                    {
                        var player=players[i];
                        if(!player || player==PlayerControl.LocalPlayer || player.Data==null || !player.cosmetics)continue;
                        var data=player.Data;var source=player.cosmetics.nameText;
                        
                        if(!source || !NativeLabelRules.Visible(rolesAboveHeads,NameIsVisible(source),
                            data.IsDead,showDead,data.Disconnected))continue;
                        UpdateNativeRoleLabel(headRoleLabels,source,data,player.PlayerId,false,refreshStyle);
                    }
                }
                RemoveStaleRoleLabels(headRoleLabels);
            }
        }
        catch(Exception ex)
        {
            // A row can disappear during the meeting cutscene. Leave the toggle
            // enabled and retry, rather than permanently disabling the feature.
            ClearRoleLabels();nextRoleLabelRetry=Time.unscaledTime+.5f;
            if(Time.unscaledTime>=nextRoleLabelWarning)
            {nextRoleLabelWarning=Time.unscaledTime+10;Plugin.Instance.Log.LogWarning("Native role labels: "+ex.Message);}
        }
    }

    [HideFromIl2Cpp]
    private static bool NameIsVisible(TextMeshPro source)
        => source && source.enabled && source.gameObject.activeInHierarchy &&
            source.renderer && source.renderer.enabled && source.color.a>.01f &&
            source.font && source.fontSharedMaterial;

    [HideFromIl2Cpp]
    private void UpdateNativeRoleLabel(Dictionary<IntPtr,NativeRoleLabel> labels,TextMeshPro source,
        NetworkedPlayerInfo? data,byte id,bool meeting,bool refreshStyle)
    {
        if(!labels.TryGetValue(source.Pointer,out var entry) || !entry.Label)
        {
            if(entry!=null)DestroyNativeRoleLabel(entry);
            // Instantiate(Component) would also duplicate its GameObject's
            // scripts, listeners and children. Build only a native TMP renderer,
            // then copy the source name styling without copying any behaviors.
            var go=new GameObject(meeting?"Orbit.MeetingRole":"Orbit.PlayerRole")
                {hideFlags=HideFlags.DontSave,layer=source.gameObject.layer};
            go.transform.SetParent(source.transform,false);
            TextMeshPro label;
            try {label=go.AddComponent<TextMeshPro>();}
            catch {go.SetActive(false);Object.Destroy(go);throw;}
            entry=new NativeRoleLabel(source,label);labels[source.Pointer]=entry;
            label.richText=false;label.enableWordWrapping=false;
            label.enableAutoSizing=false;label.overflowMode=TextOverflowModes.Overflow;
            label.raycastTarget=false;
            label.transform.localScale=Vector3.one;
            label.transform.localRotation=Quaternion.identity;
        }
        entry.Seen=roleLabelGeneration;
        var roleLabel=entry.Label;
        // The parent name transform provides native zoom, hat/name offsets and
        // animated meeting row movement. Visibility follows the actual name.
        roleLabel.enabled=source.enabled;
        if(roleLabel.renderer)roleLabel.renderer.enabled=source.renderer.enabled;
        if(roleLabel.gameObject.layer!=source.gameObject.layer)roleLabel.gameObject.layer=source.gameObject.layer;
        var alpha=source.color.a*(data?.IsDead==true?.72f:1);
        // Native ghost/cosmetic updates can tint descendants every frame. Set
        // our role color after them, even between the slower font refreshes.
        var role=data?.Role;
        var color=role==null?new Color(.73f,.79f,.86f):ReadableColor(role.NameColor);
        color.a=alpha;roleLabel.color=color;
        if(!refreshStyle && !entry.NeedsStyle)return;
        entry.NeedsStyle=false;
        var sourceMaterial=source.fontSharedMaterial;
        if(sourceMaterial && (entry.Material==null || !entry.Material || entry.SourceMaterial!=sourceMaterial.Pointer))
        {
            var previous=entry.Material;
            entry.Material=new Material(sourceMaterial){hideFlags=HideFlags.DontSave};
            entry.SourceMaterial=sourceMaterial.Pointer;
            // Assign the matching texture/material before setting the font, so
            // any TMP font/shader initialization uses our private material.
            roleLabel.fontSharedMaterial=entry.Material;
            if(previous)Object.Destroy(previous);
        }
        if(entry.Material && sourceMaterial)
        {
            // Name masks and stencil settings may change without replacing the
            // native material. Keep the owned copy synchronized with those.
            var ownedMaterial=entry.Material!;
            ownedMaterial.shader=sourceMaterial.shader;
            ownedMaterial.CopyPropertiesFromMaterial(sourceMaterial);
            // A role line sits outside the source name's glyph rectangle.
            // Copying its clipping/stencil state clips or flickers the extra
            // line on maps with name masks and after the local player dies.
            ownedMaterial.DisableKeyword("MASK_SOFT");ownedMaterial.DisableKeyword("MASK_HARD");
            ownedMaterial.EnableKeyword("MASK_OFF");
            if(ownedMaterial.HasProperty("_StencilComp"))ownedMaterial.SetInt("_StencilComp",8);
            if(ownedMaterial.HasProperty("_ClipRect"))ownedMaterial.SetVector("_ClipRect",new Vector4(-32767,-32767,32767,32767));
            if(ownedMaterial.HasProperty("_MaskCoord"))ownedMaterial.SetVector("_MaskCoord",new Vector4(0,0,32767,32767));
        }
        roleLabel.font=source.font;
        if(entry.Material)roleLabel.fontSharedMaterial=entry.Material;
        roleLabel.fontStyle=source.fontStyle;
        roleLabel.fontWeight=source.fontWeight;
        roleLabel.fontSize=Mathf.Max(.01f,source.fontSize)*NativeLabelRules.FontRatio(meeting);
        roleLabel.alignment=source.alignment;
        roleLabel.isOrthographic=source.isOrthographic;
        roleLabel.isOverlay=source.isOverlay;
        roleLabel.characterSpacing=source.characterSpacing;
        roleLabel.wordSpacing=source.wordSpacing;
        roleLabel.margin=source.margin;
        roleLabel.sortingLayerID=source.sortingLayerID;
        roleLabel.sortingOrder=source.sortingOrder+1;
        var rect=roleLabel.rectTransform;var sourceRect=source.rectTransform;
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
        rect.pivot=sourceRect.pivot;
        rect.sizeDelta=new Vector2(sourceRect.rect.width,sourceRect.rect.height);
        var name=role==null?RoleFor(id):Pretty(role.Role.ToString());
        if(string.IsNullOrWhiteSpace(name)||name=="Unassigned")name="Role unavailable";
        name=Clean(name,32);
        if(roleLabel.text!=name)roleLabel.text=name;
        // Actual TMP glyph bounds include the inherited vertical alignment.
        // Height-only centering would overlap baseline/top/bottom-aligned names.
        // This refresh runs at most five times per second per visible label.
        roleLabel.ForceMeshUpdate(false,false);
        var nameBounds=source.textBounds;var roleBounds=roleLabel.textBounds;
        var offset=nameBounds.size.y>0 && roleBounds.size.y>0
            ?NativeLabelRules.AboveGlyphBounds(nameBounds.max.y,roleBounds.min.y,source.preferredHeight,roleLabel.preferredHeight)
            :NativeLabelRules.AboveName(source.preferredHeight,roleLabel.preferredHeight);
        rect.localPosition=new Vector3(0,offset,-.005f);
    }

    [HideFromIl2Cpp]
    private void RemoveStaleRoleLabels(Dictionary<IntPtr,NativeRoleLabel> labels)
    {
        staleRoleLabels.Clear();
        foreach(var pair in labels)
            if(pair.Value.Seen!=roleLabelGeneration || !pair.Value.Source || !pair.Value.Label)staleRoleLabels.Add(pair.Key);
        foreach(var key in staleRoleLabels)
        {DestroyNativeRoleLabel(labels[key]);labels.Remove(key);}
        staleRoleLabels.Clear();
    }

    [HideFromIl2Cpp]
    private static void DestroyNativeRoleLabel(NativeRoleLabel entry)
    {
        if(entry.Label)
        {
            // Hide immediately; Destroy is deferred until the end of this frame.
            entry.Label.gameObject.SetActive(false);Object.Destroy(entry.Label.gameObject);
        }
        if(entry.Material)Object.Destroy(entry.Material);
        entry.Material=null;entry.SourceMaterial=IntPtr.Zero;
    }

    [HideFromIl2Cpp]
    private static void ClearRoleLabelSet(Dictionary<IntPtr,NativeRoleLabel> labels)
    {foreach(var entry in labels.Values)DestroyNativeRoleLabel(entry);labels.Clear();}

    [HideFromIl2Cpp]
    private void ClearRoleLabels()
    {
        ClearRoleLabelSet(headRoleLabels);ClearRoleLabelSet(meetingRoleLabels);
        staleRoleLabels.Clear();nextRoleLabelStyle=0;
    }
}
