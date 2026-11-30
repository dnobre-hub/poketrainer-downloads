using System.Text.Json;
using System.Text.RegularExpressions;

namespace G_Pokefarm;

// Key by the verified trainer, not by a reusable account slot.
internal sealed class PersonalToolsPreferences
{
    private readonly string path;
    private readonly bool defaultEnabled;
    private readonly Dictionary<string, bool> pvp = new(StringComparer.OrdinalIgnoreCase);
    internal PersonalToolsPreferences(string path, bool defaultEnabled = false)
    {
        this.path = path;
        this.defaultEnabled = defaultEnabled;
        try
        {
            if (File.Exists(path))
                foreach (var entry in JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(path)) ?? new())
                    if (Valid(entry.Key)) pvp[entry.Key] = entry.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }
    private static bool Valid(string nick) => Regex.IsMatch(nick, "^[A-Za-z0-9_.-]{2,32}$");
    internal bool Enabled(string nick) => pvp.TryGetValue(nick, out var enabled) ? enabled : defaultEnabled;
    internal bool Save(string nick, bool enabled)
    {
        if (!Valid(nick)) return false;
        var next = new Dictionary<string, bool>(pvp, StringComparer.OrdinalIgnoreCase) { [nick] = enabled };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(next));
            File.Move(path + ".tmp", path, overwrite: true);
            pvp[nick] = enabled;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
