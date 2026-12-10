using Microsoft.Win32;
using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private bool startupAccountsComplete;
    private readonly HashSet<int> greenGameAccounts=new();
    private readonly Dictionary<int,long> startupAccountOpenedAt=new();
    private readonly AutomaticLiveDelay automaticLiveDelay=new();
    private bool automaticLivesHandled,launchedByWindows,launchedMinimized;
    private string startupProgress="Preparando as contas.";
    private string? startupRegistrationError;

    private void InitializeStartupSequence(bool windowsStartup,bool minimized)
    {
        launchedByWindows=windowsStartup;launchedMinimized=minimized;
        try{
            using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            string expected="\""+Application.ExecutablePath+"\" --startup";
            if(desktopPreferences.StartWithWindows&&!string.Equals(key.GetValue("POKETRAINER") as string,expected,StringComparison.OrdinalIgnoreCase))key.SetValue("POKETRAINER",expected);
            else if(!desktopPreferences.StartWithWindows)key.DeleteValue("POKETRAINER",false);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){startupRegistrationError="Não foi possível atualizar a inicialização do Windows. Salve novamente ou confira Aplicativos de inicialização.";}
        RecordStartupProgress(startupProgress,force:true);
    }
    private object StartupRegistrationState()
    {
        try{
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            using var approval=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            bool registered=string.Equals(key?.GetValue("POKETRAINER") as string,"\""+Application.ExecutablePath+"\" --startup",StringComparison.OrdinalIgnoreCase);
            bool disabled=approval?.GetValue("POKETRAINER") is byte[] bytes&&bytes.Length>=1&&bytes[0] is 3 or 7;
            return new{registered,disabled,message=startupRegistrationError??(disabled?"O Windows desativou esta inicialização. Ative POKETRAINER em Aplicativos de inicialização.":registered?"Inicialização registrada para seu usuário do Windows.":"Inicialização com o Windows desativada.")};
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){return new{registered=false,disabled=false,message="Não foi possível consultar a inicialização do Windows."};}
    }
    private void RecordStartupProgress(string message,bool force=false)
    {
        if(!force&&startupProgress==message)return;
        startupProgress=message;
        try{
            Directory.CreateDirectory(DesktopPreferences.Folder);
            File.WriteAllText(Path.Combine(DesktopPreferences.Folder,"desktop-startup-status.json"),JsonSerializer.Serialize(new{
                at=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),processId=Environment.ProcessId,launchedByWindows,launchedMinimized,
                message,sequenceComplete=startupAccountsComplete,requested=requestedGameAccounts.Order().ToArray(),
                connected=gameEventAccounts.Order().ToArray(),green=greenGameAccounts.Order().ToArray(),liveAccounts=liveEnabledAccounts.Order().ToArray(),
                accountStartedAt=startupAccountOpenedAt,
                livesStartAt=automaticLiveDelay.DueUtc is DateTime due?new DateTimeOffset(due).ToUnixTimeMilliseconds():(long?)null
            }));
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
    }
    private void TryStartAutomaticLives()
    {
        if(closingApplication||IsDisposed||automaticLivesHandled)return;
        if(!startupAccountsComplete)return;
        if(!desktopPreferences.AutoStartLives){automaticLiveDelay.Reset();RecordStartupProgress("Contas abertas. Abertura automática das lives desativada.");return;}
        if(!DesktopStartupPolicy.GamesReady(startupAccountsComplete,requestedGameAccounts,greenGameAccounts)){
            automaticLiveDelay.Reset();RecordStartupProgress("Aguardando todas as contas ficarem verdes antes de contar a espera das lives.");return;
        }
        if(!liveEnabledAccounts.Overlaps(requestedGameAccounts)){
            automaticLiveDelay.Reset();RecordStartupProgress("Contas prontas. Nenhuma delas está marcada no Live Manager.");return;
        }
        if(!automaticLiveDelay.IsDue(true,DateTime.UtcNow,desktopPreferences.StartupLiveDelayMinutes)){
            RecordStartupProgress($"Contas prontas. Lives em {desktopPreferences.StartupLiveDelayMinutes} minuto(s), após todas ficarem verdes.");return;
        }
        automaticLivesHandled=true;liveAutoStartRequested=true;
        RecordStartupProgress("Contas conectadas. Iniciando as lives das contas marcadas.");
        nextStreamCheckUtc=DateTime.MinValue;
        if(streamChecking)queueLiveRefresh=true;else _=AtualizarStreamsAsync();
    }
    private void UpdateDesktopTrayStatus()
    {
        if(desktopTray==null)return;
        int accounts=greenGameAccounts.Count(id=>requestedGameAccounts.Contains(id)&&pokemonBrowsers.TryGetValue(id,out var view)&&!view.IsDisposed);
        int lives=streamTabsWindows.Values.Where(window=>!window.IsDisposed).Sum(window=>window.GetOpenChannelNames("Twitch").Length+window.GetOpenChannelNames("Kick").Length);
        string text=DesktopStartupPolicy.TrayText(accounts,lives);
        if(desktopTray.Text!=text){desktopTray.Text=text;RecordStartupProgress(startupProgress,force:true);}
        if(desktopTrayStatus!=null&&desktopTrayStatus.Text!=text)desktopTrayStatus.Text=text;
    }
    private bool HiddenLiveWindows()=>streamTabsWindows.Values.Any(window=>!window.IsDisposed&&!window.Visible);
    private void RevealExistingLiveWindows()
    {
        foreach(var pair in streamTabsWindows.OrderBy(pair=>pair.Key).ToArray())
            if(liveEnabledAccounts.Contains(pair.Key)&&!pair.Value.IsDisposed)pair.Value.ShowLiveWindow();
    }
}
