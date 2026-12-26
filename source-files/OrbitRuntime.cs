using System.Runtime.Versioning;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: TargetFramework(".NETCoreApp,Version=v6.0")]
namespace OrbitMenu;

public sealed partial class OrbitOverlay : MonoBehaviour
{
    internal static OrbitOverlay? Current;
    internal bool Open, Allowed, Bright, NoDarkness;
    private bool rolesAboveHeads;
    private bool noclip,showDead=true;
    private bool autoTask;
    private bool meetingRoles, killNotifications=true;
    private float speed=1, zoom=1, smoothFps=60, uiScale=1, autoDelay=.65f;
    private float nextSnapshot;
    private PlayerControl? captured;
    private Camera? camera;
    private HudManager? viewHud;
    private Camera? uiCamera;
    private MeshRenderer? shadowQuad;
    private Vector3 originalHudScale;
    private float originalUiZoom;
    private bool originalShadowEnabled;
    private AspectPosition[] hudAnchors=Array.Empty<AspectPosition>();
    private float originalSpeed, originalZoom;
    private float lastAppliedSpeed;
    private bool speedApplied,capturedDeadState;
    private bool originalCollider, failed;
    private float runtimeRetryAt,nextRuntimeFailureLog;
    private int capturedGameId;
    private string capturedMode="";
    private readonly List<CrewSnapshot> crew=new();
    private readonly List<TaskSnapshot> tasks=new();
    private IntPtr observedMinigame;
    private IntPtr capturedWorld;
    private float taskDue;
    private bool taskHandled;
    private int automatedTasks, completedTasks, totalTasks;
    private string search="";
    public OrbitOverlay(IntPtr pointer) : base(pointer) { }
    private void Awake()
    {
        Current=this;
#if ORBIT_RUNTIME_TEST
        Application.runInBackground=true;Plugin.Instance.Log.LogInfo("WORKSPACE_AWAKE_BEGIN");
#endif
        LoadFeaturePreferences();
        LoadBindings();
#if ORBIT_RUNTIME_TEST
        Plugin.Instance.Log.LogInfo("WORKSPACE_AWAKE_END");
#endif
    }

    internal static bool SessionScope()
    {
        if(Current?.featuresPaused==true)return false;
        var c=AmongUsClient.Instance; var p=PlayerControl.LocalPlayer;
        // Physics/collider objects are briefly absent during role, death,
        // meeting and revival transitions. They are required by individual
        // movement tools, but not by the connected-session predicate.
        if(!c || !p || p.Data==null) return false;
        if(c.NetworkMode.ToString()!="FreePlay" && !c.AmConnected)return false;
        return SessionPolicy.Allows(c.NetworkMode.ToString(),true,(bool)ShipStatus.Instance,
            c.AmHost,c.allClients?.Count??0,false,false,true);
    }
    internal static bool ViewAllowed() => SessionPolicy.AllowsPresentation(SessionScope(),
        MeetingBlocksFeatures(),(bool)Minigame.Instance);
    internal static bool SessionAllowed() => SessionPolicy.AllowsActions(SessionScope(),
        MeetingBlocksFeatures(),(bool)Minigame.Instance,PlayerControl.LocalPlayer &&
        PlayerControl.LocalPlayer.Data!=null && !PlayerControl.LocalPlayer.Data.IsDead);
    internal static bool BlocksGameClick()
    {
        var current=Current;if(current==null)return false;
        if(current.OrbitOwnsPointer()||current.NotificationBlocksPointer()||current.PipBlocksPointer())return true;
        if(!SessionScope())return false;
        if(current.ActiveNativeMenuCamera())return false;
        var pointer=Input.mousePosition;var scale=current.CurrentScale();
        return current.VentOverlayBlocksPointer(new Vector2(pointer.x/scale,(Screen.height-pointer.y)/scale));
    }

