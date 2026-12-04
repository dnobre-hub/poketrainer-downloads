using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

// Shares the selected game's browser profile, while keeping its own WebView
// without native messaging, injected scripts or CAPTCHA automation.
internal sealed class InternalVotePanel : Panel
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(33, 23, 27) };

    internal InternalVotePanel(int accountId, string trainer)
    {
        BackColor = Color.FromArgb(67, 43, 33);
        Padding = new Padding(2);
        var header = new Panel { Dock = DockStyle.Top, Height = 43, BackColor = BackColor };
        var title = new Label { Text = $"Votar · {trainer} · Conta {accountId}", Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), ForeColor = Color.FromArgb(255, 225, 168), AutoEllipsis = true };
        var close = new Button { Text = "✕", AccessibleName = "Fechar votação", Dock = DockStyle.Right, Width = 43,
            FlatStyle = FlatStyle.Flat, BackColor = BackColor, ForeColor = Color.FromArgb(255, 225, 168), Cursor = Cursors.Hand };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Dispose();
        header.Controls.Add(title);
        header.Controls.Add(close);
        Controls.Add(browser);
        Controls.Add(header);
    }

    internal async Task<bool> NavigateAsync(CoreWebView2Environment environment, CoreWebView2Profile accountProfile, Uri destination)
    {
        try
        {
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = accountProfile.ProfileName;
            options.IsInPrivateModeEnabled = accountProfile.IsInPrivateModeEnabled;
            await browser.EnsureCoreWebView2Async(environment, options);
            if (IsDisposed || browser.IsDisposed) return false;
            var core = browser.CoreWebView2;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.NavigationStarting += (_, args) =>
            {
                if (PersonalVoteUrl.ValidateNavigation(args.Uri) == null) args.Cancel = true;
            };
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                var target = PersonalVoteUrl.ValidateNavigation(args.Uri);
                if (target != null) core.Navigate(target.AbsoluteUri);
            };
            core.DownloadStarting += (_, args) => args.Cancel = true;
            core.Navigate(destination.AbsoluteUri);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            return false;
        }
    }
}
