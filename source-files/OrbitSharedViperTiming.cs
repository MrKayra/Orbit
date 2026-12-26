using AmongUs.GameOptions;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
namespace OrbitMenu;

public sealed partial class OrbitOverlay
{
    private IGameOptions? heldViperOptions;
    private float originalViperTime,nextViperSync;
    private int heldViperGame;

    private void MaintainSharedViperTiming()
    {
        try
        {
            var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
            var authority=c&&(c.AmHost||c.NetworkMode==NetworkModes.FreePlay)&&p&&OwnRound(p);
            if(!Opt(AdvancedFeature.InstantViper)||!authority)
            {RestoreSharedViperTiming();return;}
            var options=GameManager.Instance?GameManager.Instance.LogicOptions?.currentGameOptions:GameOptionsManager.Instance?.CurrentGameOptions;
            if(options==null||HideAndSeekMode()){RestoreSharedViperTiming();return;}
            if(!options.TryGetFloat(FloatOptionNames.ViperDissolveTime,out var current))return;
            float? inherited=null;
            if(heldViperOptions!=null&&(heldViperOptions.Pointer!=options.Pointer||heldViperGame!=c.GameId))
            {
                if(heldViperGame==c.GameId&&current==1)inherited=originalViperTime;
                RestoreSharedViperTiming();
            }
            if(heldViperOptions==null)
            {heldViperOptions=options;heldViperGame=c.GameId;originalViperTime=inherited??current;nextViperSync=0;}
            // The native Viper serializer truncates to an unsigned byte.
            // Fractional positive times serialize to zero (inactive forever).
            // One second is the minimum working time on unmodified receivers.
            if(current!=1){options.SetFloat(FloatOptionNames.ViperDissolveTime,1);nextViperSync=0;}
            if(Time.unscaledTime>=nextViperSync)
            {SyncViperOptions(options);nextViperSync=Time.unscaledTime+5;}
        }
        catch(Exception ex){FeatureError("Shared Viper dissolve",ex);}
    }
    [HideFromIl2Cpp]
    private static void SyncViperOptions(IGameOptions options)
    {
        var c=AmongUsClient.Instance;var p=PlayerControl.LocalPlayer;
        if(!c||!p||!c.AmHost||!c.AmConnected||c.NetworkMode==NetworkModes.FreePlay)return;
        // GameManager uses its own options snapshot during a round. SyncOptions
        // broadcasts that authoritative snapshot through native game-manager data.
        var logic=GameManager.Instance?GameManager.Instance.LogicOptions:null;
        if(logic!=null)
        {if(logic.currentGameOptions.Pointer==options.Pointer)logic.SyncOptions();return;}
        var manager=GameOptionsManager.Instance;
        if(manager?.CurrentGameOptions?.Pointer==options.Pointer)
            p.RpcSyncSettings(manager.gameOptionsFactory.ToBytes(options,false));
    }
    private void RestoreSharedViperTiming()
    {
        var prior=heldViperOptions;heldViperOptions=null;
        var c=AmongUsClient.Instance;
        if(prior==null||!c||heldViperGame!=c.GameId||!(c.AmHost||c.NetworkMode==NetworkModes.FreePlay))return;
        if(prior.GetFloat(FloatOptionNames.ViperDissolveTime)==1)
        {prior.SetFloat(FloatOptionNames.ViperDissolveTime,originalViperTime);SyncViperOptions(prior);}
    }
}
