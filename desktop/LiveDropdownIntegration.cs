namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private readonly HashSet<int> openingLivePlatforms=new();
    private readonly HashSet<int> dropdownLiveAccounts=new();
    private async Task OpenLivePlatformAsync(int accountId,string platform)
    {
        if(!liveEnabledAccounts.Contains(accountId)||!readyAccounts.Contains(accountId)||!openingLivePlatforms.Add(accountId))return;
        try{
            for(int i=0;streamChecking&&i<150&&!closingApplication;i++)await Task.Delay(100);
            if(closingApplication||streamChecking)return;
            dropdownLiveAccounts.Add(accountId);
            nextStreamCheckUtc=DateTime.MinValue;
            await AtualizarStreamsAsync();
            var channels=lastKnownStreamStatuses.Where(c=>c.Value&&c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)).Select(c=>c.Key.Split(':',2)[1]).Take(streamTabsWindows.TryGetValue(accountId,out var existingWindow)&&!existingWindow.IsDisposed?(platform=="Kick"?existingWindow.AutomaticKickLimit:existingWindow.AutomaticTwitchLimit):2).ToArray();
            for(int i=0;i<channels.Length&&!closingApplication&&liveEnabledAccounts.Contains(accountId);i++)await AbrirGuiaOficialAsync(accountId,platform,channels[i],autoOpened:i>0);
            if(channels.Length==0&&!closingApplication&&!IsDisposed)MessageBox.Show(this,"Nenhuma live confirmada online nesta plataforma. A lista de parceiros é atualizada pelos dados recebidos do jogo.","POKETRAINER",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }finally{openingLivePlatforms.Remove(accountId);}
    }
}
