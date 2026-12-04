using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private bool sessionSummaryEnabled,sessionSummaryReading;
    private readonly string currentSessionEpoch=Guid.NewGuid().ToString("N");
    private static readonly Lazy<string> SessionReaderScript=new(()=>
    {
        using var source=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.SessionReader.js")??throw new InvalidOperationException("Leitor de sessao ausente.");
        using var reader=new StreamReader(source);
        using var sales=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.SalesReader.js")??throw new InvalidOperationException("Leitor de vendas ausente.");
        using var salesReader=new StreamReader(sales);using var toasts=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.GameToasts.js")??throw new InvalidOperationException("Avisos ausentes.");using var toastReader=new StreamReader(toasts);return reader.ReadToEnd()+"\n"+salesReader.ReadToEnd()+"\n"+toastReader.ReadToEnd();
    });
    private async Task UpdateSessionSummaryAsync()
    {
        if(!sessionSummaryEnabled||sessionSummaryReading||closingApplication||IsDisposed||WindowState==FormWindowState.Minimized||interfaceWebView.CoreWebView2==null)return;
        sessionSummaryReading=true;
        try
        {
            var entries=new List<object>();
            foreach(var pair in pokemonBrowsers.ToArray())
            {
                if(!sessionSummaryEnabled||closingApplication)return;
                int id=pair.Key;var browser=pair.Value;
                if(browser.IsDisposed||browser.CoreWebView2==null||browser.Source?.Scheme!="https"||browser.Source.Host is not("pokeidle.io" or "www.pokeidle.io"))continue;
                try
                {
                    string json=await browser.CoreWebView2.ExecuteScriptAsync("window.__spkSession?.summary() ?? null");
                    if(json.Length>80000){entries.Add(new{accountId=id,error="Leitura de sessao grande demais."});continue;}
                    using var doc=JsonDocument.Parse(json);
                    entries.Add(new{accountId=id,snapshot=doc.RootElement.ValueKind==JsonValueKind.Object?(JsonElement?)doc.RootElement.Clone():null});
                }
                catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException or JsonException)
                {entries.Add(new{accountId=id,error="Aguardando a conexao do jogo."});}
            }
            if(sessionSummaryEnabled&&!closingApplication&&!IsDisposed)interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="gpokefarm:session-snapshot",accounts=entries,polledAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}));
        }
        finally{sessionSummaryReading=false;}
    }
}
