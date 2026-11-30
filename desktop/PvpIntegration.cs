using System.Text.Json;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private bool pvpWatching;
    private readonly Dictionary<int,JsonElement> pvpSnapshots=new();
    private static readonly Lazy<string> PvpReaderScript=new(()=>{using var source=typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.PvpReader.js")??throw new InvalidOperationException("Leitor PvP ausente.");using var reader=new StreamReader(source);return reader.ReadToEnd();});
    private void ReceivePvp(int id,JsonElement message)
    {
        if(!message.TryGetProperty("snapshot",out var snapshot)||snapshot.ValueKind!=JsonValueKind.Object||snapshot.GetRawText().Length>4000)return;
        pvpSnapshots[id]=snapshot.Clone();if(pvpWatching)PostHuntMessage(new{type="gpokefarm:pvp-state",accountId=id,snapshot=snapshot.Clone()});
    }
    private async Task ReadPvpAsync(int id)
    {
        if(pvpSnapshots.TryGetValue(id,out var snapshot))PostHuntMessage(new{type="gpokefarm:pvp-state",accountId=id,snapshot});
        if(!pvpWatching||!pokemonBrowsers.TryGetValue(id,out var browser)||browser.IsDisposed||browser.CoreWebView2==null||browser.Source?.Scheme!="https"||browser.Source.Host is not("pokeidle.io" or "www.pokeidle.io"))return;
        try{await browser.CoreWebView2.ExecuteScriptAsync("window.__spkPvp?.watch(true);void 0;");}catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
    private async Task StopPvpAsync(){foreach(var browser in pokemonBrowsers.Values.ToArray()){if(pvpWatching)return;if(!browser.IsDisposed&&browser.CoreWebView2!=null)try{await browser.CoreWebView2.ExecuteScriptAsync("window.__spkPvp?.watch(false);void 0;");}catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}}}

}
