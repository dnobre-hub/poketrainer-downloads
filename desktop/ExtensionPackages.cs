using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace G_Pokefarm;

internal sealed record ExtensionDefinition(string Id, string Name, string Author, string StoreUrl, string Description, string? SettingsPage, bool LiveOnly=false);
internal sealed record ExtensionPackage(string Version, string Package, string Directory);

internal static class ExtensionPackages
{
    internal const string RemovedHuntId = "mhnplloljgchpfpcpbhmcokmnefodjnh";
    internal const string RotomId = "olccbpdjdkbfgondiiaicmlifhbcggmk";
    internal const string BetterTtvId = "ajopnjidmegmdimjlfnijceegpefgped";
    internal static readonly ExtensionDefinition[] Catalog = [
        new(RotomId, "Rotom Sniper", "itwxxjurge", "https://chromewebstore.google.com/detail/rotom-sniper-assistente-p/olccbpdjdkbfgondiiaicmlifhbcggmk", "Radar do Mercado da Comunidade e catálogo RMT.", "cockpit.html"),
        new(BetterTtvId, "BetterTTV", "NightDev", "https://chromewebstore.google.com/detail/betterttv/ajopnjidmegmdimjlfnijceegpefgped", "Extensão para Twitch, com resgate automático de bônus de pontos. Instalada nos perfis das lives.", null, true)
    ];
    internal static string? InstalledPath(ExtensionDefinition d, ExtensionPreference p) =>
        Regex.IsMatch(p.Package ?? "", @"^\d+(\.\d+){0,3}-[a-f0-9]{12}$")
            ? Path.Combine(DesktopPreferences.Folder, "Extensions", d.Id, p.Package!) : null;