    private void Update()
    {
#if ORBIT_RUNTIME_TEST
        if(RuntimeProbeTick())return;
#endif
        try
        {
            CheckReleaseAtStartup();
            if(failed)
            {
                if(Time.unscaledTime<runtimeRetryAt)return;
                failed=false;notice="Orbit tools resumed after a temporary game-state interruption.";
            }
            ObserveChatRound();CacheLobbySettings();HandleShortcuts();MaintainCameraControls();MaintainAdvancedRuntime();MaintainHydraMethods();MaintainModeration();MaintainAntiBotCaptcha();MaintainShipControls();MaintainChatTools();MaintainShiftCooldown();MaintainPhantomCooldown();MaintainNetworkConcealment();MaintainSharedViperTiming();RestoreTransitTimers();UpdateVentTools();UpdateOrbitPeers();UpdateCameraPolicy();UpdateKillRequests();
            if(failed){ClearRoleLabels();return;}
            ObserveRoundStart();
            UpdateHostTools();UpdateNativeMeetingControls();UpdateDeadHostVoteInput();MaintainSessionLevel();
            smoothFps=Mathf.Lerp(smoothFps,1/Mathf.Max(Time.unscaledDeltaTime,.001f),.05f);
            var p=PlayerControl.LocalPlayer;
            var world=(bool)ShipStatus.Instance?ShipStatus.Instance.Pointer:IntPtr.Zero;
            var client=AmongUsClient.Instance;
            if(!SessionScope() || (captured && (captured!=p || world!=capturedWorld || client.GameId!=capturedGameId || client.NetworkMode.ToString()!=capturedMode)))
            {
                if(captured)ResetSession(startRoleGate.Pending&&assignRoleAtStart&&client&&client.AmConnected&&client.AmHost&&client.GameId==startRoleGameId);else ClearRoleLabels();
                Allowed=false; return;
            }
            if(!captured)
            {
                captured=p;capturedWorld=world;capturedGameId=client.GameId;capturedMode=client.NetworkMode.ToString();originalSpeed=p.MyPhysics.Speed;originalCollider=p.Collider.enabled;
                capturedDeadState=p.Data.IsDead;speedApplied=false;
                var hud=ExistingHud();
                camera=hud && hud.PlayerCam?hud.PlayerCam.GetComponent<Camera>():Camera.main;
                if(!camera)camera=Camera.main;
                if(camera)originalZoom=camera!.orthographicSize;
                automatedTasks=0;
                notice="Connected. Choose a workspace to configure your tools.";
            }
            ObserveRoleTransition(p);
            if(Time.unscaledTime>=nextSnapshot)
            {
                nextSnapshot=Time.unscaledTime+.25f;
                RefreshSnapshots();
            }
            HandleTaskWindow();
            UpdateShipFeatures();
            MaintainGameplayOverrides();
            MaintainGhostCooldowns();
            UpdateInsights();
            UpdateIntelligence();
            HandleWheelZoom();
            if(!ViewAllowed()) {RestoreValues();Allowed=false;return;}
            Allowed=true;
            p.MyPhysics.Speed=originalSpeed*speed;
            lastAppliedSpeed=p.MyPhysics.Speed;speedApplied=true;
            // Native ghost collision remains disabled. Persisting noclip is a
            // choice for the next living session, never a reason to revive it.
            if(!p.Data.IsDead)p.Collider.enabled=noclip?false:originalCollider;
        }
        catch(Exception ex) {Fail(ex);}
        finally {PersistFeaturePreferences();}
    }
    private void LateUpdate()
    {
        try
        {
            MaintainNativeChatHistory();MaintainCompactChat();MaintainChatVisibility();FitMatchSettings();
            MaintainMapDimming();MaintainPlayerLevelLabels();
            UpdateCameraUserLabels();
            UpdateNativeMapMarkers();
            ApplyGhostVisibility();
            MaintainPhantomReveal();MaintainPhantomKillButton();MaintainUnrestrictedKillTarget();
            MaintainImpostorNames();
            MaintainMeetingPresentation();
            UpdateRoleLabels();
            RenderPictureInPicture();
            if(!Allowed || !camera || !ViewAllowed()){MaintainMeetingCamera();return;}
            CapturePresentation();
            MaintainMeetingCamera();
            // Leave native camera size and HUD transforms to the game.
            // Zoom is applied only for world rendering, after native UI work.
            MaintainWorldProjection();
            ArrangeHudButtons();
            MaintainZoomInterfaces();
            if(shadowQuad)shadowQuad!.enabled=NoDarkness || captured?.Data?.IsDead==true?false:originalShadowEnabled;
        }
        catch(Exception ex) {Fail(ex);}
    }
    [HideFromIl2Cpp]
    private void ObserveRoleTransition(PlayerControl player)
    {
        var dead=player.Data.IsDead;
        if(dead==capturedDeadState)return;
        var nativeSpeed=player.MyPhysics.Speed;
        // A native ghost/revival transition can replace the physics baseline.
        // Do not mistake our previously applied multiplier for that baseline.
        if(float.IsFinite(nativeSpeed) && nativeSpeed>0 &&
            (!speedApplied || Mathf.Abs(nativeSpeed-lastAppliedSpeed)>.0001f))originalSpeed=nativeSpeed;
        if(!dead && player.Collider)originalCollider=player.Collider.enabled;
        capturedDeadState=dead;
    }
    private void CapturePresentation()
    {
        var hud=ExistingHud();
        if(viewHud==hud && viewHud)return;
        RestorePresentation();
        viewHud=hud;
        if(!viewHud)return;
        originalHudScale=viewHud!.transform.localScale;
        uiCamera=viewHud.UICamera;
        if(uiCamera)originalUiZoom=uiCamera!.orthographicSize;
        independentUiCamera=HudLayoutRules.IndependentUiCamera((bool)uiCamera,uiCamera==camera);
        shadowQuad=viewHud.ShadowQuad;
        if(shadowQuad)originalShadowEnabled=shadowQuad!.enabled;
        hudAnchors=viewHud.GetComponentsInChildren<AspectPosition>(true).ToArray();
        CaptureHudButtons();
    }
    private void RestorePresentation()
    {
        RestoreMeetingCamera();RestoreWorldProjection();
        if(viewHud)viewHud!.transform.localScale=originalHudScale;
        if(uiCamera && uiCamera!=camera)uiCamera!.orthographicSize=originalUiZoom;
        if(shadowQuad)shadowQuad!.enabled=captured?.Data?.IsDead==true?false:originalShadowEnabled;
        if(viewHud)AdjustHudAnchors();
        RestoreHudButtons();RestoreZoomInterfaces();
    }
    internal struct AnchorState
    {
        internal bool Active;
        internal float World,Ui;
        internal Vector3 Root;
    }
    [HideFromIl2Cpp]
    internal void PrepareNativeMapProjection()
    {
        if(!SessionScope()||!camera)return;
        CapturePresentation();camera!.orthographicSize=originalZoom;
        if(viewHud)viewHud!.transform.localScale=originalHudScale;
        if(uiCamera&&uiCamera!=camera)uiCamera!.orthographicSize=originalUiZoom;
        AdjustHudAnchors();
        // Native menus are initialized using the unchanged native projection.
    }
    [HideFromIl2Cpp]
    internal void BeginHudAnchor(AspectPosition candidate,out AnchorState state)
    {
        state=default;
        if(!Allowed||!camera||!viewHud||independentUiCamera||adjustingHudAnchors||arrangingHud)return;
        var owned=false;
        foreach(var anchor in hudAnchors)if(anchor&&anchor.Pointer==candidate.Pointer){owned=true;break;}
        if(!owned)return;
        state=new AnchorState{Active=true,World=camera!.orthographicSize,Ui=uiCamera?uiCamera!.orthographicSize:0,Root=viewHud!.transform.localScale};
        // Native anchor updates may happen after our LateUpdate, too.
        // Always calculate their local offsets in the same baseline coordinate system.
        camera.orthographicSize=originalZoom;viewHud.transform.localScale=originalHudScale;
        if(uiCamera&&uiCamera!=camera)uiCamera!.orthographicSize=originalUiZoom;
    }
    [HideFromIl2Cpp]
    internal void EndHudAnchor(AnchorState state)
    {
        if(!state.Active)return;
        if(camera)camera!.orthographicSize=state.World;
        if(uiCamera&&uiCamera!=camera)uiCamera!.orthographicSize=state.Ui;
        if(viewHud)viewHud!.transform.localScale=state.Root;
        ArrangeHudButtons();
    }

