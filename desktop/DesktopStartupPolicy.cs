namespace G_Pokefarm;

internal static class DesktopStartupPolicy
{
    internal static bool SkipWelcome(bool windowsStartup,bool startWithWindows)=>windowsStartup||startWithWindows;
    internal static bool Minimize(bool windowsStartup,bool startMinimized)=>windowsStartup&&startMinimized;
    internal static bool GamesReady(bool sequenceComplete,IEnumerable<int> requested,IReadOnlySet<int> verified)
    {
        var ids=requested.ToArray();
        return sequenceComplete&&ids.Length>0&&ids.All(verified.Contains);
    }
    internal static string TrayText(int accounts,int lives)=>$"POKETRAINER - {accounts} {(accounts==1?"Conta Ativa":"Contas Ativas")}, {lives} {(lives==1?"live":"lives")}";
}

internal sealed class AutomaticLiveDelay
{
    internal DateTime? DueUtc {get;private set;}
    internal void Reset()=>DueUtc=null;
    internal bool IsDue(bool accountsReady,DateTime now,int minutes)
    {
        if(!accountsReady){Reset();return false;}
        DueUtc??=now.AddMinutes(minutes is 2?2:1);
        return now>=DueUtc;
    }
}
