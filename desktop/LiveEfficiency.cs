using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
namespace G_Pokefarm;

public sealed partial class StreamBrowserTabsForm
{
    private static string Resource(string name){using var stream=typeof(StreamBrowserTabsForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE."+name)??throw new InvalidOperationException("Recurso ausente: "+name);using var reader=new StreamReader(stream);return reader.ReadToEnd();}
    private static readonly Lazy<string> SessionScript=new(()=>Resource("StreamSessionAgent.js"));
    private static readonly Lazy<string> BalanceScript=new(()=>"window.__spkReadChannelPoints=()=> ("+TwitchPointsBackgroundReader.TwitchPointsScript+");\n"+Resource("StreamBalanceObserver.js"));
    private static readonly Lazy<string> RewardsScript=new(()=>Resource("TwitchRewards.js"));
    private static readonly Lazy<string> QualityScript=new(()=>"try{if(location.hostname.endsWith('twitch.tv'))localStorage.setItem('video-quality',JSON.stringify({default:'160p30'}));else if(location.hostname.endsWith('kick.com'))sessionStorage.setItem('stream_quality','160')}catch{}");
    private readonly HashSet<string> sessionPaused=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,(int Points,long At)> sessionBalances=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> platformRules=new(StringComparer.OrdinalIgnoreCase);
    private bool automaticChests=true,queryingSessions,externalChestCollector;
    private int twitchLimit=2,kickLimit=2;
    private bool lowQuality=true;
    internal event Action<string,string,JsonElement>? RewardCatalogUpdated;
    internal event Func<string,string,string?,JsonElement,string?>? AuthorizeLiveReward;
    internal event Func<string,string,string?,bool>? AuthorizeLiveChest;
    internal event Action<string>? SessionNeedsAttention;
    internal event Action<string>? SessionScanCompleted;
    internal string? StreamingLogin(string platform)=>knownLogins.GetValueOrDefault(platform);
    internal bool SessionIsPaused(string platform)=>sessionPaused.Contains(platform);
    internal int AutomaticTwitchLimit=>autoCheck.Checked?twitchLimit:4;
    internal void ConfigureLimits(int twitch,int kick,bool economicalVideo)
    {
        twitchLimit=Math.Clamp(twitch,1,4);kickLimit=Math.Clamp(kick,1,4);lowQuality=economicalVideo;
        autoCheck.Text=$"ECONOMIA · TW {twitchLimit} / KICK {kickLimit}";
        if(!IsDisposed)_=SynchronizeOnlineAsync(new Dictionary<string,bool>(lastOnline,StringComparer.OrdinalIgnoreCase),freshStatusSnapshot:false);
    }
    private async Task InstallEfficiencyAsync(StreamTab channel)
    {
        var core=channel.Browser.CoreWebView2;if(core==null)return;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(SessionScript.Value);
        if(lowQuality)await core.AddScriptToExecuteOnDocumentCreatedAsync(QualityScript.Value);
        if(channel.Key.StartsWith("Twitch:")){
            await core.AddScriptToExecuteOnDocumentCreatedAsync(BalanceScript.Value);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(RewardsScript.Value);
        }
    }
    internal async Task SetLiveAutomationAsync(string platform,bool chests,string rules)
    {
        if(platform is not ("Twitch" or "Kick"))return;
        if(platform=="Twitch")automaticChests=chests;platformRules[platform]=rules;
        foreach(var channel in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)).ToArray())await ConfigureEfficiencyPageAsync(channel);
        await QuerySessionBalancesAsync();
    }
    private async Task ConfigureEfficiencyPageAsync(StreamTab channel)
    {
        if(IsDisposed||channel.Browser.IsDisposed||channel.Browser.CoreWebView2==null)return;
        string platform=channel.Key.Split(':')[0];
        var names=lastOnline.Keys.Concat(openChannels.Keys).Where(k=>k.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)&&ChannelAllowed?.Invoke(platform,k.Split(':',2)[1])!=false).Select(k=>k.Split(':',2)[1]).Distinct(StringComparer.OrdinalIgnoreCase).Take(48).ToArray();
        string config=JsonSerializer.Serialize(new{channels=names,login=StreamingLogin(platform)});
        string rules=sessionPaused.Contains(platform)?"[]":platformRules.GetValueOrDefault(platform,"[]");
        using(var doc=JsonDocument.Parse(rules))rules=JsonSerializer.Serialize(doc.RootElement.EnumerateArray().Where(r=>r.TryGetProperty("channel",out var ch)&&ch.GetString()?.Equals(channel.Key.Split(':',2)[1],StringComparison.OrdinalIgnoreCase)==true).Take(24).Select(r=>r.Clone()).ToArray());
        try{await channel.Browser.CoreWebView2.ExecuteScriptAsync("window.__ptStreams?.configure("+config+");window.__spkBonus?.configure("+(automaticChests&&!sessionPaused.Contains(platform)?"true":"false")+","+(externalChestCollector?"true":"false")+");window.__spkRewards?.configure(window.__ptStreams?.canRedeem?[]:"+rules+");void 0;");}
        catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
    private async Task QuerySessionBalancesAsync()
    {
        if(queryingSessions||IsDisposed)return;queryingSessions=true;
        try{foreach(string platform in new[]{"Twitch","Kick"}){
            if(sessionPaused.Contains(platform)||StreamingLogin(platform)==null)continue;
            foreach(var channel in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)).ToArray())await ConfigureEfficiencyPageAsync(channel);
            var first=openChannels.Values.FirstOrDefault(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)&&!c.Browser.IsDisposed&&c.Browser.CoreWebView2!=null);
            if(first!=null)await first.Browser.CoreWebView2!.ExecuteScriptAsync("window.__ptStreams?.query();void 0;");
        }}catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){}finally{queryingSessions=false;}
    }
    internal async Task<bool> ScanLiveRewardsAsync(string platform,string? channel)
    {
        await QuerySessionBalancesAsync();bool found=false;
        foreach(var tab in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)&&(channel==null||channel=="*"||c.Key.Equals(platform+":"+channel,StringComparison.OrdinalIgnoreCase))).ToArray()){
            if(tab.Browser.CoreWebView2==null)continue;
            if(platform=="Twitch")try{await tab.Browser.CoreWebView2.ExecuteScriptAsync("window.__spkRewards?.scanCatalog();void 0;");}catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){}
            found=true;
        }
        return found;
    }
    internal async Task ResumeLiveSessionAsync(string platform)
    {
        sessionPaused.Remove(platform);
        foreach(var channel in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)).ToArray())if(channel.Browser.CoreWebView2 is {} core){
            try{await core.ExecuteScriptAsync("window.__ptStreams?.configure({resume:true,login:"+JsonSerializer.Serialize(StreamingLogin(platform))+",channels:"+JsonSerializer.Serialize(lastOnline.Keys.Where(k=>k.StartsWith(platform+":")).Select(k=>k.Split(':',2)[1]).ToArray())+"});void 0;");}catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
        await QuerySessionBalancesAsync();
    }
    internal async Task<bool> RedeemSessionAsync(string platform,string channel,object request)
    {
        if(sessionPaused.Contains(platform)||ChannelAllowed?.Invoke(platform,channel)==false)return false;
        var tab=openChannels.Values.FirstOrDefault(c=>c.Key.StartsWith(platform+":")&&!c.Browser.IsDisposed&&c.Browser.CoreWebView2!=null);
        if(tab==null)return false;
        try{await tab.Browser.CoreWebView2!.ExecuteScriptAsync("window.__ptStreams?.redeem("+JsonSerializer.Serialize(request)+");void 0;");return true;}
        catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){return false;}
    }
    internal async Task<bool> CanRedeemSessionAsync(string platform)
    {
        var tab=openChannels.Values.FirstOrDefault(c=>c.Key.StartsWith(platform+":")&&!c.Browser.IsDisposed&&c.Browser.CoreWebView2!=null);
        if(tab==null||sessionPaused.Contains(platform))return false;
        try{return await tab.Browser.CoreWebView2!.ExecuteScriptAsync("!!window.__ptStreams?.canRedeem&&!window.__ptStreams.busy")=="true";}catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){return false;}
    }
    internal bool TrySessionBalance(string platform,string channel,out int points){points=0;if(!sessionBalances.TryGetValue(platform+":"+channel,out var value)||DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-value.At>120000)return false;points=value.Points;return true;}
    internal void PauseLiveSession(string platform){sessionPaused.Add(platform);SessionNeedsAttention?.Invoke(platform);foreach(var page in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":")))_=ConfigureEfficiencyPageAsync(page);}
    private bool ReceiveEfficiency(StreamTab tab,JsonElement m)
    {
        string? type=m.TryGetProperty("type",out var t)?t.GetString():null;
        if(type is not ("spk:session-balance" or "spk:session-rewards" or "spk:session-status" or "spk:stream-balance" or "spk:reward-catalog" or "spk:bonus-click-request" or "spk:reward-click-request" or "spk:reward-result" or "spk:session-redemption"))return false;
        string platform=tab.Key.Split(':')[0],channel=m.TryGetProperty("channel",out var n)&&n.ValueKind==JsonValueKind.String?n.GetString()??"":"";
        if(m.TryGetProperty("platform",out var p)&&p.GetString()!=platform)return true;
        if(type=="spk:session-status"){
            if(m.TryGetProperty("state",out var state)&&state.ValueKind==JsonValueKind.String&&state.GetString()=="paused"){sessionPaused.Add(platform);SessionNeedsAttention?.Invoke(platform);foreach(var page in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":")))_=ConfigureEfficiencyPageAsync(page);}else if(state.ValueKind==JsonValueKind.String&&state.GetString()=="ready")SessionScanCompleted?.Invoke(platform);return true;
        }
        if(!Regex.IsMatch(channel,"^[a-zA-Z0-9_.-]{2,25}$")||(!lastOnline.ContainsKey(platform+":"+channel)&&!openChannels.ContainsKey(platform+":"+channel))||ChannelAllowed?.Invoke(platform,channel)==false)return true;
        if(type is "spk:session-balance" or "spk:stream-balance"){
            if(!m.TryGetProperty("points",out var value)||value.ValueKind!=JsonValueKind.Number||!value.TryGetInt32(out int points)||points<0)return true;
            long at=PointsReadTime(m),now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();if(at<now-120000||at>now+2000)return true;
            sessionBalances[platform+":"+channel]=(points,at);
            if(platform=="Twitch"){directTwitchReads[platform+":"+channel]=DateTime.UtcNow;TwitchPointsUpdated?.Invoke(channel,points,false,at);}
            else{kickPoints[platform+":"+channel]=points;KickPointsUpdated?.Invoke(channel,points,false,at);}
            return true;
        }
        if(type is "spk:session-rewards" or "spk:reward-catalog"){
            if(m.TryGetProperty("rewards",out var list)&&list.ValueKind==JsonValueKind.Array)RewardCatalogUpdated?.Invoke(platform,channel,list.Clone());return true;
        }
        string? user=StreamingLogin(platform);
        if(type is "spk:bonus-click-request" or "spk:reward-click-request"){
            if(platform!="Twitch"||sessionPaused.Contains(platform)||!tab.Key.Equals("Twitch:"+channel,StringComparison.OrdinalIgnoreCase)||user==null)return true;
            if(type=="spk:bonus-click-request"&&(!automaticChests||AuthorizeLiveChest?.Invoke(platform,channel,user)!=true))return true;
            _=TwitchBonusInput.ClickAsync(tab.Browser.CoreWebView2!,tab.Url,type=="spk:reward-click-request"?data=>AuthorizeLiveReward?.Invoke(platform,channel,user,data)??"Regra não autorizada.":null,type=="spk:reward-click-request"?"__spkRewards":"__spkBonus");return true;
        }
        string? Text(string field)=>m.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
        int? Number(string field)=>m.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int value)&&value>=0?value:null;
        string? id=Text("id"),status=Text("status");long time=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if(id==null||status is not ("confirmed" or "error" or "unconfirmed"))return true;
        BonusLogUpdated?.Invoke(user,new(id,accountId,null,user,channel,"automatic",status,time,time,Number("before"),Number("after"),Text("error") is {} error?error[..Math.Min(180,error.Length)]:null,"reward",Text("reward"),Text("ruleId"),Number("cost"),Text("redemptionId"),platform));
        return true;
    }
}
