using System.Text.Json;
using System.Text.RegularExpressions;
namespace G_Pokefarm;
internal sealed record AvailableUpdate(string Version,Uri DownloadUrl,string Sha256,string Notes);
internal static class UpdateChannel
{
    internal static Uri Https(string value)
    {
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.IsLoopback||!string.IsNullOrEmpty(uri.UserInfo)||!string.IsNullOrEmpty(uri.Fragment))
            throw new InvalidDataException("O canal de atualização precisa usar HTTPS.");
        return uri;
    }
    internal static Version ReleaseVersion(string text)
    {
        if(!Regex.IsMatch(text,@"^\d{1,4}\.\d{1,4}(?:\.\d{1,4})?(?:\.\d{1,4})?$")||!Version.TryParse(text,out var v))throw new InvalidDataException("Versão de atualização inválida.");
        return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
    }
    internal static AvailableUpdate Parse(string json,Uri feed)
    {
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        string version=root.GetProperty("version").GetString()??"";ReleaseVersion(version);
        var download=Https(root.GetProperty("downloadUrl").GetString()??"");
        if(!download.Host.Equals(feed.Host,StringComparison.OrdinalIgnoreCase)&&download.Host!="github.com")throw new InvalidDataException("O download não pertence ao canal configurado.");
        if(!download.AbsolutePath.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Instalador de atualização inválido.");
        string hash=root.GetProperty("sha256").GetString()??"";
        if(!Regex.IsMatch(hash,"^[a-fA-F0-9]{64}$"))throw new InvalidDataException("Identificação da atualização inválida.");
        string notes=root.TryGetProperty("notes",out var n)&&n.ValueKind==JsonValueKind.String?n.GetString()??"":"";
        return new(version,download,hash.ToUpperInvariant(),notes[..Math.Min(notes.Length,2000)]);
    }
}
