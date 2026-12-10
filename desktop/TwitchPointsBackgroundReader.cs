using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

/// <summary>
/// Lê somente saldos da Twitch no chat autenticado.
/// Não coleta baús nem clica em recompensas.
/// Uma WebView de chat por conta, somente enquanto existem lives Twitch abertas.
/// </summary>
internal sealed class TwitchPointsBackgroundReader : IDisposable
{
    internal event Action<string,int,bool,long>? BalanceObserved;
    private sealed class ChatWorker
    {
        public readonly Panel Host;
        public readonly WebView2 Browser;
        public bool Busy;
        public bool Initialized;

        public ChatWorker(Form owner, int index)
        {
            Host = new Panel
            {
                Location = new Point(-6200 - index * 1600, -6000),
                Size = new Size(1240, 800),
                Visible = true,
                TabStop = false
            };
            Browser = new WebView2
            {
                Dock = DockStyle.Fill,
                TabStop = false,
                DefaultBackgroundColor = Color.Black
            };
            Host.Controls.Add(Browser);
            owner.Controls.Add(Host);
            Host.SendToBack();
        }

        public void Dispose()
        {
            if (!Browser.IsDisposed) Browser.Dispose();
            if (!Host.IsDisposed) Host.Dispose();
        }
    }

    private readonly Form owner;
    private readonly int accountId;
    private readonly ChatWorker[] workers;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 1250 };
    private readonly Dictionary<string, DateTime> nextDueUtc =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> inFlight =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> lastPositivePoints =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> zeroReadStreak =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan refreshAfterSuccess = TimeSpan.FromSeconds(90);
    private readonly TimeSpan retryAfterFailure = TimeSpan.FromSeconds(30);
    private Task<CoreWebView2Environment>? environmentTask;
    private List<string> channels = new();
    private DateTime lastManualRefreshUtc = DateTime.MinValue;
    private bool disposed;

    public event Action<string, int, bool,long>? PointsUpdated;

    public TwitchPointsBackgroundReader(Form owner, int accountId)
    {
        this.owner = owner;
        this.accountId = accountId;
        // Apenas chat, nenhum video. Nao cria janelas do Live Manager.
        // Um unico chat por conta limita o custo de memoria dos pontos.
        workers = new[] { new ChatWorker(owner, 0) };
        timer.Tick += (_, _) => Pump();
        timer.Start();
    }

    public void SetChannels(IEnumerable<string> onlineChannels)
    {
        if (disposed) return;
        var updated = onlineChannels
            .Where(name => !string.IsNullOrWhiteSpace(name) &&
                Regex.IsMatch(name, "^[A-Za-z0-9_.-]{2,25}$"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(24)
            .ToList();
        if (updated.SequenceEqual(channels, StringComparer.OrdinalIgnoreCase)) return;
        channels = updated;
        foreach (var old in nextDueUtc.Keys
            .Where(name => !channels.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToArray()) nextDueUtc.Remove(old);
        foreach (var old in lastPositivePoints.Keys
            .Where(name => !channels.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToArray()) lastPositivePoints.Remove(old);
        foreach (var old in zeroReadStreak.Keys
            .Where(name => !channels.Contains(name, StringComparer.OrdinalIgnoreCase))
            .ToArray()) zeroReadStreak.Remove(old);
        Pump();
    }

    // Consulta manual reinicia a fila sem recarregar os chats incessantemente.
    public void RequestRefresh()
    {
        if (disposed || DateTime.UtcNow - lastManualRefreshUtc < TimeSpan.FromSeconds(20))
            return;
        lastManualRefreshUtc = DateTime.UtcNow;
        nextDueUtc.Clear();
        Pump();
    }

    // Cada canal e' designado a no maximo uma WebView por vez.
    private void Pump()
    {
        if (disposed || owner.IsDisposed || channels.Count == 0) return;
        var now = DateTime.UtcNow;
        foreach (var worker in workers)
        {
            if (worker.Busy || worker.Browser.IsDisposed) continue;
            string? name = channels.Where(candidate =>
                !inFlight.Contains(candidate) &&
                (!nextDueUtc.TryGetValue(candidate, out var due) || due <= now))
                .OrderBy(candidate=>nextDueUtc.GetValueOrDefault(candidate,DateTime.MinValue))
                .FirstOrDefault();
            if (name == null) break;
            worker.Busy = true;
            inFlight.Add(name);
            // Reserva a vez de consultar; prevents workers duplicating same channel.
            nextDueUtc[name] = now.Add(retryAfterFailure);
            _ = ScanWorkerAsync(worker, name);
        }
    }

    private async Task EnsureBrowserAsync(ChatWorker worker)
    {
        if (disposed || worker.Browser.IsDisposed || worker.Initialized) return;
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "G_Pokefarm", "StreamBrowserProfiles", $"Account_{accountId}");
        Directory.CreateDirectory(folder);
        environmentTask ??= CoreWebView2Environment.CreateAsync(userDataFolder: folder,options:new(){AreBrowserExtensionsEnabled=true});
        var environment = await environmentTask;
        if (disposed || worker.Browser.IsDisposed) return;
        await worker.Browser.EnsureCoreWebView2Async(environment);
        if (disposed || worker.Browser.IsDisposed || worker.Browser.CoreWebView2 == null) return;
        var core = worker.Browser.CoreWebView2;
        core.IsMuted = true;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        // A leitura não injeta cliques nem altera o botão oficial de bônus.


        worker.Initialized = true;
    }

    private static async Task<bool> NavigateAsync(CoreWebView2 core, string url)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
            => completion.TrySetResult(e.IsSuccess);
        core.NavigationCompleted += OnCompleted;
        try
        {
            core.Navigate(url);
            var finished = await Task.WhenAny(completion.Task, Task.Delay(12500));
            return finished == completion.Task && await completion.Task;
        }
        finally { core.NavigationCompleted -= OnCompleted; }
    }

    private async Task ScanWorkerAsync(ChatWorker worker, string name)
    {
        bool confirmed = false;
        try
        {
            await EnsureBrowserAsync(worker);
            if (disposed || worker.Browser.IsDisposed || worker.Browser.CoreWebView2 == null ||
                !channels.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
            var core = worker.Browser.CoreWebView2;
            if (!await NavigateAsync(core, $"https://www.twitch.tv/popout/{name}/chat?popout="))
                return;
            // Checar cedo: nao aguardar um delay fixo quando o saldo ja apareceu.
            for (int attempt = 0; attempt < 15; attempt++)
            {
                if (disposed || worker.Browser.IsDisposed ||
                    !channels.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
                await Task.Delay(attempt == 0 ? 450 : 500);
                if (disposed || worker.Browser.IsDisposed || worker.Browser.CoreWebView2 == null) return;
                if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var uri) ||
                    !(uri.Host.Equals("www.twitch.tv", StringComparison.OrdinalIgnoreCase) ||
                      uri.Host.Equals("twitch.tv", StringComparison.OrdinalIgnoreCase)) ||
                    !string.Equals(uri.AbsolutePath.Trim('/'), $"popout/{name}/chat",
                        StringComparison.OrdinalIgnoreCase)) return;
                string raw = await core.ExecuteScriptAsync(TwitchPointsScript);
                using var result = JsonDocument.Parse(raw);
                var data = result.RootElement;
                if (data.ValueKind != JsonValueKind.Object ||
                    !data.TryGetProperty("channel", out var channel) ||
                    channel.ValueKind != JsonValueKind.String ||
                    !string.Equals(channel.GetString(), name, StringComparison.OrdinalIgnoreCase) ||
                    !data.TryGetProperty("points", out var value) ||
                    !value.TryGetInt32(out int points) || points < 0) continue;
                // Rejeita respostas que não vieram especificamente do saldo de
                // Pontos do Canal; nunca utilizar Bits/Cheers como alternativa.
                if (!data.TryGetProperty("source", out var source) ||
                    source.ValueKind != JsonValueKind.String ||
                    source.GetString() != "channel-points-only") continue;
                bool approximate = data.TryGetProperty("approximate", out var approx) &&
                    approx.ValueKind == JsonValueKind.True;
                // Evita que o 0 temporário do carregamento sobrescreva um saldo
                // positivo já confirmado. Três leituras independentes são exigidas.
                if (points == 0 && lastPositivePoints.TryGetValue(name, out var previous) &&
                    previous > 0)
                {
                    int zeros = zeroReadStreak.TryGetValue(name, out var previousZeros)
                        ? previousZeros + 1 : 1;
                    zeroReadStreak[name] = zeros;
                    if (zeros < 3) return;
                }
                else zeroReadStreak.Remove(name);
                if (points > 0) lastPositivePoints[name] = points;
                else lastPositivePoints.Remove(name);
                confirmed = true;
                if(data.TryGetProperty("observedAt",out var time)&&time.TryGetInt64(out long observedAt))BalanceObserved?.Invoke(name,points,approximate,observedAt);
                PointsUpdated?.Invoke(name, points, approximate,data.TryGetProperty("observedAt",out var stamp)&&stamp.TryGetInt64(out long readAt)?readAt:DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                return;
            }
        }
        catch (Exception)
        {
            // Chat nao carregou, nao logado, ou Twitch mudou de layout.
            // Nao publicar 0 falso; tentar de novo mais tarde.
        }
        finally
        {
            inFlight.Remove(name);
            nextDueUtc[name] = DateTime.UtcNow.Add(
                confirmed ? refreshAfterSuccess : retryAfterFailure);
            worker.Busy = false;
            if (!disposed && !owner.IsDisposed) Pump();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer.Stop();
        timer.Dispose();
        foreach (var worker in workers) worker.Dispose();
    }

    // v2.5.8 — Leitura EXCLUSIVA dos controles de Pontos do Canal.
    // Nunca interpreta os numeros de Bits/Cheers do rodape como saldo de pontos.
    internal const string TwitchPointsScript = """
(() => {
  if (!/(^|\.)twitch\.tv$/i.test(location.hostname)) return null;
  const parts = location.pathname.split('/').filter(Boolean);
  const channel = (parts[0] === 'popout' && parts[2] === 'chat' ? parts[1] : parts[0])?.toLowerCase() || '';
  if (!/^[a-z0-9_.-]{2,25}$/i.test(channel)) return null;

  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).display !== 'none' && getComputedStyle(el).visibility !== 'hidden';
  const clean = text => String(text ?? '').replace(/[\u00a0\u202f]/g, ' ').replace(/\s+/g, ' ').trim();
  const forbidden = /(?:\bbits?\b|cheer|streak|viewers?|reward[-_ ]?cost|claimable[-_ ]?bonus|subscribe|subscription)/i;
  const pointsLabel = /(?:pontos?(?: do canal)?|channel[ -]?points?|community[ -]?points?)/i;
  const marker = el => [
    el?.getAttribute?.('data-test-selector'), el?.getAttribute?.('data-a-target'),
    el?.getAttribute?.('aria-label'), el?.getAttribute?.('title'), el?.getAttribute?.('class'),
    el?.getAttribute?.('alt')
  ].map(clean).join(' ');
  const badPath = (el, stop) => {
    for (let node = el; node && node !== stop; node = node.parentElement) {
      if (forbidden.test(marker(node))) return true;
    }
    return false;
  };
  const parse = raw => {
    let value = clean(raw)
      .replace(/^(?:saldo(?: de)?|balance(?: of)?|pontos?(?: do canal)?|channel[ -]?points?|community[ -]?points?)\s*[:：-]?\s*/i, '')
      .replace(/\s*(?:pontos?(?: do canal)?|channel[ -]?points?|community[ -]?points?|points?|pts)\s*$/i, '')
      .trim();
    const short = value.match(/^(\d{1,5}(?:[.,]\d{1,2})?)\s*(kk|k|mil|m|mi|milh(?:ão|ões|ao|oes)|millions?)$/i);
    if (short) {
      const multiplier = /^(?:kk|m|mi|milh(?:ão|ões|ao|oes)|millions?)$/i.test(short[2]) ? 1000000 : 1000;
      const points = Math.round(Number(short[1].replace(',', '.')) * multiplier);
      return Number.isSafeInteger(points) && points >= 0 && points <= 2147483647
        ? {points, approximate: true} : null;
    }
    if (!/^(?:\d{1,10}|\d{1,3}(?:[., ]\d{3}){1,3})$/.test(value)) return null;
    const points = Number(value.replace(/[., ]/g, ''));
    return Number.isSafeInteger(points) && points >= 0 && points <= 2147483647
      ? {points, approximate: false} : null;
  };

  // Somente areas rotuladas como Pontos do Canal. Exclui completamente
  // widgets de Bits, mesmo quando aparecem ao lado do saldo no rodape.
  const rootSelectors = [
    '[data-test-selector="community-points-summary"]',
    '[data-a-target="community-points-summary"]',
    '[data-test-selector="channel-points-summary"]',
    '[data-a-target="channel-points-summary"]',
    '.community-points-summary',
    '[data-test-selector="community-points-balance"]',
    '[data-a-target="community-points-balance"]',
    '[data-test-selector="channel-points-balance"]',
    '[data-a-target="channel-points-balance"]',
    '[data-test-selector="channel-points-button"]',
    '[data-a-target="channel-points-button"]',
    'button[aria-label*="Pontos do Canal" i]',
    'button[aria-label*="Channel Points" i]'
  ];
  const roots = [...new Set(rootSelectors.flatMap(s => [...document.querySelectorAll(s)]))]
    .filter(root => visible(root) && !forbidden.test(marker(root)));
  if (!roots.length) return null; // NAO procurar numeros soltos no chat.

  const results = [];
  const offer = (raw, rank, element, root) => {
    if (badPath(element, root)) return;
    const value = parse(raw);
    if (value) results.push({...value, rank});
  };
  const balanceSelector = [
    '[data-test-selector="balance-string"]',
    '[data-a-target="balance-string"]',
    '[data-test-selector*="point-balance" i]',
    '[data-a-target*="point-balance" i]',
    '[class*="channel-points-balance" i]',
    '[class*="balance-string" i]',
    '[class*="animated-number" i]'
  ].join(',');
  const iconSelector = [
    '[data-test-selector*="channel-point" i]',
    '[data-a-target*="channel-point" i]',
    '[class*="channelpoint" i]',
    'img[alt*="point" i]',
    'svg[class*="point" i]'
  ].join(',');

  for (const root of roots) {
    if(root.matches(balanceSelector)&&!root.querySelector('button,[role="button"]')){
      offer(root.textContent,80,root,root);
    }
    // Preferencia absoluta por atributos de acessibilidade que nomeiem
    // PONTOS DO CANAL explicitamente, nunca Bits.
    for (const element of [root, ...root.querySelectorAll('[aria-label],[title]')]) {
      if (!visible(element) || badPath(element, root)) continue;
      for (const attribute of ['aria-label', 'title']) {
        const label = clean(element.getAttribute(attribute));
        if (pointsLabel.test(label) && !forbidden.test(label))
          offer(label, 100, element, root);
      }
    }

    // A maioria dos layouts da Twitch expõe o número em balance-string
    // ou animated-number DENTRO da area exclusiva de pontos.
    for (const node of root.querySelectorAll(balanceSelector)) {
      if (!visible(node) || badPath(node, root)) continue;
      if (node.querySelector('button,[role="button"]')) continue;
      const control = node.closest('button,[role="button"]');
      if (control && root.contains(control) && forbidden.test(marker(control))) continue;
      // Se a area contém outros botões (ex.: Bits ou baús), aceitar somente
      // um controle identificado como pontos ou um saldo sem ambiguidades.
      const pointControl = control &&
        (pointsLabel.test(marker(control)) || !!control.querySelector(iconSelector));
      const explicitBalance = /point-balance|channel-points-balance/i.test(marker(node));
      const rank = explicitBalance || pointControl ? 80 : 45;
      offer(node.getAttribute('title'), rank, node, root);
      offer(node.getAttribute('aria-label'), rank, node, root);
      offer(node.innerText || node.textContent, rank, node, root);
    }

    // Layout antigo: um UNICO botao com icone de pontos e saldo numérico.
    // Nunca examinar todos os botoes do contêiner (isso capturava Bits=0).
    const controls = root.matches('button,[role="button"]')
      ? [root] : [...root.querySelectorAll('button,[role="button"]')];
    for (const control of controls) {
      if (!visible(control) || badPath(control, root) || forbidden.test(marker(control))) continue;
      const explicitPoint = pointsLabel.test(marker(control)) || !!control.querySelector(iconSelector);
      if (!explicitPoint && controls.length !== 1) continue;
      // Sem descritor explicito, o botao unico so vale dentro da area exclusiva
      // de pontos e quando todo o texto e' UM unico numero, sem botoes filhos.
      const text = clean(control.innerText || control.textContent);
      offer(text, explicitPoint ? 70 : 20, control, root);
    }
  }

  if (!results.length) return null;
  // A rounded accessibility label must not outrank an exact balance control.
  const exact = results.filter(entry => !entry.approximate && entry.rank >= 45);
  const candidates = exact.length ? exact : results;
  candidates.sort((a,b) => b.rank - a.rank);
  const strongest = candidates.filter(entry => entry.rank === candidates[0].rank);
  if (new Set(strongest.map(entry => entry.points)).size !== 1) return null;
  const chosen = strongest.find(entry => !entry.approximate) || strongest[0];
  // Se um controle duvidoso forneceu zero mas outro controle verificável
  // apresentou pontos positivos, nao substituir o saldo por zero.
  if (chosen.points === 0 && results.some(entry => entry.points > 0)) return null;
  return {channel, points: chosen.points, approximate: chosen.approximate, observedAt:Date.now(),
    source: 'channel-points-only'};
})()
""";
}
