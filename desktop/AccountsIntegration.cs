using System.Text.Json;
namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private async Task OpenAccountLogoutAsync(int accountId)
    {
        bool opened = false;
        string error = "Abra o jogo desta conta e aguarde o carregamento antes de sair.";
        if (pokemonBrowsers.TryGetValue(accountId, out var browser) && !browser.IsDisposed && browser.CoreWebView2 != null &&
            browser.Source?.Scheme == "https" && browser.Source.Host is "pokeidle.io" or "www.pokeidle.io")
        {
            try
            {
                // Utiliza a confirmação e a limpeza de sessão oficiais do jogo.
                opened = await browser.CoreWebView2.ExecuteScriptAsync("(() => { const button=document.getElementById('btn-sair'); if(!button||button.disabled||button.classList.contains('hidden'))return false;button.click();return true; })()") == "true";
                error = "O botão oficial de saída não está disponível. Aguarde o login ou saia pelas opções do próprio jogo.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            { error = "A conta está navegando. Aguarde e tente novamente."; }
        }
        if (!closingApplication && !IsDisposed)
            PostHuntMessage(new { type="gpokefarm:account-logout-result", accountId, opened, error=opened?null:error });
    }
}