    internal static async Task<ExtensionPackage> DownloadAsync(ExtensionDefinition definition, string browserVersion)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        string version = Regex.Match(browserVersion, @"\d+(\.\d+){3}").Value;
        if (version.Length == 0) throw new InvalidDataException("Versão do WebView2 indisponível.");
        string url = "https://clients2.google.com/service/update2/crx?response=redirect&prodversion=" + version + "&acceptformat=crx3&x=" + Uri.EscapeDataString("id=" + definition.Id + "&installsource=ondemand&uc");
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > 20_000_000) throw new InvalidDataException("Pacote muito grande.");
        using var buffer = new MemoryStream(); using var stream = await response.Content.ReadAsStreamAsync();
        byte[] chunk = new byte[32768]; int count;
        while ((count = await stream.ReadAsync(chunk)) > 0) { if (buffer.Length + count > 20_000_000) throw new InvalidDataException("Pacote muito grande."); await buffer.WriteAsync(chunk.AsMemory(0, count)); }
        return InstallVerified(buffer.ToArray(), definition, Path.Combine(DesktopPreferences.Folder, "Extensions"));
    }

    // Verify the CRX3 author signature AND the public key's pinned Chrome Store ID.
    // Package code stays intact; only the unpacked manifest's identity key is supplied.
    internal static ExtensionPackage InstallVerified(byte[] bytes, ExtensionDefinition definition, string root)
    {
        if (bytes.Length < 12 || Encoding.ASCII.GetString(bytes, 0, 4) != "Cr24" || BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)) != 3) throw new InvalidDataException("O pacote não é CRX3.");
        int length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        if (length < 1 || length > 1_000_000 || 12L + length >= bytes.Length) throw new InvalidDataException("Cabeçalho inválido.");
        var header = Fields(bytes.AsSpan(12, length));
        byte[] signedHeader = header.Single(p => p.Key == 10000).Value;
        byte[] crxId = Fields(signedHeader).Single(p => p.Key == 1).Value;
        if (ToId(crxId) != definition.Id) throw new InvalidDataException("A identidade não corresponde à extensão escolhida.");
        byte[] zip = bytes[(12 + length)..];
        using var signed = new MemoryStream();
        signed.Write(Encoding.ASCII.GetBytes("CRX3 SignedData\0"));
        Span<byte> size = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)signedHeader.Length);
        signed.Write(size); signed.Write(signedHeader); signed.Write(zip);
        byte[] hash = SHA256.HashData(signed.ToArray()); byte[]? authorKey = null;
        foreach (var proof in header.Where(p => p.Key is 2 or 3)) {
            var fields = Fields(proof.Value);
            byte[] key = fields.Single(p => p.Key == 1).Value, signature = fields.Single(p => p.Key == 2).Value;
            if (ToId(SHA256.HashData(key).AsSpan(0, 16)) != definition.Id) continue;
            bool valid;
            if (proof.Key == 2) { using var rsa = RSA.Create(); rsa.ImportSubjectPublicKeyInfo(key, out _); valid = rsa.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); }
            else { using var ec = ECDsa.Create(); ec.ImportSubjectPublicKeyInfo(key, out _); valid = ec.VerifyHash(hash, signature, DSASignatureFormat.Rfc3279DerSequence); }
            if (valid) { authorKey = key; break; }
        }
        if (authorKey == null) throw new CryptographicException("A assinatura da extensão não foi confirmada.");
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        if (archive.Entries.Count > 10000 || archive.Entries.Sum(e => e.Length) > 100_000_000) throw new InvalidDataException("Limite de extração excedido.");
        var manifestEntry = archive.GetEntry("manifest.json") ?? throw new InvalidDataException("Manifesto ausente.");
        using var reader = new StreamReader(manifestEntry.Open());
        var manifest = JsonNode.Parse(reader.ReadToEnd())?.AsObject() ?? throw new InvalidDataException("Manifesto inválido.");
        string version = manifest["version"]?.GetValue<string>() ?? "";
        if (!Regex.IsMatch(version, @"^\d+(\.\d+){0,3}$")) throw new InvalidDataException("Versão inválida.");
        string package = version + "-" + Convert.ToHexString(SHA256.HashData(zip))[..12].ToLowerInvariant();
        string folder = Path.Combine(root, definition.Id, package);
        if (File.Exists(Path.Combine(folder, "manifest.json"))) return new(version, package, folder);
        string staging = folder + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Directory.CreateDirectory(staging);
        try {
            string absoluteRoot = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
            foreach (var entry in archive.Entries) {
                string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                if (relative.StartsWith("_metadata" + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue; // Chrome Store metadata is reserved in unpacked installs.
                string target = Path.GetFullPath(Path.Combine(staging, relative));
                if (!target.StartsWith(absoluteRoot, StringComparison.OrdinalIgnoreCase) || relative.Contains(':') || (entry.ExternalAttributes >> 16 & 0xf000) == 0xa000) throw new InvalidDataException("Caminho de extração inválido.");
                if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!); entry.ExtractToFile(target);
            }
            manifest["key"] = Convert.ToBase64String(authorKey);
            File.WriteAllText(Path.Combine(staging, "manifest.json"), manifest.ToJsonString());
            Directory.Move(staging, folder);
        } finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
        return new(version, package, folder);
    }
    private static string ToId(ReadOnlySpan<byte> bytes) => string.Concat(bytes.ToArray().SelectMany(b => new[] { (char)('a' + (b >> 4)), (char)('a' + (b & 15)) }));
    private static List<KeyValuePair<int, byte[]>> Fields(ReadOnlySpan<byte> data)
    {
        var result = new List<KeyValuePair<int, byte[]>>(); int offset = 0;
        while (offset < data.Length) {
            ulong tag = Varint(data, ref offset); int field = checked((int)(tag >> 3));
            if ((tag & 7) != 2) throw new InvalidDataException("Campo CRX inesperado.");
            int length = checked((int)Varint(data, ref offset));
            if (length < 0 || length > data.Length - offset) throw new InvalidDataException("Campo CRX truncado.");
            result.Add(new(field, data.Slice(offset, length).ToArray())); offset += length;
        }
        return result;
    }
    private static ulong Varint(ReadOnlySpan<byte> data, ref int offset)
    {
        ulong value = 0;
        for (int shift = 0; shift < 64 && offset < data.Length; shift += 7) { byte b = data[offset++]; value |= (ulong)(b & 127) << shift; if (b < 128) return value; }
        throw new InvalidDataException("Número CRX inválido.");
    }
}
