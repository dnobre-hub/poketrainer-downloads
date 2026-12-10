using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

// The hub and game accounts are created only after Start.
internal sealed class TrainerLauncherForm : Form
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(23, 15, 18) };

    public TrainerLauncherForm()
    {
        Text = "POKETRAINER — Bem-vindo";
        Icon = WindowBrand.Hub();
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(860, 600);
        MinimumSize = new Size(740, 560);
        MaximizeBox = false;
        BackColor = browser.DefaultBackgroundColor;
        WindowTheme.Apply(this);
        Controls.Add(browser);
        Shown += async (_, _) =>
        {
            try
            {
                string ui = Path.Combine(AppContext.BaseDirectory, "ui");
                if (!File.Exists(Path.Combine(ui, "index.html"))) throw new FileNotFoundException("Interface do aplicativo ausente.");
                string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "G_Pokefarm", "UIProfile");
                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile,
                    options: new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });
                if (IsDisposed) return;
                await browser.EnsureCoreWebView2Async(environment);
                var core = browser.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.SetVirtualHostNameToFolderMapping("app.gpokefarm.test", ui, CoreWebView2HostResourceAccessKind.DenyCors);
                core.NavigationStarting += (_, e) =>
                {
                    if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "app.gpokefarm.test") e.Cancel = true;
                };
                core.NewWindowRequested += (_, e) => e.Handled = true;
                core.WebMessageReceived += (_, e) =>
                {
                    if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "app.gpokefarm.test") return;
                    try
                    {
                        using var message = JsonDocument.Parse(e.WebMessageAsJson);
                        if (message.RootElement.TryGetProperty("type", out var type) && type.GetString() == "gpokefarm:launcher-start")
                        {
                            DialogResult = DialogResult.OK;
                            Close();
                        }
                    }
                    catch (JsonException) { }
                };
                core.Navigate("https://app.gpokefarm.test/index.html?view=welcome");
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                MessageBox.Show(this, "Não foi possível abrir a tela inicial.\n\n" + ex.Message, "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        };
    }
}
