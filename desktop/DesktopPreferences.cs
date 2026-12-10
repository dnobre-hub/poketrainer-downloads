using System.Text.Json;

namespace G_Pokefarm;

internal sealed class DesktopPreferences
{
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "G_Pokefarm");
    internal static string FilePath => Path.Combine(Folder, "desktop-settings.json");
    internal static readonly int[] FpsChoices = [0, 15, 30, 60];
    internal static readonly int[] ReloadChoices = [0, 15, 30, 60, 120, 180, 360, 720, 1440];
    internal static readonly string[] NoticeKeys = ["shiny-seen", "shiny-captured", "market-sale", "rare-drops"];
    public int Fps { get; set; }
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool AutoStartLives { get; set; }
    public bool KeepLivesInBackground { get; set; } = true;
    public int StartupLiveDelayMinutes { get; set; } = 1;
    public bool CloseToTray { get; set; }
    public bool LiveChatsHidden { get; set; }
    public int ReloadMinutes { get; set; }
    public int[] OpenAccounts { get; set; } = [];
    public Dictionary<string, bool> MobileNotifications { get; set; } = NoticeKeys.ToDictionary(k => k, _ => true);
    public Dictionary<string, bool> DesktopNotifications { get; set; } = NoticeKeys.ToDictionary(k => k, _ => true);
    public string SaleCurrency { get; set; } = "all";
    public Dictionary<string, ExtensionPreference> Extensions { get; set; } = new();

    internal void Normalize()
    {
        if (!FpsChoices.Contains(Fps)) Fps = 0;
        if (!ReloadChoices.Contains(ReloadMinutes)) ReloadMinutes = 0;
        if (StartupLiveDelayMinutes is not (1 or 2)) StartupLiveDelayMinutes = 1;
        OpenAccounts = (OpenAccounts ?? []).Where(i => i is >= 1 and <= 4).Distinct().Order().ToArray();
        MobileNotifications = NormalizeNotices(MobileNotifications);
        DesktopNotifications = NormalizeNotices(DesktopNotifications);
        if (SaleCurrency is not ("all" or "gold" or "gems")) SaleCurrency = "all";
        Extensions ??= new();
        Extensions.Remove("mhnplloljgchpfpcpbhmcokmnefodjnh");
    }
    internal static DesktopPreferences Load()
    {
        try { var p = JsonSerializer.Deserialize<DesktopPreferences>(File.ReadAllText(FilePath), Json) ?? new(); p.Normalize(); return p; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    internal void Save()
    {
        Normalize(); Directory.CreateDirectory(Folder);
        string temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json)); File.Move(temp, FilePath, true);
    }
    private static Dictionary<string,bool> NormalizeNotices(Dictionary<string,bool>? input)
    {
        var result = NoticeKeys.ToDictionary(k => k, k => input?.GetValueOrDefault(k, true) ?? true);
        if (input != null && !input.ContainsKey("rare-drops")) {
            string[] old = ["boss-token", "key-fragment", "shiny-stone", "bike-fragment", "sacrifice-bone", "other-drops"];
            result["rare-drops"] = old.Any(k => input.GetValueOrDefault(k, true));
        }
        return result;
    }
    internal bool AllowsNotice(string kind, string title, string? currency = null) => Allows(MobileNotifications, kind, currency);
    internal bool AllowsDesktopNotice(string kind, string? currency = null) => Allows(DesktopNotifications, kind, currency);
    private bool Allows(Dictionary<string,bool> values, string kind, string? currency) =>
        values.GetValueOrDefault(kind == "item" ? "rare-drops" : kind, true) && (kind != "market-sale" || SaleCurrency == "all" || currency == SaleCurrency);
    internal static string DropCategory(string title)
    {
        string n = title.ToLowerInvariant();
        if (n.Contains("boss token")) return "boss-token";
        if (n.Contains("chave")) return "key-fragment";
        if (n.Contains("shiny stone")) return "shiny-stone";
        if (n.Contains("bicicleta")) return "bike-fragment";
        if (n.Contains("osso") || n.Contains("sacrif")) return "sacrifice-bone";
        return "other-drops";
    }
}

internal sealed class ExtensionPreference
{
    public string Version { get; set; } = "";
    public string Package { get; set; } = "";
    public int[] EnabledAccounts { get; set; } = [];
}
