using System.Diagnostics;
using System.Text.Json;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private bool checkingUpdate;
    private AvailableUpdate? availableUpdate;
    private async Task CheckUpdatesAsync()
    {
        if(checkingUpdate)return;
        checkingUpdate=true;
        string current=typeof(ShellForm).Assembly.GetName().Version?.ToString(3)??"1.0.7";
        void Reply(string state,string message,AvailableUpdate? update=null)
        {
            if(closingApplication||IsDisposed||interfaceWebView.CoreWebView2==null)return;
            interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {type="gpokefarm:update-status",state,message,currentVersion=current,version=update?.Version,notes=update?.Notes}));
        }
        try
        {
            Reply("checking","Consultando atualizações…");
            using var config=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"online-services.json")));
            string? url=config.RootElement.TryGetProperty("UpdateManifestUrl",out var u)&&u.ValueKind==JsonValueKind.String?u.GetString():null;
            if(string.IsNullOrWhiteSpace(url)){availableUpdate=null;Reply("unconfigured","O canal de atualizações ainda não está disponível.");return;}
            var feed=UpdateChannel.Https(url);
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=65536};
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SUPER-POKEIDLE/"+current);
            http.DefaultRequestHeaders.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
            using var response=await http.GetAsync(feed);
            if(response.StatusCode==System.Net.HttpStatusCode.NotFound){availableUpdate=null;Reply("unpublished","O canal de downloads foi definido, mas o arquivo de atualização ainda não foi publicado pelo administrador.");return;}
            response.EnsureSuccessStatusCode();
            UpdateChannel.Https(response.RequestMessage?.RequestUri?.AbsoluteUri??"");
            var update=UpdateChannel.Parse(await response.Content.ReadAsStringAsync(),feed);
            if(UpdateChannel.ReleaseVersion(update.Version)<=UpdateChannel.ReleaseVersion(current)){availableUpdate=null;Reply("current","Você está na versão mais recente.");return;}
            availableUpdate=update;Reply("available","Nova versão disponível.",update);
        }
        catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException)
        {availableUpdate=null;Reply("error","Não foi possível consultar agora. Tente novamente mais tarde.");}
        finally{checkingUpdate=false;}
    }
    private void OpenValidatedUpdate()
    {
        if(availableUpdate==null)return;
        try{Process.Start(new ProcessStartInfo(availableUpdate.DownloadUrl.AbsoluteUri){UseShellExecute=true});}
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {MessageBox.Show(this,"Não foi possível abrir o navegador para baixar a atualização.","POKETRAINER",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    }
}
