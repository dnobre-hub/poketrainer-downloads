using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace G_Pokefarm;

// Consulta SOMENTE as APIs oficiais e os canais cadastrados. Nenhuma automação
// de reprodução, nenhuma coleta de senha/cookie/token do jogo.
public sealed class StreamMonitorService : IDisposable
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public sealed record Channel(string Platform, string Name);
    public sealed record Status(string Platform, string Name, bool? Online,
        string? Title = null, int? Viewers = null, string? Error = null);

    public async Task<IReadOnlyList<Status>> CheckAsync(IReadOnlyList<Channel> channels,
        CancellationToken cancellationToken = default)
    {
        var unique = channels
            .Where(c => (c.Platform == "Twitch" || c.Platform == "Kick") && Valid(c.Name))
            .GroupBy(c => $"{c.Platform}:{c.Name}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(150).ToArray();
        var result = new List<Status>();
        result.AddRange(await CheckTwitchAsync(unique.Where(c => c.Platform == "Twitch").ToArray(), cancellationToken));
        result.AddRange(await CheckKickAsync(unique.Where(c => c.Platform == "Kick").ToArray(), cancellationToken));
        return result;
    }

    private static bool Valid(string name) => name.Length is >= 2 and <= 25 &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');

    private async Task<IReadOnlyList<Status>> CheckTwitchAsync(Channel[] channels, CancellationToken ct)
    {
        if (channels.Length == 0) return Array.Empty<Status>();
        string? clientId = Environment.GetEnvironmentVariable("GPOKEFARM_TWITCH_CLIENT_ID");
        string? token = Environment.GetEnvironmentVariable("GPOKEFARM_TWITCH_TOKEN");
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(token))
            return channels.Select(c => new Status(c.Platform, c.Name, null, Error: "Twitch não autorizada")).ToArray();

        var output = new List<Status>();
        foreach (var batch in channels.Chunk(100))
        {
            try
            {
                string query = string.Join("&", batch.Select(c => "user_login=" + Uri.EscapeDataString(c.Name)));
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.twitch.tv/helix/streams?" + query);
                request.Headers.Add("Client-Id", clientId);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var response = await http.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                {
                    string error = response.StatusCode == HttpStatusCode.Unauthorized
                        ? "Credenciais Twitch inválidas ou expiradas"
                        : $"Twitch HTTP {(int)response.StatusCode}";
                    output.AddRange(batch.Select(c => new Status(c.Platform, c.Name, null, Error: error)));
                    continue;
                }
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var live = new Dictionary<string, (string? title, int? viewers)>(StringComparer.OrdinalIgnoreCase);
                if (json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
                    foreach (var item in data.EnumerateArray())
                    {
                        string name = item.TryGetProperty("user_login", out var login) ? login.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(name)) continue;
                        string? title = item.TryGetProperty("title", out var t) ? t.GetString() : null;
                        int? viewers = item.TryGetProperty("viewer_count", out var v) && v.TryGetInt32(out int n) ? n : null;
                        live[name] = (title, viewers);
                    }
                output.AddRange(batch.Select(c => live.TryGetValue(c.Name, out var detail)
                    ? new Status("Twitch", c.Name, true, detail.title, detail.viewers)
                    : new Status("Twitch", c.Name, false)));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                output.AddRange(batch.Select(c => new Status("Twitch", c.Name, null, Error: "Twitch indisponível")));
            }
        }
        return output;
    }

    private async Task<IReadOnlyList<Status>> CheckKickAsync(Channel[] channels, CancellationToken ct)
    {
        if (channels.Length == 0) return Array.Empty<Status>();
        string? token = Environment.GetEnvironmentVariable("GPOKEFARM_KICK_TOKEN");
        if (string.IsNullOrWhiteSpace(token))
            return channels.Select(c => new Status(c.Platform, c.Name, null, Error: "Kick não autorizada")).ToArray();

        var output = new List<Status>();
        foreach (var batch in channels.Chunk(50))
        {
            try
            {
                string query = string.Join("&", batch.Select(c => "slug=" + Uri.EscapeDataString(c.Name)));
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.kick.com/public/v1/channels?" + query);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var response = await http.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                {
                    string error = response.StatusCode == HttpStatusCode.Unauthorized
                        ? "Credencial Kick inválida ou expirada"
                        : $"Kick HTTP {(int)response.StatusCode}";
                    output.AddRange(batch.Select(c => new Status("Kick", c.Name, null, Error: error)));
                    continue;
                }
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var found = new Dictionary<string, (bool online, string? title, int? viewers)>(StringComparer.OrdinalIgnoreCase);
                if (json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
                    foreach (var item in data.EnumerateArray())
                    {
                        string slug = item.TryGetProperty("slug", out var s) ? s.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(slug)) continue;
                        string? title = item.TryGetProperty("stream_title", out var t) ? t.GetString() : null;
                        bool live = false;
                        int? viewers = null;
                        if (item.TryGetProperty("stream", out var stream) && stream.ValueKind == JsonValueKind.Object)
                        {
                            live = stream.TryGetProperty("is_live", out var flag) && flag.ValueKind == JsonValueKind.True;
                            if (stream.TryGetProperty("viewer_count", out var v) && v.TryGetInt32(out int n)) viewers = n;
                        }
                        found[slug] = (live, title, viewers);
                    }
                output.AddRange(batch.Select(c => found.TryGetValue(c.Name, out var v)
                    ? new Status("Kick", c.Name, v.online, v.title, v.viewers)
                    : new Status("Kick", c.Name, null, Error: "Canal não retornado pela Kick")));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                output.AddRange(batch.Select(c => new Status("Kick", c.Name, null, Error: "Kick indisponível")));
            }
        }
        return output;
    }

    public void Dispose() => http.Dispose();
}
