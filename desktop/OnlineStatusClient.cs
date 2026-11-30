using System.Net;
using System.Text.Json;


namespace G_Pokefarm;

// Public client: no activation token or machine identifier is transmitted.
internal sealed class OnlineStatusClient : IDisposable
{
    private const string TwitchGateway = "https://super-pokeidle-twitch-gateway.super-pokeidle.workers.dev/";
    private readonly HttpClient http;
    private readonly string directory;
    public OnlineStatusClient() : this(new HttpClientHandler { AllowAutoRedirect = false }, AppContext.BaseDirectory) { }

    internal OnlineStatusClient(HttpMessageHandler handler, string directory)
    {
        http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
        this.directory = directory;
    }

    internal static Uri ValidateBaseUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
            throw new HttpRequestException("Configure um endereço HTTPS válido para o serviço online.");
        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    public async Task<HttpResponseMessage> GetAsync(string path)
    {
        var platform = path.StartsWith("api/twitch/status?", StringComparison.Ordinal) ? "Twitch"
            : path.StartsWith("api/kick/status?", StringComparison.Ordinal) ? "Kick"
            : throw new HttpRequestException("Consulta de status inválida.");
        string? url = platform == "Twitch" ? TwitchGateway : null;
        try
        {
            var configPath = Path.Combine(directory, "online-services.json");
            if (File.Exists(configPath))
            {
                using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
                if (config.RootElement.TryGetProperty(platform + "BaseUrl", out var setting))
                    url = setting.GetString();
            }
            if (string.IsNullOrWhiteSpace(url))
                throw new HttpRequestException($"O serviço online da {platform} ainda não foi configurado pelo administrador.");
            var baseUri = ValidateBaseUrl(url);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, path));
            var response = await http.SendAsync(request);
            if (response.IsSuccessStatusCode) return response;
            var status = response.StatusCode;
            response.Dispose();
            throw new HttpRequestException(status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "O servidor online precisa ser atualizado para permitir acesso publico.",
                HttpStatusCode.NotFound => $"O servidor configurado não oferece consulta de status da {platform}.",
                HttpStatusCode.TooManyRequests => "Limite de consultas atingido. Aguarde e tente atualizar novamente.",
                _ => $"Serviço online da {platform} indisponível (HTTP {(int)status}). Tente novamente."
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            throw new HttpRequestException("Nao foi possivel ler a configuracao online.", ex);
        }
    }

    public void Dispose() => http.Dispose();
}
