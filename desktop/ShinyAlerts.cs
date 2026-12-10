using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly AccountIdentityRegistry accountIdentities;
    private readonly Dictionary<string,DateTime> recentShinyAlerts = new();
    private readonly Dictionary<string,(string Origin,DateTime When)> recentShinySources = new();
    private readonly HashSet<int> gameEventAccounts = new();
    private readonly Dictionary<string,DateTime> recentItemEvents = new();

    private readonly Dictionary<string,bool> nativeAlertPrefs=new(){["windows"]=true,["item"]=true,["shiny-seen"]=true,["shiny-captured"]=true};
    private void ShowMinimizedOwnedAlert(int accountId,string eventId,string eventType,string title,string? icon,string? nick)
    {
        if(!desktopPreferences.AllowsDesktopNotice(eventType))return;
        if((object)this is not Form form||form.WindowState!=FormWindowState.Minimized||!nativeAlertPrefs.GetValueOrDefault("windows")||!nativeAlertPrefs.GetValueOrDefault(eventType))return;
        string alertId=$"{accountId}:{eventId}";
        gameAlertToastHost??=new GameAlertToastHost();gameAlertToastHost.Show(form,accountId,title,()=>interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="gpokefarm:dismiss-game-alert",alertId})),nick,alertId,eventType,icon);
    }

    internal static bool IsSpecialDrop(string name)
    {
        string normalized=string.Concat(name.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark));
        normalized=System.Text.RegularExpressions.Regex.Replace(normalized.ToLowerInvariant(),"[^a-z0-9]+"," ").Trim();
        return System.Text.RegularExpressions.Regex.IsMatch(normalized,
            "^(?:aoe tm disk piece|(?:key|bicycle|shiny stone|mega stone|mega shiny stone|shiny egg|z move|elemental tm disk) fragment|sacrifice bone|osso (?:de|do) sacrificio|fragmento de (?:bicicleta|chave|mega shiny stone|mega stone|ovo shiny|shiny stone|z move|disco tm elemental)|(?:bronze|silver|gold|golden|platinum|diamond) boss token)$");
    }

    private void NotifyAlertMonitor(int accountId,string state,string detail)
    {
        if(closingApplication||IsDisposed||interfaceWebView.IsDisposed||interfaceWebView.CoreWebView2==null)return;
        interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {
            type="gpokefarm:alert-monitor-status",accountId,state,detail,source="sessao-eventos"
        }));
    }

    private void ReceiveOwnedItem(int accountId,JsonElement message)
    {
        string? Field(string name)=>message.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
        string? actor=Field("actorNick"),item=Field("item"),id=Field("eventId");
        if(Field("origin")!="battle"||actor==null||item==null||item.Length is <1 or >100||id==null||id.Length is <1 or >160||
            accountIdentities.Resolve(accountId,actor,false)!=accountId||!readyAccounts.Contains(accountId)||
            !message.TryGetProperty("quantity",out var q)||q.ValueKind!=JsonValueKind.Number||!q.TryGetInt32(out int quantity)||quantity is <1 or >1000000)return;
        int? itemId=message.TryGetProperty("itemId",out var itemIdValue)&&itemIdValue.ValueKind==JsonValueKind.Number&&itemIdValue.TryGetInt32(out int rawItemId)?rawItemId:null;
        if(!IsSpecialDrop(item)&&!(itemId.HasValue&&new[]{70000,70011,70012,70013,70014,70015,70017,70018,59194,40530}.Contains(itemId.Value)))return;
        string? icon=GameAlertToastHost.SafeItemIcon(Field("icon"));
        string eventId=$"item:{accountId}:{id}";
        var now=DateTime.UtcNow;
        foreach(var key in recentItemEvents.Where(p=>now-p.Value>TimeSpan.FromMinutes(2)).Select(p=>p.Key).ToArray())recentItemEvents.Remove(key);
        if(!recentItemEvents.TryAdd(eventId,now))return;
        interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new {
            type="gpokefarm:game-alert",accountId,eventId,eventType="item",item,quantity,itemId,icon,
            trainerNick=accountIdentities.GetName(accountId)??actor,title=$"Item obtido: {quantity}x {item}",
            source="sessao-propria",observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        }));
        ShowMinimizedOwnedAlert(accountId,eventId,"item",$"Item obtido: {quantity}x {item}",icon,accountIdentities.GetName(accountId)??actor);
    }

    private void ReceiveOwnedShiny(int sourceAccount,JsonElement message)
    {
        string? Field(string key)=>message.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
        string? kind=Field("kind"),actor=Field("actorNick"),origin=Field("origin");
        if(kind is not ("shiny-seen" or "shiny-captured") || actor==null || origin is not ("battle" or "announcement"))return;
        if(kind=="shiny-seen" && origin!="battle")return;
        int? owner=accountIdentities.Resolve(sourceAccount,actor,origin=="announcement");
        if(owner==null || !readyAccounts.Contains(owner.Value))return;
        // A sessão privada do dono é a fonte completa, inclusive em abas ocultas.
        // O anúncio público é redundante e não deve apagar outra captura próxima.
        if(origin=="announcement"&&gameEventAccounts.Contains(owner.Value))return;
        string pokemon=Field("pokemon") ?? "Pokemon shiny";
        if(pokemon.Length is <1 or >80)return;
        string? pokemonId=Field("pokemonId");
        string group=$"{owner}:{kind}:{pokemon.ToLowerInvariant()}";
        string? eventId=Field("eventId");
        string key=kind=="shiny-captured"&&pokemonId!=null?$"{owner}:capture:{pokemonId}":eventId!=null?$"{owner}:{eventId}":$"{group}:{pokemonId}";
        var now=DateTime.UtcNow;
        foreach(var old in recentShinyAlerts.Where(p=>now-p.Value>TimeSpan.FromMinutes(2)).Select(p=>p.Key).ToArray())recentShinyAlerts.Remove(old);
        foreach(var old in recentShinySources.Where(p=>now-p.Value.When>TimeSpan.FromMinutes(2)).Select(p=>p.Key).ToArray())recentShinySources.Remove(old);
        // Anuncio global e evento privado da mesma captura nao viram dois avisos.
        if(recentShinyAlerts.TryGetValue(key,out var last)&&now-last<TimeSpan.FromSeconds(30))return;
        if(recentShinySources.TryGetValue(group,out var previous)&&previous.Origin!=origin&&now-previous.When<TimeSpan.FromSeconds(15))return;
        recentShinyAlerts[key]=now;
        recentShinySources[group]=(origin,now);
        int? level=message.TryGetProperty("level",out var l)&&l.ValueKind==JsonValueKind.Number&&l.TryGetInt32(out int n)&&n>0?n:null;
        string nick=accountIdentities.GetName(owner.Value) ?? actor;
        interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            type="gpokefarm:game-alert",accountId=owner.Value,trainerNick=nick,eventId=$"shiny:{key}",
            eventType=kind,title=$"{(kind=="shiny-captured"?"Shiny Capturado":"Shiny Avistado")}: {pokemon}",
            pokemon,level,source="sessao-propria",observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        }));
        ShowMinimizedOwnedAlert(owner.Value,$"shiny:{key}",kind,$"{(kind=="shiny-captured"?"Shiny Capturado":"Shiny Avistado")}: {pokemon}",null,nick);
    }
}
