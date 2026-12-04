namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private InternalVotePanel? internalVotePanel;
    private int internalVoteAccount;
    private string? internalVoteTrainer;

    private async Task<bool> OpenPersonalVoteAsync(int accountId, string trainer, string url)
    {
        var destination = PersonalVoteUrl.Validate(url);
        if (destination == null || closingApplication || IsDisposed || !IsGameReady(accountId, out var game) ||
            !string.Equals(VerifiedPersonalNick(accountId), trainer, StringComparison.OrdinalIgnoreCase)) return false;
        var gameCore = game!.CoreWebView2;
        internalVotePanel?.Dispose();
        var panel = new InternalVotePanel(accountId, trainer);
        internalVotePanel = panel;
        internalVoteAccount = accountId;
        internalVoteTrainer = trainer;
        Controls.Add(panel);
        PositionInternalVote();
        bool opened = await panel.NavigateAsync(gameCore.Environment, gameCore.Profile, destination);
        if (!opened || closingApplication || !string.Equals(VerifiedPersonalNick(accountId), trainer, StringComparison.OrdinalIgnoreCase))
        {
            panel.Dispose();
            return false;
        }
        PositionInternalVote();
        return !panel.IsDisposed;
    }

    private void PositionInternalVote()
    {
        var panel = internalVotePanel;
        if (panel == null || panel.IsDisposed) return;
        if (!string.Equals(VerifiedPersonalNick(internalVoteAccount), internalVoteTrainer, StringComparison.OrdinalIgnoreCase))
        {
            panel.Dispose();
            return;
        }
        if (!pokemonBrowsers.TryGetValue(internalVoteAccount, out var game) || !game.Visible)
        {
            panel.Visible = false;
            return;
        }
        var area = Rectangle.Intersect(ClientRectangle, game.Bounds);
        int width = Math.Min(1000, Math.Max(0, area.Width - 24));
        int height = Math.Min(850, Math.Max(0, area.Height - 24));
        panel.Bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
        panel.Visible = width > 120 && height > 100;
        panel.BringToFront();
    }
}
