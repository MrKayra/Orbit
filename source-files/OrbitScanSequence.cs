using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private readonly ScanSequenceClock scanClock=new();
    private MedScanSystem? scanSystem;
    private Coroutine? scannerWalk;
    private bool scannerMoveable,scannerRequested,scannerStarted;
    private Vector2 scanPad;
    private float scanDuration;
    private AudioClip? padSound;
    private AudioSource? padSource;
    private void StartScanVisual(){
        var player=effectPlayer!;
        player.MyPhysics.body.velocity=Vector2.zero;
        scannerOrigin=player.GetTruePosition();
        scannerStarted=true;
        player.RpcSetScanner(true);
        player.moveable=scannerMoveable;
        // RpcSetScanner normally starts both clips. Only repair a missing local start.
        EnsureNativeScan();
        try{
            var sound=SoundManager.Instance;
            if(padSound&&sound&&Constants.ShouldPlaySfx())
                padSource=sound.PlaySound(padSound!,true,1f,sound.SfxChannel);
        }catch(Exception error){FeatureError("Scanner sound",error);}
    }
    private float nextScanCheck;
    private void EnsureNativeScan(){
        nextScanCheck=Time.unscaledTime+.25f;
        var player=effectPlayer!;
        var anim=player.MyPhysics.Animations;
        if(!anim)return;
        var active=false;
        if(anim.scannerAnims!=null)foreach(var layer in anim.scannerAnims)
            if(layer&&layer.gameObject.activeInHierarchy&&layer.Playing){active=true;break;}
        if(!active)anim.PlayScanner(true,player.Data.IsDead,player.cosmetics.FlipX);
    }
    private void StopScanVisual(){
        if(padSource&&padSource!.clip==padSound)padSource.Stop();
        padSource=null;padSound=null;
        if(!scannerStarted)return;
        scannerStarted=false;
        if(!effectPlayer||effectPlayer!=PlayerControl.LocalPlayer)return;
        try{if(SessionScope())effectPlayer!.RpcSetScanner(false);}
        finally{if(effectPlayer!.MyPhysics&&effectPlayer.MyPhysics.Animations)
            effectPlayer.MyPhysics.Animations.PlayScanner(false,false,false);}
    }
    private string ScanStatus()=>scanClock.Step switch{ScanStep.Waiting=>"Waiting for the scanner",ScanStep.Walking=>"Walking onto the native pad",ScanStep.Scanning=>"Native scan / "+scanClock.Remaining(Time.time).ToString("0.0")+" s",ScanStep.Finishing=>"Finishing scan",_=>"Ready"};
    private void BeginScanSequence()
    {
        if(!CanVisualEffect(TaskTypes.SubmitScan,out var reason)){notice=reason;return;}
        if(!ShipRequestReady())return;
        try
        {
            effectPlayer=PlayerControl.LocalPlayer;effectShip=ShipStatus.Instance;
            if(!HasSystem(SystemTypes.MedBay)){notice="This map has no native scanner queue.";return;}
            scanSystem=effectShip.Systems[SystemTypes.MedBay].TryCast<MedScanSystem>();
            if(scanSystem==null){notice="The scanner system is unavailable.";return;}
            if(scanSystem.CurrentUser!=MedScanSystem.NoPlayer&&scanSystem.CurrentUser!=effectPlayer.PlayerId)
            {notice="The scanner is occupied. Wait for its current user.";return;}
            scanPad=effectShip.MedScanner.Position;scanDuration=10;padSound=null;
            var taskPrefabs=effectShip.GetAllTasks();
            if(taskPrefabs!=null)foreach(var task in taskPrefabs)
            {
                if(!task||task.TaskType!=TaskTypes.SubmitScan||!task.MinigamePrefab)continue;
                var prefab=task.MinigamePrefab.TryCast<MedScanMinigame>();
                if(prefab is not null&&prefab&&float.IsFinite(prefab.ScanDuration)&&prefab.ScanDuration>0){padSound=prefab.ScanSound;scanDuration=Mathf.Clamp(prefab.ScanDuration,1,60);break;}
            }
            scannerEffect=true;scannerMoveable=effectPlayer.moveable;scannerOrigin=effectPlayer.GetTruePosition();
            effectPlayer.moveable=false;effectPlayer.MyPhysics.body.velocity=Vector2.zero;
            scannerRequested=true;scanClock.Begin(Time.time,scanDuration);
            effectShip.RpcUpdateSystem(SystemTypes.MedBay,(byte)(MedScanSystem.Request|effectPlayer.PlayerId));
            Open=false;DismissInfo();notice="Full scan sequence requested. The native scanner queue decides availability.";
        }
        catch(Exception ex){CancelScanSequence();FeatureError("Full scanner sequence",ex);}
    }
    private void UpdateScanSequence()
    {
        if(!scannerEffect)return;
        try
        {
            if(effectPlayer is null||!effectPlayer||!effectShip||scanSystem==null)
            {CancelScanSequence();return;}
            if(Minigame.Instance||MapBehaviour.Instance&&MapBehaviour.Instance.IsOpen||effectPlayer.inVent||effectPlayer.onLadder||effectPlayer.inMovingPlat)
            {CancelScanSequence();return;}
            effectPlayer.moveable=scannerStarted&&scannerMoveable;
            if(scanClock.Step==ScanStep.Scanning&&Vector2.Distance(effectPlayer.GetTruePosition(),scannerOrigin)>.22f)
            {notice="Scanner sequence cancelled because you left the pad.";CancelScanSequence();return;}
            // A visual scan does not need task assignment. Some clients never
            // receive a queue acknowledgement for role-free requests; an empty
            // scanner may still run its local visual sequence without altering queue state.
            var available=scanSystem.CurrentUser==effectPlayer.PlayerId||scanSystem.CurrentUser==MedScanSystem.NoPlayer;
            var onPad=Mathf.Min(Vector2.Distance(effectPlayer.GetTruePosition(),scanPad),Vector2.Distance(effectPlayer.transform.position,scanPad))<.035f;
            var action=scanClock.Tick(Time.time,available,onPad);
            switch(action)
            {
                case ScanAction.Walk:
                    scannerWalk=effectPlayer.MyPhysics.StartCoroutine(effectPlayer.MyPhysics.WalkPlayerTo(scanPad,.01f,1f,false));
                    break;
                case ScanAction.StartScan:
                    StopScannerWalk();StartScanVisual();break;
                case ScanAction.StopScan:
                    StopScanVisual();break;
                case ScanAction.Restore:
                    var finished=scanClock.Step==ScanStep.Complete;CancelScanSequence();
                    notice=finished?"Native scan sequence finished. No task progress was changed.":"Scanner sequence cancelled: queue, approach or timing unavailable.";
                    break;
            }
            if(scanClock.Step==ScanStep.Finishing)effectPlayer.MyPhysics.body.velocity=Vector2.zero;
            if(scannerStarted&&Time.unscaledTime>=nextScanCheck)EnsureNativeScan();
        }
        catch(Exception ex){CancelScanSequence();FeatureError("Scanner sequence",ex);}
    }
    private void StopScannerWalk()
    {
        if(scannerWalk!=null&&effectPlayer is not null&&effectPlayer&&effectPlayer.MyPhysics)effectPlayer.MyPhysics.StopCoroutine(scannerWalk);
        scannerWalk=null;
    }
    private void CancelScanSequence()
    {
        var active=scannerEffect;scannerEffect=false;scanClock.Cancel();
        try{StopScannerWalk();StopScanVisual();}
        catch(Exception ex){FeatureError("Restore scanner",ex);}
        finally{
            scanSystem=null;scannerStarted=false;
            if(active&&effectPlayer&&effectPlayer==PlayerControl.LocalPlayer&&!MeetingHud.Instance&&!Minigame.Instance)
                effectPlayer!.moveable=scannerMoveable;
            var release=scannerRequested;scannerRequested=false;
            try{
                if(release&&effectPlayer&&effectShip&&effectShip==ShipStatus.Instance&&SessionScope())
                    effectShip!.RpcUpdateSystem(SystemTypes.MedBay,(byte)(MedScanSystem.Release|effectPlayer!.PlayerId));
            }catch(Exception ex){FeatureError("Release scanner",ex);}
        }
    }
}
