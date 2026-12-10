using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace G_Pokefarm;

public partial class Form1 : Form
{
    private const int MaxAccounts = 4;
    private readonly Color Orange = Color.FromArgb(22, 126, 249);
    private readonly Color Red = Color.FromArgb(236, 67, 67);
    private bool dark = true;
    private bool onHome = true;
    private bool pulse = true;
    private int nextId = 1;
    private int activeId = -1;
    private string sideSection = "Shinies & Drops";
    private string filter = "Todas";
    private readonly List<GameAccount> accounts = new();
    private readonly System.Windows.Forms.Timer animation = new() { Interval = 850 };

    private Panel header = null!, tabsBar = null!, pages = null!, homePage = null!, livePage = null!;
    private Panel gameArea = null!, gameColumn = null!, rightSidebar = null!, monitorShell = null!, filterHolder = null!;
    private FlowLayoutPanel tabs = null!, sideContent = null!;
    private Button homeButton = null!, liveButton = null!, themeButton = null!, addButton = null!;
    private Label redDot = null!, pageCount = null!;
    private ComboBox filterCombo = null!;
    private readonly List<Button> sideButtons = new();

    private Color BackgroundColor => dark ? Color.FromArgb(15, 17, 21) : Color.FromArgb(243, 245, 249);
    private Color PanelColor => dark ? Color.FromArgb(23, 26, 33) : Color.White;
    private Color SurfaceColor => dark ? Color.FromArgb(31, 35, 44) : Color.FromArgb(229, 233, 240);
    private Color SurfaceColor2 => dark ? Color.FromArgb(19, 22, 28) : Color.FromArgb(242, 244, 248);
    private Color ForegroundColor => dark ? Color.FromArgb(246, 247, 250) : Color.FromArgb(27, 31, 38);
    private Color MutedColor => dark ? Color.FromArgb(166, 173, 185) : Color.FromArgb(97, 104, 114);
    private Color DividerColor => dark ? Color.FromArgb(52, 58, 72) : Color.FromArgb(218, 223, 230);

    private sealed class GameAccount
    {
        public int Id { get; init; }
        public string Name { get; set; } = "";
        public WebView2 Browser { get; init; } = null!;
        public Panel TabSurface { get; init; } = null!;
        public Button TabButton { get; init; } = null!;
        public Button CloseButton { get; init; } = null!;
    }

    private sealed record DemoEvent(int Account, string Title, string Description, string Status, string Time);
    private readonly DemoEvent[] examples =
    {
        new(1, "✨ Charizard Shiny", "Encontrado; escapou da captura", "Escapou", "16:42"),
        new(2, "🎁 Bronze Boss Token", "+1 item obtido", "Obtido", "16:38"),
        new(3, "✨ Pikachu Shiny", "Capturado com sucesso", "Capturado", "16:25"),
        new(4, "🎁 Rare Candy", "+2 itens obtidos", "Obtido", "16:12"),
        new(1, "🎁 Bronze Boss Token", "+1 item obtido", "Obtido", "15:58")
    };

    public Form1()
    {
        InitializeComponent();
        Text = "POKETRAINER";
        Size = new Size(1510, 900);
        MinimumSize = new Size(1090, 670);
        StartPosition = FormStartPosition.CenterScreen;
        Font = TrainerTypography.Create(10);
        Controls.Clear();
        BuildLayout();
        AddAccount();
        animation.Tick += (_, _) => { pulse = !pulse; redDot.ForeColor = pulse ? Red : Color.FromArgb(105, 35, 35); };
        animation.Start();
    }

    private static void Round(Control control, int radius)
    {
        if (control.Width < 3 || control.Height < 3) return;
        int r = Math.Min(radius, Math.Min(control.Width, control.Height) / 2);
        using var path = new GraphicsPath();
        int d = r * 2;
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        var old = control.Region;
        control.Region = new Region(path);
        old?.Dispose();
    }

