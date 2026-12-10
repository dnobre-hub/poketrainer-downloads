using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SUPER_POKEIDLE;

// Janela TEMPORÁRIA para validar a primeira sessão real antes de
// posicionarmos os navegadores sobre o layout React do G_POKEFARM.
public sealed class PokemonBrowserForm : Form
{
    private readonly int accountId;
    private readonly WebView2 browser;
    private readonly Label status;

    public PokemonBrowserForm(int accountId = 1)
    {
        if (accountId < 1 || accountId > 4)
            throw new ArgumentOutOfRangeException(nameof(accountId));

        this.accountId = accountId;
        Text = $"POKETRAINER — Conta {accountId} (teste)";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1180, 780);
        MinimumSize = new Size(800, 550);
        BackColor = Color.FromArgb(23, 19, 16);

        var toolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = Color.FromArgb(36, 30, 26)
        };

        status = new Label
        {
            Text = "Carregando jogo...",
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 12, 0, 0),
            AutoEllipsis = true
        };

        var refresh = new Button
        {
            Text = "Recarregar",
            Dock = DockStyle.Right,
            Width = 120,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            BackColor = Color.FromArgb(84, 76, 70)
        };
        refresh.FlatAppearance.BorderSize = 0;
        toolbar.Controls.Add(status);
        toolbar.Controls.Add(refresh);

        browser = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.FromArgb(23, 19, 16)
        };
        Controls.Add(browser);
        Controls.Add(toolbar);

        refresh.Click += (_, _) => browser.CoreWebView2?.Reload();
        Shown += async (_, _) => await InitializeGameAsync();
    }

    private async Task InitializeGameAsync()
    {
        try
        {
            // Mesmo diretório-base do ShellForm, mas cada conta usa um
            // perfil do Edge separado, com cookies e login próprios.
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "G_Pokefarm", "UIProfile");
            Directory.CreateDirectory(userDataFolder);

            var environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: userDataFolder,
                options: new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = $"Pokemon_{accountId}";
            options.IsInPrivateModeEnabled = false;

            await browser.EnsureCoreWebView2Async(environment, options);
            browser.CoreWebView2.NavigationCompleted += (_, e) =>
            {
                status.Text = e.IsSuccess
                    ? $"Conta {accountId} — site aberto"
                    : $"Erro ao navegar: {e.WebErrorStatus}";
            };

            // Endereço do PokeIdle indicado pela página pública do jogo.
            browser.CoreWebView2.Navigate("https://pokeidle.io/");
        }
        catch (Exception ex)
        {
            status.Text = "Não foi possível abrir o PokéIdle.";
            MessageBox.Show(ex.Message, "POKETRAINER — WebView2",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
