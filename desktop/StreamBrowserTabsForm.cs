using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

public sealed partial class StreamBrowserTabsForm : Form
{
    // Auto-opened per-account windows should never steal focus from the game.
    protected override bool ShowWithoutActivation => true;
    private sealed class StreamTab
    {
        public required string Key { get; init; }
        public required string Url { get; init; }
        public required TabPage Page { get; init; }
        public required WebView2 Browser { get; init; }
        public bool AutoOpened { get; set; }
        public bool ManualAccess { get; set; }
        public string Health { get; set; }="Aguardando player";
        public DateTime OpenedUtc { get; }=DateTime.UtcNow;
        public bool OutputMuted { get; set; } = true;
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public event Action<string, int, bool,long>? KickPointsUpdated;
    public event Action<string,int,bool,long>? TwitchPointsUpdated;
    internal event Func<string?,TwitchBonusLogEntry,bool>? BonusLogUpdated;
    internal Func<string,string,bool>? ChannelAllowed;
    internal async Task ApplyChannelExclusionsAsync(string[] restored){
        foreach(var key in restored)suppressed.Remove(key);
        foreach(var tab in openChannels.Values.ToArray()){var parts=tab.Key.Split(':',2);if(!tab.ManualAccess&&ChannelAllowed?.Invoke(parts[0],parts[1])==false)RemoveTab(tab);}
        await SynchronizeOnlineAsync(new Dictionary<string,bool>(lastOnline,StringComparer.OrdinalIgnoreCase),freshStatusSnapshot:false);
    }
    private readonly Dictionary<string,DateTime> directTwitchReads=new(StringComparer.OrdinalIgnoreCase);
    private bool readingTwitchPoints;
    public string[] GetTwitchChannelsNeedingReader()=>openChannels.Values
        .Where(c=>c.Key.StartsWith("Twitch:",StringComparison.OrdinalIgnoreCase)&&!SessionIsPaused("Twitch")&&DateTime.UtcNow-c.OpenedUtc>TimeSpan.FromMinutes(6)&&
            (!directTwitchReads.TryGetValue(c.Key,out var read)||DateTime.UtcNow-read>TimeSpan.FromMinutes(5)))
        .Select(c=>c.Key.Split(':',2)[1]).ToArray();
    public event Action? OpenChannelsChanged;
    public string[] GetOpenChannelNames(string platform) => openChannels.Values
        .Where(c => c.Key.StartsWith(platform + ":", StringComparison.OrdinalIgnoreCase) &&
            !c.Browser.IsDisposed && c.Browser.CoreWebView2 != null)
        .Select(c => c.Key.Split(':', 2)[1]).ToArray();
    public event Action<string, string?>? StreamingLoginUpdated;
    private readonly Dictionary<string, string> knownLogins = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer loginTimer = new() { Interval = 20000 };
    private bool checkingLogin;
    private readonly Dictionary<string, bool> lastOnline = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> offlineTicks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> kickPoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> suppressed = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer pointsTimer = new() { Interval = 120000 };
    private bool readingPoints;
    private bool autoUpdating;
    private CheckBox autoCheck = null!;
    private readonly int accountId;
    private readonly TabControl tabs;
    private readonly Panel liveSidebar;
    private readonly FlowLayoutPanel liveSidebarList;
    private readonly Label sidebarTotal;
    private readonly ContextMenuStrip tabMenu;
    private readonly ToolStripMenuItem muteMenuItem;
    private readonly Button muteOutputButton;
    private readonly Button chatVisibilityButton;
    private bool chatsHidden;
    public event Action<bool>? ChatVisibilityRequested;
    internal async Task SetChatsHiddenAsync(bool hidden)
    {
        chatsHidden=hidden;
        chatVisibilityButton.Text=hidden?"Mostrar chats":"Ocultar chats";
        chatVisibilityButton.AccessibleName=hidden?"Mostrar chats de todas as lives":"Ocultar chats de todas as lives";
        foreach(var channel in openChannels.Values.ToArray())
            if(!channel.Browser.IsDisposed&&channel.Browser.CoreWebView2 is {} core)
                try{await core.ExecuteScriptAsync("window.__ptLiveChat?.configure("+(hidden?"true":"false")+");void 0;");}
                catch(Exception e)when(e is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
    public event Action<bool>? OutputMuteRequested;
    private bool audioMuted = true;
    private bool recoveryEnabled=true;
    private readonly StreamRecoveryPolicy recoveryPolicy=new();
    private readonly System.Windows.Forms.Timer playbackTimer=new(){Interval=5000};
    private readonly Dictionary<string, StreamTab> openChannels = new(StringComparer.OrdinalIgnoreCase);
    private Task<CoreWebView2Environment>? environmentTask;
    private readonly SemaphoreSlim browserInitialization = new(1, 1);
    private string? sidebarSignature;
    private sealed record SidebarRow(Panel Panel,Button Select,Label Status,Button Mute,Button Close,Label Health);
    private readonly Dictionary<string,SidebarRow> sidebarRows=new(StringComparer.OrdinalIgnoreCase);
    private readonly ToolTip sidebarTips=new();
    private sealed class BufferedSidebarPanel:FlowLayoutPanel
    {public BufferedSidebarPanel(){DoubleBuffered=true;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}}

    private readonly Icon liveIconOn=WindowBrand.Live(true),liveIconOff=WindowBrand.Live(false);
    private bool liveIconPhase;
    internal bool KeepRunningOnClose;
    internal event Action? HiddenInBackground;
    internal void StartInBackground()
    {
        _=Handle;
        pointsTimer.Start();loginTimer.Start();playbackTimer.Start();
    }
    internal void ShowLiveWindow()=>RestoreWindow();
    internal void ClosePermanently(){KeepRunningOnClose=false;Close();}
    internal void SetAccountName(string? nick){Text=$"LIVE | {nick ?? "Conta"} | Conta {accountId} | POKETRAINER v{WindowBrand.VersionLabel}";}

    public StreamBrowserTabsForm(int accountId)
    {
        this.accountId = accountId;
        Icon=liveIconOn;
        Text = $"POKETRAINER — Lives | Conta {accountId}";
        SetAccountName(null);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1040, 650);
        Size = new Size(1210, 735);
        BackColor = Color.Black;
        ForeColor = Color.White;
        KeyPreview = true;
        KeyDown += HandleShortcuts;
        FormClosing+=(_,e)=>{
            if(e.CloseReason!=CloseReason.UserClosing||!KeepRunningOnClose)return;
            e.Cancel=true;Hide();HiddenInBackground?.Invoke();
        };

        tabs = new LivePages
        {
            Dock = DockStyle.Fill,
            SizeMode = TabSizeMode.Fixed,
            ItemSize = new Size(155, 31),
            DrawMode = TabDrawMode.OwnerDrawFixed,
            ShowToolTips = true,
            Font = TrainerTypography.Create(9f, FontStyle.Bold),
            BackColor = Color.Black,
        };
        tabs.DrawItem += DrawTab;
        tabs.SizeChanged+=(_,_)=>UpdateLiveViewports();
        tabs.SelectedIndexChanged += async (_, _) =>
        {
            RefreshLiveSidebar();
            if (tabs.SelectedTab?.Tag is string key &&
                key.StartsWith("Kick:", StringComparison.OrdinalIgnoreCase))
            {
                await Task.Delay(1000);
                if (!IsDisposed) await ReadKickPointsAsync();
            }
        };
        Controls.Add(tabs);

        // Native side panel: does not alter the Twitch/Kick pages or their DOM.
        liveSidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 260,
            BackColor = Color.FromArgb(21, 18, 15),
            Padding = new Padding(0),
        };
        liveSidebarList = new BufferedSidebarPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = false,
            FlowDirection = FlowDirection.TopDown,
            BackColor = Color.FromArgb(21, 18, 15),
            Padding = new Padding(5, 5, 4, 5),
        };
        var sidebarHeading = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.FromArgb(31, 26, 22) };
        var sidebarTitle = new Label
        {
            Text = "LIVES ABERTAS",
            Font = TrainerTypography.Create(9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(238, 238, 238),
            AutoSize = true,
            Location = new Point(11, 9)
        };
        sidebarTotal = new Label
        {
            Text = "0 canais",
            Font = TrainerTypography.Create(8f),
            ForeColor = Color.FromArgb(170, 160, 153),
            AutoSize = true,
            Location = new Point(11, 30)
        };
        sidebarHeading.Controls.Add(sidebarTitle);
        sidebarHeading.Controls.Add(sidebarTotal);
        liveSidebar.Controls.Add(liveSidebarList);
        liveSidebar.Controls.Add(sidebarHeading);
        Controls.Add(liveSidebar);
        liveSidebar.Resize += (_, _) => RefreshLiveSidebar();

        // Compact native toolbar. This does not modify the official Kick/Twitch pages.
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(25, 21, 18)
        };
        Controls.Add(header);
        header.BringToFront();

