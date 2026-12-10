using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private bool extensionWorking;
    private string? extensionDetail;
    private readonly Dictionary<string, Form> extensionWindows = new();

    private async Task WithExtensionProfileAsync(int id, Func<CoreWebView2Profile, Task> action)
    {
        if (pokemonBrowsers.TryGetValue(id, out var game) && game.CoreWebView2 != null && !game.IsDisposed) { await action(game.CoreWebView2.Profile); return; }
        if (environment == null) throw new InvalidOperationException("Aguarde a inicialização das contas.");
        using var view = new WebView2 { Bounds = new Rectangle(-5000, 0, 20, 20) };
        Controls.Add(view); var options = environment.CreateCoreWebView2ControllerOptions(); options.ProfileName = $"Pokemon_{id}";
        await view.EnsureCoreWebView2Async(environment, options);
        await action(view.CoreWebView2.Profile);
    }
    private async Task ApplyAccountExtensionsAsync(int id, CoreWebView2 core)
    {
        // Keep the hub's own /hunt. Remove an older optional /hunt install from this profile.
        var removedHunt = (await core.Profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == ExtensionPackages.RemovedHuntId);
        if (removedHunt != null) await removedHunt.RemoveAsync();
        foreach (var d in ExtensionPackages.Catalog.Where(d=>!d.LiveOnly)) {
            var installed = (await core.Profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == d.Id);
            if (!desktopPreferences.Extensions.TryGetValue(d.Id, out var pref)) { if (installed != null) await installed.RemoveAsync(); continue; }
            string? path = ExtensionPackages.InstalledPath(d, pref);
            if (path == null || !File.Exists(Path.Combine(path, "manifest.json"))) continue;
            installed ??= await core.Profile.AddBrowserExtensionAsync(path);
            await installed.EnableAsync(pref.EnabledAccounts.Contains(id));
        }
        core.NewWindowRequested += (_, args) => {
            if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "chrome-extension" || !ExtensionPackages.Catalog.Any(d => d.Id == uri.Host)) return;
            args.Handled = true;
            var definition = ExtensionPackages.Catalog.First(d => d.Id == uri.Host);
            _ = OpenExtensionSettingsAsync(definition, id);
        };
    }
    private async Task PublishExtensionsAsync()
    {
        try {
            var list = new List<object>();
            foreach (var d in ExtensionPackages.Catalog) {
                desktopPreferences.Extensions.TryGetValue(d.Id, out var pref);
                var accounts = new List<object>();
                for (int id = 1; id <= 4; id++) {
                    bool installed = false, enabled = false;
                    if(d.LiveOnly){
                        if(streamTabsWindows.TryGetValue(id,out var live)&&!live.IsDisposed){
                            await live.WithProfileAsync(async profile=>{var ext=(await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e=>e.Id==d.Id);installed=ext!=null;enabled=ext?.IsEnabled==true;});
                        }
                    }else if (pokemonBrowsers.TryGetValue(id, out var browser) && browser.CoreWebView2 != null && !browser.IsDisposed) {
                        var ext = (await browser.CoreWebView2.Profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == d.Id);
                        installed = ext != null; enabled = ext?.IsEnabled == true;
                    }
                    accounts.Add(new { id, installed, enabled, selected = pref?.EnabledAccounts.Contains(id) == true });
                }
                list.Add(new { id = d.Id, name = d.Name, author = d.Author, storeUrl = d.StoreUrl, description = d.Description, liveOnly=d.LiveOnly, configurable = d.SettingsPage != null, version = pref?.Version, accounts });
            }
            PostHuntMessage(new { type = "gpokefarm:extensions-state", extensions = list, busy = extensionWorking, detail = extensionDetail });
        } catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) {
            PostHuntMessage(new { type = "gpokefarm:extensions-state", busy = extensionWorking, detail = "As contas estão carregando. Abra novamente em instantes." });
        }
    }
    private async Task HandleExtensionCommandAsync(JsonElement m)
    {
        var d = ExtensionPackages.Catalog.FirstOrDefault(e => e.Id == Str(m, "id"));
        string action = Str(m, "action");
        if (d == null || action is not ("install" or "enable" or "remove" or "configure" or "store")) return;
        if (action == "store") { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d.StoreUrl) { UseShellExecute = true }); return; }
        int account = (int)Num(m, "accountId");
        if (action == "configure") { if (account is >= 1 and <= 4) await OpenExtensionSettingsAsync(d, account); return; }
        if (extensionWorking || desktopReloading || mobileActionAccount != 0) { extensionDetail = "Aguarde a operação em andamento."; await PublishExtensionsAsync(); return; }
        extensionWorking = true; extensionDetail = action == "install" ? "Baixando e verificando o pacote da Chrome Web Store…" : "Atualizando os perfis…";
        await PublishExtensionsAsync();
        try {
            if (action == "install") {
                var package = await ExtensionPackages.DownloadAsync(d, environment!.BrowserVersionString);
                desktopPreferences.Extensions.TryGetValue(d.Id, out var old);
                var pref = new ExtensionPreference { Version = package.Version, Package = package.Package, EnabledAccounts = old?.EnabledAccounts ?? [1, 2, 3, 4] };
                // Persist the package first, so a later retry can finish any interrupted profile installation.
                desktopPreferences.Extensions[d.Id] = pref; desktopPreferences.Save();
                for (int id = 1; id <= 4; id++) {
                    int profileId = id;
                    await WithDefinitionProfileAsync(d,id, async profile => {
                        var ext = await profile.AddBrowserExtensionAsync(package.Directory);
                        if (ext.Id != d.Id) { await ext.RemoveAsync(); throw new InvalidDataException("Identidade da extensão divergente."); }
                        await ext.EnableAsync(pref.EnabledAccounts.Contains(profileId));
                    });
                }
                string reload = await ReloadDefinitionAccountsAsync(d,[1, 2, 3, 4]);
                extensionDetail = d.Name + " " + package.Version + " instalada nas quatro contas. " + reload;
            } else if (action == "enable" && account is >= 1 and <= 4 && desktopPreferences.Extensions.TryGetValue(d.Id, out var pref)) {
                bool enabled = m.TryGetProperty("enabled", out var value) && value.ValueKind == JsonValueKind.True;
                await WithDefinitionProfileAsync(d,account, async profile => {
                    var ext = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == d.Id);
                    if (ext == null) throw new InvalidOperationException("Instale a extensão primeiro.");
                    await ext.EnableAsync(enabled);
                });
                if(!enabled && extensionWindows.TryGetValue(d.Id+":"+account,out var disabledWindow))disabledWindow.Close();
                pref.EnabledAccounts = enabled ? pref.EnabledAccounts.Append(account).Distinct().Order().ToArray() : pref.EnabledAccounts.Where(id => id != account).ToArray();
                desktopPreferences.Save();
                extensionDetail = $"{d.Name}: {(enabled ? "ativada" : "desativada")} na C{account}. " + await ReloadDefinitionAccountsAsync(d,[account]);
            } else if (action == "remove") {
                foreach (var key in extensionWindows.Keys.Where(k => k.StartsWith(d.Id + ":")).ToArray()) extensionWindows[key].Close();
                for (int id = 1; id <= 4; id++) await WithDefinitionProfileAsync(d,id, async profile => { var ext = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Id == d.Id); if (ext != null) await ext.RemoveAsync(); });
                desktopPreferences.Extensions.Remove(d.Id); desktopPreferences.Save();
                extensionDetail = d.Name + " removida dos quatro perfis. " + await ReloadDefinitionAccountsAsync(d,[1, 2, 3, 4]);
            }
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException or InvalidOperationException or System.Runtime.InteropServices.COMException or System.Security.Cryptography.CryptographicException or JsonException or ArgumentException) {
            extensionDetail = "Não foi possível concluir: " + e.Message[..Math.Min(200, e.Message.Length)] + " Tente novamente; os logins foram preservados.";
        } finally { extensionWorking = false; await PublishExtensionsAsync(); }
    }
    private async Task<string> ReloadExtensionAccountsAsync(int[] ids)
    {
        var waiting = new List<int>();
        foreach (int id in ids) {
            if (!pokemonBrowsers.ContainsKey(id)) continue;
            if (!await PrepareDesktopReloadAsync(id)) { waiting.Add(id); continue; }
            ReloadGameAccount(id); await Task.Delay(500);
        }
        return waiting.Count == 0 ? "As contas abertas foram recarregadas para aplicar." : "Recarregue as contas ocupadas para aplicar: " + string.Join(", ", waiting.Select(id => "C" + id)) + ".";
    }
    private async Task OpenExtensionSettingsAsync(ExtensionDefinition d, int id)
    {
        string key = d.Id + ":" + id;
        if (d.SettingsPage == null || environment == null) return;
        if (!desktopPreferences.Extensions.TryGetValue(d.Id, out var pref) || !pref.EnabledAccounts.Contains(id)) {
            extensionDetail = pref == null ? "Baixe e instale o Rotom Sniper para usar o botão Auto Sniper." : $"Ative o Rotom Sniper na C{id} para abrir o painel desta conta.";
            PostHuntMessage(new { type = "gpokefarm:extensions-open", accountId = id });
            await PublishExtensionsAsync(); return;
        }
        bool installed = false;
        try { await WithExtensionProfileAsync(id, async profile => { installed = (await profile.GetBrowserExtensionsAsync()).Any(e => e.Id == d.Id && e.IsEnabled); }); }
        catch(Exception e) when(e is InvalidOperationException or System.Runtime.InteropServices.COMException) {
            extensionDetail="A conta ainda está carregando. Aguarde um instante e tente novamente.";
            PostHuntMessage(new { type = "gpokefarm:extensions-open", accountId = id });
            await PublishExtensionsAsync();return;
        }
        if (!installed) {
            extensionDetail = "A instalação desta conta precisa ser concluída. Clique em Baixar e instalar novamente.";
            PostHuntMessage(new { type = "gpokefarm:extensions-open", accountId = id });
            await PublishExtensionsAsync(); return;
        }
        if (extensionWindows.TryGetValue(key, out var existing) && !existing.IsDisposed) { existing.Show(); existing.Activate(); return; }
        var form = new Form { Text = d.Name + " · Conta " + id, Size = new Size(1160, 800), StartPosition = FormStartPosition.CenterParent, Icon = WindowBrand.Hub() };
        WindowTheme.Apply(form);
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(30, 20, 17) }; form.Controls.Add(view);
        extensionWindows[key] = form; form.FormClosed += (_, _) => { extensionWindows.Remove(key); view.Dispose(); };
        form.Show(this);
        try {
            var options = environment.CreateCoreWebView2ControllerOptions(); options.ProfileName = $"Pokemon_{id}";
            await view.EnsureCoreWebView2Async(environment, options);
            if (form.IsDisposed) return;
            var core = view.CoreWebView2;
            core.Settings.IsWebMessageEnabled = false; core.Settings.AreHostObjectsAllowed = false;
            core.NavigationStarting += (_, e) => { if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "chrome-extension" || uri.Host != d.Id) e.Cancel = true; };
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.Navigate("chrome-extension://" + d.Id + "/" + d.SettingsPage);
        } catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) {
            form.Close(); extensionDetail = "Não foi possível abrir a configuração da extensão nesta conta."; await PublishExtensionsAsync();
        }
    }
}