    private T Rounded<T>(T control, int radius = 12) where T : Control
    {
        control.Resize += (_, _) => Round(control, radius);
        Round(control, radius);
        return control;
    }

    private Label TextLabel(string value, int size = 10, bool bold = false, Color? color = null)
        => new() { Text = value, AutoSize = true, ForeColor = color ?? ForegroundColor,
            Font = TrainerTypography.Create(size, bold ? FontStyle.Bold : FontStyle.Regular), BackColor = Color.Transparent };

    private Button Btn(string value, int width = 110)
    {
        var button = Rounded(new Button
        {
            Text = value, Width = width, Height = 36, FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor, ForeColor = ForegroundColor,
            Font = TrainerTypography.Create(9, FontStyle.Regular), Cursor = Cursors.Hand,
            Margin = new Padding(3), UseVisualStyleBackColor = false
        }, 17);
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private Panel Card(int radius = 18, Color? bg = null)
        => Rounded(new Panel { BackColor = bg ?? PanelColor, Padding = new Padding(12) }, radius);

    private Panel Separator(bool vertical, int size = 1)
        => new() { BackColor = DividerColor, Width = vertical ? size : 0, Height = vertical ? 0 : size,
            Dock = vertical ? DockStyle.Left : DockStyle.Top, Margin = Padding.Empty };

    private void BuildLayout()
    {
        BackColor = BackgroundColor;
        header = new Panel { Dock = DockStyle.Top, Height = 55, BackColor = PanelColor, Padding = new Padding(12, 8, 12, 7) };
        tabsBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = BackgroundColor, Padding = new Padding(8, 7, 8, 4) };
        pages = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor };
        Controls.Add(pages);
        Controls.Add(header);

        homeButton = Btn("⌂  Início", 130);
        homeButton.Location = new Point(12, 9);
        homeButton.Click += (_, _) => ShowPage(true);
        liveButton = Btn("     Live Manager", 165);
        liveButton.Location = new Point(150, 9);
        liveButton.Click += (_, _) => ShowPage(false);
        redDot = TextLabel("●", 12, true, Red);
        redDot.Location = new Point(161, 16);
        themeButton = Btn("☾  Dark Mode", 132);
        themeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        themeButton.Location = new Point(1300, 9);
        themeButton.Click += (_, _) => { dark = !dark; ApplyTheme(); };
        header.Controls.AddRange(new Control[] { homeButton, liveButton, redDot, themeButton });
        redDot.BringToFront();
        header.Resize += (_, _) => themeButton.Left = header.ClientSize.Width - themeButton.Width - 15;