    private void RefreshSnapshots()
    {
        crew.Clear();tasks.Clear();totalTasks=completedTasks=0;
        var p=PlayerControl.LocalPlayer;
        var players=PlayerControl.AllPlayerControls;
        for(int i=0;i<players.Count && i<64;i++)
        {
            var other=players[i];
            if(!other || other.Data==null || other.Data.Disconnected)continue;
            var data=other.Data!;
            crew.Add(new CrewSnapshot(other.PlayerId,Clean(data.PlayerName,24),
                data.Role==null?"Unassigned":Pretty(data.Role.Role.ToString()),other.transform.position,
                data.IsDead,other.isDummy,ReadableColor(data.Color),Vector2.Distance(p.transform.position,other.transform.position),other));
            if(!data.IsDead)killLedger.MarkAlive(other.PlayerId);
        }
        crew.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        var assigned=p.myTasks;
        if(assigned!=null) for(int i=0;i<assigned.Count && i<128;i++)
        {
            var task=assigned[i]?.TryCast<NormalPlayerTask>();
            if(task==null)continue;
            totalTasks++;if(task.IsComplete)completedTasks++;
            tasks.Add(new TaskSnapshot(task.Id,Pretty(task.TaskType.ToString()),task.TaskStep,task.MaxStep,task.IsComplete,task.StartAt.ToString()));
        }
    }
    private void HandleTaskWindow()
    {
        var mg=TaskWindow(Minigame.Instance);
        if(!mg) {observedMinigame=IntPtr.Zero;taskHandled=false;return;}
        if(mg!.Pointer!=observedMinigame)
        {observedMinigame=mg.Pointer;taskDue=Time.unscaledTime+(IsRepairWindow(mg)?repairDelay:autoDelay);taskHandled=false;}
        if((!autoTask&&!autoRepair) || Time.unscaledTime<taskDue || MeetingBlocksFeatures() || mg.amOpening||mg.amClosing!=Minigame.CloseState.None)return;
        if(IsRepairWindow(mg)){if(autoRepair)HandleRepairWindow(mg);return;}
        if(!autoTask||taskHandled)return;
        var task=ResolveOpenedNormalTask(mg,Minigame.Instance);
        if(!task)return;
        try
        {
            if(!CompleteOpenedNormalTask(task!))return;
            taskHandled=true;automatedTasks++;
            notice=$"Auto task: {Pretty(task!.TaskType.ToString())} completed.";
            var root=Minigame.Instance;
            if(root)root.Close();else mg.Close();
        }
        catch(Exception ex)
        {
            // Delayed task binding or a transitioning child panel can fail for
            // one frame. Retry without permanently latching this window done.
            taskDue=Time.unscaledTime+.75f;
            notice="Auto task will retry after the panel finishes initializing.";
            Plugin.Instance.Log.LogWarning("Auto task: "+ex.Message);
        }
    }
    [HideFromIl2Cpp]
    private static Minigame? TaskWindow(Minigame? root)
    {
        // Multistage Begin publishes the wrapper as Instance without assigning
        // its MyTask. Fuel's active child owns the task and opening state.
        for(var depth=0;root&&depth<8;depth++)
        {var stages=root!.TryCast<MultistageMinigame>();if(!stages||!stages!.stage||!stages.stage.gameObject.activeInHierarchy)break;root=stages.stage;}
        return root;
    }
    [HideFromIl2Cpp]
    private NormalPlayerTask? ResolveOpenedNormalTask(Minigame active,Minigame? root)
    {
        var player=PlayerControl.LocalPlayer;if(!player||player.myTasks==null)return null;
        return ResolveWindowNormalTask(active,root,player,player.myTasks);
    }
    [HideFromIl2Cpp]
    internal static NormalPlayerTask? ResolveWindowNormalTask(Minigame active,Minigame? root,
        PlayerControl? player,Il2CppSystem.Collections.Generic.List<PlayerTask> assigned)
    {
        NormalPlayerTask? Assigned(PlayerTask? candidate)
        {
            var normal=candidate?.TryCast<NormalPlayerTask>();if(!normal||normal!.Owner&&normal.Owner!=player)return null;
            foreach(var owned in assigned)if(owned&&owned.Pointer==normal.Pointer)return normal;
            return null;
        }
        var task=Assigned(active.MyTask)??Assigned(active.MyNormTask);
        if(task)return task;
        if(root&&root!=active)task=Assigned(root!.MyTask)??Assigned(root.MyNormTask);
        if(task)return task;
        var parent=active.GetComponentInParent<MultistageMinigame>();
        return parent?Assigned(parent!.MyTask)??Assigned(parent.MyNormTask):null;
    }
    [HideFromIl2Cpp]
    private bool CompleteOpenedNormalTask(NormalPlayerTask task)
    {
        var player=PlayerControl.LocalPlayer;
        if(!player||!task||task.Owner&&task.Owner!=player)return false;
        var assigned=false;
        foreach(var owned in player.myTasks)if(owned&&owned.Pointer==task.Pointer){assigned=true;break;}
        if(!assigned)return false;
        // Airship tasks can use separate arrows, task data, timers or child
        // minigames. Replaying NextStep skips those minigame-specific changes
        // and may throw inside UpdateArrowAndLocation before the final RPC.
        // Complete is the native terminal state; RpcCompleteTask publishes it
        // and invokes PlayerControl.CompleteTask locally exactly once.
        var info=player.Data?.FindTaskById(task.Id);
        task.Complete();
        if(info?.Complete!=true)
        {
            if(AmongUsClient.Instance.NetworkMode==NetworkModes.FreePlay)player.CompleteTask(task.Id);
            else player.RpcCompleteTask(task.Id);
        }
        if(task.Arrow)task.Arrow.gameObject.SetActive(false);
        return task.IsComplete;
    }



