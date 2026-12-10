using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private DesktopPreferences desktopPreferences = DesktopPreferences.Load();
    private readonly System.Windows.Forms.Timer desktopTimer = new() { Interval = 1000 };
    private NotifyIcon? desktopTray;
    private ToolStripMenuItem? desktopTrayStatus;
    private bool desktopExit, desktopSaving, desktopReloading;
    private DateTime nextDesktopReload = DateTime.MaxValue;
    private readonly HashSet<int> desktopReloadPending = new();
    private string desktopReloadStatus = "Desativada";
    private static readonly Lazy<string> FrameLimiterScript = new(() => {
        using var stream = typeof(ShellForm).Assembly.GetManifestResourceStream("SUPER_POKEIDLE.FrameLimiter.js")!;
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    });

    private void InitializeDesktop(bool startMinimized)
    {
        desktopTray = new NotifyIcon { Icon = WindowBrand.Hub(), Text = "POKETRAINER", Visible = desktopPreferences.CloseToTray || startMinimized };
        var menu = new ContextMenuStrip { Font = TrainerTypography.Create(9f) };
        desktopTrayStatus=new ToolStripMenuItem(DesktopStartupPolicy.TrayText(0,0)){Enabled=false};menu.Items.Add(desktopTrayStatus);menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Abrir POKETRAINER", null, (_, _) => RestoreDesktop());
        menu.Items.Add("Mostrar lives", null, (_, _) => RevealExistingLiveWindows());
        menu.Items.Add("Sair do POKETRAINER", null, (_, _) => { desktopExit = true; Close(); });
        desktopTray.ContextMenuStrip = menu;
        desktopTray.DoubleClick += (_, _) => RestoreDesktop();
        FormClosing += (_, args) => {
            if (args.CloseReason != CloseReason.UserClosing || desktopExit || !desktopPreferences.CloseToTray) return;
            args.Cancel = true; desktopTray.Visible = true; Hide();
            if(desktopPreferences.KeepLivesInBackground)foreach(var live in streamTabsWindows.Values.ToArray())if(!live.IsDisposed)live.Hide();
        };
        FormClosed += (_, _) => { desktopTimer.Stop(); desktopTimer.Dispose(); desktopTray.Visible = false; desktopTray.Dispose(); menu.Dispose(); };
        ResetDesktopReload();
        desktopTimer.Tick += async (_, _) => {
            if (Program.Activation?.WaitOne(0) == true) RestoreDesktop();
            TryStartAutomaticLives();
            UpdateDesktopTrayStatus();
            if (nextDesktopReload <= DateTime.UtcNow) await RunDesktopReloadAsync();
        };
        desktopTimer.Start();
        if (startMinimized) Shown += (_, _) => { desktopTray.Visible = true; WindowState = FormWindowState.Minimized; Hide(); };
    }
    private void RestoreDesktop()
    {
        Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate(); desktopTray!.Visible = desktopPreferences.CloseToTray||HiddenLiveWindows();
    }
    private void ResetDesktopReload()
    {
        desktopReloadPending.Clear();
        nextDesktopReload = desktopPreferences.ReloadMinutes == 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(desktopPreferences.ReloadMinutes);
        desktopReloadStatus = desktopPreferences.ReloadMinutes == 0 ? "Desativada" : "Programada";
    }
    private void RememberDesktopAccounts()
    {
        int[] ids = requestedGameAccounts.Order().ToArray();
        if (desktopPreferences.OpenAccounts.SequenceEqual(ids)) return;
        desktopPreferences.OpenAccounts = ids;
        try { desktopPreferences.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    private object DesktopSettingsState() => new {
        fps = desktopPreferences.Fps, startWithWindows = desktopPreferences.StartWithWindows,
        startMinimized = desktopPreferences.StartMinimized, closeToTray = desktopPreferences.CloseToTray,
        autoStartLives=desktopPreferences.AutoStartLives,keepLivesInBackground=desktopPreferences.KeepLivesInBackground,
        startupLiveDelayMinutes=desktopPreferences.StartupLiveDelayMinutes,
        reloadMinutes = desktopPreferences.ReloadMinutes, mobileNotifications = desktopPreferences.MobileNotifications,
        desktopNotifications = desktopPreferences.DesktopNotifications, saleCurrency = desktopPreferences.SaleCurrency
    };
    private void PublishDesktopSettings(string? requestId = null, string? error = null)
    {
        if (!IsDisposed) PostHuntMessage(new { type = "gpokefarm:desktop-settings", requestId, values = DesktopSettingsState(), error,
            startupRegistration=StartupRegistrationState(),startupProgress,
            nextReloadAt = nextDesktopReload == DateTime.MaxValue ? (long?)null : new DateTimeOffset(nextDesktopReload).ToUnixTimeMilliseconds(), reloadStatus = desktopReloadStatus });
    }
    private bool HandleDesktopSettings(JsonElement m)
    {
        string type = Str(m, "type");
        if(type=="gpokefarm:windows-startup-settings"){
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception){}
            return true;
        }
        if (type == "gpokefarm:desktop-settings-get") { PublishDesktopSettings(); _ = PublishExtensionsAsync(); return true; }
        if (type == "gpokefarm:extension-command") { _ = HandleExtensionCommandAsync(m.Clone()); return true; }
        if (type != "gpokefarm:desktop-settings-set") return false;
        _ = SaveDesktopSettingsAsync(m.Clone()); return true;
    }
    private async Task<bool> PrepareDesktopReloadAsync(int id)
    {
        if (mobileActionAccount != 0 || mobileServiceRequests.Count != 0 || pendingHuntTravels.ContainsKey(id) || applyingUltra || reloadingGrid ||
            DateTime.UtcNow - lastGameReload.GetValueOrDefault(id) < TimeSpan.FromSeconds(8) || !IsGameReady(id, out var browser)) return false;
        string ready = await browser!.CoreWebView2.ExecuteScriptAsync("(()=>{if(window.__gpokefarmAutoMarket?.busy||window.__spkPrey?.busy)return false;window.__ptReloading=true;return true})()");
        if (ready != "true") return false;
        if (mobileActionAccount != 0 || mobileServiceRequests.Count != 0 || closingApplication || pendingHuntTravels.ContainsKey(id)) {
            await browser.CoreWebView2.ExecuteScriptAsync("window.__ptReloading=false;void 0;"); return false;
        }
        return true;
    }
    private async Task SaveDesktopSettingsAsync(JsonElement m)
    {
        string requestId = Str(m, "requestId");
        if (desktopSaving) { PublishDesktopSettings(requestId, "Aguarde o salvamento em andamento."); return; }
        desktopSaving = true;
        var previous = desktopPreferences;
        string? previousRun = null; bool changedRun = false;
        try {
            var next = JsonSerializer.Deserialize<DesktopPreferences>(m.GetProperty("values").GetRawText(), DesktopPreferences.Json) ?? throw new JsonException();
            next.Normalize(); next.OpenAccounts = previous.OpenAccounts; next.Extensions = previous.Extensions; next.LiveChatsHidden = previous.LiveChatsHidden;
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            previousRun = key.GetValue("POKETRAINER") as string;
            if (next.StartWithWindows) key.SetValue("POKETRAINER", "\"" + Application.ExecutablePath + "\" --startup");
            else key.DeleteValue("POKETRAINER", false);
            changedRun = true;
            next.Save(); desktopPreferences = next;
            startupRegistrationError=null;
            if(next.AutoStartLives!=previous.AutoStartLives){automaticLivesHandled=false;automaticLiveDelay.Reset();}
            if(next.StartupLiveDelayMinutes!=previous.StartupLiveDelayMinutes)automaticLiveDelay.Reset();
            foreach(var live in streamTabsWindows.Values.ToArray())if(!live.IsDisposed)live.KeepRunningOnClose=next.KeepLivesInBackground;
            TryStartAutomaticLives();
            if(next.SaleCurrency!=previous.SaleCurrency || DesktopPreferences.NoticeKeys.Any(k=>next.DesktopNotifications[k]!=previous.DesktopNotifications[k]))gameAlertToastHost?.Clear();
            if (next.ReloadMinutes != previous.ReloadMinutes) ResetDesktopReload();
            desktopTray!.Visible = next.CloseToTray || !Visible||HiddenLiveWindows();
            foreach (var browser in pokemonBrowsers.Values.ToArray())
                if (!browser.IsDisposed && browser.CoreWebView2 != null) {
                    try { await browser.CoreWebView2.ExecuteScriptAsync("window.__ptFrames?.configure(" + next.Fps + ");void 0;"); }
                    catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
                }
            PublishDesktopSettings(requestId);
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or System.Security.SecurityException) {
            if (changedRun && ReferenceEquals(desktopPreferences, previous)) {
                try { using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); if (previousRun == null) key.DeleteValue("POKETRAINER", false); else key.SetValue("POKETRAINER", previousRun); } catch { }
            }
            PublishDesktopSettings(requestId, "Não foi possível salvar. Confira a permissão de gravação e tente novamente.");
        } finally { desktopSaving = false; }
    }
    private async Task RunDesktopReloadAsync()
    {
        if (desktopReloading || closingApplication || extensionWorking || desktopPreferences.ReloadMinutes == 0) return;
        desktopReloading = true;
        try {
            if (desktopReloadPending.Count == 0) desktopReloadPending.UnionWith(pokemonBrowsers.Keys);
            foreach (int id in desktopReloadPending.ToArray()) {
                if (mobileActionAccount != 0 || mobileServiceRequests.Count != 0 || pendingHuntTravels.ContainsKey(id) || applyingUltra || reloadingGrid) continue;
                if (!IsGameReady(id, out var browser)) { if (!pokemonBrowsers.ContainsKey(id)) desktopReloadPending.Remove(id); continue; }
                if (!await PrepareDesktopReloadAsync(id)) continue;
                ReloadGameAccount(id); desktopReloadPending.Remove(id);
                await Task.Delay(600);
            }
            desktopReloadStatus = desktopReloadPending.Count > 0 ? "Aguardando contas livres" : "Programada";
            nextDesktopReload = desktopPreferences.ReloadMinutes == 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(desktopReloadPending.Count > 0 ? 1 : desktopPreferences.ReloadMinutes);
            PublishDesktopSettings();
        } catch (Exception e) when (e is InvalidOperationException or System.Runtime.InteropServices.COMException) {
            nextDesktopReload = DateTime.UtcNow.AddMinutes(1); desktopReloadStatus = "Aguardando conexão";
        } finally { desktopReloading = false; }
    }
}
