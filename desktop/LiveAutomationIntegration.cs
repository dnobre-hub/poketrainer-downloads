using System.Text.Json;
using System.Text.RegularExpressions;
namespace G_Pokefarm;

internal sealed record LiveEfficiencyOptions(int twitch=2,int kick=2,bool lowQuality=true);
public sealed partial class ShellForm
{
    private readonly Dictionary<string,TwitchAutomationStore> liveAutomationStores=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,(TwitchChannelReward[] Rewards,long At)> liveRewardCatalogs=new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> kickRedemptionBusy=new();
    private Dictionary<int,LiveEfficiencyOptions>? liveOptions;
    private sealed record TwitchChannelReward(string id,string title,int cost);
    private static string LiveDataFile(string file)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm",file);
    private TwitchAutomationStore LiveAutomation(string platform)
    {
        if(!liveAutomationStores.TryGetValue(platform,out var store))liveAutomationStores[platform]=store=new(LiveDataFile("live-"+platform.ToLowerInvariant()+"-automation-v2.json"));return store;
    }
    private LiveEfficiencyOptions EfficiencyFor(int id)
    {
        if(liveOptions==null){try{liveOptions=JsonSerializer.Deserialize<Dictionary<int,LiveEfficiencyOptions>>(File.ReadAllText(LiveDataFile("live-efficiency-v2.json")))??new();}catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){liveOptions=new();}}
        var value=liveOptions.GetValueOrDefault(id,new());return value with{twitch=Math.Clamp(value.twitch,1,4),kick=Math.Clamp(value.kick,1,4)};
    }
    private void PublishLiveOptions()=>PostHuntMessage(new{type="gpokefarm:live-efficiency",accounts=Enumerable.Range(1,4).Select(id=>new{id,config=EfficiencyFor(id)}).ToArray()});
    private bool HandleLiveAutomationCommand(JsonElement message)
    {
        if(!message.TryGetProperty("type",out var t)||t.ValueKind!=JsonValueKind.String)return false;
        if(t.GetString() is not ("gpokefarm:twitch-automation-get" or "gpokefarm:twitch-automation-set" or "gpokefarm:twitch-automation-resume" or "gpokefarm:twitch-rewards-scan" or "gpokefarm:twitch-session-check" or "gpokefarm:live-efficiency-get" or "gpokefarm:live-efficiency-set"))return false;
        _=RunLiveAutomationCommandAsync(message.Clone());return true;
    }
    private async Task RunLiveAutomationCommandAsync(JsonElement message)
    {
        string type=message.GetProperty("type").GetString()!,platform=message.TryGetProperty("platform",out var p)&&p.GetString()=="Kick"?"Kick":"Twitch";
        try{
            if(type=="gpokefarm:live-efficiency-get"){PublishLiveOptions();return;}
            if(type=="gpokefarm:live-efficiency-set"){
                if(!message.TryGetProperty("accountId",out var a)||!a.TryGetInt32(out int id)||id is <1 or >4||!message.TryGetProperty("config",out var c)||c.GetRawText().Length>500)return;
                var config=JsonSerializer.Deserialize<LiveEfficiencyOptions>(c.GetRawText());if(config==null||config.twitch is <1 or >4||config.kick is <1 or >4)return;
                _=EfficiencyFor(id);var next=new Dictionary<int,LiveEfficiencyOptions>(liveOptions!){[id]=config};string file=LiveDataFile("live-efficiency-v2.json");Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file+".tmp",JsonSerializer.Serialize(next));File.Move(file+".tmp",file,true);liveOptions=next;
                if(streamTabsWindows.TryGetValue(id,out var w)&&!w.IsDisposed)w.ConfigureLimits(config.twitch,config.kick,config.lowQuality);
                PublishLiveOptions();return;
            }
            var store=LiveAutomation(platform);
            if(type=="gpokefarm:twitch-automation-set"){
                if(!message.TryGetProperty("chestsEnabled",out var chest)||chest.ValueKind is not (JsonValueKind.True or JsonValueKind.False)||!message.TryGetProperty("rules",out var list)||list.ValueKind!=JsonValueKind.Array||list.GetRawText().Length>30000)throw new InvalidOperationException("Configuração inválida.");
                var rules=JsonSerializer.Deserialize<List<TwitchRewardRule>>(list.GetRawText())??new();
                if(!TwitchAutomationStore.ValidRules(rules))throw new InvalidOperationException("Confira os nomes, contas e limites das regras.");
                for(int i=0;i<rules.Count;i++){
                    string? user=streamTabsWindows.TryGetValue(rules[i].accountId,out var window)&&!window.IsDisposed?window.StreamingLogin(platform):null;
                    if(rules[i].enabled&&user==null)throw new InvalidOperationException("Entre na "+platform+" desta conta antes de ativar uma recompensa.");
                    rules[i]=rules[i] with{twitchUser=rules[i].enabled?user:rules[i].twitchUser};
                }
                if(!store.Configure(chest.GetBoolean(),rules))throw new InvalidOperationException(store.ValidationError??store.Error??"Não foi possível salvar.");
                PostHuntMessage(new{type="gpokefarm:twitch-automation-saved",platform,success=true});
            }
            if(type=="gpokefarm:twitch-automation-resume"&&message.TryGetProperty("ruleId",out var r)&&r.GetString() is {} ruleId)store.Resume(ruleId);
            if(type=="gpokefarm:twitch-rewards-scan"&&message.TryGetProperty("accountId",out var account)&&account.TryGetInt32(out int scanId)){
                string? channel=message.TryGetProperty("channel",out var ch)?ch.GetString():null;
                bool started=streamTabsWindows.TryGetValue(scanId,out var w)&&!w.IsDisposed&&await w.ScanLiveRewardsAsync(platform,channel);
                foreach(var entry in liveRewardCatalogs.Where(e=>e.Key.StartsWith(scanId+":"+platform+":")))PostHuntMessage(new{type="gpokefarm:twitch-reward-catalog",platform,accountId=scanId,channel=entry.Key.Split(':',3)[2],rewards=entry.Value.Rewards});
                PostHuntMessage(new{type="gpokefarm:twitch-rewards-scan-result",platform,started,error=started?null:"Abra uma live e entre na conta desta plataforma."});
            }
            if(type=="gpokefarm:twitch-session-check"&&message.TryGetProperty("accountId",out var acc)&&acc.TryGetInt32(out int checkId)&&streamTabsWindows.TryGetValue(checkId,out var check)&&!check.IsDisposed){await check.ResumeLiveSessionAsync(platform);PostHuntMessage(new{type="gpokefarm:twitch-session-check-result",platform,message="Uma nova consulta foi solicitada. Se a plataforma recusar, o automático permanece pausado."});}
            await PublishLiveAutomationAsync(platform);
        }catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException){PostHuntMessage(new{type=type=="gpokefarm:live-efficiency-set"?"gpokefarm:live-efficiency-error":"gpokefarm:twitch-automation-saved",platform,success=false,error=error.Message});}
    }
    private bool HasLongLiveBonus(int id,string platform,string title)
    {
        if(!streamBoosts.TryGetValue(id,out var all)||!all.TryGetValue(platform,out var value))return false;
        var root=JsonSerializer.SerializeToElement(value);
        if(!root.TryGetProperty("known",out var k)||k.ValueKind!=JsonValueKind.True||!root.TryGetProperty("bonuses",out var rows))return false;
        string key=TwitchPokeIdleRewards.Key(title),kind=Regex.IsMatch(key,"captur|capture")?"captur":Regex.IsMatch(key,"shiny|lure")?"shiny":Regex.IsMatch(key,"\\bxp\\b|exper")?"xp":"";
        return kind.Length>0&&rows.EnumerateArray().Any(b=>b.TryGetProperty("kind",out var t)&&t.GetString() is {} name&&name.Contains(kind,StringComparison.OrdinalIgnoreCase)&&b.TryGetProperty("expiresAt",out var until)&&until.TryGetInt64(out long at)&&at>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+1800000);
    }
    private async Task PublishLiveAutomationAsync(string platform)
    {
        if(closingApplication||IsDisposed)return;
        var store=LiveAutomation(platform);var state=store.State;long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();string day=DateTime.UtcNow.ToString("yyyy-MM-dd");
        PostHuntMessage(new{type="gpokefarm:twitch-automation",platform,chestsEnabled=state.chestsEnabled,rules=state.rules,notice=store.Notice,error=store.Error,integrity=streamTabsWindows.Where(p=>!p.Value.IsDisposed&&p.Value.SessionIsPaused(platform)).Select(p=>new{accountId=p.Key,blocked=true}).ToArray(),paused=state.budgets.Where(b=>b.paused||b.pendingId!=null).Select(b=>new{b.ruleId,b.channel,pending=b.pendingId!=null}).ToArray()});
        foreach(var pair in streamTabsWindows.ToArray()){
            var window=pair.Value;if(window.IsDisposed)continue;
            var rules=state.rules.Where(r=>r.accountId==pair.Key).SelectMany(r=>{
                var channels=r.channel=="*"?lastKnownStreamStatuses.Keys.Where(k=>k.StartsWith(platform+":")&&!ChannelExclusionsFor(pair.Key).IsExcluded(platform,k.Split(':',2)[1])).Select(k=>k.Split(':',2)[1]).ToArray():new[]{r.channel};
                return channels.Select(channel=>{var b=state.budgets.FirstOrDefault(b=>b.ruleId==r.id&&b.channel.Equals(channel,StringComparison.OrdinalIgnoreCase));return new{r.id,r.accountId,channel,r.rewardTitle,r.maxCost,r.reservePoints,r.dailyLimit,r.intervalMinutes,enabled=r.enabled&&store.Error==null&&liveEnabledAccounts.Contains(pair.Key)&&!window.SessionIsPaused(platform)&&!ChannelExclusionsFor(pair.Key).IsExcluded(platform,channel)&&r.twitchUser!=null&&r.twitchUser.Equals(window.StreamingLogin(platform),StringComparison.OrdinalIgnoreCase)&&!HasLongLiveBonus(pair.Key,platform,r.rewardTitle)&&!LiveRewardPolicy.RecentlyConfirmed(BonusLogs.Entries,pair.Key,platform,r.rewardTitle,now)&&b?.paused!=true&&b?.pendingId==null&&!(b?.day==day&&b.count>=r.dailyLimit),blockedUntil=b?.nextAt??0L};});
            }).ToArray();
            await window.SetLiveAutomationAsync(platform,state.chestsEnabled&&store.Error==null&&BonusLogs.SaveError==null,JsonSerializer.Serialize(rules));
        }
    }
    private void ReceiveLiveCatalog(int account,string platform,string channel,JsonElement list)
    {
        var rewards=list.EnumerateArray().Where(r=>r.ValueKind==JsonValueKind.Object&&r.TryGetProperty("id",out var id)&&id.ValueKind==JsonValueKind.String&&id.GetString()?.Length<=100&&r.TryGetProperty("title",out var title)&&title.ValueKind==JsonValueKind.String&&TwitchPokeIdleRewards.IsPokeIdle(title.GetString())&&r.TryGetProperty("cost",out var cost)&&cost.ValueKind==JsonValueKind.Number&&cost.TryGetInt32(out int n)&&n>0).Where(r=>!r.TryGetProperty("enabled",out var enabled)||enabled.ValueKind!=JsonValueKind.False).Where(r=>!r.TryGetProperty("requiresInput",out var text)||text.ValueKind!=JsonValueKind.True).Select(r=>new TwitchChannelReward(r.GetProperty("id").GetString()!,r.GetProperty("title").GetString()!,r.GetProperty("cost").GetInt32())).Take(300).ToArray();
        liveRewardCatalogs[account+":"+platform+":"+channel]=(rewards,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        PostHuntMessage(new{type="gpokefarm:twitch-reward-catalog",platform,accountId=account,channel,rewards});
    }
    private string? AuthorizeLiveRedemption(int account,string platform,string channel,string? user,JsonElement data)
    {
        string? Text(string key)=>data.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
        int? Number(string key)=>data.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)?n:null;
        if(Text("kind")=="ui")return null;
        var store=LiveAutomation(platform);string? id=Text("id"),ruleId=Text("ruleId"),title=Text("reward");int? before=Number("before"),cost=Number("cost");
        var rule=store.State.rules.FirstOrDefault(r=>r.id==ruleId&&r.accountId==account);long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if(id==null||!Regex.IsMatch(id,"^[a-zA-Z0-9_-]{1,100}$")||rule==null||before==null||cost==null||TwitchPokeIdleRewards.Key(rule.rewardTitle)!=TwitchPokeIdleRewards.Key(title)||!liveEnabledAccounts.Contains(account)||ChannelExclusionsFor(account).IsExcluded(platform,channel)||HasLongLiveBonus(account,platform,rule.rewardTitle))return "Regra, conta ou bônus não permite este resgate.";
        if(!liveRewardCatalogs.TryGetValue(account+":"+platform+":"+channel,out var catalog)||now-catalog.At>600000||!catalog.Rewards.Any(r=>TwitchPokeIdleRewards.Key(r.title)==TwitchPokeIdleRewards.Key(title)&&r.cost==cost))return "Recompensa e custo não confirmados no catálogo deste canal.";
        if(store.State.budgets.Any(b=>b.pendingId!=null&&store.State.rules.Any(r=>r.id==b.ruleId&&r.accountId==account)))return "Há um resgate desta conta aguardando confirmação.";
        if(LiveRewardPolicy.RecentlyConfirmed(BonusLogs.Entries,account,platform,rule.rewardTitle,now))return "Aguardando dez minutos para atualizar este tipo de bônus no jogo.";
        var denied=store.Authorize(rule,channel,user,before.Value,cost.Value,id,now);if(denied!=null)return denied;
        if(!ReceiveBonusLog(account,user,new(id,account,null,user,channel,"automatic","attempt",now,null,before,null,null,"reward",title,ruleId,cost,null,platform))){store.Complete(id,"error",now);return "Não foi possível registrar a tentativa.";}
        _=PublishLiveAutomationAsync(platform);return null;
    }
    private void CompleteLiveAutomation(TwitchBonusLogEntry row)
    {
        if(row.kind=="reward"&&row.status is "confirmed" or "error" or "unconfirmed"){LiveAutomation(row.platform).Complete(row.id,row.status,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());_=PublishLiveAutomationAsync(row.platform);}
        if(row.status=="error"&&Regex.IsMatch(row.error??"","integrity|unauth|forbidden",RegexOptions.IgnoreCase)&&streamTabsWindows.TryGetValue(row.accountId,out var window))window.PauseLiveSession(row.platform);
    }
    private async Task TrySessionRedemptionAsync(int account,string platform)
    {
        if(!kickRedemptionBusy.Add(account+":"+platform))return;
        try{
            if(!liveEnabledAccounts.Contains(account)||!streamTabsWindows.TryGetValue(account,out var window)||window.IsDisposed||!await window.CanRedeemSessionAsync(platform))return;
            var store=LiveAutomation(platform);string? user=window.StreamingLogin(platform);if(user==null)return;
            foreach(var rule in store.State.rules.Where(r=>r.enabled&&r.accountId==account&&!HasLongLiveBonus(account,platform,r.rewardTitle)&&!LiveRewardPolicy.RecentlyConfirmed(BonusLogs.Entries,account,platform,r.rewardTitle,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))){
                foreach(var entry in liveRewardCatalogs.Where(e=>e.Key.StartsWith(account+":"+platform+":")&&(rule.channel=="*"||e.Key.Equals(account+":"+platform+":"+rule.channel,StringComparison.OrdinalIgnoreCase))).ToArray()){
                    string channel=entry.Key.Split(':',3)[2];var reward=entry.Value.Rewards.FirstOrDefault(r=>TwitchPokeIdleRewards.Key(r.title)==TwitchPokeIdleRewards.Key(rule.rewardTitle));
                    if(reward==null||!window.TrySessionBalance(platform,channel,out int balance))continue;
                    var budget=store.State.budgets.FirstOrDefault(b=>b.ruleId==rule.id&&b.channel.Equals(channel,StringComparison.OrdinalIgnoreCase));long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    if(budget?.paused==true||budget?.pendingId!=null||budget?.nextAt>now||budget?.day==DateTime.UtcNow.ToString("yyyy-MM-dd")&&budget.count>=rule.dailyLimit||reward.cost>rule.maxCost)continue;
                    if(balance<(long)reward.cost+rule.reservePoints)return;
                    string id=Guid.NewGuid().ToString("N");var request=JsonSerializer.SerializeToElement(new{id,ruleId=rule.id,reward=reward.title,before=balance,cost=reward.cost,kind="reward"});
                    if(AuthorizeLiveRedemption(account,platform,channel,user,request)!=null)continue;
                    if(!await window.RedeemSessionAsync(platform,channel,new{id,ruleId=rule.id,channel,title=reward.title,rewardId=reward.id,cost=reward.cost,reservePoints=rule.reservePoints}))ReceiveBonusLog(account,user,new(id,account,null,user,channel,"automatic","error",DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),balance,null,"Pedido não enviado: a sessão ficou indisponível.","reward",reward.title,rule.id,reward.cost,null,platform));
                    return;
                }
            }
        }finally{kickRedemptionBusy.Remove(account+":"+platform);}
    }
}
