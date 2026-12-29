namespace OrbitMenu;
internal static class RepairAutomationRules
{
    internal static byte[] LightSwitches(byte actual,byte expected,int count)
    {
        var mismatch=(byte)(actual^expected);var flips=new List<byte>();
        for(byte i=0;i<Math.Clamp(count,0,8);i++)if((mismatch&(1<<i))!=0)flips.Add(i);
        return flips.ToArray();
    }
    internal static bool TryPanelRequest(int console,byte operation,out byte amount)
    {
        amount=0;if(console is not (0 or 1)||operation is not (16 or 64))return false;
        amount=(byte)(operation|console);return true;
    }
    internal static bool CanReleaseCleaning(int startedGame,int currentGame,uint startedPlayer,uint currentPlayer,nint startedSystem,nint currentSystem,int startedVent,int? currentVent)
        =>startedVent>=0&&startedVent<=255&&startedGame==currentGame&&startedPlayer==currentPlayer&&startedSystem!=0&&startedSystem==currentSystem&&(!currentVent.HasValue||currentVent.Value==startedVent);
}
