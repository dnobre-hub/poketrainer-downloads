using System.Text.Json;
using System.Text.RegularExpressions;
namespace G_Pokefarm;
internal sealed class LiveChannelExclusions{
 private bool unavailable;private readonly string path;private HashSet<string> excluded=new(StringComparer.OrdinalIgnoreCase);
 internal string? Error {get;private set;}
 internal string[] Entries=>StreamerIdentities.Expand(excluded).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();
 internal LiveChannelExclusions(string path,string? legacyPath=null){this.path=path;var source=File.Exists(path)?path:legacyPath??path;try{if(File.Exists(source)){if(new FileInfo(source).Length>1000000)throw new IOException();var rows=JsonSerializer.Deserialize<string[]>(File.ReadAllText(source));if(rows==null||rows.Length>1000||rows.Any(r=>!Valid(r)))throw new IOException();excluded=new(rows.Select(r=>r.Split(':')[0]+":"+r.Split(':')[1].ToLowerInvariant()),StringComparer.OrdinalIgnoreCase);}}catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException){unavailable=true;Error="Não foi possível ler os canais excluídos. Aberturas suspensas; restaure a lista para continuar.";}}
 private static bool Valid(string? key)=>key!=null&&Regex.IsMatch(key,"^(Twitch|Kick):[a-zA-Z0-9_.-]{2,25}$");
 internal bool IsExcluded(string platform,string name)=>unavailable||StreamerIdentities.Expand(excluded).Contains(platform+":"+name,StringComparer.OrdinalIgnoreCase);
 internal bool Set(string platform,string name,bool remove){string key=platform+":"+name.ToLowerInvariant();if(!Valid(key))return false;var next=new HashSet<string>(excluded,StringComparer.OrdinalIgnoreCase);if(remove)next.Add(key);else next.Remove(key);return Save(next);}
 internal bool RestoreAll()=>Save(new(StringComparer.OrdinalIgnoreCase));
 internal bool SetMany(string[] keys,bool remove){if(keys.Length is <1 or >1000||keys.Any(k=>!Valid(k)))return false;var next=new HashSet<string>(excluded,StringComparer.OrdinalIgnoreCase);foreach(var key in StreamerIdentities.Expand(keys)){var parts=key.Split(':',2);var canonical=parts[0]+":"+parts[1].ToLowerInvariant();if(remove)next.Add(canonical);else next.Remove(canonical);}return Save(next);}
 private bool Save(HashSet<string> next){try{Directory.CreateDirectory(Path.GetDirectoryName(path)!);using(var file=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(file,next.ToArray());file.Flush(true);}File.Move(path+".tmp",path,true);excluded=next;unavailable=false;Error=null;return true;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Error="Não foi possível salvar os canais excluídos. Nenhuma preferência foi descartada.";return false;}}
}