        var accent = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 2,
            BackColor = Color.FromArgb(211, 131, 70)
        };
        header.Controls.Add(accent);

        var brand = new Label
        {
            Text = "POKETRAINER",
            Font = TrainerTypography.Create(11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(221, 158, 109),
            AutoSize = true,
            Location = new Point(16, 17)
        };
        header.Controls.Add(brand);

        var accountTag = new Label
        {
            Text = $"CONTA {accountId}  ·  LIVE MANAGER",
            Font = TrainerTypography.Create(8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(207, 198, 191),
            AutoSize = true,
            Location = new Point(153, 21)
        };
        header.Controls.Add(accountTag);

        autoCheck = new CheckBox
        {
            Text = "ECONOMIA · TW 2 / KICK 2",
            Checked = true,
            AutoSize = true,
            ForeColor = Color.FromArgb(169, 233, 181),
            BackColor = Color.FromArgb(25, 21, 18),
            Font = TrainerTypography.Create(8.5f, FontStyle.Bold),
            Location = new Point(382, 20),
            Cursor = Cursors.Hand,
        };
        autoCheck.CheckedChanged += async (_, _) =>
        {
            await SynchronizeOnlineAsync(
                    new Dictionary<string, bool>(lastOnline, StringComparer.OrdinalIgnoreCase),
                    freshStatusSnapshot: false);
        };
        header.Controls.Add(autoCheck);

        pointsTimer.Tick += async (_, _) => {await QuerySessionBalancesAsync();await ReadKickPointsAsync();await ReadTwitchPointsAsync();};
        loginTimer.Tick += async (_, _) => await DetectStreamingLoginsAsync();
        Shown += (_, _) => { pointsTimer.Start(); loginTimer.Start(); };
        playbackTimer.Tick+=(_,_)=>{
            if(IsDisposed)return;
            liveIconPhase=!liveIconPhase;Icon=liveIconPhase?liveIconOn:liveIconOff;
            foreach(var channel in openChannels.Values.ToArray())
                try{if(!channel.Browser.IsDisposed&&channel.Browser.CoreWebView2 is { } core&&recoveryEnabled&&core.IsMuted!=channel.OutputMuted)core.IsMuted=channel.OutputMuted;}
                catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        };
        Shown+=(_,_)=>playbackTimer.Start();
        FormClosed += (_, _) => { pointsTimer.Dispose(); loginTimer.Dispose();playbackTimer.Dispose();sidebarTips.Dispose();liveIconOn.Dispose();liveIconOff.Dispose(); };

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 310,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 12, 10, 0),
            BackColor = Color.FromArgb(25, 21, 18)
        };
        header.Controls.Add(actions);
        actions.BringToFront();

        var closeTab = CreateAction("Fechar guia", 101);
        closeTab.BackColor = Color.FromArgb(47, 42, 38);
        closeTab.FlatAppearance.BorderColor = Color.FromArgb(82, 75, 70);
        closeTab.Click += (_, _) => CloseSelectedTab();
        actions.Controls.Add(closeTab);

        // A single reload button for the CURRENT live. Never reloads the game,
        // other stream tabs, or the per-account WebView2 profile.
        var reloadSelected = CreateAction("↻", 36);
        reloadSelected.AccessibleName = "Recarregar live selecionada";
        reloadSelected.BackColor = Color.FromArgb(44, 38, 34);
        reloadSelected.FlatAppearance.BorderColor = Color.FromArgb(86, 78, 72);
        var reloadTip = new ToolTip();
        reloadTip.SetToolTip(reloadSelected, "Recarregar somente a live selecionada");
        reloadSelected.Click += (_, _) => ReloadSelectedLive();
        actions.Controls.Add(reloadSelected);
        muteOutputButton=CreateAction("Silenciar todas",116);
        muteOutputButton.AccessibleName="Silenciar saída de todas as lives sem mutar os players";
        muteOutputButton.Click+=(_,_)=>ToggleAudio();
        actions.Controls.Add(muteOutputButton);
        chatVisibilityButton=CreateAction("Ocultar chats",133);
        chatVisibilityButton.AccessibleName="Ocultar chats de todas as lives";
        sidebarTips.SetToolTip(chatVisibilityButton,"Mostrar ou ocultar os chats da Twitch e Kick em todas as contas. As lives continuam abertas.");
        chatVisibilityButton.Click+=(_,_)=>{if(ChatVisibilityRequested is {} requested)requested(!chatsHidden);else _=SetChatsHiddenAsync(!chatsHidden);};

        // Separate containers make the browser start below the toolbar at every DPI.
        // The old top panel was drawn over the TabControl and cropped Twitch's navigation.
        header.Controls.Clear();header.Height=87;
        var headingFlow=new FlowLayoutPanel{Dock=DockStyle.Top,Height=37,WrapContents=false,BackColor=header.BackColor,Padding=new Padding(12,0,0,0)};
        brand.Margin=new Padding(0,8,10,0);accountTag.Margin=new Padding(0,12,0,0);
        headingFlow.Controls.Add(brand);headingFlow.Controls.Add(accountTag);
        var controlFlow=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=header.BackColor,Padding=new Padding(10,5,0,0)};
        autoCheck.Margin=new Padding(0,7,8,0);
        controlFlow.Controls.Add(autoCheck);controlFlow.Controls.Add(chatVisibilityButton);
        controlFlow.Controls.Add(muteOutputButton);controlFlow.Controls.Add(reloadSelected);controlFlow.Controls.Add(closeTab);
        header.Controls.Add(controlFlow);header.Controls.Add(headingFlow);header.Controls.Add(accent);
        actions.Dispose();
        var content=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=Padding.Empty};
        content.Controls.Add(tabs);content.Controls.Add(header);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,260));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        liveSidebar.Dock=DockStyle.Fill;liveSidebar.Margin=Padding.Empty;
        layout.Controls.Add(liveSidebar,0,0);layout.Controls.Add(content,1,0);Controls.Add(layout);

        tabMenu = new ContextMenuStrip { BackColor = Color.FromArgb(12, 12, 12), ForeColor = Color.White };
        muteMenuItem = new ToolStripMenuItem("Silenciar todas as lives (Ctrl+M)");
        muteMenuItem.Click += (_, _) => ToggleAudio();
        tabMenu.Items.Add(muteMenuItem);
        var recoveryMenu=new ToolStripMenuItem("Recuperação automática do player"){Checked=true,CheckOnClick=true};
        recoveryMenu.CheckedChanged+=async(_,_)=>{recoveryEnabled=recoveryMenu.Checked;foreach(var channel in openChannels.Values.ToArray())await ConfigurePlaybackAsync(channel);};
        tabMenu.Items.Add(recoveryMenu);
        tabMenu.Items.Add("Fechar guia", null, (_, _) => CloseSelectedTab());
        tabs.ContextMenuStrip = tabMenu;
        RefreshLiveSidebar();
        SetOutputMuted(true);
    }

    // Reflect ONLY real open native WebView2 tabs. Twitch first, then Kick.
    private void UpdateLiveViewports()
    {
        if(tabs.IsDisposed)return;
        var viewport=tabs.DisplayRectangle;
        foreach(var channel in openChannels.Values.ToArray()){
            if(channel.Page.IsDisposed||channel.Browser.IsDisposed)continue;
            if(channel.Page.Bounds!=viewport)channel.Page.Bounds=viewport;
            channel.Page.PerformLayout();
        }
    }
    private void RefreshLiveSidebar()
    {
        if (IsDisposed || liveSidebarList.IsDisposed) return;
        var selectedKey = tabs.SelectedTab?.Tag as string;
        sidebarTotal.Text = $"{openChannels.Count} {(openChannels.Count == 1 ? "canal" : "canais")}";
        int usableWidth = Math.Max(140, liveSidebarList.ClientSize.Width - liveSidebarList.Padding.Horizontal - 4 -
            (liveSidebarList.VerticalScroll.Visible?0:SystemInformation.VerticalScrollBarWidth));
        string signature = usableWidth + "|" + string.Join("|",
            openChannels.Keys.OrderBy(c=>c,StringComparer.OrdinalIgnoreCase));
        if (signature == sidebarSignature){UpdateSidebarRows();return;}
        sidebarSignature = signature;
        var scroll=liveSidebarList.AutoScrollPosition;
        liveSidebarList.SuspendLayout();
        try
        {
            // ControlCollection.Clear only removes the controls; explicitly dispose
            // their fonts/buttons to prevent leaks across periodic status refreshes.
            var oldRows = liveSidebarList.Controls.Cast<Control>().ToArray();
            liveSidebarList.Controls.Clear();
            foreach (var oldRow in oldRows) oldRow.Dispose();
            sidebarRows.Clear();
            foreach (var platform in new[] { "Twitch", "Kick" })
            {
                var channels = openChannels.Values
                    .Where(c => c.Key.StartsWith(platform + ":", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase).ToArray();
                var title = new Label
                {
                    Text = $"{(platform == "Twitch" ? "TWITCH" : "KICK")}  ·  {channels.Length}",
                    Width = usableWidth,
                    Height = 30,
                    ForeColor = platform == "Twitch" ? Color.FromArgb(194, 153, 251) : Color.FromArgb(121, 244, 118),
                    BackColor = Color.FromArgb(21, 18, 15),
                    Font = tabs.Font,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Margin = new Padding(2, 7, 0, 2)
                };
                liveSidebarList.Controls.Add(title);
                foreach (var channel in channels)
                {
                    bool selected = string.Equals(selectedKey, channel.Key, StringComparison.OrdinalIgnoreCase);
                    Color rowBack = selected ? Color.FromArgb(57, 42, 30) : Color.FromArgb(37, 32, 28);
                    var row = new Panel
                    {
                        Width = usableWidth, Height = 65, BackColor = rowBack,
                        Margin = new Padding(1, 2, 0, 2)
                    };
                    // A confirmed status is indicated only when the API reported it.
                    var dot = new Label
                    {
                        Text = lastOnline.TryGetValue(channel.Key, out var online) ? (online ? "●" : "○") : "·",
                        Width = 14, Height = 24,
                        Location = new Point(4, 3),
                        ForeColor = lastOnline.TryGetValue(channel.Key, out online)
                            ? (online ? Color.FromArgb(79, 223, 129) : Color.FromArgb(220, 156, 107))
                            : Color.FromArgb(148, 140, 133),
                        TextAlign = ContentAlignment.MiddleCenter,
                    };
                    row.Controls.Add(dot);
                    var switchTo = new Button
                    {
                        Text = channel.Key.Split(':', 2)[1],
                        Location = new Point(19, 2),
                        Width = Math.Max(90, usableWidth - 48), Height = 26,
                        AutoEllipsis=true,
                        FlatStyle = FlatStyle.Flat,
                        ForeColor = selected ? Color.FromArgb(226, 173, 133) : Color.FromArgb(235, 235, 235),
                        BackColor = rowBack,
                        Font = selected ? tabs.Font : liveSidebarList.Font,
                        TextAlign = ContentAlignment.MiddleLeft,
                        Cursor = Cursors.Hand,
                        TabStop = false,
                    };
                    switchTo.FlatAppearance.BorderSize = 0;
                    switchTo.FlatAppearance.MouseOverBackColor = Color.FromArgb(64, 50, 39);
                    switchTo.Click += (_, _) =>
                    {
                        if (!IsDisposed && !channel.Page.IsDisposed) tabs.SelectedTab = channel.Page;
                    };
                    row.Controls.Add(switchTo);
                    int muteWidth=Math.Max(72,TextRenderer.MeasureText("Mudo",tabs.Font).Width+16);
                    var health=new Label{Text=channel.Health,Location=new Point(22,32),Width=usableWidth-muteWidth-30,Height=25,AutoEllipsis=true,
                        Font=TrainerTypography.Create(7.5f),ForeColor=Color.FromArgb(177,163,150),TextAlign=ContentAlignment.MiddleLeft,BackColor=rowBack};
                    row.Controls.Add(health);
                    var mute=new Button{Text="Mudo",Width=muteWidth,Height=25,Location=new Point(usableWidth-muteWidth-4,33),
                        FlatStyle=FlatStyle.Flat,BackColor=rowBack,ForeColor=Color.FromArgb(229, 181, 145),
                        Font=tabs.Font,Cursor=Cursors.Hand,TabStop=false};
                    mute.FlatAppearance.BorderColor=Color.FromArgb(109, 76, 51);
                    mute.Click+=(_,_)=>{if(!openChannels.ContainsKey(channel.Key))return;channel.OutputMuted=!channel.OutputMuted;ApplyChannelOutputMute(channel);UpdateSidebarRows();};
                    row.Controls.Add(mute);
                    var remove = new Button
                    {
                        Text = "×", Width = 24, Height = 26,
                        Location = new Point(usableWidth - 26, 3),
                        FlatStyle = FlatStyle.Flat, BackColor = rowBack,
                        ForeColor = Color.FromArgb(177, 169, 163),
                        Font = tabs.Font,
                        Cursor = Cursors.Hand,
                        TabStop = false,
                    };
                    remove.FlatAppearance.BorderSize = 0;
                    remove.FlatAppearance.MouseOverBackColor = Color.FromArgb(103, 48, 48);
                    remove.Click += (_, _) =>
                    {
                        if (!openChannels.ContainsKey(channel.Key)) return;
                        suppressed.Add(channel.Key); // Manual close should not auto-reopen while live.
                        RemoveTab(channel);
                    };
                    row.Controls.Add(remove);
                    sidebarRows[channel.Key]=new SidebarRow(row,switchTo,dot,mute,remove,health);
                    liveSidebarList.Controls.Add(row);
                }
                if (channels.Length == 0)
                    liveSidebarList.Controls.Add(new Label
                    {
                        Text = "Nenhum canal aberto",
                        Width = usableWidth, Height = 28,
                        ForeColor = Color.FromArgb(122, 128, 137),
                        Font = liveSidebarList.Font,
                        Margin = new Padding(4, 0, 0, 4)
                    });
            }
        }
        finally { liveSidebarList.ResumeLayout(true);liveSidebarList.AutoScrollPosition=new Point(-scroll.X,-scroll.Y); }
        UpdateSidebarRows();
    }

    private void UpdateSidebarRows()
    {
        string? selected=tabs.SelectedTab?.Tag as string;
        foreach(var pair in sidebarRows)
        {
            if(!openChannels.TryGetValue(pair.Key,out var channel))continue;
            var row=pair.Value;bool active=string.Equals(selected,pair.Key,StringComparison.OrdinalIgnoreCase);
            Color background=active?Color.FromArgb(57, 42, 30):Color.FromArgb(37, 32, 28);
            if(row.Panel.BackColor!=background)row.Panel.BackColor=background;
            if(row.Select.BackColor!=background)row.Select.BackColor=background;
            Color foreground=active?Color.FromArgb(226, 173, 133):Color.FromArgb(235,235,235);
            if(row.Select.ForeColor!=foreground)row.Select.ForeColor=foreground;
            string name=channel.Key.Split(':',2)[1];
            string label=name;
            if(row.Select.Text!=label)row.Select.Text=label;
            row.Health.Text=channel.Health.Split(" · ",2)[0];row.Health.BackColor=background;
            string dot=lastOnline.TryGetValue(pair.Key,out var online)?online?"●":"○":"·";
            if(row.Status.Text!=dot)row.Status.Text=dot;
            Color statusColor=dot=="●"?Color.FromArgb(79,223,129):dot=="○"?Color.FromArgb(220, 156, 107):Color.FromArgb(148, 140, 133);
            if(row.Status.ForeColor!=statusColor)row.Status.ForeColor=statusColor;
            string mute=channel.OutputMuted?"Som":"Mudo";
            if(row.Mute.Text!=mute)row.Mute.Text=mute;
            string action=(channel.OutputMuted?"Ativar saída de áudio de ":"Silenciar saída de ")+name;
            row.Mute.AccessibleName=action;
            if(sidebarTips.GetToolTip(row.Mute)!=action)sidebarTips.SetToolTip(row.Mute,action);
            string channelTip=name+" · "+channel.Health;
            if(sidebarTips.GetToolTip(row.Select)!=channelTip)sidebarTips.SetToolTip(row.Select,channelTip);
        }
    }

    private void ApplyChannelOutputMute(StreamTab channel)
    {
        if(channel.Browser.IsDisposed||channel.Browser.CoreWebView2==null)return;
        try{channel.Browser.CoreWebView2.IsMuted=channel.OutputMuted;}
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            int enabled = 1;
            DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)); // dark title bar
            int black = 0x000000;
            int white = 0xFFFFFF;
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                DwmSetWindowAttribute(Handle, 35, ref black, sizeof(int));
                DwmSetWindowAttribute(Handle, 36, ref white, sizeof(int));
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private static Button CreateAction(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 31,
            Margin = new Padding(4, 0, 1, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(21, 21, 21),
            ForeColor = Color.FromArgb(240, 240, 240),
            Font = TrainerTypography.Create(8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = true,
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 63);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(41, 41, 41);
        return b;
    }

    private void DrawTab(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= tabs.TabCount) return;
        bool selected = e.Index == tabs.SelectedIndex;
        var rect = e.Bounds;
        using var back = new SolidBrush(selected ? Color.FromArgb(32, 32, 32) : Color.Black);
        e.Graphics.FillRectangle(back, rect);
        if (selected)
        {
            using var accent = new SolidBrush(Color.FromArgb(212, 134, 74));
            e.Graphics.FillRectangle(accent, rect.Left + 3, rect.Bottom - 3, rect.Width - 6, 3);
        }
        TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font,
            new Rectangle(rect.X + 9, rect.Y + 2, rect.Width - 18, rect.Height - 6),
            selected ? Color.White : Color.FromArgb(163, 163, 163),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static string? OfficialUrl(string platform, string name)
    {
        if (!Regex.IsMatch(name, "^[A-Za-z0-9_.-]{2,25}$")) return null;
        return platform switch
        {
            "Twitch" => $"https://www.twitch.tv/{name}",
            "Kick" => $"https://kick.com/{name}",
            _ => null,
        };
    }

    private Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        // Allow a later opening to retry after a transient runtime startup failure.
        if (environmentTask != null && !environmentTask.IsFaulted && !environmentTask.IsCanceled)
            return environmentTask;
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "G_Pokefarm", "StreamBrowserProfiles", $"Account_{accountId}");
        Directory.CreateDirectory(folder);
        environmentTask = CoreWebView2Environment.CreateAsync(userDataFolder: folder,options:new(){AreBrowserExtensionsEnabled=true});
        return environmentTask;
    }

    internal Func<CoreWebView2Profile,Task>? PrepareProfileExtensions;
    internal async Task WithProfileAsync(Func<CoreWebView2Profile,Task> action)
    {
        var existing=openChannels.Values.FirstOrDefault(c=>!c.Browser.IsDisposed&&c.Browser.CoreWebView2!=null);
        if(existing!=null){await action(existing.Browser.CoreWebView2!.Profile);return;}
        using var view=new WebView2{Bounds=new Rectangle(-5000,0,20,20)};
        Controls.Add(view);await view.EnsureCoreWebView2Async(await GetEnvironmentAsync());
        await action(view.CoreWebView2.Profile);
    }
    internal async Task RefreshLiveExtensionsAsync()
    {
        await WithProfileAsync(async profile=>{
            if(PrepareProfileExtensions!=null)await PrepareProfileExtensions(profile);
            externalChestCollector=(await profile.GetBrowserExtensionsAsync()).Any(e=>e.Id=="ajopnjidmegmdimjlfnijceegpefgped"&&e.IsEnabled);
        });
        foreach(var channel in openChannels.Values.ToArray()){
            if(channel.Browser.CoreWebView2!=null&&!channel.Browser.IsDisposed)channel.Browser.CoreWebView2.Reload();
        }
    }

    public async Task OpenChannelAsync(string platform, string name, bool focus = true, bool autoOpened = false, bool manualAccess = false)
    {
        manualAccess=manualAccess&&!autoOpened;
        if(!manualAccess&&ChannelAllowed?.Invoke(platform,name)==false){if(focus&&!autoOpened)MessageBox.Show(this,"Este canal foi excluído. Restaure-o em Live Manager > Canais permitidos.","POKETRAINER",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        string? url = OfficialUrl(platform, name);
        if (url == null || IsDisposed) return;
        string key = platform + ":" + name.ToLowerInvariant();

        if (openChannels.TryGetValue(key, out var existing) && !existing.Page.IsDisposed)
        {
            if(manualAccess)existing.ManualAccess=true;
            if (focus) { existing.AutoOpened = false; tabs.SelectedTab = existing.Page; RestoreWindow(); }
            return;
        }

        var page = new TabPage($"{(platform == "Twitch" ? "TW" : "KICK")}  {name}")
        {
            ToolTipText = $"{platform}: {name}",
            BackColor = Color.Black,
            Tag = key,
            Padding = new Padding(0),
        };
        var browser = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.Black,
        };
        page.Controls.Add(browser);
        var channel = new StreamTab { Key = key, Url = url, Page = page, Browser = browser, AutoOpened = autoOpened,OutputMuted=audioMuted,ManualAccess=manualAccess };
        openChannels.Add(key, channel);
        bool wasEmpty = tabs.TabCount == 0;
        tabs.TabPages.Add(page);
        UpdateLiveViewports();
        if (focus) { tabs.SelectedTab = page; RestoreWindow(); }
        else if (wasEmpty) tabs.SelectedTab = page;
        RefreshLiveSidebar();

        bool initializationAcquired = false;
        try
        {
            // Share the account environment and avoid concurrent renderer startup spikes.
            await browserInitialization.WaitAsync();
            initializationAcquired = true;
            if (IsDisposed || browser.IsDisposed) return;
            var env = await GetEnvironmentAsync();
            if (IsDisposed || browser.IsDisposed) return;
            await browser.EnsureCoreWebView2Async(env);
            if (IsDisposed || browser.IsDisposed || browser.CoreWebView2 == null) return;
            if(PrepareProfileExtensions!=null)await PrepareProfileExtensions(browser.CoreWebView2.Profile);
            externalChestCollector=(await browser.CoreWebView2.Profile.GetBrowserExtensionsAsync()).Any(e=>e.Id=="ajopnjidmegmdimjlfnijceegpefgped"&&e.IsEnabled);
            browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            browser.CoreWebView2.IsMuted = channel.OutputMuted;
            browser.ZoomFactor = 0.90;
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(LiveChatPresentation.Script+"\nwindow.__ptLiveChat?.configure("+(chatsHidden?"true":"false")+");");
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(StreamPlaybackAgent.Script);
            await InstallEfficiencyAsync(channel);
            if(platform=="Twitch"){
                await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(TwitchBonusAgent.Script+"\nwindow.__spkBonus?.configure("+(automaticChests?"true":"false")+","+(externalChestCollector?"true":"false")+");");
            }
            browser.CoreWebView2.WebMessageReceived+=(_,e)=>ReceivePlaybackHealth(channel,e);
            browser.CoreWebView2.ProcessFailed+=(_,_)=>RecoverStream(channel);
            if (platform == "Kick")
                await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(KickOwnProfileMenuObserverScript);
            if (IsDisposed || browser.IsDisposed) return;
            if (platform == "Kick")
                browser.CoreWebView2.NavigationCompleted += async (_, e) =>
                {
                    if (!e.IsSuccess || IsDisposed) return;
                    await Task.Delay(2000);
                    if (!IsDisposed) await ReadKickPointsAsync();
                };
            browser.CoreWebView2.NavigationCompleted += async (_, args) =>
            {
                if (!args.IsSuccess || IsDisposed) return;
                await ConfigurePlaybackAsync(channel);
                try{await browser.CoreWebView2.ExecuteScriptAsync("window.__ptLiveChat?.configure("+(chatsHidden?"true":"false")+");void 0;");}catch(Exception ex)when(ex is InvalidOperationException or COMException){}
                await ConfigureEfficiencyPageAsync(channel);
                await QuerySessionBalancesAsync();
                OpenChannelsChanged?.Invoke();
                await Task.Delay(2500);
                if (!IsDisposed) await DetectStreamingLoginsAsync();
                if(!IsDisposed&&platform=="Twitch")await ReadTwitchPointsAsync();
            };
            if(!channel.ManualAccess&&ChannelAllowed?.Invoke(platform,name)==false){RemoveTab(channel);return;}
            browser.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            if (IsDisposed || page.IsDisposed || browser.IsDisposed) return;
            if (openChannels.TryGetValue(key, out var current) && ReferenceEquals(current, channel))
                RemoveTab(channel);
            MessageBox.Show(this,
                "Não foi possível abrir este canal.\n\n" + ex.Message,
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (initializationAcquired) browserInitialization.Release();
        }
    }

    private void RestoreWindow()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (!Visible) Show();
        BringToFront();
        Activate();
    }

    private static long PointsReadTime(JsonElement m){foreach(string field in new[]{"observedAt","at"})if(m.TryGetProperty(field,out var v)&&v.TryGetInt64(out long time)&&time>0)return time;return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}
    private async Task ReadTwitchPointsAsync()
    {
        if(readingTwitchPoints||IsDisposed)return;readingTwitchPoints=true;
        try{
            foreach(var channel in openChannels.Values.Where(c=>c.Key.StartsWith("Twitch:",StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                if(IsDisposed||channel.Browser.IsDisposed||channel.Browser.CoreWebView2==null)continue;
                try{
                    string raw=await channel.Browser.CoreWebView2.ExecuteScriptAsync(TwitchPointsBackgroundReader.TwitchPointsScript);
                    using var document=JsonDocument.Parse(raw);var m=document.RootElement;
                    if(m.ValueKind!=JsonValueKind.Object||!m.TryGetProperty("channel",out var n)||n.ValueKind!=JsonValueKind.String||
                        !string.Equals("Twitch:"+n.GetString(),channel.Key,StringComparison.OrdinalIgnoreCase)||
                        !m.TryGetProperty("points",out var p)||!p.TryGetInt32(out int points)||points<0)continue;
                    bool approximate=m.TryGetProperty("approximate",out var a)&&a.ValueKind==JsonValueKind.True;
                    if(!approximate)directTwitchReads[channel.Key]=DateTime.UtcNow;
                    TwitchPointsUpdated?.Invoke(n.GetString()!,points,approximate,PointsReadTime(m));
                    if(!approximate)await channel.Browser.CoreWebView2.ExecuteScriptAsync("window.__spkBonus?.setBalance("+points+");void 0;");
                }catch(Exception ex)when(ex is JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
            }
            if(!IsDisposed)OpenChannelsChanged?.Invoke();
        }finally{readingTwitchPoints=false;}
    }

    private async Task ConfigurePlaybackAsync(StreamTab channel)
    {
        if(IsDisposed||channel.Browser.IsDisposed||channel.Browser.CoreWebView2==null)return;
        try{await channel.Browser.CoreWebView2.ExecuteScriptAsync("if(window.__superPlaybackAgent){window.__superPlaybackAgent.enabled="+(recoveryEnabled?"true":"false")+";window.__superPlaybackAgent.audioEnabled=true;}");}
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
    private void ReceivePlaybackHealth(StreamTab channel,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(IsDisposed||channel.Browser.IsDisposed||!openChannels.ContainsKey(channel.Key))return;
        if(!Uri.TryCreate(e.Source,UriKind.Absolute,out var uri)||!Uri.TryCreate(channel.Url,UriKind.Absolute,out var expected)||!uri.Host.Equals(expected.Host,StringComparison.OrdinalIgnoreCase))return;
        try{
            using var document=JsonDocument.Parse(e.WebMessageAsJson);var m=document.RootElement;
            if(!m.TryGetProperty("type",out var type))return;
            if(ReceiveEfficiency(channel,m))return;
            if(type.GetString()=="spk:bonus-result")
            {
                if(!channel.Key.StartsWith("Twitch:",StringComparison.Ordinal))return;
                string? Text(string field)=>m.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
                int? Balance(string field)=>m.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)&&n>=0?n:null;
                string? id=Text("id"),name=Text("channel"),status=Text("status"),mode=Text("mode"),error=Text("error");
                if(id==null||!Regex.IsMatch(id,"^[a-zA-Z0-9_-]{1,100}$")||name==null||!string.Equals(channel.Key,"Twitch:"+name,StringComparison.OrdinalIgnoreCase)||
                    status is not ("attempt" or "confirmed" or "error" or "unconfirmed")||mode is not ("manual" or "automatic"))return;
                knownLogins.TryGetValue("Twitch",out var user);
                long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                BonusLogUpdated?.Invoke(user,new TwitchBonusLogEntry(id,accountId,null,user,name,mode,status,now,status=="attempt"?null:now,Balance("before"),Balance("after"),error?.Length>180?error[..180]:error,type.GetString()=="spk:reward-result"?"reward":"chest",Text("reward"),Text("ruleId"),Balance("cost"),Text("redemptionId"),"Twitch",m.TryGetProperty("clickDelivered",out var delivered)?delivered.ValueKind==JsonValueKind.True:null,m.TryGetProperty("requestObserved",out var observed)?observed.ValueKind==JsonValueKind.True:null));
                if(status=="confirmed"&&Balance("after") is int after){directTwitchReads[channel.Key]=DateTime.UtcNow;TwitchPointsUpdated?.Invoke(name,after,false,PointsReadTime(m));}
                return;
            }
            if(type.GetString()=="spk:bonus-health")
            {
                if(!channel.Key.StartsWith("Twitch:",StringComparison.Ordinal))return;
                string? bonus=m.TryGetProperty("state",out var bonusState)&&bonusState.ValueKind==JsonValueKind.String?bonusState.GetString():null;
                if(bonus is "waiting" or "disabled" or "interaction-unavailable" or "external-collector"){
                    knownLogins.TryGetValue("Twitch",out var login);long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    string detail=bonus=="external-collector"?"BetterTTV ativo neste perfil. Ative Auto-claim Bonus Channel Points nas configurações da extensão.":bonus=="disabled"?"Coletor de baús desativado nas preferências.":bonus=="waiting"?"Coletor ativo; aguardando um baú disponível na página.":"Baú localizado, mas o controle não pôde receber interação. Confira a página da live.";
                    BonusLogUpdated?.Invoke(login,new TwitchBonusLogEntry(Guid.NewGuid().ToString("N"),accountId,null,login,channel.Key.Split(':',2)[1],"automatic","info",now,now,null,null,detail,"monitor"));
                }
                channel.Page.ToolTipText=channel.Key+" · "+(bonus switch{
                    "error"=>"Twitch informou erro no bônus. Confira o histórico e o estado de recuperação; clique manual continua disponível.",
                    "auto-attempt"=>"Bônus: tentativa automática enviada à Twitch.",
                    "manual-attempt"=>"Bônus: clique manual observado.",
                    "unconfirmed"=>"Bônus: crédito não confirmado; confira o saldo na Twitch.",
                    _=>"Bônus: aguardando baú disponível."});
                return;
            }
            if(type.GetString()!="spk:playback-health")return;
            string? state=m.TryGetProperty("state",out var s)&&s.ValueKind==JsonValueKind.String?s.GetString():null;
            channel.Health=state switch{"playing"=>"Reproduzindo","offline"=>"Player offline","paused"=>"Player pausado","buffering"=>"Carregando vídeo","stalled"=>"Player sem avanço","error"=>"Erro no player","interaction-required"=>"Clique em reproduzir na live",_=>"Aguardando player"};
            bool videoMuted=m.TryGetProperty("muted",out var muted)&&muted.ValueKind==JsonValueKind.True;
            channel.Health+=" · "+(videoMuted?"player silenciado":channel.OutputMuted?"saída silenciada":channel.Browser.CoreWebView2?.IsDocumentPlayingAudio==true?"áudio detectado":"sem áudio detectado");
            channel.Page.ToolTipText=channel.Key+" · "+channel.Health;
            if(m.TryGetProperty("reload",out var reload)&&reload.ValueKind==JsonValueKind.True)RecoverStream(channel);
            RefreshLiveSidebar();
        }catch(Exception ex)when(ex is JsonException or InvalidOperationException){}
    }
    private void RecoverStream(StreamTab channel)
    {
        if(channel.ManualAccess||!recoveryEnabled||IsDisposed||channel.Browser.IsDisposed||channel.Browser.CoreWebView2==null||!recoveryPolicy.TryReload(channel.Key,DateTime.UtcNow))return;
        channel.Health="Recarregando esta live";
        try{channel.Browser.CoreWebView2.Reload();}catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }

    private void ReloadSelectedLive()
    {
        if (IsDisposed || tabs.SelectedTab?.Tag is not string key) return;
        if (!openChannels.TryGetValue(key, out var selected) || selected.Browser.IsDisposed) return;
        var core = selected.Browser.CoreWebView2;
        if (core == null) return;
        // WebView2.Reload() keeps this account's cookies and authentication.
        core.Reload();
    }

    private void CloseSelectedTab()
    {
        if (tabs.SelectedTab?.Tag is not string key) return;
        if (openChannels.TryGetValue(key, out var channel))
        {
            suppressed.Add(key);
            RemoveTab(channel);
        }
    }

    private void RemoveTab(StreamTab channel)
    {
        if (!openChannels.Remove(channel.Key)) return;
        offlineTicks.Remove(channel.Key);
        directTwitchReads.Remove(channel.Key);
        recoveryPolicy.Forget(channel.Key);
        if (ReferenceEquals(tabs.SelectedTab, channel.Page))
        {
            var replacement = tabs.TabPages.Cast<TabPage>()
                .FirstOrDefault(p => !ReferenceEquals(p, channel.Page));
            if (replacement != null) tabs.SelectedTab = replacement;
        }
        tabs.TabPages.Remove(channel.Page);
        channel.Page.Dispose(); // Fecha somente o WebView2 dessa guia.
        RefreshLiveSidebar();
        OpenChannelsChanged?.Invoke();
    }

    public async Task SynchronizeOnlineAsync(
        IReadOnlyDictionary<string, bool> statuses, bool freshStatusSnapshot = true, bool manageOpenings = true)
    {
        if (IsDisposed) return;
        foreach(var tab in openChannels.Values.ToArray()){var parts=tab.Key.Split(':',2);if(!tab.ManualAccess&&ChannelAllowed?.Invoke(parts[0],parts[1])==false)RemoveTab(tab);}
        var snapshot = statuses.ToArray();
        lastOnline.Clear();
        foreach (var item in snapshot) lastOnline[item.Key] = item.Value;
        foreach (var item in snapshot.Where(x => !x.Value)) suppressed.Remove(item.Key);

        // Only a NEW real API status refresh counts towards an offline confirmation.
        // Cache replays, user toggles and Kick points updates must never advance it.
        // This applies even when auto-replacement is disabled.
        if (freshStatusSnapshot)
        {
            foreach (var channel in openChannels.Values.ToArray())
            {
                if(channel.ManualAccess)continue;
                bool? status=lastOnline.TryGetValue(channel.Key,out var currentStatus)?currentStatus:null;
                if(recoveryPolicy.Observe(channel.Key,status))RecoverStream(channel);
                if (!lastOnline.TryGetValue(channel.Key, out bool online) || online)
                {
                    offlineTicks.Remove(channel.Key); // Unknown status is not "offline".
                    continue;
                }
                int count = offlineTicks.TryGetValue(channel.Key, out int old) ? old + 1 : 1;
                if (count >= 2)
                {
                    RemoveTab(channel);
                }
                else offlineTicks[channel.Key] = count;
            }
        }
        RefreshLiveSidebar();
        if(!manageOpenings)return;
        if (autoUpdating) return;
        autoUpdating = true;
        bool limitAtStart=autoCheck.Checked;
        try
        {
            var onlineTwitch=snapshot.Where(x=>x.Value&&x.Key.StartsWith("Twitch:",StringComparison.OrdinalIgnoreCase)&&!suppressed.Contains(x.Key)&&ChannelAllowed?.Invoke("Twitch",x.Key.Split(':',2)[1])!=false)
                .OrderByDescending(x=>openChannels.ContainsKey(x.Key)).ThenByDescending(x=>sessionBalances.TryGetValue(x.Key,out var balance)?balance.Points:-1).ThenBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToArray();
            var twitchTargets=LiveWindowPolicy.SelectTargets("Twitch",onlineTwitch.Select(x=>x.Key),openChannels.ToDictionary(x=>x.Key,x=>x.Value.AutoOpened,StringComparer.OrdinalIgnoreCase),lastOnline,AutomaticTwitchLimit);
            foreach(var page in openChannels.Values.ToArray())if(page.AutoOpened&&page.Key.StartsWith("Twitch:")&&!twitchTargets.Contains(page.Key)&&lastOnline.TryGetValue(page.Key,out bool stillLive)&&stillLive)RemoveTab(page);
            foreach (var item in onlineTwitch.Where(x=>twitchTargets.Contains(x.Key)))
            {
                if (IsDisposed) return;
                if (!lastOnline.TryGetValue(item.Key, out bool stillOnline) || !stillOnline) continue;
                if (openChannels.ContainsKey(item.Key) || suppressed.Contains(item.Key)||ChannelAllowed?.Invoke("Twitch",item.Key.Split(':',2)[1])==false) continue;
                var parts = item.Key.Split(':', 2);
                if (parts.Length != 2) continue;
                await OpenChannelAsync("Twitch", parts[1], focus: false, autoOpened: true);
                await Task.Delay(2400);
            }

            // Checked limits automatic Kick tabs; unchecked opens every online partner.
            var onlineKick = snapshot.Where(x => x.Value &&
                x.Key.StartsWith("Kick:", StringComparison.OrdinalIgnoreCase) &&
                !suppressed.Contains(x.Key)&&ChannelAllowed?.Invoke("Kick",x.Key.Split(':',2)[1])!=false)
                .OrderByDescending(x => kickPoints.TryGetValue(x.Key, out var total) ? total : -1)
                .ThenByDescending(x => openChannels.ContainsKey(x.Key))
                .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var target=LiveWindowPolicy.SelectTargets("Kick",onlineKick.Select(x=>x.Key),openChannels.ToDictionary(x=>x.Key,x=>x.Value.AutoOpened,StringComparer.OrdinalIgnoreCase),lastOnline,AutomaticKickLimit);

            foreach (var channel in openChannels.Values.ToArray())
                if (channel.AutoOpened && channel.Key.StartsWith("Kick:", StringComparison.OrdinalIgnoreCase) &&
                    !target.Contains(channel.Key) &&
                    // Do not remove on an API failure/unknown status.
                    lastOnline.TryGetValue(channel.Key, out bool isOnline) && isOnline)
                    RemoveTab(channel);

            foreach (var item in onlineKick.Where(x => target.Contains(x.Key)))
            {
                if (IsDisposed) return;
                if (!lastOnline.TryGetValue(item.Key, out bool stillOnline) || !stillOnline ||
                    suppressed.Contains(item.Key)) continue;
                if (openChannels.ContainsKey(item.Key)) continue;
                var parts = item.Key.Split(':', 2);
                if (parts.Length != 2) continue;
                await OpenChannelAsync("Kick", parts[1], focus: false, autoOpened: true);
                await Task.Delay(2400);
            }
        }
        finally {
            autoUpdating = false;
            if(!IsDisposed&&limitAtStart!=autoCheck.Checked)await SynchronizeOnlineAsync(new Dictionary<string,bool>(lastOnline,StringComparer.OrdinalIgnoreCase),freshStatusSnapshot:false);
        }
    }

    internal int AutomaticKickLimit => autoCheck.Checked ? kickLimit : 4;

    public void SeedKnownKickPoints(string channel, int points)
    {
        if (!Regex.IsMatch(channel, "^[A-Za-z0-9_.-]{2,25}$") || points < 0) return;
        kickPoints[$"Kick:{channel}"] = points;
    }

    // Executed in the official Kick page. On avatar/menu interaction, observe the
    // visible account dropdown briefly and store the OWN verified username for
    // the next lightweight native scan (runs every ~6 s). Never auto-clicks pages.
    private const string KickOwnProfileMenuObserverScript = """
(() => {
  if (!/(^|\.)kick\.com$/i.test(location.hostname) || window.__gpfKickObserverInstalled) return;
  window.__gpfKickObserverInstalled = true;
  const valid = text => {
    const value = String(text || '').trim().replace(/^@/, '');
    return /^[a-z0-9_.-]{2,25}$/i.test(value) &&
      !/^(?:profile|perfil|account|conta|settings|configura[cç][aã]o|logout|sair|dashboard|home|channel|canal)$/i.test(value)
      ? value : null;
  };
  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).visibility !== 'hidden';
  const menuSelector = [
    '[role="menu"]', '[data-testid="user-menu"]', '[data-testid="account-menu"]',
    '[data-testid="profile-dropdown"]', '[data-state="open"][role="dialog"]',
    '[class*="user-menu" i]', '[class*="profile-dropdown" i]',
    '[class*="account-dropdown" i]'
  ].join(',');
  function readMenu() {
    for (const menu of document.querySelectorAll(menuSelector)) {
      if (!visible(menu)) continue;
      const body = (menu.innerText || '').slice(0, 2000);
      // Only account settings/profile/logout menus, NOT streamer/profile pages.
      if (!/(?:log\s*out|logout|sair|sign\s*out|settings|configura[cç][oõ]es|my\s+channel|meu\s+canal|my\s+profile|meu\s+perfil)/i.test(body)) continue;
      const labeled = menu.querySelectorAll(
        '[data-testid*="username" i], [class*="username" i], [class*="user-name" i], [class*="display-name" i]');
      for (const el of labeled) {
        if (!visible(el)) continue;
        const nick = valid(el.textContent);
        if (nick) { window.__gpfKickOwnNick = nick; return; }
      }
      for (const a of menu.querySelectorAll('a[href]')) {
        if (!visible(a) || !/^(?:meu\s+canal|my\s+channel|your\s+channel|seu\s+canal)$/i.test((a.textContent || '').trim())) continue;
        const href = a.getAttribute('href') || '';
        const match = href.match(/^\/?([a-z0-9_.-]{2,25})\/?(?:[?#].*)?$/i);
        const nick = match && valid(match[1]);
        if (nick) { window.__gpfKickOwnNick = nick; return; }
      }
      const topLines = body.split(/\n+/).map(s => s.trim()).filter(Boolean).slice(0, 4);
      for (const line of topLines) {
        const nick = valid(line);
        if (nick) { window.__gpfKickOwnNick = nick; return; }
      }
    }
  }
  let observer = null;
  let stopTimer = 0;
  let scheduled = false;
  function scheduleRead() {
    if (scheduled) return;
    scheduled = true;
    setTimeout(() => { scheduled = false; readMenu(); }, 150);
  }
  function watchMenu() {
    if (observer) observer.disconnect();
    observer = new MutationObserver(scheduleRead);
    observer.observe(document.body, { childList: true, subtree: true });
    scheduleRead();
    clearTimeout(stopTimer);
    stopTimer = setTimeout(() => { observer?.disconnect(); observer = null; }, 12000);
  }
  document.addEventListener('click', event => {
    const target = event.target instanceof Element ? event.target : null;
    const trigger = target?.closest('button, [role="button"]');
    if (!trigger) return;
    const rect = trigger.getBoundingClientRect();
    const attrs = [trigger.getAttribute('data-testid'), trigger.getAttribute('aria-label'),
      trigger.getAttribute('title'), trigger.className].join(' ').toLowerCase();
    const explicit = /(?:profile.menu|user.menu|account.menu|user.avatar|profile.avatar|account.avatar)/i.test(attrs);
    const topRightAvatar = rect.top < 175 && rect.right > innerWidth * 0.65 &&
      (trigger.querySelector('img') || target.closest('img'));
    if (explicit || topRightAvatar) watchMenu();
  }, true);
})()
""";

    private const string StreamingLoginScript = """
(() => {
  const host = location.hostname.toLowerCase();
  const platform = /(^|\.)twitch\.tv$/.test(host) ? 'Twitch' :
    /(^|\.)kick\.com$/.test(host) ? 'Kick' : null;
  if (!platform) return null;
  const clean = v => String(v ?? '').replace(/\s+/g, ' ').trim();
  const valid = v => /^[A-Za-z0-9_.-]{2,25}$/.test(v);
  const visible = e => !!e && e.getClientRects().length > 0 &&
    getComputedStyle(e).visibility !== 'hidden';
  const get = (root, selector) => {
    try { return [...root.querySelectorAll(selector)].filter(visible); } catch { return []; }
  };
  const exact = value => {
    const v = clean(value).replace(/^@/, '');
    return valid(v) && !/^(?:login|logout|profile|settings|channel|account|twitch|kick|subscribe|dashboard|follow|following)$/i.test(v) ? v : null;
  };
  const usernameFromLabel = value => {
    const valueText = clean(value);
    let m = valueText.match(/(?:logged\s+in\s+as|signed\s+in\s+as|account\s*[:：]|usu[aá]rio\s*[:：]|avatar\s+(?:of|de)|profile\s+(?:of|de))\s*@?([A-Za-z0-9_.-]{2,25})(?:\b|$)/i);
    if (m) return exact(m[1]);
    return null;
  };
  const top = document.querySelector('header') || document.querySelector('nav[aria-label*="top" i]');
  const buttons = top ? get(top, 'button, [role="button"]') : [];
  const loginVisible = buttons.some(e => /^(?:log in|sign in|entrar|login)$/i.test(clean(e.innerText)));
  if (loginVisible) return { platform, loggedOut: true };
  if (platform === 'Kick' && window.__gpfKickOwnNick) {
    const verifiedOwnNick = exact(window.__gpfKickOwnNick);
    if (verifiedOwnNick) return { platform, username: verifiedOwnNick };
  }
  const selectors = platform === 'Twitch' ? [
    '[data-a-target="user-display-name"]',
    '[data-test-selector="user-display-name"]',
    '[data-a-target="user-menu-username"]',
    '[data-test-selector="user-menu-username"]'
  ] : [
    '[data-testid="user-menu-username"]',
    '[data-testid="account-username"]'
  ];
  for (const el of get(document, selectors.join(','))) {
    const name = exact(el.textContent);
    if (name) return { platform, username: name };
  }
  const triggers = platform === 'Twitch' ? [
    '[data-a-target="user-menu-toggle"]', '[data-test-selector="user-menu-toggle"]'
  ] : [
    '[data-testid="user-menu-toggle"]', '[data-testid="profile-menu-trigger"]',
    '[aria-label*="account menu" i]', '[aria-label*="profile menu" i]'
  ];
  for (const el of get(document, triggers.join(','))) {
    for (const a of [el.getAttribute('title'), el.getAttribute('aria-label'),
      ...[...el.querySelectorAll('img[alt], [title], [aria-label]')].slice(0, 3)
        .flatMap(n => [n.getAttribute('alt'), n.getAttribute('aria-label'), n.getAttribute('title')])]) {
      const name = usernameFromLabel(a);
      if (name) return { platform, username: name };
    }
  }
  const menus = platform === 'Twitch' ? [
    '[data-a-target="user-menu-dropdown"]', '[data-test-selector="user-menu-dropdown"]',
    '[data-a-target="user-menu-popover"]'
  ] : [
    '[data-testid="user-menu"]', '[data-testid="profile-dropdown"]',
    '[role="menu"][data-state="open"]', '[data-testid="account-menu"]'
  ];
  for (const menu of get(document, menus.join(','))) {
    for (const el of get(menu, '[data-testid*="username" i], [data-a-target*="username" i], strong, b')) {
      const name = exact(el.textContent);
      if (name) return { platform, username: name };
    }
    for (const a of get(menu, 'a[href]')) {
      const href = a.getAttribute('href') || '';
      if (/\/settings|\/dashboard|\/logout|\/subscriptions/i.test(href)) continue;
      const m = href.match(/^\/?([A-Za-z0-9_.-]{2,25})\/?$/);
      const name = m && exact(m[1]);
      if (name && /^(?:my channel|your channel|meu canal|channel|canal)$/i.test(clean(a.textContent)))
        return { platform, username: name };
    }
  }
  return { platform, pending: true, signedIn: platform==='Twitch'&&get(document,triggers.join(',')).length>0 };
})()
""";

    private async Task DetectStreamingLoginsAsync()
    {
        if (checkingLogin || IsDisposed) return;
        checkingLogin = true;
        try
        {
            foreach (var platform in new[] { "Twitch", "Kick" })
            {
                var candidates = openChannels.Values
                    .Where(x => x.Key.StartsWith(platform + ":", StringComparison.OrdinalIgnoreCase) &&
                        !x.Browser.IsDisposed && x.Browser.CoreWebView2 != null)
                    .OrderByDescending(x => ReferenceEquals(x.Page, tabs.SelectedTab))
                    .Take(3) // Prefer the active official page; avoid scanning 20+ WebViews.
                    .ToArray();
                foreach (var channel in candidates)
                {
                    try
                    {
                        var uri = channel.Browser.CoreWebView2!.Source;
                        if (!Uri.TryCreate(uri, UriKind.Absolute, out var address) ||
                            !(platform == "Twitch" && (address.Host.Equals("www.twitch.tv", StringComparison.OrdinalIgnoreCase) ||
                                address.Host.Equals("twitch.tv", StringComparison.OrdinalIgnoreCase)) ||
                              platform == "Kick" && (address.Host.Equals("kick.com", StringComparison.OrdinalIgnoreCase) ||
                                address.Host.Equals("www.kick.com", StringComparison.OrdinalIgnoreCase)))) continue;
                        var json = await channel.Browser.CoreWebView2.ExecuteScriptAsync(StreamingLoginScript);
                        if (IsDisposed) return;
                        using var doc = System.Text.Json.JsonDocument.Parse(json);
                        var r = doc.RootElement;
                        if (r.ValueKind != System.Text.Json.JsonValueKind.Object) continue;
                        if (r.TryGetProperty("loggedOut", out var outEl) && outEl.ValueKind == System.Text.Json.JsonValueKind.True)
                        {
                            // Another tab may be logged in or still loading; never clear a verified nick here.
                            continue;
                        }
                        string? nick=r.TryGetProperty("username",out var nickEl)&&nickEl.ValueKind==System.Text.Json.JsonValueKind.String?nickEl.GetString():null;
                        if(nick==null&&platform=="Twitch")
                            nick=await ReadTwitchProfileLoginAsync(channel.Browser.CoreWebView2,r.TryGetProperty("signedIn",out var signedIn)&&signedIn.ValueKind==JsonValueKind.True);
                        if (nick == null || !Regex.IsMatch(nick, "^[A-Za-z0-9_.-]{2,25}$")) continue;
                        if (!knownLogins.TryGetValue(platform, out var old) ||
                            !old.Equals(nick, StringComparison.OrdinalIgnoreCase))
                        {
                            knownLogins[platform] = nick;
                            StreamingLoginUpdated?.Invoke(platform, nick);
                            foreach(var live in openChannels.Values.Where(c=>c.Key.StartsWith(platform+":",StringComparison.OrdinalIgnoreCase)).ToArray()){
                                await ConfigureEfficiencyPageAsync(live);
                                if(platform=="Twitch"&&live.Browser.CoreWebView2!=null&&!live.Browser.IsDisposed)
                                    await live.Browser.CoreWebView2.ExecuteScriptAsync("window.__spkBonus?.refresh();void 0;");
                            }
                        }
                        break; // Identified the account itself; do not scan other channel headers.
                    }
                    catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException)
                    {
                    }
                }
            }
        }
        finally { checkingLogin = false; }
    }

    internal static async Task<string?> ReadTwitchProfileLoginAsync(CoreWebView2 core,bool signedIn)
    {
        if(!signedIn||!Uri.TryCreate(core.Source,UriKind.Absolute,out var source)||source.Scheme!="https"||source.Host is not ("www.twitch.tv" or "twitch.tv"))return null;
        // Only the non-secret login label is read. Session/auth cookie values never
        // leave the WebView profile, and a visible signed-in account control is required.
        var cookies=await core.CookieManager.GetCookiesAsync("https://www.twitch.tv");
        var label=cookies.FirstOrDefault(cookie=>cookie.Name=="login"&&cookie.Domain.TrimStart('.').ToLowerInvariant() is "twitch.tv" or "www.twitch.tv");
        string? login=label?.Value;
        return login!=null&&Regex.IsMatch(login,"^[A-Za-z0-9_]{2,25}$")?login:null;
    }

    private const string KickPointsScript = """
(() => {
  if (!/(^|\.)kick\.com$/i.test(location.hostname)) return null;
  const clean = v => String(v ?? '').replace(/[\u00a0\u202f]/g, ' ').replace(/\s+/g, ' ').trim();
  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).visibility !== 'hidden' && getComputedStyle(el).display !== 'none';
  const parse = raw => {
    let v = clean(raw).replace(/^(?:channel[ -]?points?|community[ -]?points?|pontos?(?: do canal)?)\s*[:\-]?\s*/i,'').replace(/\s*(?:channel[ -]?points?|community[ -]?points?|pontos?(?: do canal)?)\s*$/i,'').replace(/\s+/g, '');
    v = v.replace(/^(?:pontos?|points?|saldo|balance)[:：-]?/i, '')
      .replace(/(?:pontos?|points?)$/i, '');
    const compact = v.match(/^(\d{1,7}(?:[.,]\d{1,2})?)\s*(k|mil|m|milh(?:ão|ões|ao|oes))$/i);
    if (compact) {
      const million = /^(?:m|milh)/i.test(compact[2]) && !/^mil$/i.test(compact[2]);
      const points = Math.round(Number(compact[1].replace(',', '.')) * (million ? 1000000 : 1000));
      return Number.isSafeInteger(points) && points >= 0 ? { points, approximate: true } : null;
    }
    if (!/^(?:\d{1,9}|\d{1,3}(?:[.,]\d{3}){1,3})$/.test(v)) return null;
    const points = Number(v.replace(/[.,]/g, ''));
    return Number.isSafeInteger(points) && points >= 0 ? { points, approximate: false } : null;
  };
  // Prefer balances whose surrounding attributes explicitly mention channel points.
  const pointSelectors = '[data-testid*="point" i], [aria-label*="point" i], [aria-label*="ponto" i], [title*="point" i], [title*="ponto" i], [class*="channel-point" i], [class*="channel_point" i], [class*="reward-point" i]';
  const roots = [...document.querySelectorAll(pointSelectors)].filter(visible);
  const chatSelectors = '[class*="chatroom" i], [class*="chat-container" i], [data-chat], [class*="chat-input" i]';
  const chats = [...document.querySelectorAll(chatSelectors)].filter(visible);
  for (const container of chats) for (const button of container.querySelectorAll('button,[role="button"]')) {
    if (!visible(button)) continue;
    const attrs = [button.getAttribute('aria-label'),button.getAttribute('title'),button.className,
      ...[...button.querySelectorAll('[data-ds-icon],svg,[aria-label],[title]')].slice(0, 8)
        .map(el => [el.getAttribute('data-ds-icon'),el.getAttribute('aria-label'),el.getAttribute('title')].join(' '))].join(' ');
    if (/(?:channel.?point|pontos?|reward.?point)/i.test(attrs)) roots.push(button);
  }
  const scored = new Map();
  function register(raw, score) {
    const result = parse(raw);
    if (!result) return;
    const key = result.points + ':' + result.approximate;
    const existing = scored.get(key);
    if (!existing || existing.score < score) scored.set(key, {...result, score});
  }
  for (const root of roots) {
    const attrs = [root.getAttribute('aria-label'),root.getAttribute('title'),root.getAttribute('data-testid'),root.className].join(' ');
    const named = /(?:channel.?point|pontos?|reward.?point)/i.test(attrs);
    const base = named ? 8 : 3;
    register(root.innerText || root.textContent, base);
    register(root.getAttribute('aria-label'), base + 1);
    register(root.getAttribute('title'), base + 1);
    // Balance is usually in a small span; avoid unrelated viewer/chat counts.
    for (const leaf of root.querySelectorAll('span,strong,b,[class*="balance" i],[data-testid]')) {
      if (!visible(leaf) || leaf.children.length > 1) continue;
      register(leaf.innerText || leaf.textContent, base + (leaf.children.length === 0 ? 2 : 1));
    }
  }
  if (!scored.size) return null;
  const list = [...scored.values()].sort((a,b) => b.score-a.score);
  const exactBalances=list.filter(item=>!item.approximate&&item.score>=8);
  const candidates=exactBalances.length?exactBalances:list;
  const top = candidates.filter(item => item.score === candidates[0].score);
  // Multiple distinct high-confidence balances = ambiguous, never guess.
  let selected = top.length === 1 ? top[0] : null;
  if (!selected) {
    const exact = top.filter(v => !v.approximate);
    const approx = top.filter(v => v.approximate);
    if (exact.length === 1 && approx.every(v => Math.abs(exact[0].points-v.points) <=
        Math.max(50, Math.round(v.points * .05)))) selected = exact[0];
  }
  if (!selected) return null;
  return { channel: location.pathname.split('/').filter(Boolean)[0]?.toLowerCase() || '',
    points: selected.points, approximate: selected.approximate, observedAt:Date.now() };
})()
""";

    private async Task ReadKickPointsAsync()
    {
        if (readingPoints || IsDisposed) return;
        readingPoints = true;
        bool changed = false;
        try
        {
            foreach (var channel in openChannels.Values.ToArray())
            {
                if (!channel.Key.StartsWith("Kick:", StringComparison.OrdinalIgnoreCase) ||
                    channel.Browser.IsDisposed || channel.Browser.CoreWebView2 == null) continue;
                try
                {
                    var source = channel.Browser.CoreWebView2.Source;
                    if (!Uri.TryCreate(source, UriKind.Absolute, out var address) ||
                        !(address.Host.Equals("kick.com", StringComparison.OrdinalIgnoreCase) ||
                          address.Host.Equals("www.kick.com", StringComparison.OrdinalIgnoreCase))) continue;
                    var result = await channel.Browser.CoreWebView2.ExecuteScriptAsync(KickPointsScript);
                    if (IsDisposed) return;
                    using var doc = System.Text.Json.JsonDocument.Parse(result);
                    if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object ||
                        !doc.RootElement.TryGetProperty("channel", out var nameEl) ||
                        !doc.RootElement.TryGetProperty("points", out var pointsEl) ||
                        nameEl.ValueKind != System.Text.Json.JsonValueKind.String ||
                        !pointsEl.TryGetInt32(out int points)) continue;
                    string name = nameEl.GetString() ?? "";
                    if (points < 0 || !channel.Key.Equals($"Kick:{name}", StringComparison.OrdinalIgnoreCase)) continue;
                    if (kickPoints.TryGetValue(channel.Key, out int old) && old == points) continue;
                    kickPoints[channel.Key] = points;
                    bool approximate = doc.RootElement.TryGetProperty("approximate", out var a) &&
                        a.ValueKind == System.Text.Json.JsonValueKind.True;
                    KickPointsUpdated?.Invoke(name, points, approximate,PointsReadTime(doc.RootElement));
                    changed = true;
                }
                catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or ArgumentException)
                {
                }
            }
        }
        finally { readingPoints = false; }
        if (changed && autoCheck.Checked && !IsDisposed)
            await SynchronizeOnlineAsync(lastOnline.ToDictionary(x => x.Key, x => x.Value,
                StringComparer.OrdinalIgnoreCase), freshStatusSnapshot: false);
    }

    private void ToggleAudio()
    {
        if(OutputMuteRequested!=null)OutputMuteRequested(!audioMuted);
        else SetOutputMuted(!audioMuted);
    }
    public void SetOutputMuted(bool muted)
    {
        if(IsDisposed)return;
        audioMuted=muted;
        muteMenuItem.Text=muted?"Ativar som de todas as lives (Ctrl+M)":"Silenciar todas as lives (Ctrl+M)";
        muteOutputButton.Text=muted?"Ativar som":"Silenciar todas";
        foreach (var item in openChannels.Values)
        {
            item.OutputMuted=muted;
            ApplyChannelOutputMute(item);
        }
        UpdateSidebarRows();
    }

    private void HandleShortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.M)
        {
            ToggleAudio();
            e.Handled = true;
        }
    }

    // Channels are selected in the sidebar; the native tab strip only duplicated it.
    private sealed class LivePages : TabControl
    {
        public override Rectangle DisplayRectangle => ClientRectangle;
        protected override void WndProc(ref Message message)
        {
            const int AdjustTabPageRectangle = 0x1328;
            if (message.Msg == AdjustTabPageRectangle && !DesignMode) {
                message.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref message);
        }
    }
}
