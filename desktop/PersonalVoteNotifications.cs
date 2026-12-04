using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private readonly Dictionary<string, string> personalVoteNotified = new(StringComparer.OrdinalIgnoreCase);
    private void NotifyPersonalVote(int id, string nick, JsonElement state)
    {
        if (!voteReminders.Enabled(nick) || !state.TryGetProperty("vote", out var vote) || vote.ValueKind != JsonValueKind.Object ||
            !vote.TryGetProperty("available", out var available) || available.ValueKind != JsonValueKind.True) return;
        string cycle = vote.TryGetProperty("total", out var total) && total.ValueKind == JsonValueKind.Number ? total.GetRawText() : "available";
        if (personalVoteNotified.GetValueOrDefault(nick) == cycle) return;
        personalVoteNotified[nick] = cycle;
        gameAlertToastHost ??= new GameAlertToastHost();
        gameAlertToastHost.Show(this, id, "Voto disponível. Clique para abrir; o CAPTCHA é manual.", () =>
        {
            if (closingApplication || IsDisposed || !voteReminders.Enabled(nick) ||
                !string.Equals(VerifiedPersonalNick(id), nick, StringComparison.OrdinalIgnoreCase)) return;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show(); Activate();
            interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "gpokefarm:focus-account", accountId = id }));
            _ = RunPersonalActionAsync(id, "vote", false);
        }, nick, "personal-vote:" + nick.ToLowerInvariant() + ":" + cycle, "vote-ready");
    }
}
