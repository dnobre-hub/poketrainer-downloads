using System.Text.Json;
using System.Text.RegularExpressions;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private readonly Dictionary<int,Dictionary<string,object>> streamBoosts=new();
    private readonly Dictionary<(int AccountId,string Platform),object> officialPartnerCatalogues=new();
    private void SendOfficialPartnerCatalogues(){foreach(var message in officialPartnerCatalogues.Values)PostHuntMessage(message);}
    private void ReceiveStreamBoosts(int accountId,JsonElement message)
    {
        if(!message.TryGetProperty("platform",out var p)||p.ValueKind!=JsonValueKind.String||p.GetString() is not ("Twitch" or "Kick")||!message.TryGetProperty("bonuses",out var list)||list.ValueKind!=JsonValueKind.Array)return;
        long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var bonuses=list.EnumerateArray().Take(16).Where(b=>b.ValueKind==JsonValueKind.Object&&b.TryGetProperty("kind",out var kind)&&kind.ValueKind==JsonValueKind.String&&Regex.IsMatch(kind.GetString()??"","^[a-zA-Z0-9_-]{1,32}$")&&b.TryGetProperty("expiresAt",out var until)&&until.ValueKind==JsonValueKind.Number&&until.TryGetDouble(out double n)&&double.IsFinite(n)&&n>=0&&n<now+TimeSpan.FromDays(3650).TotalMilliseconds)
            .Select(b=>new{kind=b.GetProperty("kind").GetString(),expiresAt=(long)b.GetProperty("expiresAt").GetDouble()}).ToArray();
        bool known=message.TryGetProperty("known",out var k)&&k.ValueKind==JsonValueKind.True;
        var entry=new{platform=p.GetString(),known,bonuses,observedAt=now};
        if(!streamBoosts.TryGetValue(accountId,out var values))streamBoosts[accountId]=values=new();values[p.GetString()!]=entry;
        PostHuntMessage(new{type="gpokefarm:stream-boosts",accountId,entry});
    }
    private void SendStreamBoosts(){foreach(var account in streamBoosts)foreach(var entry in account.Value.Values)PostHuntMessage(new{type="gpokefarm:stream-boosts",accountId=account.Key,entry});}
    private void ClearStreamBoosts(int accountId)
    {
        streamBoosts.Remove(accountId);
        foreach(var key in officialPartnerCatalogues.Keys.Where(key=>key.AccountId==accountId).ToArray())officialPartnerCatalogues.Remove(key);
        foreach(string platform in new[]{"Twitch","Kick"})PostHuntMessage(new{type="gpokefarm:stream-boosts",accountId,entry=new{platform,known=false,bonuses=Array.Empty<object>(),observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}});
    }
}