    private bool ActionReady()
    {
        if(!SessionAllowed()){notice="This action needs an active player outside a meeting or task window.";return false;}
        var p=PlayerControl.LocalPlayer;
        if(p.inVent || p.onLadder || p.inMovingPlat || p.walkingToVent || p.shapeshifting || p.isKilling)
        {notice="Finish the current movement or role animation first.";return false;}
        return true;
    }


    internal void ResetAdjustments()
    {
        if(featuresPaused)ResumeFeatures();
        freeCamera=followCamera=pictureInPicture=showCameraUsers=compactChat=dimMap=showPlayerLevels=false;ReleaseCameraResources();RestoreCompactChat();RestoreMapDimming();RestorePlayerLevelLabels();ClearCameraUserLabels();
        advancedFlags=0;ownReach=-1;ResetAdvancedRuntime();
        autoRepair=showVentOccupants=cleanVentsOnClick=false;speed=zoom=1;noclip=Bright=NoDarkness=rolesAboveHeads=meetingRoles=autoTask=false;
        unlockVents=meetingRoam=seeGhosts=sabotageInsteadOfMap=false;mapMarkers=sabotageMapMarkers=false;
        hideOtherGhosts=noAngelCooldown=noSpiritCooldown=false;
        infinitePhantom=instantShapeshift=false;RestorePhantomDuration();
        liveVotes=revealPhantoms=phantomKills=false;RestorePhantomKillButton();
        revealVotes=showGhostMessages=showProtections=assignRoleAtStart=false;
        abilitiesDuringComms=immortality=noKillCooldown=noSabotageCooldown=overlapSabotages=catalogCosmetics=false;
        allowExtraImpostors=assignRosterRoles=assignDeathRole=false;rosterRoles.Clear();ResetHostTools();
        RestoreGameplayOverrides();
        RestoreInsights();RestoreIntelligence();RestoreGhostTools();
        RestoreShipFeatures();ClearNativeMapMarkers();RestoreGhostVisibility();
        ClearRoleLabels();
        
        RestoreValues();notice="Movement, display overlays and automation reset.";
        PersistFeaturePreferences(true);
    }
    private void RestoreValues()
    {
        if(captured && captured!.MyPhysics)
        {captured!.MyPhysics.Speed=originalSpeed;speedApplied=false;if(captured.Collider && captured.Data!=null && !captured.Data.IsDead)captured.Collider.enabled=originalCollider;}
        if(camera)camera!.orthographicSize=originalZoom;
        RestorePresentation();
    }
    internal void ResetSession(bool preserveStartRole=false)
    {
        ResetHostTools();
        // Leaving a map restores only the entity/camera that Orbit touched.
        // Chosen feature values remain available to the next lobby and match.
        try{ResetAdvancedRuntime();ClearCaptchaPlayers();captchaGame=-1;captchaRosterSeeded=false;RestoreCompactChat();RestoreMapDimming();RestorePlayerLevelLabels();ClearCameraUserLabels();CloseMatchSettings();ClearNativeMeetingControls();RestorePhantomDuration();RestorePhantomKillButton();RestoreGameplayOverrides();RestoreInsights(preserveStartRole);RestoreIntelligence();RestoreGhostTools();RestoreShipFeatures();ClearNativeMapMarkers();RestoreGhostVisibility();RestoreValues();}catch(Exception ex){Plugin.Instance.Log.LogWarning("Restore: "+ex.Message);}
        captured=null;camera=null;viewHud=null;uiCamera=null;shadowQuad=null;hudAnchors=Array.Empty<AspectPosition>();Allowed=false;
        speedApplied=false;lastAppliedSpeed=0;capturedDeadState=false;
        observedMinigame=IntPtr.Zero;taskHandled=false;queuedKill=null;killRequestPending=false;crew.Clear();tasks.Clear();
        ClearRoleLabels();
        
        kills.Clear();killLedger.Clear();nextSnapshot=0;
    }
    [HideFromIl2Cpp]
    private void Fail(Exception ex)
    {
        if(Time.unscaledTime>=nextRuntimeFailureLog){Plugin.Instance.Log.LogError("Temporary runtime error; Orbit will retry: "+ex);nextRuntimeFailureLog=Time.unscaledTime+10;}
        failed=true;runtimeRetryAt=Time.unscaledTime+1;
        try{ResetSession();}catch(Exception resetEx){Plugin.Instance.Log.LogWarning("Runtime recovery: "+resetEx.Message);}
        notice="A game state changed unexpectedly. Orbit is retrying automatically.";
    }
    private void OnDestroy()
    {
        try{PersistFeaturePreferences(true);}finally
        {glassBackdrop.Release();ResetSession();ClearCaptchaPlayers();DestroyNativeChatHistory();DestroySettingsTemplate();ReleaseVoteArtwork();foreach(var texture in textures)if(texture)Object.Destroy(texture);textures.Clear();Current=null;}
    }
    private static string Clean(string value,int max) => TaskRules.CleanLabel(value,max);
    private static string Pretty(string value) => System.Text.RegularExpressions.Regex.Replace(value,"(?<=[a-z])(?=[A-Z])"," ");
    private static Color ReadableColor(Color color)=>Mathf.Max(color.r,color.g,color.b)<.45f?Color.Lerp(color,Color.white,.5f):color;
    private sealed record CrewSnapshot(byte Id,string Name,string Role,Vector2 Position,bool Dead,bool Dummy,Color Color,float Distance,PlayerControl Player);
    private sealed record TaskSnapshot(uint Id,string Name,int Step,int Max,bool Done,string Room);
}

