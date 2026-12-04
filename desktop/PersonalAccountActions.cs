using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly PersonalToolsPreferences personalTools = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "G_Pokefarm", "personal-account-tools.json"));
    private readonly PersonalToolsPreferences voteReminders = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "G_Pokefarm", "personal-vote-reminders.json"), defaultEnabled: true);
    private readonly Dictionary<int, JsonElement> personalToolStates = new();
    private readonly Dictionary<int, Guid> personalRestoreRequests = new();
    private static readonly Lazy<string> PersonalToolsScript = new(() =>
    {
        using var stream = typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.PersonalAccountTools.js")
            ?? throw new InvalidOperationException("Controles pessoais indisponiveis.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
    private string? VerifiedPersonalNick(int id)
    {
        string? nick = accountIdentities.GetName(id);
        return nick != null && accountIdentities.Resolve(id, nick, false) == id ? nick : null;
    }
    private void PublishPersonalTools(int id, string? detail = null, bool? success = null)
    {
        string? nick = VerifiedPersonalNick(id);
        PostHuntMessage(new
        {
            type = "gpokefarm:single-tools-state", accountId = id, ready = nick != null,
            savedPvp = nick != null && personalTools.Enabled(nick),
            voteReminder = nick != null && voteReminders.Enabled(nick),
            state = nick != null && personalToolStates.TryGetValue(id, out var state) ? state : (JsonElement?)null,
            detail, success
        });
    }
    private void ResetPersonalTools(int id)
    {
        personalRestoreRequests.Remove(id);
        personalToolStates.Remove(id);
        PublishPersonalTools(id);
    }
    private void ReceivePersonalTools(int id, JsonElement message)
    {
        if (message.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.Object && state.GetRawText().Length < 1000 &&
            state.TryGetProperty("nick", out var nick) && nick.ValueKind == JsonValueKind.String &&
            string.Equals(nick.GetString(), VerifiedPersonalNick(id), StringComparison.OrdinalIgnoreCase))
        {
            personalToolStates[id] = state.Clone();
            NotifyPersonalVote(id, nick.GetString()!, state);
            PublishPersonalTools(id);
        }
    }
    private async Task<JsonElement> ExecutePersonalActionAsync(int id, string action, bool enabled, string nick)
    {
        if (!IsGameReady(id, out var browser)) return JsonSerializer.SerializeToElement(new { success = false, retryable = true, detail = "Aguarde o jogo carregar." });
        string requestId = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var core = browser!.CoreWebView2;
        void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            if (!Uri.TryCreate(args.Source, UriKind.Absolute, out var source) || source.Scheme != "https" || source.Host is not ("pokeidle.io" or "www.pokeidle.io")) return;
            try
            {
                using var document = JsonDocument.Parse(args.WebMessageAsJson);
                var data = document.RootElement;
                if (data.TryGetProperty("type", out var type) && type.GetString() == "spk:personal-action-result" &&
                    data.TryGetProperty("requestId", out var key) && key.GetString() == requestId &&
                    data.TryGetProperty("result", out var result) && result.GetRawText().Length < 2000)
                    completion.TrySetResult(result.Clone());
            }
            catch (JsonException) { }
        }
        core.WebMessageReceived += Receive;
        try
        {
            string call = action == "vote" ? "vote(" + JsonSerializer.Serialize(nick) + ")"
                : action == "pass" ? "openPass(" + JsonSerializer.Serialize(nick) + ")"
                : "setPvp(" + (enabled ? "true" : "false") + "," + JsonSerializer.Serialize(nick) + ")";
            string script = "(async()=>{let result;try{result=await window.__spkPersonalTools?." + call +
                ";}catch{result={success:false,detail:'Nao foi possivel aplicar a acao no jogo.'};}" +
                "window.chrome.webview.postMessage({type:'spk:personal-action-result',requestId:" + JsonSerializer.Serialize(requestId) +
                ",result:result||{success:false,retryable:true,detail:'Aguarde o jogo carregar.'}})})();void 0;";
            await core.ExecuteScriptAsync(script);
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(9));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or TimeoutException)
        {
            return JsonSerializer.SerializeToElement(new { success = false, detail = "O jogo nao confirmou a acao. Tente novamente." });
        }
        finally { core.WebMessageReceived -= Receive; }
    }
    private async Task RunPersonalActionAsync(int id, string action, bool enabled)
    {
        if (action == "pvp") personalRestoreRequests.Remove(id);
        string? nick = VerifiedPersonalNick(id);
        if (nick == null) { PublishPersonalTools(id, "Entre nesta conta do jogo primeiro.", false); return; }
        if (action == "vote-reminder")
        {
            bool saved = voteReminders.Save(nick, enabled);
            PublishPersonalTools(id, saved ? enabled ? "Avisos de voto ativados para este treinador." : "Avisos de voto desativados para este treinador." : "Nao foi possivel salvar os avisos.", saved);
            return;
        }
        var result = await ExecutePersonalActionAsync(id, action, enabled, nick);
        if (!string.Equals(VerifiedPersonalNick(id), nick, StringComparison.OrdinalIgnoreCase)) return;
        bool success = result.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True;
        string detail = result.TryGetProperty("detail", out var text) ? text.GetString() ?? "" : "";
        if (success && action == "pvp" && !personalTools.Save(nick, enabled)) detail += " A preferencia nao foi salva neste computador.";
        ReceivePersonalTools(id, result);
        if (success && action == "vote" && result.TryGetProperty("url", out var link) && link.ValueKind == JsonValueKind.String)
        {
            if (!await OpenPersonalVoteAsync(id, nick, link.GetString()!)) { success = false; detail = "Nao foi possivel abrir a votacao no hub. Tente novamente."; }
            else
            {
                detail = "Votacao aberta dentro do hub. Resolva o CAPTCHA e conclua o voto; aguardando confirmacao do jogo.";
                if (IsGameReady(id, out var browser))
                    try { await browser!.CoreWebView2.ExecuteScriptAsync("window.__spkPersonalTools?.markVoteOpened(" + JsonSerializer.Serialize(nick) + ");void 0;"); }
                    catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
            }
        }
        PublishPersonalTools(id, detail, success);
    }
    private async Task ReadPersonalToolsAsync(int id)
    {
        if (!IsGameReady(id, out var browser)) { PublishPersonalTools(id); return; }
        try
        {
            string json = await browser!.CoreWebView2.ExecuteScriptAsync("({state:window.__spkPersonalTools?.state()})");
            using var document = JsonDocument.Parse(json);
            ReceivePersonalTools(id, document.RootElement);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or JsonException) { }
        PublishPersonalTools(id);
    }
    private async Task RestorePersonalToolsAsync(int id)
    {
        string? nick = VerifiedPersonalNick(id);
        PublishPersonalTools(id);
        if (nick == null || !personalTools.Enabled(nick)) return;
        Guid request = Guid.NewGuid();
        personalRestoreRequests[id] = request;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            await Task.Delay(700);
            if (closingApplication || IsDisposed || personalRestoreRequests.GetValueOrDefault(id) != request ||
                !string.Equals(VerifiedPersonalNick(id), nick, StringComparison.OrdinalIgnoreCase)) return;
            var result = await ExecutePersonalActionAsync(id, "pvp", true, nick);
            if (personalRestoreRequests.GetValueOrDefault(id) != request || !string.Equals(VerifiedPersonalNick(id), nick, StringComparison.OrdinalIgnoreCase)) return;
            bool success = result.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True;
            if (!success && result.TryGetProperty("retryable", out var retry) && retry.ValueKind == JsonValueKind.True && attempt < 5) continue;
            ReceivePersonalTools(id, result);
            PublishPersonalTools(id, result.TryGetProperty("detail", out var text) ? text.GetString() : null, success);
            return;
        }
    }
}
