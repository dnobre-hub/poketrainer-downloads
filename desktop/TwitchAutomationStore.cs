using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Text;
namespace G_Pokefarm;
internal static class TwitchPokeIdleRewards{
    internal static string Key(string? title){
        string plain=new((title??"").Normalize(NormalizationForm.FormKD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark).ToArray());
        return Regex.Replace(Regex.Replace(plain.ToLowerInvariant(),"poke[\\s_-]*idle","pokeidle"),"\\s+"," ").Trim();
    }
    internal static bool IsPokeIdle(string? title)=>Regex.IsMatch(Key(title),"\\bpokeidle\\b");
}
internal sealed record TwitchRewardRule(string id,int accountId,string channel,string rewardTitle,int maxCost,int reservePoints,int dailyLimit,int intervalMinutes,bool enabled,string? twitchUser=null);
internal sealed record TwitchRewardBudget(string ruleId,string channel,string day,int count,long nextAt,string? pendingId,bool paused);
internal sealed record TwitchAutomationState(bool chestsEnabled,List<TwitchRewardRule> rules,List<TwitchRewardBudget> budgets);
internal sealed class TwitchAutomationStore
{
    private readonly string path;
    internal TwitchAutomationState State {get;private set;}=new(true,new(),new());
    internal string? Error {get;private set;}
    internal string? ValidationError {get;private set;}
    internal string? Notice {get;private set;}
    internal TwitchAutomationStore(string path){this.path=path;try{
        if(File.Exists(path)){if(new FileInfo(path).Length>4000000)throw new IOException();var stored=JsonSerializer.Deserialize<TwitchAutomationState>(File.ReadAllText(path));
            if(stored==null||stored.rules==null||stored.budgets==null||!ValidRules(stored.rules))throw new IOException();State=stored with{budgets=stored.budgets.Select(b=>b.pendingId!=null?b with{pendingId=null,paused=true}:b).ToList()};
            var conflicts=DuplicateRuleIds(State.rules);if(conflicts.Count>0){var safe=State with{rules=State.rules.Select(r=>conflicts.Contains(r.id)?r with{enabled=false}:r).ToList(),budgets=MergeConflictBudgets(State,conflicts)};if(Save(safe))Notice="Regras sobrepostas de recompensa foram desativadas. Limites anteriores preservados; revise e mantenha apenas uma por canal.";}
        }
    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){State=new(false,new(),new());Error="Não foi possível ler as regras. Automático bloqueado; revise as configurações.";}}
    internal static bool ValidRules(List<TwitchRewardRule> rules)=>rules.Count<=24&&rules.All(r=>r!=null)&&rules.Select(r=>r.id).Distinct().Count()==rules.Count&&rules.All(r=>r!=null&&Regex.IsMatch(r.id??"","^[a-zA-Z0-9_-]{1,80}$")&&r.accountId is >=1 and <=4&&(r.channel=="*"||Regex.IsMatch(r.channel??"","^[a-zA-Z0-9_.-]{2,25}$"))&&!string.IsNullOrWhiteSpace(r.rewardTitle)&&r.rewardTitle.Length<=120&&r.maxCost is >=1 and <=100000000&&r.reservePoints is >=0 and <=100000000&&r.dailyLimit is >=1 and <=100&&r.intervalMinutes is >=1 and <=1440&&(r.twitchUser==null||Regex.IsMatch(r.twitchUser,"^[a-zA-Z0-9_.-]{2,25}$")));
    private bool Save(TwitchAutomationState next){try{
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);using(var file=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(file,next);file.Flush(true);}File.Move(path+".tmp",path,true);State=next;Error=null;return true;
    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){Error="Não foi possível salvar as regras. Nenhum novo resgate foi autorizado.";return false;}}
    internal static bool Overlaps(TwitchRewardRule a,TwitchRewardRule b)=>a.accountId==b.accountId&&TwitchPokeIdleRewards.Key(a.rewardTitle)==TwitchPokeIdleRewards.Key(b.rewardTitle)&&(a.channel=="*"||b.channel=="*"||a.channel.Equals(b.channel,StringComparison.OrdinalIgnoreCase));
    internal static HashSet<string> DuplicateRuleIds(List<TwitchRewardRule> rules){var ids=new HashSet<string>();for(int i=0;i<rules.Count;i++)for(int j=i+1;j<rules.Count;j++)if(rules[i].enabled&&rules[j].enabled&&Overlaps(rules[i],rules[j])){ids.Add(rules[i].id);ids.Add(rules[j].id);}return ids;}
    private static List<TwitchRewardBudget> MergeConflictBudgets(TwitchAutomationState state,HashSet<string> conflicts){
        var result=state.budgets.ToList();
        foreach(var rule in state.rules.Where(r=>conflicts.Contains(r.id))){
            var related=state.rules.Where(r=>conflicts.Contains(r.id)&&Overlaps(rule,r)).Select(r=>r.id).ToHashSet();
            foreach(var group in state.budgets.Where(b=>related.Contains(b.ruleId)&&(rule.channel=="*"||rule.channel.Equals(b.channel,StringComparison.OrdinalIgnoreCase))).GroupBy(b=>b.channel,StringComparer.OrdinalIgnoreCase)){
                string day=group.Select(b=>b.day).OrderByDescending(d=>d,StringComparer.Ordinal).First();
                int count=(int)Math.Min(int.MaxValue,group.Where(b=>b.day==day).Sum(b=>(long)b.count));
                result.RemoveAll(b=>b.ruleId==rule.id&&b.channel.Equals(group.Key,StringComparison.OrdinalIgnoreCase));
                result.Add(new(rule.id,group.Key,day,count,group.Max(b=>b.nextAt),null,group.Any(b=>b.paused||b.pendingId!=null)));
            }
        }
        return result;
    }
    internal bool Configure(bool chests,List<TwitchRewardRule> rules){
        ValidationError=null;
        if(!ValidRules(rules)){ValidationError="Regras inválidas.";return false;}
        if(DuplicateRuleIds(rules).Count>0){ValidationError="Há regras ativas da mesma recompensa que atingem o mesmo canal. Mantenha apenas uma; Todos os canais também inclui os canais individuais.";return false;}
        if(!Save(State with{chestsEnabled=chests,rules=rules}))return false;Notice=null;return true;
    }
    internal string? Authorize(TwitchRewardRule submitted,string channel,string? login,int before,int cost,string attempt,long now){
        if(Error!=null)return Error;
        var rule=State.rules.FirstOrDefault(r=>r.id==submitted.id&&r.accountId==submitted.accountId&&r.enabled);
        if(rule==null||string.IsNullOrEmpty(login)||string.IsNullOrEmpty(rule.twitchUser)||!rule.twitchUser.Equals(login,StringComparison.OrdinalIgnoreCase))return "Login da Twitch diferente ou não identificado. Revise a regra.";
        if(State.rules.Any(r=>r.id!=rule.id&&r.enabled&&Overlaps(rule,r)))return "Regras duplicadas ou sobrepostas. Revise antes de gastar pontos.";
        if(!TwitchPokeIdleRewards.IsPokeIdle(rule.rewardTitle))return "Somente recompensas PokeIdle podem ser resgatadas.";
        if(rule.channel!="*"&&!rule.channel.Equals(channel,StringComparison.OrdinalIgnoreCase))return "Canal não autorizado nesta regra.";
        if(cost<1||cost>rule.maxCost||before<cost||(long)before-cost<rule.reservePoints)return "Saldo ou custo fora dos limites da regra.";
        var day=DateTimeOffset.FromUnixTimeMilliseconds(now).UtcDateTime.ToString("yyyy-MM-dd");
        var old=State.budgets.FirstOrDefault(b=>b.ruleId==rule.id&&b.channel.Equals(channel,StringComparison.OrdinalIgnoreCase));
        if(old?.paused==true||old?.pendingId!=null)return "Regra pausada: há um resgate sem confirmação. Confira o histórico antes de liberar.";
        if(old!=null&&old.nextAt>now)return "Aguardando intervalo entre resgates.";
        int count=old?.day==day?old.count:0;if(count>=rule.dailyLimit)return "Limite diário de resgates atingido neste canal.";
        var budgets=State.budgets.Where(b=>b!=old).ToList();budgets.Add(new(rule.id,channel,day,count+1,now+rule.intervalMinutes*60000L,attempt,true));
        return Save(State with{budgets=budgets})?null:Error;
    }
    internal void Complete(string attempt,string status,long now){
        var old=State.budgets.FirstOrDefault(b=>b.pendingId==attempt);if(old==null)return;
        var next=status=="confirmed"?old with{pendingId=null,paused=false}:status=="error"?old with{pendingId=null,paused=false,count=Math.Max(0,old.count-1),nextAt=now+300000}:old with{pendingId=null,paused=true};
        Save(State with{budgets=State.budgets.Select(b=>b==old?next:b).ToList()});
    }
    internal bool Resume(string ruleId)=>State.rules.Any(r=>r.id==ruleId)&&!State.budgets.Any(b=>b.ruleId==ruleId&&b.pendingId!=null)&&Save(State with{budgets=State.budgets.Select(b=>b.ruleId==ruleId?b with{pendingId=null,paused=false}:b).ToList()});
}
