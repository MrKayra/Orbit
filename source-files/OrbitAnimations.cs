using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using Object=UnityEngine.Object;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private Console[] fallbackVisualConsoles=Array.Empty<Console>();
    private IntPtr visualConsoleShip;
    private float nextVisualConsoles;

    private float AnimationsPanel()=>FeatureCards(("faketasks","Visual Effects",NativeAnimationsPanel));
    private float NativeAnimationsPanel()
    {
        var y=0f;
        AnimationRow(y,"Shield Effect","Prime the ship's shield lights. Native shields may already be lit for this round.",TaskTypes.PrimeShields);y+=67;
        AnimationRow(y,"Asteroid Effect","Fire one weapons burst.",TaskTypes.ClearAsteroids);y+=67;
        AnimationRow(y,"Garbage Effect","Open the storage hatch and eject garbage. Both garbage and chute console definitions are supported.",TaskTypes.EmptyGarbage);y+=67;
        var enabled=GUI.enabled;CanVisualEffect(TaskTypes.SubmitScan,out var scanReason);
        Card(y,59);GUI.Label(new Rect(13,y+8,contentWidth-161,24),"Medbay Scan",text);GUI.Label(new Rect(13,y+32,contentWidth-161,20),scannerEffect?ScanStatus():scanReason,small);
        InfoButton(new Rect(contentWidth-157,y+18,21,21),"Medbay Scan","Requests the native scanner queue, walks onto the actual pad and plays your original full scan animation for the map's task duration. Movement returns after completion or cancellation. No scan task is assigned or completed.");
        GUI.enabled=enabled||scannerEffect;if(Button(contentWidth-129,y+14,116,scannerEffect?"Stop Scan":"Start Scan")){if(scannerEffect)StopScannerEffect();else StartScannerEffect();}GUI.enabled=enabled;y+=67;
        CanCameraEffect(out var cameraReason);
        Card(y,59);GUI.Label(new Rect(13,y+8,contentWidth-161,24),"Camera Activity Lights",text);GUI.Label(new Rect(13,y+32,contentWidth-161,20),cameraEffect?"Camera lights / stops after 3 s":cameraReason,small);
        InfoButton(new Rect(contentWidth-157,y+18,21,21),"Camera Activity Lights","Requests the security-camera-in-use lights near the camera console. Stops automatically after three seconds. This does not open or watch the cameras.");
        GUI.enabled=enabled||cameraEffect;if(Button(contentWidth-129,y+14,116,cameraEffect?"Stop Lights":"Show Lights")){if(cameraEffect)StopCameraEffect();else StartCameraEffect();}GUI.enabled=enabled;y+=67;
        GUI.enabled=scannerEffect||cameraEffect;if(Button(0,y,contentWidth,"Stop Effects"))StopVisualEffects();GUI.enabled=enabled;
        return y+48;
    }
    private void AnimationRow(float y,string titleText,string explanation,TaskTypes task)
    {
        CanVisualEffect(task,out var reason);Card(y,59);GUI.Label(new Rect(13,y+8,contentWidth-162,24),titleText,text);GUI.Label(new Rect(13,y+32,contentWidth-162,20),reason,small);
        InfoButton(new Rect(contentWidth-143,y+18,21,21),titleText,explanation+" Move to the corresponding console first. The button sends one native animation request; it does not assign or complete a task.");
        // Keep a request clickable when far away or unsupported so the user can
        // see the exact reason instead of a permanently gray, unexplained button.
        if(Button(contentWidth-112,y+14,99,"Play Effect"))PlayVisualEffect(task);
    }
    [HideFromIl2Cpp]
    private bool CanVisualEffect(TaskTypes task,out string reason)
    {
        reason="Load a map first.";var ship=ShipStatus.Instance;var p=PlayerControl.LocalPlayer;
        if(!SessionScope()||!ship||!p)return false;
        var supported=task switch
        {
            TaskTypes.PrimeShields=>ship.ShieldsActive&&ship.ShieldsImages!=null&&ship.ShieldsImages.Length>0,
            TaskTypes.ClearAsteroids=>ship.WeaponFires!=null&&ship.WeaponFires.Length>0,
            TaskTypes.EmptyGarbage=>ship.Hatch&&ship.HatchActive,
            TaskTypes.SubmitScan=>(bool)ship.MedScanner,
            _=>false
        };
        if(!supported){reason="Effect unavailable on this map";return false;}
        if(!SessionAllowed()||p.inVent||p.onLadder||p.inMovingPlat||p.walkingToVent||p.shapeshifting||p.isKilling)
        {reason="Needs a living, available player";return false;}
        var from=p.GetTruePosition();var closest=float.MaxValue;var obstructed=false;
        if(ship.AllConsoles!=null)foreach(var console in ship.AllConsoles)
            if(CheckVisualConsole(console,task,p,from,ref closest,ref obstructed))
            {reason="Nearby console / ready";return true;}
        // Loaded maps normally expose AllConsoles. A delayed map initialization
        // can leave it empty; a bounded discovery pass also covers modded maps.
        if(visualConsoleShip!=ship.Pointer||Time.unscaledTime>=nextVisualConsoles)
        {visualConsoleShip=ship.Pointer;nextVisualConsoles=Time.unscaledTime+2;fallbackVisualConsoles=Object.FindObjectsOfType<Console>().ToArray();}
        foreach(var console in fallbackVisualConsoles)
            if(CheckVisualConsole(console,task,p,from,ref closest,ref obstructed))
            {reason="Nearby console / ready";return true;}
        // Visual props exist independently of assigned tasks and console task
        // lists. Their native positions also cover maps with filtered consoles.
        Transform? prop=task switch
        {
            TaskTypes.SubmitScan=>ship.MedScanner?ship.MedScanner.transform:null,
            TaskTypes.EmptyGarbage=>ship.Hatch?ship.Hatch.transform:null,
            TaskTypes.ClearAsteroids=>ship.WeaponsImage?ship.WeaponsImage!.transform:null,
            TaskTypes.PrimeShields=>ship.ShieldsImages!=null&&ship.ShieldsImages.Length>0&&ship.ShieldsImages[0]?ship.ShieldsImages[0].transform:null,
            _=>null
        };
        if(prop&&Vector2.Distance(from,prop!.position)<=3f)
        {reason="Nearby visual prop / ready";return true;}
        reason=closest<float.MaxValue?(obstructed?"Move to the clear side of the console":"Nearest console / "+closest.ToString("0.0")+" m away"):"No compatible console on this map";
        return false;
    }
    [HideFromIl2Cpp]
    private static bool VisualConsoleMatches(Console console,TaskTypes task)
    {
        if(!console)return false;
        if(task==TaskTypes.EmptyGarbage&&console.Room!=SystemTypes.Storage)return false;
        if(console.TaskTypes!=null)foreach(var type in console.TaskTypes)
            if(VisualEffectRules.TaskMatches((int)task,(int)type))return true;
        // Native multistep consoles, including the Skeld storage hatch, define
        // their task only in ValidTasks. This checks metadata, never player tasks.
        if(console.ValidTasks!=null)foreach(var set in console.ValidTasks)
            if(set!=null&&VisualEffectRules.TaskMatches((int)task,(int)set.taskType))return true;
        return false;
    }
    [HideFromIl2Cpp]
    private static bool CheckVisualConsole(Console console,TaskTypes task,PlayerControl player,Vector2 from,ref float closest,ref bool obstructed)
    {
        if(!console||!console.gameObject.activeInHierarchy||!VisualConsoleMatches(console,task))return false;
        var to=(Vector2)console.transform.position;var distance=Vector2.Distance(from,to);closest=Mathf.Min(closest,distance);
        if(!VisualEffectRules.InRange(distance,console.UsableDistance))return false;
        if(console.checkWalls&&PhysicsHelpers.AnythingBetween(player.Collider,from,to,Constants.ShipOnlyMask,false)){obstructed=true;return false;}
        return true;
    }
    private void PlayVisualEffect(TaskTypes task)
    {
        if(!CanVisualEffect(task,out var reason)){notice=reason;return;}
        if(!ShipRequestReady())return;
        try{PlayerControl.LocalPlayer.RpcPlayAnimation((byte)task);notice=Pretty(task.ToString())+" animation requested. Remote playback depends on server acceptance.";}
        catch(Exception ex){FeatureError("Visual animation",ex);}
    }
    private void StartScannerEffect()
    {
        BeginScanSequence();
    }
    private void StopScannerEffect()
    {
        CancelScanSequence();
    }
    [HideFromIl2Cpp]
    private bool CanCameraEffect(out string reason)
    {
        reason="No camera system on this map";if(!HasSystem(SystemTypes.Security))return false;
        var ship=ShipStatus.Instance;var p=PlayerControl.LocalPlayer;
        if(!SessionAllowed()||!p||!ship||p.inVent||p.onLadder||p.inMovingPlat||p.walkingToVent)
        {reason="Needs a living, available player";return false;}
        if(ship.Systems[SystemTypes.Security].TryCast<SecurityCameraSystemType>()==null)return false;
        if(Time.unscaledTime>=nextSystemConsoles)
        {nextSystemConsoles=Time.unscaledTime+2;systemConsoles=Object.FindObjectsOfType<SystemConsole>().ToArray();}
        var closest=float.MaxValue;
        foreach(var console in systemConsoles)
        {
            if(!console||!console.gameObject.activeInHierarchy||!console.MinigamePrefab)continue;
            var name=console.MinigamePrefab.GetIl2CppType().Name;
            if(!name.Contains("Surveillance",StringComparison.OrdinalIgnoreCase)&&
                !console.MinigamePrefab.name.Contains("Surveillance",StringComparison.OrdinalIgnoreCase))continue;
            var distance=Vector2.Distance(p.GetTruePosition(),console.transform.position);closest=Mathf.Min(closest,distance);
            if(VisualEffectRules.InRange(distance,console.UsableDistance)){reason="Nearby camera console / ready";return true;}
        }
        reason=closest<float.MaxValue?"Nearest camera console / "+closest.ToString("0.0")+" m away":"No camera console on this map";return false;
    }
    private void StartCameraEffect()
    {
        if(!CanCameraEffect(out var reason)){notice=reason;return;}if(!ShipRequestReady())return;
        try{effectPlayer=PlayerControl.LocalPlayer;effectShip=ShipStatus.Instance;effectShip.RpcUpdateSystem(SystemTypes.Security,SecurityCameraSystemType.IncrementOp);cameraEffect=true;cameraExpires=Time.unscaledTime+3;notice="Camera-in-use lights requested / automatic stop in 3 seconds.";}
        catch(Exception ex){FeatureError("Camera effect",ex);}
    }
    private void StopCameraEffect()
    {
        if(!cameraEffect)return;cameraEffect=false;
        try
        {
            var mg=Minigame.Instance;if(mg&&mg.GetIl2CppType().Name.Contains("Surveillance",StringComparison.OrdinalIgnoreCase))return;
            if(effectShip&&effectShip==ShipStatus.Instance&&SessionScope())effectShip!.RpcUpdateSystem(SystemTypes.Security,SecurityCameraSystemType.DecrementOp);
        }
        catch(Exception ex){FeatureError("Stop camera effect",ex);}
    }
    private void StopVisualEffects()
    {
        StopScannerEffect();StopCameraEffect();effectPlayer=null;effectShip=null;
        fallbackVisualConsoles=Array.Empty<Console>();visualConsoleShip=IntPtr.Zero;nextVisualConsoles=0;
    }
}
