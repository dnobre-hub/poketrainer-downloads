using System.Text.Json;
namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private bool applyingUltra, reloadingGrid;
    private readonly Dictionary<int,DateTime> lastGameReload=new();
    private bool IsGameReady(int id,out Microsoft.Web.WebView2.WinForms.WebView2? browser)
    {
        browser=null;
        if(!pokemonBrowsers.TryGetValue(id,out var candidate)||candidate.IsDisposed||candidate.CoreWebView2==null||candidate.Source?.Scheme!="https"||candidate.Source.Host is not ("pokeidle.io" or "www.pokeidle.io"))return false;
        browser=candidate;return true;
    }
    private void ReloadGameAccount(int id)
    {
        if(!IsGameReady(id,out var browser)||DateTime.UtcNow-lastGameReload.GetValueOrDefault(id)<TimeSpan.FromSeconds(8))return;
        lastGameReload[id]=DateTime.UtcNow;
        ClearStreamBoosts(id);
        EnviarEstadoBrowser(id,"loading","Recarregando PokéIdle...");
        PostHuntMessage(new {type="gpokefarm:account-reset",accountId=id});
        nextAccountReadUtc=DateTime.MinValue;
        try{browser!.CoreWebView2.Reload();}
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){_ = browser!.CoreWebView2.ExecuteScriptAsync("window.__ptReloading=false;void 0;");EnviarEstadoBrowser(id,"error","Aguarde a navegação antes de recarregar.");}
    }
    private async Task ReloadGridAccountsAsync(int[] ids)
    {
        if(reloadingGrid)return;reloadingGrid=true;
        try{foreach(int id in ids){if(closingApplication||IsDisposed)break;ReloadGameAccount(id);await Task.Delay(300);}}
        finally{reloadingGrid=false;}
    }
    private async Task ReadUltraStatesAsync(int[] ids)
    {
        var states=new List<object>();
        foreach(int id in ids)
        {
            if(!IsGameReady(id,out var browser)){states.Add(new {accountId=id,enabled=(bool?)null});continue;}
            try{string result=await browser!.CoreWebView2.ExecuteScriptAsync("document.documentElement.classList.contains('modo-ultra')");states.Add(new {accountId=id,enabled=(bool?)(result=="true")});}
            catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){states.Add(new {accountId=id,enabled=(bool?)null});}
        }
        PostHuntMessage(new {type="gpokefarm:ultra-state",states});
    }
    private async Task SetUltraAccountsAsync(int[] ids,bool enabled)
    {
        if(applyingUltra)return;applyingUltra=true;
        var results=new List<object>();
        try{
            foreach(int id in ids){
                if(closingApplication||IsDisposed)break;
                if(!IsGameReady(id,out var browser)){results.Add(new {accountId=id,success=false,enabled=(bool?)null,error="Conta ainda não carregada."});continue;}
                try{
                    // ExecuteScriptAsync does not await a returned Promise. Return through the message bridge instead.
                    string script=UltraEconomyAgent.Script.Replace("__DESIRED__",enabled?"true":"false",StringComparison.Ordinal);
                    string wrapped="(async()=>{try{const result=await "+script+";window.chrome.webview.postMessage({type:'spk:ultra-result',...result});}catch{window.chrome.webview.postMessage({type:'spk:ultra-result',success:false,error:'Falha ao aplicar Ultra.'})}})();void 0;";
                    var completion=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
                    void Receive(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs args){
                        if(!Uri.TryCreate(args.Source,UriKind.Absolute,out var source)||source.Scheme!="https"||source.Host is not ("pokeidle.io" or "www.pokeidle.io"))return;
                        try{using var doc=JsonDocument.Parse(args.WebMessageAsJson);if(doc.RootElement.TryGetProperty("type",out var t)&&t.GetString()=="spk:ultra-result")completion.TrySetResult(doc.RootElement.Clone());}catch(JsonException){}
                    }
                    var core=browser!.CoreWebView2;core.WebMessageReceived+=Receive;
                    try{await core.ExecuteScriptAsync(wrapped);var data=await completion.Task.WaitAsync(TimeSpan.FromSeconds(4));
                        bool success=data.TryGetProperty("success",out var ok)&&ok.ValueKind==JsonValueKind.True;
                        bool? state=data.TryGetProperty("enabled",out var on)&&on.ValueKind is JsonValueKind.True or JsonValueKind.False?on.GetBoolean():null;
                        string? error=data.TryGetProperty("error",out var err)&&err.ValueKind==JsonValueKind.String?err.GetString():null;
                        results.Add(new {accountId=id,success,enabled=state,error});
                    }finally{core.WebMessageReceived-=Receive;}
                }catch(Exception ex)when(ex is TimeoutException or InvalidOperationException or System.Runtime.InteropServices.COMException){results.Add(new {accountId=id,success=false,enabled=(bool?)null,error="O jogo não confirmou a mudança. Tente novamente."});}
            }
        }finally{applyingUltra=false;PostHuntMessage(new {type="gpokefarm:ultra-result",results});}
    }
}
