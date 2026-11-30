using System.Text.Json;
using System.Text.RegularExpressions;
namespace G_Pokefarm;

internal sealed record TwitchBonusLogEntry(string id,int accountId,string? trainer,string? twitchUser,string channel,
    string mode,string status,long attemptedAt,long? completedAt,int? before,int? after,string? error,
    string kind="chest",string? reward=null,string? ruleId=null,int? cost=null,string? redemptionId=null,
    string platform="Twitch",bool? clickDelivered=null,bool? requestObserved=null);

internal sealed class TwitchBonusLogStore
{
    private readonly string file;
    internal string JournalPath=>Path.ChangeExtension(file,"jsonl");
    private readonly List<TwitchBonusLogEntry> entries=new();
    internal string? SaveError {get;private set;}
    internal IReadOnlyList<TwitchBonusLogEntry> Entries=>entries.ToArray();
    internal TwitchBonusLogStore(string path)
    {
        file=path;
        try{
            if(File.Exists(file)&&new FileInfo(file).Length<=2500000)
                entries.AddRange((JsonSerializer.Deserialize<List<TwitchBonusLogEntry>>(File.ReadAllText(file))??new()).Where(Valid).Take(2000));
            if(File.Exists(JournalPath)){
                foreach(string line in File.ReadLines(JournalPath)){
                    if(line.Length>10000)continue;
                    TwitchBonusLogEntry? row;try{row=JsonSerializer.Deserialize<TwitchBonusLogEntry>(line);}catch(JsonException){continue;}
                    if(!Valid(row))continue;
                    int index=entries.FindIndex(e=>e.id==row!.id&&e.accountId==row.accountId);
                    if(index>=0)entries[index]=row!;else entries.Insert(0,row!);
                    if(entries.Count>2000)entries.RemoveAt(entries.Count-1);
                }
            }else if(entries.Count>0){foreach(var row in entries)Append(row);}
            // Pending attempts from a previous process cannot be reported as successes.
            for(int i=0;i<entries.Count;i++)if(entries[i].status=="attempt"){
                var ended=entries[i] with{status="unconfirmed",completedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),error="Sessão encerrada antes da confirmação."};
                Append(ended);entries[i]=ended;
            }
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException){SaveError="Não foi possível carregar o histórico local de baús.";}
    }
    private static bool Valid(TwitchBonusLogEntry? e)=>e!=null&&(e.platform is "Twitch" or "Kick")&&(e.platform!="Kick"||e.kind!="chest")&&e.accountId is >=1 and <=4&&Regex.IsMatch(e.id??"","^[a-zA-Z0-9_-]{1,100}$")&&Regex.IsMatch(e.channel??"","^[a-zA-Z0-9_.-]{2,25}$")&&e.mode is "manual" or "automatic"&&e.status is "attempt" or "confirmed" or "error" or "unconfirmed" or "info"&&e.kind is "chest" or "reward" or "monitor" or "configuration"&&e.attemptedAt>0&&e.before is null or >=0&&e.after is null or >=0&&(e.error?.Length??0)<=180&&(e.trainer?.Length??0)<=80&&(e.twitchUser?.Length??0)<=25&&(e.reward?.Length??0)<=120&&(e.redemptionId?.Length??0)<=120;
    private void Append(TwitchBonusLogEntry row){
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var stream=new FileStream(JournalPath,FileMode.Append,FileAccess.Write,FileShare.Read);
        var bytes=System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row)+"\n");stream.Write(bytes);stream.Flush(true);
    }
    internal bool Apply(TwitchBonusLogEntry e)
    {
        if(e.platform is not ("Twitch" or "Kick")||!Valid(e)||e.status=="confirmed"&&(e.kind=="chest"?e.after==null:string.IsNullOrWhiteSpace(e.redemptionId)))return false;
        int index=entries.FindIndex(old=>old.id==e.id&&old.accountId==e.accountId);
        if(index>=0){var old=entries[index];if(old.status!="attempt")return false;
            if(e.status=="attempt")return old.channel==e.channel&&old.ruleId==e.ruleId;
            e=e with{attemptedAt=old.attemptedAt,before=old.before,trainer=old.trainer,twitchUser=old.twitchUser,kind=old.kind,reward=old.reward,ruleId=old.ruleId,cost=old.cost};
        }else if(e.status!="attempt"&&e.kind is not ("monitor" or "configuration"))return false;
        try{Append(e);SaveError=null;}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){SaveError="Falha ao gravar o registro. Resgates automáticos bloqueados até corrigir o armazenamento.";return false;}
        if(index>=0)entries[index]=e;else entries.Insert(0,e);
        if(entries.Count>2000)entries.RemoveRange(2000,entries.Count-2000);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(entries));File.Move(file+".tmp",file,true);SaveError=null;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){SaveError="Não foi possível salvar o histórico de baús no computador.";}
        return true;
    }
}
