namespace G_Pokefarm;
internal sealed class StreamRecoveryPolicy
{
    private readonly Dictionary<string,bool> online=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Queue<DateTime>> reloads=new(StringComparer.OrdinalIgnoreCase);
    internal bool Observe(string key,bool? value)
    {
        if(!value.HasValue)return false;
        bool returned=value.Value&&online.TryGetValue(key,out var wasOnline)&&!wasOnline;
        online[key]=value.Value;return returned;
    }
    internal bool TryReload(string key,DateTime now)
    {
        if(!reloads.TryGetValue(key,out var times))reloads[key]=times=new();
        while(times.TryPeek(out var oldest)&&now-oldest>=TimeSpan.FromMinutes(10))times.Dequeue();
        if(times.Count>=3||times.Count>0&&now-times.Last()<TimeSpan.FromSeconds(90))return false;
        times.Enqueue(now);return true;
    }
    internal void Forget(string key){online.Remove(key);reloads.Remove(key);}
}
