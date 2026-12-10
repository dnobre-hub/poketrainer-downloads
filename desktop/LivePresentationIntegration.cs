namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private bool applyingLiveChatVisibility;
    private async Task SetAllLiveChatsHiddenAsync(bool hidden)
    {
        desktopPreferences.LiveChatsHidden=hidden;
        if(applyingLiveChatVisibility)return;
        applyingLiveChatVisibility=true;
        try{
            bool applied;
            do{
                applied=desktopPreferences.LiveChatsHidden;
                foreach(var window in streamTabsWindows.Values.ToArray())
                    if(!window.IsDisposed)await window.SetChatsHiddenAsync(applied);
            }while(applied!=desktopPreferences.LiveChatsHidden&&!closingApplication);
            try{desktopPreferences.Save();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }finally{applyingLiveChatVisibility=false;}
    }
}
