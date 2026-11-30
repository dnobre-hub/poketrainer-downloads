using System.Text.Json;
using System.Text.RegularExpressions;

namespace G_Pokefarm;

// Nicks persistidos sao rotulos; apenas identidades confirmadas nesta sessao autorizam alertas.
internal sealed class AccountIdentityRegistry
{
    private readonly string path;
    private readonly Dictionary<int,string> saved = new();
    private readonly Dictionary<int,string> verified = new();
    public AccountIdentityRegistry(string path)
    {
        this.path=path;
        try
        {
            if(File.Exists(path))
                foreach(var pair in JsonSerializer.Deserialize<Dictionary<int,string>>(File.ReadAllText(path)) ?? new())
                    if(pair.Key is >=1 and <=4 && Valid(pair.Value)) saved[pair.Key]=pair.Value;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { }
    }
    private static bool Valid(string? nick)=>nick!=null && Regex.IsMatch(nick,"^[A-Za-z0-9_.-]{2,32}$");
    public bool Register(int accountId,string nick)
    {
        nick=nick.Trim();
        if(accountId is <1 or >4)return false;
        if(!Valid(nick)){verified.Remove(accountId);return false;}
        verified[accountId]=nick;
        if(!saved.TryGetValue(accountId,out var old)||old!=nick){saved[accountId]=nick;Save();}
        return true;
    }
    public string? GetName(int accountId)=>saved.GetValueOrDefault(accountId);
    public int? Resolve(int sourceAccount,string actorNick,bool announcement)
    {
        if(!Valid(actorNick))return null;
        if(!announcement)return verified.TryGetValue(sourceAccount,out var own)&&string.Equals(own,actorNick,StringComparison.OrdinalIgnoreCase)?sourceAccount:null;
        foreach(var pair in verified.OrderBy(p=>p.Key))if(string.Equals(pair.Value,actorNick,StringComparison.OrdinalIgnoreCase))return pair.Key;
        return null;
    }
    public void Unverify(int accountId,bool forget=false)
    {
        verified.Remove(accountId);
        if(forget&&saved.Remove(accountId))Save();
    }
    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(saved));
            File.Move(path+".tmp",path,overwrite:true);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
    }
}