[HarmonyPatch]
internal static class PreserveHudAnchors
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.DeclaredMethod(typeof(AspectPosition),nameof(AspectPosition.AdjustPosition),Type.EmptyTypes);
        yield return AccessTools.DeclaredMethod(typeof(AspectPosition),nameof(AspectPosition.AdjustPosition),new[]{typeof(float)});
    }
    private static void Prefix(AspectPosition __instance,out OrbitOverlay.AnchorState __state)
    {__state=default;OrbitOverlay.Current?.BeginHudAnchor(__instance,out __state);}
    private static Exception? Finalizer(Exception? __exception,OrbitOverlay.AnchorState __state)
    {OrbitOverlay.Current?.EndHudAnchor(__state);return __exception;}
}

[HarmonyPatch(typeof(ShipStatus),nameof(ShipStatus.CalculateLightRadius))]
internal static class SoloLight
{
    private static void Postfix(ShipStatus __instance,ref float __result)
    {if(OrbitOverlay.Current?.Bright==true && OrbitOverlay.ViewAllowed())__result=__instance.MaxLightRadius;}
}
[HarmonyPatch]
internal static class PreventClickThrough
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(PassiveButton),nameof(PassiveButton.ReceiveClickDown));
        yield return AccessTools.Method(typeof(PassiveButton),nameof(PassiveButton.ReceiveClickUp));
        yield return AccessTools.Method(typeof(PassiveButton),nameof(PassiveButton.ReceiveRepeatDown));
    }
    private static bool Prefix() => !OrbitOverlay.BlocksGameClick();
}


