namespace G_Pokefarm;
internal static class TwitchBonusAgent
{
    private static readonly Lazy<string> Source=new(()=>{
        using var stream=typeof(TwitchBonusAgent).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.TwitchBonus.js")??throw new InvalidOperationException("Agente de bonus ausente.");
        using var reader=new StreamReader(stream);return reader.ReadToEnd().Replace("enabled:true","enabled:false");
    });
    internal static string Script=>Source.Value;
}
