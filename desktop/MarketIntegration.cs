using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly Dictionary<int,string> pendingMarketReads=new();
    private static readonly Lazy<string> MarketReaderScript=new(()=>
    {
        using var stream=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.MarketReader.js")
            ?? throw new InvalidOperationException("Leitor do mercado ausente.");
        using var reader=new StreamReader(stream);return reader.ReadToEnd();
    });
    private async Task ReadMarketAsync(int accountId,string requestId,JsonElement message)
    {
        void Error(string error)=>PostHuntMessage(new{type="gpokefarm:market-snapshot",accountId,requestId,error});
        if(pendingMarketReads.ContainsKey(accountId)){Error("Aguarde a leitura desta conta terminar.");return;}
        if(!pokemonBrowsers.TryGetValue(accountId,out var browser)||browser.IsDisposed||browser.CoreWebView2==null||
            browser.Source?.Scheme!="https"||browser.Source.Host is not("pokeidle.io" or "www.pokeidle.io"))
        {Error("Abra e conecte a conta do jogo primeiro.");return;}
        string query=message.TryGetProperty("query",out var q)&&q.ValueKind==JsonValueKind.String?(q.GetString()??""):"";
        if(query.Length>80){Error("Busca muito longa.");return;}
        int page=message.TryGetProperty("page",out var p)&&p.TryGetInt32(out int n)?Math.Clamp(n,0,40):0;
        pendingMarketReads[accountId]=requestId;
        _=ExpireMarketReadAsync(accountId,requestId);
        try
        {
            var available=await browser.CoreWebView2.ExecuteScriptAsync("!!window.__spkHunt?.readMarket && !!window.__spkMarket");
            if(available!="true"){pendingMarketReads.Remove(accountId);Error("Recarregue o jogo uma vez para ativar o novo leitor do Mercado.");return;}
            await browser.CoreWebView2.ExecuteScriptAsync("window.__spkHunt.readMarket("+JsonSerializer.Serialize(requestId)+","+JsonSerializer.Serialize(new{query,page})+");void 0;");
        }
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {pendingMarketReads.Remove(accountId);Error("O jogo esta navegando. Tente novamente.");}
    }
    private async Task ExpireMarketReadAsync(int accountId,string requestId)
    {
        await Task.Delay(120000);
        if(!closingApplication&&!IsDisposed&&pendingMarketReads.TryGetValue(accountId,out var pending)&&pending==requestId)
        {
            pendingMarketReads.Remove(accountId);
            PostHuntMessage(new{type="gpokefarm:market-snapshot",accountId,requestId,error="A leitura excedeu o tempo. Tente novamente."});
        }
    }
    private async Task CancelMarketReadAsync(int accountId,string requestId)
    {
        if(!pendingMarketReads.TryGetValue(accountId,out var pending)||pending!=requestId||
            !pokemonBrowsers.TryGetValue(accountId,out var browser)||browser.IsDisposed||browser.CoreWebView2==null)return;
        try{await browser.CoreWebView2.ExecuteScriptAsync("window.__spkMarket?.cancel("+JsonSerializer.Serialize(requestId)+");void 0;");}
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
    private void ReceiveMarketSnapshot(int accountId,JsonElement message)
    {
        if(!message.TryGetProperty("requestId",out var id)||id.ValueKind!=JsonValueKind.String||
            !pendingMarketReads.TryGetValue(accountId,out var expected)||id.GetString()!=expected)return;
        bool progress=message.TryGetProperty("progress",out var pr)&&pr.ValueKind==JsonValueKind.True;
        if(progress)
        {
            int pages=message.TryGetProperty("pages",out var p)&&p.TryGetInt32(out int n)?Math.Clamp(n,0,15):0;
            int rows=message.TryGetProperty("rows",out var r)&&r.TryGetInt32(out int count)?Math.Clamp(count,0,5000):0;
            PostHuntMessage(new{type="gpokefarm:market-snapshot",accountId,requestId=expected,progress=true,pages,rows});return;
        }
        pendingMarketReads.Remove(accountId);
        string? error=message.TryGetProperty("error",out var e)&&e.ValueKind==JsonValueKind.String?e.GetString():null;
        JsonElement? snapshot=message.TryGetProperty("snapshot",out var s)&&s.ValueKind==JsonValueKind.Object&&s.GetRawText().Length<=4000000?s.Clone():null;
        if(snapshot==null&&error==null)error="Leitura ausente ou grande demais.";
        PostHuntMessage(new{type="gpokefarm:market-snapshot",accountId,requestId=expected,error,snapshot});
    }
}
