namespace G_Pokefarm;
internal static class LiveWindowPolicy
{
    internal static HashSet<string> SelectTargets(string platform,IEnumerable<string> orderedOnline,IReadOnlyDictionary<string,bool> openedAutomatic,IReadOnlyDictionary<string,bool> statuses,int limit)
    {
        string prefix=platform+":";
        bool Matches(string key)=>key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
        int reserved=openedAutomatic.Count(p=>Matches(p.Key)&&(!p.Value||!statuses.TryGetValue(p.Key,out bool online)||!online));
        return orderedOnline.Where(Matches).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(key=>!openedAutomatic.TryGetValue(key,out bool automatic)||automatic)
            .Take(Math.Max(0,Math.Clamp(limit,1,4)-reserved)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
