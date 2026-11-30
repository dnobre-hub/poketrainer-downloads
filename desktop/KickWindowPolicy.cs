namespace G_Pokefarm;
internal static class KickWindowPolicy
{
    internal static HashSet<string> SelectTargets(IEnumerable<string> orderedOnline,IReadOnlyDictionary<string,bool> openedAutomatic,IReadOnlyDictionary<string,bool> status,bool limited)
    {
        bool Kick(string key)=>key.StartsWith("Kick:",StringComparison.OrdinalIgnoreCase);
        int reserved=openedAutomatic.Count(x=>Kick(x.Key)&&(!x.Value||!status.TryGetValue(x.Key,out bool online)||!online));
        int slots=limited?Math.Max(0,6-reserved):int.MaxValue;
        return orderedOnline.Where(key=>Kick(key)&&(!openedAutomatic.TryGetValue(key,out bool automatic)||automatic)).Take(slots).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