        tabs = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight, BackColor = BackgroundColor, Padding = new Padding(5, 0, 0, 0) };
        tabsBar.Controls.Add(tabs);
        addButton = Btn("+ Nova conta", 122);
        addButton.BackColor = Color.FromArgb(33, 66, 105);
        addButton.ForeColor = Color.White;
        addButton.Margin = new Padding(4, 2, 0, 0);
        addButton.Click += (_, _) => AddAccount();
        pageCount = TextLabel("0/4 contas", 9, false, MutedColor);
        pageCount.Margin = new Padding(12, 12, 0, 0);

        homePage = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor };
        gameColumn = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor };
        gameArea = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor, Padding = new Padding(8, 6, 4, 8) };
        gameColumn.Controls.Add(gameArea);
        gameColumn.Controls.Add(tabsBar);
        rightSidebar = Card(20, PanelColor);
        rightSidebar.Dock = DockStyle.Right;
        rightSidebar.Width = 340;
        rightSidebar.Margin = new Padding(6);
        rightSidebar.Padding = new Padding(10, 0, 10, 10);
        homePage.Controls.Add(gameColumn);
        homePage.Controls.Add(rightSidebar);
        BuildRightPanel();

        livePage = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor, Padding = new Padding(26) };
        var liveHeading = TextLabel("Live Manager", 22, true, Orange);
        liveHeading.Location = new Point(26, 25);
        var liveDesc = TextLabel("Canais Twitch e Kick — conexão e atualização em uma próxima etapa.", 11, false, MutedColor);
        liveDesc.Location = new Point(28, 83);
        livePage.Controls.AddRange(new Control[] { liveHeading, liveDesc });

        pages.Controls.Add(homePage);
        pages.Controls.Add(livePage);
        ShowPage(true);
    }

    private void BuildRightPanel()
    {
        rightSidebar.Controls.Clear();

        var topWrap = Card(16, SurfaceColor2);
        topWrap.Dock = DockStyle.Top;
        topWrap.Height = 148;
        topWrap.Padding = new Padding(10, 7, 10, 7);

        var title = TextLabel("CENTRAL DE MONITORAMENTO", 9, true, Orange);
        title.Dock = DockStyle.Top;
        title.Height = 22;
        title.AutoSize = false;

        var monitorNote = TextLabel("dados locais • integração pendente", 8, false, MutedColor);
        monitorNote.Dock = DockStyle.Top;
        monitorNote.Height = 18;
        monitorNote.AutoSize = false;

        monitorShell = Rounded(new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = SurfaceColor,
            Padding = new Padding(0),
            Margin = Padding.Empty
        }, 11);

        var btnStreams = CreateSegmentButton("Streams", 94);
        var btnGold = CreateSegmentButton("Gold & XP", 98);
        var btnShiny = CreateSegmentButton("Shinies & Drops", 118);

        btnShiny.Click += (_, _) => { sideSection = "Shinies & Drops"; UpdateSideButtons(); RefreshSideContent(); };
        btnGold.Click += (_, _) => { sideSection = "Gold & XP"; UpdateSideButtons(); RefreshSideContent(); };
        btnStreams.Click += (_, _) => { sideSection = "Streams"; UpdateSideButtons(); RefreshSideContent(); };

        sideButtons.Clear();
        sideButtons.Add(btnShiny);
        sideButtons.Add(btnGold);
        sideButtons.Add(btnStreams);

        monitorShell.Controls.Add(btnStreams);
        monitorShell.Controls.Add(Separator(true));
        monitorShell.Controls.Add(btnGold);
        monitorShell.Controls.Add(Separator(true));
        monitorShell.Controls.Add(btnShiny);

        filterHolder = new Panel { Dock = DockStyle.Top, Height = 51, BackColor = SurfaceColor2, Padding = new Padding(0, 5, 0, 0) };
        var filterLabel = TextLabel("Visualizar dados", 8, true, MutedColor);
        filterLabel.Location = new Point(2, 0);
        filterCombo = new ComboBox
        {
            Left = 0,
            Top = 19,
            Width = 294,
            Height = 30,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = ForegroundColor,
            Font = TrainerTypography.Create(9)
        };
        filterCombo.Items.AddRange(new object[] { "Todas", "Conta 1", "Conta 2", "Conta 3", "Conta 4" });
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += (_, _) => { filter = filterCombo.SelectedItem?.ToString() ?? "Todas"; RefreshSideContent(); };
        filterHolder.Controls.Add(filterLabel);
        filterHolder.Controls.Add(filterCombo);

        topWrap.Controls.Add(filterHolder);
        topWrap.Controls.Add(monitorShell);
        topWrap.Controls.Add(monitorNote);
        topWrap.Controls.Add(title);

        sideContent = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = PanelColor,
            Padding = new Padding(0, 5, 3, 0)
        };
        sideContent.SizeChanged += (_, _) => ResizeSideCards();

        rightSidebar.Controls.Add(sideContent);
        rightSidebar.Controls.Add(topWrap);
        UpdateSideButtons();
        RefreshSideContent();
    }

    private Button CreateSegmentButton(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            Dock = DockStyle.Left,
            Width = width,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = ForegroundColor,
            Font = TrainerTypography.Create(8, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private void UpdateSideButtons()
    {
        foreach (var button in sideButtons)
        {
            bool active = button.Text == sideSection;
            button.BackColor = active ? Orange : Color.Transparent;
            button.ForeColor = active ? Color.White : ForegroundColor;
        }

        if (filterHolder != null)
            filterHolder.Visible = sideSection != "Streams";
    }

    private void ResizeSideCards()
    {
        if (sideContent == null) return;
        int w = Math.Max(200, sideContent.ClientSize.Width - 14);
        foreach (Control card in sideContent.Controls) card.Width = w;
        if (filterCombo != null) filterCombo.Width = Math.Max(190, rightSidebar.ClientSize.Width - 38);
    }

    private void AddInfoCard(string heading, string sub, string? status = null)
    {
        var card = Card(14, SurfaceColor2);
        card.Size = new Size(Math.Max(200, sideContent.ClientSize.Width - 14), status == null ? 72 : 92);
        card.Margin = new Padding(1, 0, 0, 8);
        card.Padding = new Padding(12, 10, 12, 10);

        var name = TextLabel(heading, 9, true);
        name.Location = new Point(12, 10);
        var description = TextLabel(sub, 8, false, MutedColor);
        description.Location = new Point(12, 35);
        card.Controls.Add(name);
        card.Controls.Add(description);
        if (status != null)
        {
            var statusText = TextLabel(status, 8, true,
                status == "Escapou" ? Red : Color.FromArgb(69, 190, 126));
            statusText.Location = new Point(12, 60);
            card.Controls.Add(statusText);
        }
        sideContent.Controls.Add(card);
    }

    private void RefreshSideContent()
    {
        if (sideContent == null) return;
        sideContent.SuspendLayout();
        sideContent.Controls.Clear();
        var data = examples.Where(e => filter == "Todas" || filter == $"Conta {e.Account}").ToArray();

        if (sideSection == "Shinies & Drops")
        {
            AddInfoCard("✨ Shinies vistos: " + data.Count(e => e.Title.Contains("Shiny")),
                "Capturados: " + data.Count(e => e.Status == "Capturado") + "  •  Escaparam: " + data.Count(e => e.Status == "Escapou"));
            foreach (var evt in data)
                AddInfoCard(evt.Title, $"Conta {evt.Account} • {evt.Time} • {evt.Description}", evt.Status);
            if (data.Length == 0) AddInfoCard("Sem eventos", "Nenhum evento registrado nesta conta.");
        }
        else if (sideSection == "Gold & XP")
        {
            AddInfoCard("Gold total", "Aguardando leitura dos dados reais do jogo");
            AddInfoCard("XP total", "Aguardando leitura dos dados reais do jogo");
            AddInfoCard("Gold/h e XP/h", "Será calculado por conta e por sessão");
            AddInfoCard("Histórico", "Comparação de 1h, 24h e 7 dias (planejado)");
        }
        else
        {
            AddInfoCard("Twitch • 5 online", "12 offline — exemplo da sua referência");
            AddInfoCard("Kick • 6 online", "11 offline — exemplo da sua referência");
            AddInfoCard("Atualização automática", "Será ativada ao conectar as APIs oficiais");
            AddInfoCard("Live Manager", "Abra a aba superior para gerenciar canais");
        }
        sideContent.ResumeLayout();
        ResizeSideCards();
    }

    private void AddAccount()
    {
        if (accounts.Count >= MaxAccounts) return;
        int id = nextId++;
        var tabSurface = Rounded(new Panel { Width = 190, Height = 36, Margin = new Padding(4, 2, 2, 0), BackColor = SurfaceColor }, 17);
        var tabButton = Btn($"●  Conta {id}", 154);
        tabButton.Location = new Point(0, 0);
        tabButton.TextAlign = ContentAlignment.MiddleLeft;
        tabButton.Click += (_, _) => SelectAccount(id);
        var close = Btn("×", 33);
        close.Location = new Point(155, 0);
        close.Click += (_, _) => RemoveAccount(id);
        tabSurface.Controls.Add(tabButton);
        tabSurface.Controls.Add(close);

        var browser = new WebView2
        {
            Dock = DockStyle.Fill,
            Visible = false,
            DefaultBackgroundColor = Color.FromArgb(24, 27, 32),
            CreationProperties = new CoreWebView2CreationProperties
            {
                UserDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "G_Pokefarm", "Profiles", $"Pokemon_{id}")
            }
        };
        accounts.Add(new GameAccount { Id = id, Name = $"Conta {id}", Browser = browser,
            TabSurface = tabSurface, TabButton = tabButton, CloseButton = close });
        gameArea.Controls.Add(browser);
        SelectAccount(id);
    }

    private void SelectAccount(int id)
    {
        activeId = id;
        foreach (var a in accounts) a.Browser.Visible = a.Id == id;
        var active = accounts.FirstOrDefault(a => a.Id == id);
        active?.Browser.BringToFront();
        UpdateTabs();
        ShowPage(true);
    }

    private void RemoveAccount(int id)
    {
        var account = accounts.FirstOrDefault(a => a.Id == id);
        if (account == null) return;
        gameArea.Controls.Remove(account.Browser);
        account.Browser.Dispose();
        account.TabSurface.Dispose();
        accounts.Remove(account);
        activeId = accounts.Any() ? accounts[^1].Id : -1;
        if (activeId >= 0) SelectAccount(activeId);
        else { UpdateTabs(); ShowPage(true); }
    }

    private void UpdateTabs()
    {
        tabs.SuspendLayout();
        tabs.Controls.Clear();
        foreach (var a in accounts)
        {
            bool selected = a.Id == activeId;
            a.TabSurface.BackColor = selected ? Color.FromArgb(31, 62, 98) : SurfaceColor;
            a.TabButton.BackColor = a.TabSurface.BackColor;
            a.TabButton.ForeColor = selected ? Color.White : ForegroundColor;
            a.CloseButton.BackColor = a.TabSurface.BackColor;
            a.CloseButton.ForeColor = selected ? Color.White : ForegroundColor;
            tabs.Controls.Add(a.TabSurface);
        }
        addButton.Visible = accounts.Count < MaxAccounts;
        addButton.Enabled = accounts.Count < MaxAccounts;
        tabs.Controls.Add(addButton);
        pageCount.Text = $"{accounts.Count}/4 contas";
        pageCount.ForeColor = MutedColor;
        tabs.Controls.Add(pageCount);
        tabs.ResumeLayout();
    }

    private void ShowPage(bool home)
    {
        onHome = home;
        tabsBar.Visible = home;
        homePage.Visible = home;
        livePage.Visible = !home;
        if (home) homePage.BringToFront(); else livePage.BringToFront();
        homeButton.BackColor = home ? Orange : SurfaceColor;
        homeButton.ForeColor = home ? Color.White : ForegroundColor;
        liveButton.BackColor = home ? SurfaceColor : Orange;
        liveButton.ForeColor = home ? ForegroundColor : Color.White;
    }

    private void ApplyTheme()
    {
        BackColor = BackgroundColor;
        header.BackColor = PanelColor;
        tabsBar.BackColor = BackgroundColor;
        tabs.BackColor = BackgroundColor;
        pages.BackColor = BackgroundColor;
        homePage.BackColor = BackgroundColor;
        gameColumn.BackColor = BackgroundColor;
        livePage.BackColor = BackgroundColor;
        gameArea.BackColor = BackgroundColor;
        rightSidebar.BackColor = PanelColor;
        themeButton.Text = dark ? "☾  Dark Mode" : "☀  Light Mode";
        themeButton.BackColor = SurfaceColor;
        themeButton.ForeColor = ForegroundColor;
        foreach (Control c in livePage.Controls)
            if (c is Label l) l.ForeColor = l.Text == "Live Manager" ? Orange : MutedColor;
        BuildRightPanel();
        UpdateTabs();
        ShowPage(onHome);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        animation.Stop();
        animation.Dispose();
        base.OnFormClosed(e);
    }
}
