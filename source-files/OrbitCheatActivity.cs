using HarmonyLib;
using Hazel;
using InnerNet;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private long cheatMessages,cheatSubjects,cheatGraceSkips,cheatDecodeErrors,cheatNotices;
    private float cheatLastTraffic=-1,cheatRoundSince,cheatLastHealthLog,cheatLastDecodeLog;
    private IntPtr cheatRoundShip;
    private string cheatLastPacket="None",cheatLastIssue="None";
    private bool cheatWasEnabled;

    private void MaintainCheatHealth()
    {
        var enabled=CheatAlertsEnabled;
        if(enabled&&!cheatWasEnabled){cheatRoundShip=IntPtr.Zero;cheatRoundSince=Time.unscaledTime;}
        cheatWasEnabled=enabled;
        try{SampleAlertState();}catch(Exception ex){CheatDecodeFailure("Player history",ex);}
        if(!enabled||!trackingAlerts)return;
        var c=AmongUsClient.Instance;if(!c)return;
        var ship=ShipStatus.Instance;
        var identity=ship?ship.Pointer:IntPtr.Zero;
        if(!c.IsGameStarted||!ship||IntroCutscene.Instance){cheatRoundShip=IntPtr.Zero;cheatRoundSince=Time.unscaledTime;}
        else if(cheatRoundShip!=identity){cheatRoundShip=identity;cheatRoundSince=Time.unscaledTime;}
        if(Time.unscaledTime-cheatLastHealthLog>=30){cheatLastHealthLog=Time.unscaledTime;Plugin.Instance.Log.LogInfo("Cheat Alerts health: messages="+cheatMessages+", subjects="+cheatSubjects+", grace skips="+cheatGraceSkips+", decode failures="+cheatDecodeErrors+", notices="+cheatNotices+", levels="+levelMessages+", checks="+checkedRules+", custom="+customMessages+", skipped="+alertSkipped+", suppressed="+alertSuppressed+", last="+cheatLastPacket);}
    }
    [HideFromIl2Cpp]
    private void ObserveCheatTraffic(string packet)
    {if(!CheatAlertsEnabled)return;cheatMessages++;cheatLastTraffic=Time.unscaledTime;cheatLastPacket=packet;}
    [HideFromIl2Cpp]
    private void CheatDecodeFailure(string packet,Exception error)
    {
        cheatDecodeErrors++;cheatLastIssue=packet+": "+error.GetType().Name;
        if(Time.unscaledTime-cheatLastDecodeLog>10){cheatLastDecodeLog=Time.unscaledTime;Plugin.Instance.Log.LogWarning("Cheat Alerts could not inspect "+cheatLastIssue+". Native processing continues.");}
    }
    [HideFromIl2Cpp]
    internal void TestCheatAlert()
    {
        var sample=new AlertSession();sample.Begin(1,0,false);
        var first=sample.Level(1,2,20,0,true,false);
        var repeat=sample.Level(1,2,20,1,true,false);
        var change=sample.Level(1,2,21,2,true,false);
        var ok=first==null&&repeat?.Code=="level-repeat"&&change?.Code=="level-change";
        PublishOrbitNotice(ok?"Local simulation passed. A first level was accepted and repeat and change alerts were detected.":"Local rule test failed.",OrbitNoticeKind.Warning,"CHEAT ALERT TEST",9,"cheat-test",1);
    }
    private float CheatHealthPanel(float y)
    {
        var state=!Opt(AdvancedFeature.CheatDetection)?"Disabled":featuresPaused?"Paused":!trackingAlerts?"Waiting for online play":"Monitoring";
        GUI.Label(new Rect(8,y,contentWidth-16,104),state+"  /  "+cheatMessages+" messages  /  "+cheatNotices+" notices\nLevel messages  "+levelMessages+"     Mod events  "+customMessages+
            "\nRule checks  "+checkedRules+"     Filtered  "+(alertSkipped+cheatGraceSkips)+"\nDuplicates  "+alertSuppressed+"     Parse errors  "+cheatDecodeErrors+"\nLatest  "+cheatLastPacket,small);y+=110;
        if(cheatDecodeErrors>0){GUI.Label(new Rect(8,y,contentWidth-16,36),cheatLastIssue,small);y+=38;}
        if(Button(0,y,contentWidth,"Test Alert"))TestCheatAlert();y+=38;
        if(recentFindings.Count>0){
            GUI.Label(new Rect(8,y,contentWidth-16,26),"Recent observations",text);y+=30;
            foreach(var msg in recentFindings.Reverse()){
                var h=Mathf.Max(32,small!.CalcHeight(new GUIContent(msg),contentWidth-16)+6);
                GUI.Label(new Rect(8,y,contentWidth-16,h),msg,small);y+=h;
            }
        }
        return y;
    }
}
