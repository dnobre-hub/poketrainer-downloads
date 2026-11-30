using System.Text.Json;
namespace G_Pokefarm;
internal sealed record TwitchIntegrityState(int accountId,string channel,long retryAt,bool blocked);
internal sealed class TwitchIntegrityRecovery{
    private readonly string path;
    internal List<TwitchIntegrityState> States {get;private set;}=new();
    internal bool StorageFailed {get;private set;}
    internal TwitchIntegrityRecovery(string path){this.path=path;try{if(File.Exists(path)){
        if(new FileInfo(path).Length>100000)throw new IOException();
        States=JsonSerializer.Deserialize<List<TwitchIntegrityState>>(File.ReadAllText(path))??new();
        if(States.Count>4||States.Any(s=>s==null||s.accountId is <1 or >4||s.retryAt<1||!System.Text.RegularExpressions.Regex.IsMatch(s.channel??"","^[a-zA-Z0-9_.-]{2,25}$"))||States.Select(s=>s.accountId).Distinct().Count()!=States.Count)throw new IOException();
        // A restarted process must not repeat an integrity recovery automatically.
        States=States.Select(s=>s with{blocked=true}).ToList();
    }}catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){States=new();StorageFailed=true;}}
    internal static bool IsIntegrity(string? error)=>error?.Contains("integrity",StringComparison.OrdinalIgnoreCase)==true;
    private bool Save(List<TwitchIntegrityState> next){try{Directory.CreateDirectory(Path.GetDirectoryName(path)!);using(var stream=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(stream,next);stream.Flush(true);}File.Move(path+".tmp",path,true);States=next;StorageFailed=false;return true;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){StorageFailed=true;return false;}}
    // True authorizes one normal page reload, not a retry loop.
    internal bool Failure(int account,string channel,long now){
        var old=States.FirstOrDefault(s=>s.accountId==account);
        if(old!=null){if(!old.blocked&&old.channel.Equals(channel,StringComparison.OrdinalIgnoreCase)&&now>=old.retryAt)Save(States.Select(s=>s==old?s with{blocked=true}:s).ToList());return false;}
        return Save(States.Append(new TwitchIntegrityState(account,channel,now+120000,false)).ToList());
    }
    internal bool CanCollect(int account,string channel,long now){var state=States.FirstOrDefault(s=>s.accountId==account);return !StorageFailed&&(state==null||!state.blocked&&now>=state.retryAt&&state.channel.Equals(channel,StringComparison.OrdinalIgnoreCase));}
    internal bool AuthorizeCollect(int account,string channel,long now){if(!CanCollect(account,channel,now))return false;var state=States.FirstOrDefault(s=>s.accountId==account);return state==null||Save(States.Select(s=>s==state?s with{blocked=true}:s).ToList());}
    internal bool CanRedeem(int account)=>!StorageFailed&&!States.Any(s=>s.accountId==account);
    internal bool Confirmed(int account)=>!States.Any(s=>s.accountId==account)||Save(States.Where(s=>s.accountId!=account).ToList());
}
