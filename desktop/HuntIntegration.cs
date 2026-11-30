using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly Dictionary<int, HashSet<string>> pendingHuntReads = new();
    private readonly Dictionary<int, string> pendingHuntTravels = new();
    private void PostHuntMessage(object value)
    {
        if (closingApplication || IsDisposed) return;
        string json = JsonSerializer.Serialize(value);
        interfaceWebView.CoreWebView2?.PostWebMessageAsJson(json);
        liveManagerWebView?.CoreWebView2?.PostWebMessageAsJson(json);
    }
    private static readonly Lazy<string> HuntReaderScript = new(() =>
    {
        using var resource = typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.HuntReader.js")
            ?? throw new InvalidOperationException("Leitor de hunt ausente na compilacao.");
        using var reader = new StreamReader(resource);
        return reader.ReadToEnd();
    });

    private async Task ReadHuntAsync(int accountId, string requestId, string? evolutionName = null)
    {
        void Error(string text)
        {
            if (pendingHuntReads.TryGetValue(accountId,out var active)) active.Remove(requestId);
            PostHuntMessage(new { type = "gpokefarm:hunt-snapshot", accountId, requestId, error = text });
        }
        if (!pokemonBrowsers.TryGetValue(accountId, out var browser) || browser.IsDisposed || browser.CoreWebView2 == null ||
            browser.Source?.Scheme != "https" || browser.Source.Host is not ("pokeidle.io" or "www.pokeidle.io"))
        { Error("Abra o jogo desta conta e entre antes de ler os dados."); return; }
        if (!pendingHuntReads.TryGetValue(accountId,out var pending))
            pendingHuntReads[accountId] = pending = new HashSet<string>();
        if (pending.Count >= 8) { Error("Muitas leituras simultâneas. Aguarde e tente novamente."); return; }
        pending.Add(requestId);
        _ = ExpireHuntReadAsync(accountId,requestId);
        try
        {
            string available = await browser.CoreWebView2.ExecuteScriptAsync("!!window.__spkHunt");
            if (available != "true") { Error("Recarregue o jogo para ativar o leitor de hunt."); return; }
            await browser.CoreWebView2.ExecuteScriptAsync("window.__spkHunt.read(" + JsonSerializer.Serialize(requestId) + "," + JsonSerializer.Serialize(new {name=evolutionName}) + ");void 0;");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        { Error("O jogo esta navegando. Aguarde e tente novamente."); }
    }

    private async Task ReadPublicEvolutionAsync(string requestId, string name)
    {
        var candidate=accountSlots.Keys.Concat(pokemonBrowsers.Keys).Distinct().FirstOrDefault(id=>pokemonBrowsers.TryGetValue(id,out var browser)&&!browser.IsDisposed&&browser.CoreWebView2!=null&&browser.Source?.Scheme=="https"&&browser.Source.Host is "pokeidle.io" or "www.pokeidle.io");
        if(candidate==0){PostHuntMessage(new {type="gpokefarm:hunt-snapshot",requestId,error="Abra uma aba do jogo no hub para consultar o catalogo publico. Nao e necessario selecionar uma conta no EVO."});return;}
        await ReadHuntAsync(candidate,requestId,name);
    }

    private async Task ExpireHuntReadAsync(int accountId,string requestId)
    {
        await Task.Delay(45000);
        if (!closingApplication && !IsDisposed && pendingHuntReads.TryGetValue(accountId,out var pending))
            pending.Remove(requestId);
    }

    private async Task OpenHuntPokemonAsync(int accountId, string pokemonId)
    {
        bool success = false;
        string error = "Abra a equipe, Depot ou Colecao no jogo para carregar a ficha deste Pokemon.";
        if (pokemonBrowsers.TryGetValue(accountId, out var browser) && !browser.IsDisposed &&
            browser.CoreWebView2 != null && browser.Source?.Scheme == "https" &&
            browser.Source.Host is "pokeidle.io" or "www.pokeidle.io")
        {
            try
            {
                string script = "(() => { const id = " + JsonSerializer.Serialize(pokemonId) + ";" +
                    "const row = [...document.querySelectorAll('.poke-linha[data-id]')].find(r => r.dataset.id === id);" +
                    "const button = row?.querySelector('button.pl-ficha');" +
                    "if (!button || button.disabled) return false; button.click(); return true; })();";
                success = await browser.CoreWebView2.ExecuteScriptAsync(script) == "true";
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            { error = "O jogo esta carregando. Aguarde e tente novamente."; }
        }
        if (!closingApplication && !IsDisposed)
            PostHuntMessage(new
            { type = "gpokefarm:hunt-opened", accountId, pokemonId, success, error = success ? null : error });
    }

    private async Task SelectHuntAsync(int accountId, string slug, string requestId)
    {
        void Error(string error) => PostHuntMessage(new { type="gpokefarm:hunt-travel", accountId, slug, requestId, success=false, error });
        if (!pokemonBrowsers.TryGetValue(accountId,out var browser) || browser.IsDisposed || browser.CoreWebView2 == null ||
            browser.Source?.Scheme != "https" || browser.Source.Host is not ("pokeidle.io" or "www.pokeidle.io"))
        { Error("Abra e conecte o jogo desta conta primeiro."); return; }
        if (pendingHuntTravels.ContainsKey(accountId)) { Error("Aguarde a viagem anterior desta conta."); return; }
        pendingHuntTravels[accountId] = requestId;
        _ = ExpireHuntTravelAsync(accountId,requestId);
        try
        {
            if (await browser.CoreWebView2.ExecuteScriptAsync("!!window.__spkHunt?.goToHunt") != "true")
            { pendingHuntTravels.Remove(accountId); Error("Recarregue o jogo para ativar o botão de hunt."); return; }
            await browser.CoreWebView2.ExecuteScriptAsync("window.__spkHunt.goToHunt(" +
                JsonSerializer.Serialize(slug) + "," + JsonSerializer.Serialize(requestId) + ");void 0;");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        { pendingHuntTravels.Remove(accountId); Error("A conexão do jogo mudou. Tente novamente."); }
    }

    private void ReceiveHuntTravel(int accountId, JsonElement message)
    {
        if (!message.TryGetProperty("requestId",out var id) || id.ValueKind != JsonValueKind.String ||
            !pendingHuntTravels.TryGetValue(accountId,out var expected) || id.GetString()!=expected) return;
        pendingHuntTravels.Remove(accountId);
        bool success=message.TryGetProperty("success",out var value) && value.ValueKind==JsonValueKind.True;
        string? error=message.TryGetProperty("error",out var e) && e.ValueKind==JsonValueKind.String ? e.GetString() : null;
        PostHuntMessage(new {type="gpokefarm:hunt-travel",accountId,requestId=expected,success,error});
    }

    private async Task ExpireHuntTravelAsync(int accountId,string requestId)
    {
        await Task.Delay(30000);
        if (!closingApplication && !IsDisposed && pendingHuntTravels.TryGetValue(accountId,out var pending) && pending == requestId)
            pendingHuntTravels.Remove(accountId);
    }

    private void ReceiveHuntSnapshot(int accountId, JsonElement message)
    {
        if (!message.TryGetProperty("requestId", out var id) || id.ValueKind != JsonValueKind.String ||
            !pendingHuntReads.TryGetValue(accountId, out var pending) || !pending.Remove(id.GetString() ?? "")) return;
        string? error = message.TryGetProperty("error", out var errorEl) && errorEl.ValueKind == JsonValueKind.String
            ? errorEl.GetString() : null;
        JsonElement? snapshot = message.TryGetProperty("snapshot", out var data) && data.ValueKind == JsonValueKind.Object
            && data.GetRawText().Length <= 8000000 ? data.Clone() : null;
        if (snapshot == null && error == null) error = "Leitura ausente ou grande demais. Nenhum dado foi aplicado.";
        PostHuntMessage(new
        { type = "gpokefarm:hunt-snapshot", accountId, requestId = id.GetString(), snapshot, error });
    }
}
