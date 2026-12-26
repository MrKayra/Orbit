using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
using Object=UnityEngine.Object;

namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private sealed class CaptchaPlayer
    {
        internal PlayerControl Player=null!;
        internal int Owner;
        internal uint Net;
        internal byte Id;
        internal float Joined=-1,VerifiedUntil,AnnouncementAfter;
        internal bool Verified,RemovalRequested,AnnouncementSent;
        internal TextMeshPro? Label;
        internal Material? Material;
        internal string Rendered="";
    }
    private readonly Dictionary<int,CaptchaPlayer> captchaPlayers=new();
    private readonly List<int> staleCaptchaPlayers=new();
    private int captchaGame=-1;
    private float nextCaptchaScan,nextCaptchaAnnouncement;
    private bool captchaRosterSeeded;

    private float AntiBotCaptchaPanel()
    {
        var client=AmongUsClient.Instance;
        var host=client&&client.AmConnected&&client.AmHost&&client.NetworkMode!=NetworkModes.FreePlay;
        var enabled=GUI.enabled;GUI.enabled=enabled&&host;
        var selected=Toggle(0,"Anti-Bot CAPTCHA","Ask new players to send any chat message within 20 seconds after their character finishes loading. Starting a round is never blocked. Players already present, including verified players between rounds, stay verified. Timeout uses the native host ban request.",Opt(AdvancedFeature.AntiBotCaptcha));
        GUI.enabled=enabled;
        if(selected!=Opt(AdvancedFeature.AntiBotCaptcha))
        {
            Put(AdvancedFeature.AntiBotCaptcha,selected);
            captchaRosterSeeded=false;ClearCaptchaPlayers();
            if(selected&&!host){Put(AdvancedFeature.AntiBotCaptcha,false);ExplainAction("Anti-Bot CAPTCHA requires you to be the lobby host.");}
        }
        var active=Opt(AdvancedFeature.AntiBotCaptcha)&&host;
        GUI.Label(new Rect(4,44,contentWidth-8,40),active?"Enabled. 20 seconds begins after the join prompt is sent; start is never blocked.":host?"Disabled. Existing players are grandfathered when enabled.":"Host the lobby to configure verification.",small);
        return 88;
    }

    private void MaintainAntiBotCaptcha(bool forceRefresh=false)
    {
        var client=AmongUsClient.Instance;
        if(!Opt(AdvancedFeature.AntiBotCaptcha)||!client||!client.AmConnected||!client.AmHost||client.NetworkMode==NetworkModes.FreePlay)
        {
            if(captchaPlayers.Count>0||captchaRosterSeeded)ClearCaptchaPlayers();
            captchaGame=client&&client.AmConnected?client.GameId:-1;captchaRosterSeeded=false;
            return;
        }
        if(captchaGame!=client.GameId)
        {ClearCaptchaPlayers();captchaGame=client.GameId;captchaRosterSeeded=false;}
        if(!forceRefresh&&Time.unscaledTime<nextCaptchaScan)return;
        nextCaptchaScan=Time.unscaledTime+.25f;
        var roster=StableHostRoster();var present=new HashSet<int>();var local=PlayerControl.LocalPlayer;
        if(!captchaRosterSeeded)
        {
            foreach(var player in roster)
            {
                if(!player||player==local||player.Data==null||player.Data.Disconnected)continue;
                var entry=NewCaptchaPlayer(player,true);captchaPlayers[player.OwnerId]=entry;
            }
            captchaRosterSeeded=true;
        }
        foreach(var player in roster)
        {
            if(!player||player==local||player.Data==null||player.Data.Disconnected)continue;
            present.Add(player.OwnerId);
            if(!captchaPlayers.TryGetValue(player.OwnerId,out var entry)||entry.Net!=player.NetId||entry.Id!=player.PlayerId)
            {
                if(entry!=null)DestroyCaptchaLabel(entry);
                entry=NewCaptchaPlayer(player,false);captchaPlayers[player.OwnerId]=entry;
                PublishOrbitNotice(Clean(player.Data.PlayerName,32)+" needs to verify in chat within 20 seconds after loading.",OrbitNoticeKind.Warning,"ANTI-BOT CAPTCHA",8,"captcha:"+client.GameId+":"+player.NetId,1);
            }
            entry.Player=player;
            if(entry.Verified&&entry.VerifiedUntil<=0)continue;
            if(!entry.Verified&&!entry.AnnouncementSent)TryAnnounceCaptchaPlayer(entry,client);
            if(!entry.Verified&&entry.AnnouncementSent&&Time.unscaledTime-entry.Joined>=20f&&!entry.RemovalRequested)
            {
                entry.RemovalRequested=true;
                if(TryNativeKick(player,entry.Owner,entry.Net,entry.Id,client.GameId,out var status,true,true))
                    PublishOrbitNotice(Clean(player.Data.PlayerName,32)+" did not verify; native host ban sent.",OrbitNoticeKind.Warning,"CAPTCHA TIMEOUT",9,"captcha-ban:"+client.GameId+":"+entry.Net,1);
                else
                {
                    entry.RemovalRequested=false;
                    PublishOrbitNotice("CAPTCHA ban failed for "+Clean(player.Data.PlayerName,24)+": "+Clean(status,75),OrbitNoticeKind.Warning,"CAPTCHA TIMEOUT",9,"captcha-failed:"+client.GameId+":"+entry.Net,2);
                }
            }
            UpdateCaptchaLabel(entry);
        }
        staleCaptchaPlayers.Clear();foreach(var pair in captchaPlayers)if(!present.Contains(pair.Key))staleCaptchaPlayers.Add(pair.Key);
        foreach(var owner in staleCaptchaPlayers){DestroyCaptchaLabel(captchaPlayers[owner]);captchaPlayers.Remove(owner);}
    }

    [HideFromIl2Cpp]
    private CaptchaPlayer NewCaptchaPlayer(PlayerControl player,bool verified)
        =>new(){Player=player,Owner=player.OwnerId,Net=player.NetId,Id=player.PlayerId,Joined=-1,AnnouncementAfter=Time.unscaledTime+2f,Verified=verified,VerifiedUntil=0};

    [HideFromIl2Cpp]
    private bool CaptchaPlayerLoaded(CaptchaPlayer entry,AmongUsClient client)
    {
        var player=entry.Player;
        if(!player||player.Data==null||player.Data.Disconnected||!player.hasBeenSerialized)return false;
        var owner=client.FindClientById(entry.Owner);
        return owner==null||!owner.Character||owner.Character==player;
    }

    [HideFromIl2Cpp]
    private void TryAnnounceCaptchaPlayer(CaptchaPlayer entry,AmongUsClient client)
    {
        if(entry.AnnouncementSent||Time.unscaledTime<entry.AnnouncementAfter||Time.unscaledTime<nextCaptchaAnnouncement||!CaptchaPlayerLoaded(entry,client))return;
        var local=PlayerControl.LocalPlayer;
        if(local&&local.Data!=null&&local.RpcSendChat("CAPTCHA: "+Clean(entry.Player.Data.PlayerName,24)+", type anything in chat within 20s or you will be banned."))
        {
            entry.AnnouncementSent=true;entry.Joined=Time.unscaledTime;nextCaptchaAnnouncement=Time.unscaledTime+3f;
            Plugin.Instance.Log.LogInfo("CAPTCHA prompt sent after player load: owner="+entry.Owner+" net="+entry.Net);
        }
        else nextCaptchaAnnouncement=Time.unscaledTime+1f;
    }

    [HideFromIl2Cpp]
    internal void ObserveCaptchaChat(PlayerControl player,string message)
    {
        if(!Opt(AdvancedFeature.AntiBotCaptcha)||!player||player.Data==null||string.IsNullOrWhiteSpace(message))return;
        var client=AmongUsClient.Instance;
        if(!client||!client.AmHost||!captchaPlayers.TryGetValue(player.OwnerId,out var entry)||entry.Net!=player.NetId||entry.Verified)return;
        entry.Verified=true;entry.RemovalRequested=false;entry.VerifiedUntil=Time.unscaledTime+3f;
        PublishOrbitNotice(Clean(player.Data.PlayerName,32)+" verified by sending a chat message.",OrbitNoticeKind.Success,"PLAYER VERIFIED",5,"captcha-ok:"+client.GameId+":"+entry.Net,1);
        UpdateCaptchaLabel(entry,true);
    }

    [HideFromIl2Cpp]
    private void UpdateCaptchaLabel(CaptchaPlayer entry,bool force=false)
    {
        if(entry.Verified&&(entry.VerifiedUntil<=0||Time.unscaledTime>=entry.VerifiedUntil)){DestroyCaptchaLabel(entry);return;}
        var source=entry.Player&&entry.Player.cosmetics?entry.Player.cosmetics.nameText:null;
        if(!source||!source!.font||!source.fontSharedMaterial){DestroyCaptchaLabel(entry);return;}
        var nameText=source!;
        var existingLabel=entry.Label;
        if(!existingLabel||existingLabel!.transform.parent!=nameText.transform)
        {
            DestroyCaptchaLabel(entry);
            var go=new GameObject("Orbit.AntiBotCaptcha"){hideFlags=HideFlags.DontSave,layer=nameText.gameObject.layer};
            go.transform.SetParent(nameText.transform,false);go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
            entry.Label=go.AddComponent<TextMeshPro>();entry.Label.raycastTarget=false;entry.Label.enableWordWrapping=false;entry.Label.enableAutoSizing=false;entry.Label.richText=true;entry.Label.overflowMode=TextOverflowModes.Overflow;
            entry.Material=new Material(nameText.fontSharedMaterial){hideFlags=HideFlags.DontSave};entry.Label.fontSharedMaterial=entry.Material;entry.Label.font=nameText.font;
            entry.Material.shader=nameText.fontSharedMaterial.shader;entry.Material.CopyPropertiesFromMaterial(nameText.fontSharedMaterial);
            entry.Material.DisableKeyword("MASK_SOFT");entry.Material.DisableKeyword("MASK_HARD");entry.Material.EnableKeyword("MASK_OFF");
            if(entry.Material.HasProperty("_StencilComp"))entry.Material.SetInt("_StencilComp",8);
            if(entry.Material.HasProperty("_ClipRect"))entry.Material.SetVector("_ClipRect",new Vector4(-32767,-32767,32767,32767));
            if(entry.Material.HasProperty("_MaskCoord"))entry.Material.SetVector("_MaskCoord",new Vector4(0,0,32767,32767));
        }
        var label=entry.Label!;label.enabled=nameText.enabled;label.font=nameText.font;label.fontSize=Mathf.Max(.01f,nameText.fontSize*.46f);label.fontStyle=FontStyles.Bold;
        label.alignment=TextAlignmentOptions.Center;label.color=entry.Verified?new Color(.30f,1,.47f,nameText.color.a):new Color(1,.84f,.34f,nameText.color.a);
        label.sortingLayerID=nameText.sortingLayerID;label.sortingOrder=nameText.sortingOrder+2;
        label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(.5f,.5f);label.rectTransform.pivot=new Vector2(.5f,.5f);
        label.rectTransform.sizeDelta=new Vector2(Mathf.Max(nameText.rectTransform.rect.width,3.4f),.88f);
        var remaining=entry.Joined<0?20:Mathf.Max(0,20-Mathf.FloorToInt(Time.unscaledTime-entry.Joined));
        var content=entry.Verified?"<color=#79F59C>VERIFIED</color>":"<color=#FFD466>ANTI-BOT CAPTCHA</color>\n<color=#FFFFFF>Type anything in chat to verify!</color>\nTime remaining: <color=#FF8D68>"+remaining+"s</color>";
        if(force||entry.Rendered!=content)
        {
            entry.Rendered=content;label.text=content;label.ForceMeshUpdate(false,false);
            var offset=nameText.textBounds.max.y+Mathf.Max(.15f,label.preferredHeight*.5f)+.12f;
            label.rectTransform.localPosition=new Vector3(0,offset,-.01f);
        }
    }

    private void ClearCaptchaPlayers()
    {foreach(var entry in captchaPlayers.Values)DestroyCaptchaLabel(entry);captchaPlayers.Clear();}
    private static void DestroyCaptchaLabel(CaptchaPlayer entry)
    {
        if(entry.Label){entry.Label!.gameObject.SetActive(false);Object.Destroy(entry.Label.gameObject);}
        if(entry.Material)Object.Destroy(entry.Material);entry.Label=null;entry.Material=null;entry.Rendered="";
    }
}

[HarmonyPatch(typeof(ChatController),nameof(ChatController.AddChat))]
internal static class VerifyCaptchaFromChat
{private static void Postfix(PlayerControl __0,string __1)=>OrbitOverlay.Current?.ObserveCaptchaChat(__0,__1);}
