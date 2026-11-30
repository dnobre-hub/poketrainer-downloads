namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private TwitchBonusLogStore? bonusLogs;
    private TwitchBonusLogStore BonusLogs=>bonusLogs??=new TwitchBonusLogStore(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm","twitch-bonus-history.json"));
    private void SendBonusLogs()=>PostHuntMessage(new{type="gpokefarm:bonus-logs",entries=BonusLogs.Entries,error=BonusLogs.SaveError});
    private void ExportBonusLog(){
        if(!File.Exists(BonusLogs.JournalPath)){PostHuntMessage(new{type="gpokefarm:bonus-log-export",error="Nenhum registro salvo ainda."});return;}
        using var dialog=new SaveFileDialog{Title="Salvar histórico Twitch",Filter="Registro JSONL (*.jsonl)|*.jsonl",FileName="POKETRAINER-resgates-"+DateTime.Now.ToString("yyyy-MM-dd")+".jsonl"};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        try{if(!Path.GetFullPath(dialog.FileName).Equals(Path.GetFullPath(BonusLogs.JournalPath),StringComparison.OrdinalIgnoreCase))File.Copy(BonusLogs.JournalPath,dialog.FileName,true);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){PostHuntMessage(new{type="gpokefarm:bonus-log-export",error="Não foi possível exportar o histórico."});}
    }
    private bool ReceiveBonusLog(int accountId,string? user,TwitchBonusLogEntry entry)
    {
        if(entry.platform is not ("Twitch" or "Kick"))return false;
        var row=entry with{accountId=accountId,trainer=accountIdentities.GetName(accountId),twitchUser=user};
        if(BonusLogs.Apply(row)){
            CompleteLiveAutomation(row);
            SendBonusLogs();
            if(row.status=="attempt")_=ExpirePendingBonusAsync(row.accountId,row.id);
            return true;
        }
        return false;
    }
    private async Task ExpirePendingBonusAsync(int accountId,string id)
    {
        await Task.Delay(25000);
        if(closingApplication||IsDisposed)return;
        var pending=BonusLogs.Entries.FirstOrDefault(row=>row.accountId==accountId&&row.id==id&&row.status=="attempt");
        if(pending!=null&&ReceiveBonusLog(accountId,pending.twitchUser,pending with{status="unconfirmed",completedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),error="A Twitch não confirmou o crédito; a live pode ter sido recarregada ou fechada."}))SendBonusLogs();
    }
}
