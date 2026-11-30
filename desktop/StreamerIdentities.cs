using System.Text.Json;
namespace G_Pokefarm;
internal static class StreamerIdentities
{
    private static readonly Lazy<string[][]> Groups = new(() => {
        using var stream=typeof(StreamerIdentities).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.StreamerIdentities.json") ?? throw new InvalidOperationException("Catalogo de streamers ausente.");
        using var doc=JsonDocument.Parse(stream);
        return doc.RootElement.EnumerateArray().Select(person=>{
            var names=new List<string>();
            foreach(var property in new[]{"name","Twitch","Kick"})if(person.GetProperty(property).ValueKind==JsonValueKind.String)names.Add(person.GetProperty(property).GetString()!);
            names.AddRange(person.GetProperty("aliases").EnumerateArray().Select(a=>a.GetString()!));
            return names.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(name=>new[]{"Twitch:"+name.ToLowerInvariant(),"Kick:"+name.ToLowerInvariant()}).ToArray();
        }).ToArray();
    });
    internal static string[] Expand(IEnumerable<string> keys){var result=new HashSet<string>(keys,StringComparer.OrdinalIgnoreCase);foreach(var group in Groups.Value)foreach(var platform in new[]{"Twitch:","Kick:"}){var scoped=group.Where(key=>key.StartsWith(platform,StringComparison.Ordinal));if(scoped.Any(result.Contains))result.UnionWith(scoped);}return result.ToArray();}
}
