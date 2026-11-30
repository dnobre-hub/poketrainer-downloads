using System.Text.RegularExpressions;
namespace G_Pokefarm;
internal static class LiveRewardPolicy
{
    internal static string Kind(string? title)
    {
        string value=TwitchPokeIdleRewards.Key(title);
        return Regex.IsMatch(value,"captur|capture")?"captura":Regex.IsMatch(value,"shiny|lure")?"shiny":Regex.IsMatch(value,"\\bxp\\b|exper")?"xp":value;
    }
    internal static bool RecentlyConfirmed(IEnumerable<TwitchBonusLogEntry> rows,int account,string platform,string title,long now)=>rows.Any(r=>r.accountId==account&&r.platform==platform&&r.kind=="reward"&&r.status=="confirmed"&&r.completedAt is {} at&&at>now-600000&&at<=now+2000&&Kind(r.reward)==Kind(title));
}
