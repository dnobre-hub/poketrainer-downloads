using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace G_Pokefarm;

public sealed partial class ShellForm : Form
{
    private const int MaxAccounts = 4;
    private readonly WebView2 interfaceWebView;
    private CoreWebView2Environment? environment;

    private Form? liveManagerForm;
    private WebView2? liveManagerWebView;
    private readonly Dictionary<int, StreamBrowserTabsForm> streamTabsWindows = new();
    private readonly Dictionary<int, Dictionary<string, int>> knownKickBalances = new();
    private readonly Dictionary<int, KickPointsBackgroundReader> backgroundKickReaders = new();
    private readonly Dictionary<int, TwitchPointsBackgroundReader> backgroundTwitchReaders = new();
    private readonly Dictionary<string, bool> lastKnownStreamStatuses = new(StringComparer.OrdinalIgnoreCase);
    // As lives automáticas só são autorizadas depois que a pessoa abre o Live Manager.
    // Em cada abertura do app essa autorização começa desativada.
    private bool liveAutoStartRequested;
    private readonly List<int> liveAccountOrder = new();
    // Escolha das contas autorizadas a criar WebViews de lives (nao afeta o jogo).
    private readonly HashSet<int> liveEnabledAccounts = new() { 1, 2, 3, 4 };
    private static readonly string LiveAccountPreferencesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "G_Pokefarm", "live-accounts-enabled.json");
    private bool liveWindowReady;
    private bool keepLiveInBackground = true;
    private bool closingApplication;
    private string? latestLiveSync;
    private int? pendingLiveAccountId;
    private string? pendingLiveStreamId;

    private readonly SystemMetricsService metricsService = new();
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 5000 };
    private bool refreshing;
    private DateTime nextAccountReadUtc = DateTime.MinValue;
    private DateTime nextMetricsReadUtc = DateTime.MinValue;
    private readonly StreamMonitorService streamMonitor = new();
    private readonly OnlineStatusClient twitchBackendClient = new();
    private const int StreamRefreshSeconds = 60;
    private readonly List<StreamMonitorService.Channel> watchedChannels = new();
    private DateTime nextStreamCheckUtc = DateTime.MinValue;
    private bool streamChecking;
    private string? pendingLiveRefreshId;
    private bool queueLiveRefresh;


    private readonly Dictionary<int, WebView2> pokemonBrowsers = new();
    private readonly HashSet<int> loadingAccounts = new();
    private readonly HashSet<int> readyAccounts = new();
    private readonly HashSet<int> requestedGameAccounts = new();
    private bool initializingBackgroundAccounts;
    private readonly Dictionary<int, Rectangle> accountSlots = new();
    private GameAlertToastHost? gameAlertToastHost;
    // Retangulo do popover React convertido para coordenadas do Form.
    // Os WebView2 do jogo ficam acima da interface React na ordem nativa.
    private Rectangle? alertOverlayBounds;
    private float alertOverlayRadius = 14;
    private Rectangle? autoMarketOverlayBounds;
    private readonly Dictionary<string,float> panelOverlayRadii=new();
    // Janela Configurações da interface React precisa ficar na frente do WebView2 do jogo.
    private Rectangle? settingsOverlayBounds;
    private Rectangle? gridOverlayBounds;
    private Rectangle? huntOverlayBounds;
    private Rectangle? marketInsightsOverlayBounds;
    private Rectangle? liveDropdownOverlayBounds;
    private Rectangle? evoOverlayBounds;
    private Rectangle? accountsOverlayBounds;
    private float evoOverlayRadius=15,accountsOverlayRadius=15;
    private readonly Dictionary<int, string> autoMarketConfigs = new();

    // HUD + estatísticas da sessão, por conta e sem navegar fora do PokeIdle.
    // Isolado no contexto de cada conta; observador registra apenas deltas.
    
    // O motor de compras fica em AutoMarketEngine.cs (classe parcial).

    private const string GameAlertObserverScript = """
(() => {
  // v2: uma instância independente em cada WebView2/conta. Nenhuma solicitação de rede.
  if (window.__spkHunt) return; // Não manter observadores DOM quando o fluxo privado está instalado.
  if (window.__gpokefarmAlertObserverV2) return;
  window.__gpokefarmAlertObserverV2 = true;
  const clean = v => String(v ?? '').replace(/\s+/g, ' ').trim();
  const lower = v => clean(v).toLocaleLowerCase('pt-BR');
  const post = payload => { try { window.chrome?.webview?.postMessage(payload); } catch {} };
  const recent = new Map();
  const totals = new Map();
  let hud = null, hudObserver = null, busy = false;
  let lastScan = 0, lastStatus = '', primed = false;
  const hudSelectors = '#hud-log, [data-testid="combat-log"], .hud-log, [class*="combat-log" i], [id*="battle-log" i], [class*="battle-log" i], [class*="loot-log" i]';
  const important = /(boss\s*tokens?|tokens?\s*(?:de|do)\s*boss|(?:bronze|silver|gold|prata|ouro)\s*boss|mystic\s*ticket|shiny\s*stone|(?:fragmento|fragment|piece|pe[çc]a)\s*(?:de\s*)?(?:chave|key|bike|bicicleta|shiny|egg|ovo|tm)|(?:shiny\s*egg|ovo\s*shiny)|(?:casa|house|bicicleta|bike)\s*(?:lend[aá]ri[ao]|legendary)|(?:lend[aá]ri[ao]|legendary)\s*(?:house|casa|bike|bicicleta))/i;
  const snapshotNames = [
    { re: /(?:bronze\s*|wooden\s*|silver\s*|gold\s*|wood\s*|madeira\s*)?boss\s*tokens?|tokens?\s*(?:de|do)\s*boss/i, name: 'Boss Token' },
    { re: /mystic\s*ticket/i, name: 'Mystic Ticket' },
    { re: /shiny\s*stone/i, name: 'Shiny Stone' },
    { re: /(?:shiny\s*egg|ovo\s*shiny)/i, name: 'Shiny Egg' },
    { re: /(?:fragmento|fragment|piece|pe[çc]a)\s*(?:de\s*)?(?:chave|key|bike|bicicleta|shiny|egg|ovo|tm)/i, name: null },
    { re: /(?:casa|house|bicicleta|bike)\s*(?:lend[aá]ri[ao]|legendary)/i, name: null }
  ];
  function notify(kind, title, raw, item, quantity, source, pokemon = null, level = null) {
    if (window.__spkHunt) return; // O fluxo privado já acompanha drops sem depender do DOM.
    if (kind !== 'item') return; // Shinies somente pelos eventos autenticados da conta.
    const now = Date.now();
    const normalizedItem = lower(item || pokemon || title).replace(/\b(?:bronze\s*)?boss\s*token\b/g, 'boss token');
    // Não dobrar quando a mesma recompensa vier do HUD e da estatística.
    const signature = `${kind}:${normalizedItem}`;
    const group = source.startsWith('sessao') ? 'sessao' : source;
    const prev = recent.get(signature);
    // O mesmo drop pode chegar pelo HUD e pelo resumo da sessão.
    // Deltas independentes da sessão nunca são descartados por serem próximos.
    if (prev && ((prev.source !== group && prev.when > now - 15000) ||
                 (group === 'hud' && prev.source === 'hud' && prev.when > now - 5000))) return;
    recent.set(signature, { when: now, source: group });
    for (const [key, saved] of recent) if (saved.when < now - 60000) recent.delete(key);
    post({ type: 'gpokefarm:game-alert', eventType: kind, title: clean(title).slice(0, 140),
      raw: clean(raw).slice(0, 260), item: item || null, quantity: Number.isInteger(quantity) ? quantity : null,
      pokemon, level, source, observedAt: now });
  }
  function status(state, source, detail) {
    const message = `${state}:${source}:${detail}`;
    if (lastStatus === message && Date.now() - lastScan < 45000) return;
    lastStatus = message;
    post({ type: 'gpokefarm:alert-monitor-status', state, source, detail: clean(detail).slice(0, 150), observedAt: Date.now() });
  }
  function parseHud(original) {
    const raw = clean(original);
    if (raw.length < 7 || raw.length > 280) return;
    // Somente textos vindos do log, jamais textos do chat ou do mercado.
    let item = null, quantity = null;
    let m = raw.match(/(?:voc[eê]\s+)?(?:obteve|recebeu|ganhou|conseguiu|dropou|encontrou|you\s+(?:got|received|obtained))\s+(\d{1,5})\s*[x×]?\s+([^|.;]{2,85})/i);
    if (m) { item = clean(m[2]); quantity = Number(m[1]); }
    if (!item) {
      m = raw.match(/(?:voc[eê]\s+)?(?:obteve|recebeu|ganhou|conseguiu|dropou|encontrou|you\s+(?:got|received|obtained))\s+([^|.;]{2,85}?)(?:\s+[x×]\s*(\d{1,5}))?$/i);
      if (m) { item = clean(m[1]); quantity = Number(m[2] || 1); }
    }
    if (!item) {
      const tokenDrop = raw.match(/(?:drop(?:ou|ado)?|recebeu|obteve|ganhou|encontrou|obtained|dropped)[^\n]{0,70}?((?:bronze|silver|gold|wooden|madeira)?\s*boss\s*token)[^\n]{0,30}?(?:[x×]\s*(\d{1,4}))?/i);
      if (tokenDrop) { item = clean(tokenDrop[1]); quantity = Number(tokenDrop[2] || 1); }
    }
    if(item && /\bshiny\b/i.test(item) && !important.test(item)) item=null;
    if (item && item.length > 2 && !/^(?:xp|exp|experi[eê]ncia|gold|ouro|coins|moedas?|dano|damage)\b/i.test(item))
      notify('item', `Item obtido: ${quantity}x ${item}`, raw, item, quantity, 'hud');
    const captured = raw.match(/(?:shiny\s+capturad[oa]|capturou\s+(?:um\s+)?shiny|shiny\s+caught)\s*[:：-]?\s*([\p{L}\p{N}\s.'-]{2,38})/iu);
    const seen = !captured && raw.match(/(?:shiny\s+(?:avistad[oa]|encontrad[oa]|vist[oa]|apareceu|surgiu)|(?:found|spotted)\s+shiny)\s*[:：-]?\s*([\p{L}\p{N}\s.'-]{2,38})/iu);
    if (captured || seen) {
      const pokemon = clean((captured || seen)[1]).replace(/\s+(?:nv|lv|n[ií]vel)\b.*$/i, '').replace(/[.!;,]+$/, '');
      const lm = raw.match(/(?:nv|lv|n[ií]vel)\.?\s*(\d{1,5})/i);
      if (pokemon.length > 1 && pokemon.length < 40) notify(captured ? 'shiny-captured' : 'shiny-seen',
        `${captured ? 'Shiny capturado' : 'Shiny avistado'}: ${pokemon}`, raw, null, null, 'hud', pokemon, lm ? Number(lm[1]) : null);
    }
  }
  function leaf(node) {
    if (node.nodeType === 3) { if (node.parentElement?.closest(hudSelectors)) parseHud(node.textContent); return; }
    if (node.nodeType !== 1) return;
    if (node.matches(hudSelectors)) return;
    if (!node.closest(hudSelectors)) return;
    // Ler a linha inteira preserva mensagens fragmentadas em varios spans.
    parseHud(node.textContent);
    const leaves = node.querySelectorAll('*');
    if (leaves.length > 120) return;
    if (!leaves.length) parseHud(node.textContent);
    else for (const el of leaves) if (!el.children.length) parseHud(el.textContent);
  }
  // Another source is the game's temporary reward/toast notifications.
  // Only NEW messages in dedicated reward/notification containers are read.
  // Chat, market, inventory and historic tables are explicitly excluded.
  const toastSelectors = '[role="status"], [role="alert"], [aria-live="polite"], [aria-live="assertive"], [class*="toast" i], [class*="notification" i], [class*="reward-log" i]';
  let toastObserver = null;
  function watchToasts() {
    if (toastObserver || !document.body) return;
    toastObserver = new MutationObserver(records => {
      const candidates = new Set();
      for (const record of records) {
        const target = record.target.nodeType === 1 ? record.target : record.target.parentElement;
        const container = target?.closest(toastSelectors);
        if (container) candidates.add(container);
        for (const node of record.addedNodes) {
          if (node.nodeType === 1) candidates.add(node);
        }
      }
      for (const element of candidates) {
        if (element.closest('[class*="chat" i],[id*="chat" i],[class*="market" i],[class*="inventory" i]')) continue;
        const matched = element.matches(toastSelectors) ? [element] : [...element.querySelectorAll(toastSelectors)].slice(0, 10);
        for (const el of matched) {
          const text = clean(el.innerText || el.textContent);
          if (text.length <= 260 && /(?:boss\s*token|drop|recebeu|obteve|ganhou|shiny|capturou|encontrou)/i.test(text)) parseHud(text);
        }
      }
      watchHud();
    });
    toastObserver.observe(document.body, { childList: true, subtree: true, characterData: true });
  }
  function watchHud() {
    watchToasts();
    const candidate = document.querySelector(hudSelectors);
    if (!candidate || candidate === hud) return;
    hudObserver?.disconnect(); hud = candidate;
    hudObserver = new MutationObserver(records => {
      for (const r of records) {
        if (r.type === 'characterData') parseHud(r.target.parentElement?.textContent || r.target.textContent);
        for (const added of r.addedNodes) leaf(added);
      }
    });
    hudObserver.observe(hud, { childList: true, subtree: true, characterData: true });
    status('watching', 'hud', 'Log de combate monitorado');
  }
  const isSessionLabel = txt => /(?:estat[ií]sticas?\s+(?:(?:da|de)\s+)?sess[aã]o|sess[aã]o\s+atual|session\s+stats?|session\s+statistics)/i.test(clean(txt));
  function findSessionRoot() {
    const query = '[data-testid*="session" i], [id*="session-stat" i], [class*="session-stat" i], [class*="sessao-stat" i], [class*="estatistic" i], dialog, [role="dialog"], h1, h2, h3, h4, strong';
    for (const el of document.querySelectorAll(query)) {
      if (el.matches('button, a, input, [role="button"]')) continue;
      const t = clean(el.textContent);
      if (!isSessionLabel(t) || t.length > 13000) continue;
      if (el.matches('[role="dialog"],dialog,[class*="session-stat" i],[id*="session-stat" i]') && t.length > 60) return el;
      if (t.length > 110 && !el.matches('strong,h1,h2,h3,h4')) return el;
      for (let node = el.parentElement, i = 0; node && i < 5; node = node.parentElement, i++) {
        const label = clean(node.textContent);
        if (label.length > 13000) break;
        if (node.matches('[role="dialog"],dialog,section,article,[class*="modal" i],[class*="panel" i]') && label.length >= 50) return node;
      }
    }
    return null;
  }
  function meaningfulRow(row) {
    const t = clean(row);
    if (!important.test(t) || t.length > 220) return null;
    const match = snapshotNames.find(e => e.re.test(t));
    if (!match) return null;
    const item = match.name || clean(t.match(match.re)?.[0]);
    if (!item) return null;
    // Contagem cumulativa do painel; se um item repetir em linhas de eventos,
    // o agregador soma uma unidade por linha. Evita pegar level/horas.
    const after = t.slice((t.search(match.re) + t.match(match.re)[0].length));
    const before = t.slice(0, t.search(match.re));
    const quantityMatch = after.match(/^\s*(?:[x×:]\s*|\bquantidade\s*[:=]?\s*)?(\d{1,6})\s*(?:unidades?|itens?|x|×)?\s*$/i) ||
      before.match(/(?:^|\s)(\d{1,6})\s*[x×]?\s*$/i) ||
      after.match(/\b(?:x|×)\s*(\d{1,6})\b/i);
    const quantity = quantityMatch ? Number(quantityMatch[1]) : 1;
    return { item, quantity: Math.min(quantity, 100000), raw: t };
  }
  function getSessionSnapshot(root) {
    // Leitura estrutural do DOM; sem consultar conta/API, sem OCR e sem abrir janela nativa.
    const rows = [];
    const seen = new Set();
    const selectors = 'tr,li,[data-testid*="drop" i],[class*="drop-row" i],[class*="loot-item" i],[class*="drop-item" i],[class*="stat-row" i]';
    for (const el of root.querySelectorAll(selectors)) {
      if (el.closest('script,style,button')) continue;
      const text = clean(el.innerText || el.textContent);
      if (text.length < 4 || text.length > 220 || seen.has(el)) continue;
      // Numa tabela, ler somente a linha mais específica (evita duplicação de nested nodes).
      if (el.querySelector('tr,li,[data-testid*="drop" i],[class*="drop-row" i],[class*="loot-item" i],[class*="drop-item" i],[class*="stat-row" i]')) continue;
      seen.add(el);
      const row = meaningfulRow(text);
      if (row) rows.push(row);
    }
    // Compatibilidade com sessões onde os itens são texto simples.
    if (!rows.length) for (const el of root.querySelectorAll('div,span,p')) {
      if (el.childElementCount > 2 || el.querySelector('div,span,p')) continue;
      const row = meaningfulRow(el.innerText || el.textContent);
      if (row) rows.push(row);
      if (rows.length > 120) break;
    }
    const items = new Map();
    for (const row of rows) {
      const key = lower(row.item);
      const entry = items.get(key) || { item: row.item, quantity: 0, raw: row.raw };
      entry.quantity = Math.min(1000000, entry.quantity + row.quantity);
      items.set(key, entry);
    }
    return items;
  }
  function consumeSnapshot(snapshot, source) {
    if (!primed) {
      // A primeira leitura é referência, NÃO é nova recompensa.
      primed = true;
      for (const [key, v] of snapshot) totals.set(key, v.quantity);
      status('ready', source, `Base inicial: ${snapshot.size} item(ns) raro(s)`);
      return;
    }
    for (const [key, entry] of snapshot) {
      const before = totals.get(key) || 0;
      if (entry.quantity > before) {
        const delta = entry.quantity - before;
        notify('item', `Drop raro: ${delta}x ${entry.item}`, entry.raw, entry.item, delta, source);
      }
    }
    // Não apagar itens ausentes: histórico paginado pode esconder linhas antigas.
    // Um contador presente que diminuiu indica reset de sessão e vira nova base.
    for (const [key, v] of snapshot) totals.set(key, v.quantity);
    status('ready', source, `Sessão lida: ${snapshot.size} item(ns) raro(s)`);
  }

  // v2.3: o PokeIdle identifica recompensas pelas classes ss-drops/ss-slot
  // e shinies pelos atributos data-k=shiniesVistos e data-k=shinies.
  // A primeira leitura e' a referencia; apenas incrementos disparam alertas.
  const structuredTotals = new Map();
  let structuredPrimed = false;
  let silentStatsDisabled = false;
  const statControls = '.ss-drops .ss-slot[title],.ss-shinies [data-k="shiniesVistos"],.ss-shinies [data-k="shinies"]';
  const statFrame = '.ss-drops,.ss-shinies';
  const nInt = raw => {
    const value = clean(raw).replace(/[\u00a0\u202f]/g, '');
    const m = value.match(/(\d[\d.,]*)/);
    if (!m) return null;
    const text = m[1];
    const normalized = /[.,]\d{3}(?:[.,]|$)/.test(text) ? text.replace(/[.,]/g, '') : text.replace(',', '.');
    const number = Number(normalized);
    return Number.isSafeInteger(number) && number >= 0 ? number : null;
  };
  function readStructuredStats() {
    const seen = new Map();
    const slots = [...document.querySelectorAll('.ss-drops .ss-slot[title]')];
    for (const slot of slots) {
      const title = clean(slot.getAttribute('title'));
      const match = title.match(/^(.+?):\s*(\d[\d.,]*)\s*$/);
      if (!match) continue;
      const item = clean(match[1]);
      const quantity = nInt(match[2]);
      if (!item || quantity === null || !important.test(item)) continue;
      const key = 'drop:' + lower(item);
      seen.set(key, { kind:'item', item, quantity, raw: title });
    }
    for (const [dataKey, kind, description] of [
      ['shiniesVistos', 'shiny-seen', 'Shinies avistados'],
      ['shinies', 'shiny-captured', 'Shinies capturados']
    ]) {
      const el = document.querySelector(`.ss-shinies [data-k="${dataKey}"]`) ||
        document.querySelector(`[data-k="${dataKey}"]`);
      if (!el) continue;
      const amount = nInt(el.getAttribute('data-value') || el.textContent);
      if (amount === null) continue;
      seen.set('counter:' + dataKey, { kind, item:description, quantity:amount,
        raw: `${description}: ${amount}` });
    }
    if (seen.size === 0) return false;
    if (!structuredPrimed) {
      structuredPrimed = true;
      for (const [key, value] of seen) structuredTotals.set(key, value.quantity);
      status('ready','sessao','Estatísticas da sessão conectadas. Acompanhando novidades.');
      return true;
    }
    for (const [key, entry] of seen) {
      const previous = structuredTotals.get(key) ?? 0;
      // Quando a sessão reinicia, a diminuição se torna uma nova referência.
      if (entry.quantity > previous) {
        const delta = entry.quantity - previous;
        if (entry.kind === 'item') notify('item', `Drop raro: +${delta} ${entry.item}`,
          entry.raw, entry.item, delta, 'sessao-estruturada');
        else notify(entry.kind, `${entry.item}: +${delta}`, entry.raw,
          null, delta, 'sessao-estruturada');
      }
      structuredTotals.set(key, entry.quantity);
    }
    status('ready','sessao','Estatísticas verificadas. Novidades serão notificadas.');
    return true;
  }
  function statsContainer() {
    const element = document.querySelector(statFrame);
    if (!element) return null;
    return element.closest('[role="dialog"],dialog,.modal,.modal-overlay,[class*="modal" i],[class*="popup" i]') ||
      element.parentElement?.parentElement || element.parentElement;
  }
  function ensureSessionStealth() {
    if (document.getElementById('gpf-session-stealth-v23')) return;
    const style = document.createElement('style');
    style.id = 'gpf-session-stealth-v23';
    style.textContent = `html[data-gpf-silent-session="1"] [data-gpf-session-root="1"],
      html[data-gpf-silent-session="1"] [role="dialog"]:has(.ss-drops),
      html[data-gpf-silent-session="1"] [role="dialog"]:has(.ss-shinies),
      html[data-gpf-silent-session="1"] .modal:has(.ss-drops),
      html[data-gpf-silent-session="1"] .modal:has(.ss-shinies),
      html[data-gpf-silent-session="1"] [class*="overlay" i]:has(.ss-drops),
      html[data-gpf-silent-session="1"] [class*="overlay" i]:has(.ss-shinies)
      { opacity: 0 !important; visibility: hidden !important; pointer-events: none !important;
        transition: none !important; animation: none !important; }`;
    document.head.appendChild(style);
  }
  function canOpenSilently() {
    // Quando o usuário estiver usando algum menu/modal, nunca interferimos.
    const openDialog = [...document.querySelectorAll('[role="dialog"],dialog,.modal,.modal-overlay,[class*="modal" i]')]
      .some(el => el.getClientRects().length && getComputedStyle(el).visibility !== 'hidden' &&
        !el.querySelector(statFrame) && !el.matches('[class*="hidden" i]'));
    return !openDialog;
  }
  function findSessionClose(root) {
    if (!root) return null;
    const elements = [...root.querySelectorAll('button,[role="button"]')];
    const candidates = elements.filter(el => {
      const label = clean([el.getAttribute('title'),el.getAttribute('aria-label'),el.textContent].filter(Boolean).join(' '));
      return /(?:^|\s)(?:fechar|close|×)(?:\s|$)/i.test(label) ||
        /(?:close|fechar|btn-x)/i.test(el.className || '');
    });
    return candidates.length === 1 ? candidates[0] : null;
  }
  async function readHiddenSessionStats() {
    if (document.querySelector(statFrame)) return readStructuredStats();
    if (silentStatsDisabled || !canOpenSilently()) return false;
    const trigger = document.querySelector('button#cena-sessao.sessao-btn,button#cena-sessao');
    if (!trigger) return false;
    ensureSessionStealth();
    const html = document.documentElement;
    html.dataset.gpfSilentSession = '1';
    let root = null;
    const hideRoot = () => {
      const candidate = statsContainer();
      if (candidate && candidate !== document.body) {
        root = candidate;
        root.setAttribute('data-gpf-session-root','1');
      }
    };
    // MutationObserver roda antes do próximo frame e minimiza qualquer abertura visível.
    const shield = new MutationObserver(hideRoot);
    shield.observe(document.body, { childList:true, subtree:true });
    try {
      trigger.click();
      for (let i = 0; i < 14 && !document.querySelector(statFrame); i++)
        await new Promise(resolve => setTimeout(resolve, 65));
      hideRoot();
      if (!root) return false;
      return readStructuredStats();
    } catch (e) {
      status('error','sessao','Não foi possível atualizar as estatísticas agora.');
      return false;
    } finally {
      shield.disconnect();
      const close = findSessionClose(root);
      if (close) close.click();
      else if (root) {
        // O botão da sessão pode atuar como alternância, mas não presumimos isso.
        root.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));
      }
      await new Promise(resolve => setTimeout(resolve, 100));
      if (root && root.isConnected && document.querySelector(statFrame)) {
        silentStatsDisabled = true;
        status('limited','sessao','Não foi possível fechar a janela automaticamente.');
      }
      root?.removeAttribute('data-gpf-session-root');
      html.removeAttribute('data-gpf-silent-session');
    }
  }

  // v2.3: uso opcional da janela de estatísticas com proteção visual.
  // O ciclo só é iniciado quando nenhum outro diálogo estiver em uso.
  async function scanSession() {
    if (busy || document.readyState === 'loading') return;
    busy = true;
    lastScan = Date.now();
    try {
      watchHud();
      // Se os elementos já estão montados (por exemplo, em uma sessão aberta
      // manualmente), lemos diretamente sem nenhum clique.
      if (document.querySelector(statFrame)) {
        readStructuredStats();
        return;
      }
      const root = findSessionRoot();
      if (root) { consumeSnapshot(getSessionSnapshot(root), 'sessao-passiva'); return; }
      const read = await readHiddenSessionStats();
      if (!read && !silentStatsDisabled) status('limited','hud','Aguardando novas informações da sessão.');
    } catch (e) { status('error','sessao','Não foi possível acompanhar a sessão neste momento.'); }
    finally { busy = false; }
  }
  window.__gpokefarmScanSessionStats = () => scanSession();
  let statsObserver = null, observedStats = null, statsTimer = 0;
  function watchStats() {
    const root = document.querySelector(statFrame)?.parentElement;
    if (!root || root === observedStats) return;
    statsObserver?.disconnect(); observedStats = root;
    statsObserver = new MutationObserver(() => {
      if (statsTimer) return;
      statsTimer = setTimeout(() => {
        statsTimer = 0;
        if (!busy) readStructuredStats();
      }, 100);
    });
    statsObserver.observe(root, { childList: true, subtree: true, characterData: true });
  }
  const init = () => { watchHud(); watchStats(); setTimeout(scanSession, 1500); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, { once: true });
  else init();
  setInterval(() => { watchHud(); watchStats(); }, 2000);
  setInterval(scanSession, 10000);
})();
""";

    private const string AccountReadScript = """
(() => {
  const clean = v => String(v ?? '').replace(/\s+/g, ' ').trim();
  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).visibility !== 'hidden';
  const ignored = el => !!el?.closest('[class*="chat" i], [id*="chat" i], [class*="message-list" i], [class*="tooltip" i]');
  const nodes = selector => { try { return [...document.querySelectorAll(selector)].filter(el => visible(el) && !ignored(el)); } catch { return []; } };
  const readFirst = selectors => {
    for (const selector of selectors) for (const el of nodes(selector)) {
      const text = clean(el.innerText || el.textContent);
      if (text && text.length <= 120) return text;
    }
    return '';
  };
  const cleanName = s => {
    s = clean(s).replace(/^[@#]/, '');
    return /^[A-Za-z0-9_.-]{2,32}$/.test(s) ? s : null;
  };
  const levelFrom = s => {
    const m = clean(s).match(/(?:N[ií]vel|Level|Lv\.?|Lvl\.?|Nv\.?)\s*[:：#-]?\s*(\d{1,5})/i);
    return m && Number(m[1]) > 0 ? Number(m[1]) : null;
  };
  const pair = s => {
    const m = clean(s).match(/([\p{L}][\p{L}\p{N}\s.'_-]{1,35}?)\s*(?:Nv\.?|Lv\.?|Lvl\.?|N[ií]vel|Level)\s*[:：#-]?\s*(\d{1,5})/iu);
    return m ? { name: clean(m[1]).replace(/^(?:em campo|pokemon|pok[eé]mon|atual|hunting)\s*[:：-]?\s*/i, '').replace(/[-–:|·\s]+$/, ''), level: Number(m[2]) } : null;
  };
  const nearestBlock = (labelRegex, minimum = 22, maximum = 500) => {
    const leaves = nodes('span, strong, b, small, label, h2, h3, h4, button');
    for (const el of leaves) {
      const text = clean(el.innerText || el.textContent);
      if (text.length < 3 || text.length > 45 || !labelRegex.test(text)) continue;
      let parent = el.parentElement;
      for (let i = 0; i < 4 && parent; i++, parent = parent.parentElement) {
        if (!visible(parent) || ignored(parent)) continue;
        const t = clean(parent.innerText);
        if (t.length >= minimum && t.length <= maximum && t !== text) return t;
      }
    }
    return '';
  };

  const nickText = readFirst([
    '[data-testid="trainer-name"]', '[data-testid="player-name"]',
    '[data-testid="username"]', '.trainer-name', '.player-name',
    '[class*="trainerName"]', '[class*="playerName"]'
  ]);
  let trainer = cleanName(nickText);
  const trainerArea = nearestBlock(/^(?:treinador|trainer|perfil|profile)(?:\s+do\s+treinador)?$/i, 12, 350);
  let trainerLevel = levelFrom(readFirst([
    '[data-testid="trainer-level"]', '[data-testid="player-level"]',
    '.trainer-level', '.player-level', '[class*="trainerLevel"]', '[class*="playerLevel"]'
  ])) || levelFrom(trainerArea);
  if (!trainer) trainer = cleanName(trainerArea.match(/(?:treinador|trainer|jogador|player|nick)\s*[:：]\s*([A-Za-z0-9_.-]{2,32})/i)?.[1]);

  const realTrainerHeader = readFirst(['.tr-topo']);
  const trainerHeaderMatch = realTrainerHeader.match(/^([A-Za-z0-9_.-]{2,32})\s+(?:Nv\.?|Lv\.?)\s*(\d{1,5})(?=\s|$)/i);
  if (trainerHeaderMatch) {
    trainer = cleanName(trainerHeaderMatch[1]);
    trainerLevel = Number(trainerHeaderMatch[2]);
  }

  if (!trainer || !trainerLevel) {
    const candidates = [];
    for (const el of nodes('span, strong, b, div')) {
      const r = el.getBoundingClientRect();
      if (r.left < 0 || r.top < 0 || r.left > Math.min(330, innerWidth * .32) ||
          r.top > Math.min(180, innerHeight * .3)) continue;
      const t = clean(el.innerText || el.textContent);
      if (t.length >= 4 && t.length <= 90) candidates.push(t);
      if (candidates.length > 220) break;
    }
    for (const t of candidates.sort((a,b) => a.length - b.length)) {
      const m = t.match(/(?:^|\s)([A-Za-z0-9_.-]{2,32})\s*(?:Nv\.?|Lv\.?|Lvl\.?|N[ií]vel|Level)\s*[:#]?\s*(\d{1,5})(?:\s|$)/i);
      if (!m) continue;
      trainer ||= cleanName(m[1]);
      trainerLevel ||= Number(m[2]);
      break;
    }
  }

  const currentField = readFirst([
    '.ativo-nome', '.poke-linha.ativo .pl-nome',
    '[data-testid="active-pokemon"]', '[data-testid="field-pokemon"]',
    '.field-pokemon-name', '.active-pokemon-name', '.on-field-pokemon',
    '[class*="activePokemonName"]', '[class*="fieldPokemonName"]'
  ]) || nearestBlock(/^(?:em campo|on field)$/i, 15, 520);
  let pokemon = null, pokemonLevel = null;
  const onFieldMatch = pair(currentField);
  if (onFieldMatch) { pokemon = onFieldMatch.name; pokemonLevel = onFieldMatch.level; }
  const exactField = clean(currentField).match(/^(.{2,45}?)\s+(?:Nv\.?|Lv\.?)\s*(\d{1,5})(?=\s|$)/i);
  if (exactField) {
    pokemon = clean(exactField[1]);
    pokemonLevel = Number(exactField[2]);
  }
  if (pokemon && pokemon.length > 42) pokemon = null;

  const socialRead = (platform) => {
    const p = platform.toLowerCase();
    const direct = readFirst([
      `[data-testid="${p}-linked-username"]`, `[data-testid="${p}-username"]`,
      `[data-testid="${p}-account"]`, `[class*="${p}Username"]`,
      `[class*="${p}-connected-user"]`
    ]);
    const named = cleanName(direct) || cleanName(direct.match(/(?:@|:|：)\s*([A-Za-z0-9_.-]{2,32})/)?.[1]);
    if (named) return named;
    const cards = nodes('[class*="trainer" i], [class*="profile" i], [data-testid*="profile" i]');
    for (const el of cards.slice(0, 75)) {
      const t = clean(el.innerText || '');
      if (!t || t.length > 650) continue;
      const pattern = new RegExp(`(?:^|\\s)${platform}\\s*(?:vinculad[oa]|conectad[oa]|linked|connected)?\\s*[:：-]\\s*@?([A-Za-z0-9_.-]{2,32})(?=\\s|$)`, 'i');
      const m = t.match(pattern);
      if (m) return cleanName(m[1]);
    }
    return null;
  };
  const twitchUser = socialRead('Twitch');
  const kickUser = socialRead('Kick');
  const twitchBonusRaw = readFirst([
    '.tr-ativo.twitch.tw-ativo', '.tr-ativo.twitch',
    'button.tw-ativo', '.tw-ativo'
  ]);
  const twitchBonusMatch = twitchBonusRaw.match(/B[oô]nus\s*Twitch\s*\+?\s*(\d{1,3}(?:[.,]\d{1,2})?)\s*%\s*(?:XP)?/i);
  const twitchBonus = twitchBonusMatch ? `Bônus Twitch +${twitchBonusMatch[1]}% XP` : null;
  const kickBonusActive = nodes('button.tr-ativo.kick.kk-ativo, .tr-ativo.kick.kk-ativo').length > 0;
  const visibleSocialUser = (platform) => {
    const p = platform.toLowerCase();
    for (const anchor of nodes(`a[href*="${p === 'twitch' ? 'twitch.tv/' : 'kick.com/'}"]`)) {
      const href = anchor.getAttribute('href') || '';
      const parent = anchor.closest('[class*="perfil" i],[class*="profile" i],[class*="conta" i],[class*="account" i],[class*="vincul" i]');
      if (!parent) continue;
      const match = href.match(p === 'twitch' ? /twitch\.tv\/([\w.-]{2,25})(?:[/?#]|$)/i : /kick\.com\/([\w.-]{2,25})(?:[/?#]|$)/i);
      if (match && !/^(?:settings|login|signup|directory|categories)$/i.test(match[1])) return match[1];
    }
    return null;
  };
  const resolvedTwitchUser = twitchUser || visibleSocialUser('Twitch');
  const resolvedKickUser = kickUser || visibleSocialUser('Kick');

  const foundChannels = [];
  const uniqueLinks = new Set();
  for (const anchor of nodes('a[href]')) {
    const link = anchor.getAttribute('href') || '';
    const m = link.match(/^https?:\/\/(?:www\.)?(twitch\.tv|kick\.com)\/([A-Za-z0-9_.-]{2,25})(?:[/?#]|$)/i);
    if (!m) continue;
    const name = m[2];
    if (/^(?:directory|settings|login|signup|categories|videos|clips)$/i.test(name)) continue;
    const section = clean(anchor.closest('[class*="stream" i],[class*="live" i],[class*="twitch" i],[class*="kick" i]')?.innerText || '');
    if (!section || section.length > 280) continue;
    const platform = m[1].toLowerCase().startsWith('twitch') ? 'Twitch' : 'Kick';
    const key = platform + ':' + name.toLowerCase();
    if (uniqueLinks.has(key)) continue;
    uniqueLinks.add(key);
    foundChannels.push({ platform, name });
    if (foundChannels.length >= 45) break;
  }

  const passwordVisible = nodes('input[type="password"]').length > 0;
  const loginButtonVisible = nodes('button').some(el => /^(?:entrar|login|sign in|iniciar sess[aã]o)$/i.test(clean(el.textContent)));
  const session = window.__spkHunt?.sessionProfile?.();
  const loginVisible = passwordVisible && loginButtonVisible;
  if(!loginVisible && session) {
    trainer = session.trainer || trainer;
    trainerLevel = session.trainerLevel ?? trainerLevel;
    pokemon = session.pokemon || pokemon;
    pokemonLevel = session.pokemonLevel ?? pokemonLevel;
  }
  const gameLoggedIn = loginVisible ? false : trainer && trainerLevel ? true : null;
  return { gameLoggedIn, trainer, trainerLevel, pokemon, pokemonLevel,
    twitchUser: resolvedTwitchUser, kickUser: resolvedKickUser, twitchBonus, kickBonusActive, discoveredChannels: foundChannels };
})();
""";

    private const string BonusModalReadScript = """
(() => {
  const clean = v => String(v ?? '').replace(/\s+/g, ' ').trim();
  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).display !== 'none' && getComputedStyle(el).visibility !== 'hidden';
  const exactText = el => clean(el.innerText || el.textContent);
  const nodes = [...document.querySelectorAll('h1,h2,h3,h4,div,span,strong,b')]
    .filter(el => visible(el) && el.childElementCount < 5);
  const header = nodes.find(el => {
    const t = exactText(el);
    if (!/^B[ÔO]NUS\s+(?:TWITCH|(?:NA\s+)?KICK)$/i.test(t)) return false;
    return ![...el.children].some(child => exactText(child) === t);
  });
  if (!header) return null;
  const platform = /TWITCH/i.test(exactText(header)) ? 'Twitch' : 'Kick';

  let modal = null;
  let parent = header.parentElement;
  for (let depth = 0; parent && depth < 12; depth++, parent = parent.parentElement) {
    const txt = exactText(parent);
    if (txt.length > 40 && txt.length < 24000 && /AO VIVO|OFFLINE/i.test(txt)) {
      modal = parent;
      break;
    }
  }
  if (!modal) return null;
  const isStatus = t => /^(?:[●•🟢🔴]\s*)?(?:AO VIVO|OFFLINE)$/i.test(t);
  const invalid = /^(?:ao|vivo|offline|voce|você|já|esta|está|lá|bonus|bônus|ativado|twitch|kick|ver|copiar|mod|canal|canais|pontos|pts|na|no|de|ao|live)$/i;
  const userFromText = value => {
    const t = clean(value).replace(/^[^\p{L}\p{N}_]+/u,'');
    const tokens = t.match(/[A-Za-z0-9_.-]{2,25}/g) || [];
    return tokens.find(x => !invalid.test(x) && !/^\d+$/.test(x)) || null;
  };
  const channels = [];
  const seen = new Set();
  const statusElements = [...modal.querySelectorAll('*')].filter(el => {
    if (!visible(el)) return false;
    const txt = exactText(el);
    return isStatus(txt) && ![...el.children].some(ch => isStatus(exactText(ch)));
  });
  for (const statusEl of statusElements) {
    const isLive = /AO VIVO/i.test(exactText(statusEl));
    let row = null;
    let node = statusEl.parentElement;
    for (let level = 0; level < 9 && node && node !== modal; level++, node = node.parentElement) {
      const text = exactText(node);
      if (text.length > 12 && text.length < 240 && /AO VIVO|OFFLINE/i.test(text)) {
        const nick = userFromText(text);
        if (nick && !invalid.test(nick)) { row = node; break; }
      }
    }
    if (!row) continue;
    const rawText = exactText(row);
    let nick = userFromText(rawText);
    if (!nick || invalid.test(nick)) continue;
    const key = nick.toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    channels.push({
      name: nick,
      online: isLive,
      watching: isLive && /VOC[EÊ]\s+J[AÁ]\s+EST[AÁ]\s+L[AÁ]/i.test(rawText),
      bonusActivated: /B[ÔO]NUS\s+ATIVADO/i.test(rawText)
    });
  }
  if (!channels.length) return { platform, channels: [], needsSelectors: true };
  return { platform, channels, needsSelectors: false };
})();
""";

    public ShellForm(bool startMinimized = false,bool windowsStartup = false)
    {
        accountIdentities=new AccountIdentityRegistry(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"G_Pokefarm","account-nicks.json"));
        CarregarContasPermitidasLive();
        Text = "POKETRAINER";
        Icon=WindowBrand.Hub();
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1100, 700);
        Size = new Size(1500, 900);
        BackColor = Color.FromArgb(23, 20, 17);
        WindowTheme.Apply(this);

        interfaceWebView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.FromArgb(23, 20, 17)
        };
        Controls.Add(interfaceWebView);
        InitializeMobile();
        InitializeDesktop(startMinimized);
        InitializeStartupSequence(windowsStartup,startMinimized);
        Shown += async (_, _) =>
        {
            await InicializarInterfaceAsync();
            if (!IsDisposed && interfaceWebView.CoreWebView2 != null)
            {
                nextStreamCheckUtc = DateTime.MinValue;
                if (streamChecking) queueLiveRefresh = true;
                else _ = AtualizarStreamsAsync();
            }
        };
        Resize += (_, _) => AtualizarPosicoes();
        refreshTimer.Tick += async (_, _) => await AtualizarDadosAsync();
    }

    private async Task InicializarInterfaceAsync()
    {
        try
        {
            string uiFolder = EncontrarPastaDeInterface();
            string profileFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "G_Pokefarm", "UIProfile");
            Directory.CreateDirectory(profileFolder);

            environment = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: profileFolder,
                options: new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });

            await interfaceWebView.EnsureCoreWebView2Async(environment);
            InstallDisplayShortcuts(interfaceWebView);
            interfaceWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.gpokefarm.test",
                uiFolder,
                CoreWebView2HostResourceAccessKind.DenyCors);

            interfaceWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            interfaceWebView.CoreWebView2.Settings.IsWebMessageEnabled = true;
            interfaceWebView.CoreWebView2.WebMessageReceived += ReceberComandoReact;
            interfaceWebView.CoreWebView2.Navigate(
                "https://app.gpokefarm.test/index.html");
            refreshTimer.Start();
            requestedGameAccounts.UnionWith(desktopPreferences.OpenAccounts);
            _ = InicializarContasEmSegundoPlanoAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Não foi possível carregar a interface.\n\n" + ex.Message,
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static bool OrigemInterfaceValida(string sourceText) =>
        Uri.TryCreate(sourceText, UriKind.Absolute, out var source) &&
        source.Scheme == Uri.UriSchemeHttps &&
        string.Equals(source.Host, "app.gpokefarm.test", StringComparison.OrdinalIgnoreCase);

    private void CarregarContasPermitidasLive()
    {
        try
        {
            if (!File.Exists(LiveAccountPreferencesPath)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(LiveAccountPreferencesPath));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;
            var enabled = new HashSet<int>();
            foreach (var entry in doc.RootElement.EnumerateArray())
                if (entry.ValueKind == JsonValueKind.Number && entry.TryGetInt32(out int id) &&
                    id >= 1 && id <= MaxAccounts) enabled.Add(id);
            liveEnabledAccounts.Clear();
            liveEnabledAccounts.UnionWith(enabled);
        }
        catch (Exception)
        {
            // Preferencias ausentes/corrompidas: preservar o padrao (todas habilitadas).
        }
    }

    private void PublicarContasPermitidasLive()
    {
        var payload=JsonSerializer.Serialize(new
        {
            type = "gpokefarm:live-accounts-settings",
            enabledAccounts = liveEnabledAccounts.OrderBy(id => id).ToArray()
        });
        interfaceWebView.CoreWebView2?.PostWebMessageAsJson(payload);
        if(liveWindowReady)liveManagerWebView?.CoreWebView2?.PostWebMessageAsJson(payload);
    }

    private void AtualizarContasPermitidasLive(HashSet<int> enabled)
    {
        liveEnabledAccounts.Clear();
        liveEnabledAccounts.UnionWith(enabled);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LiveAccountPreferencesPath)!);
            File.WriteAllText(LiveAccountPreferencesPath,
                JsonSerializer.Serialize(liveEnabledAccounts.OrderBy(id => id).ToArray()));
        }
        catch (Exception)
        {
            // Falha na gravacao nao altera a escolha desta sessao.
        }
        // Encerrar somente as janelas de lives das contas desmarcadas.
        // Os WebViews do PokeIdle permanecem abertos, com suas automacoes e alertas.
        foreach (var id in streamTabsWindows.Keys.Where(id => !liveEnabledAccounts.Contains(id)).ToArray())
        {
            if (streamTabsWindows.TryGetValue(id, out var window) && !window.IsDisposed)
            {
                window.ClosePermanently();
                if (!window.IsDisposed) window.Dispose();
            }
            streamTabsWindows.Remove(id);
        }
        // Os leitores de saldos usam WebViews de CHAT (sem video), por isso
        // tambem sao desligados para contas desmarcadas. O WebView do jogo fica.
        foreach (var id in backgroundTwitchReaders.Keys.Where(id => !liveEnabledAccounts.Contains(id)).ToArray())
            if (backgroundTwitchReaders.Remove(id, out var reader)) reader.Dispose();
        foreach (var id in backgroundKickReaders.Keys.Where(id => !liveEnabledAccounts.Contains(id)).ToArray())
            if (backgroundKickReaders.Remove(id, out var reader)) reader.Dispose();
        PublicarContasPermitidasLive();
        // Atualizar as lives somente apos uma nova confirmacao de status online.
        if (liveAutoStartRequested)
        {
            nextStreamCheckUtc = DateTime.MinValue;
            if (streamChecking) queueLiveRefresh = true;
            else _ = AtualizarStreamsAsync();
        }
    }

    private async Task AbrirJanelaLiveAsync(int? accountId = null, string? streamId = null)
    {
        if (accountId is >= 1 and <= MaxAccounts &&
            (liveManagerForm == null || liveManagerForm.IsDisposed || streamId != null))
        {
            pendingLiveAccountId = accountId;
            pendingLiveStreamId = streamId;
        }

        if (liveManagerForm != null && !liveManagerForm.IsDisposed)
        {
            if (!liveManagerForm.Visible) liveManagerForm.Show();
            if (liveManagerForm.WindowState == FormWindowState.Minimized)
                liveManagerForm.WindowState = FormWindowState.Normal;
            liveManagerForm.BringToFront();
            liveManagerForm.Activate();
            EntregarSelecaoLive();
            return;
        }

        if (environment == null) return;
        var window = new Form
        {
            Text = "POKETRAINER — Live Manager",
            StartPosition = FormStartPosition.CenterScreen,
            MinimumSize = new Size(950, 650),
            Size = new Size(1540, 900),
            BackColor = Color.FromArgb(23, 20, 17)
        };
        var browser = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.FromArgb(23, 20, 17)
        };
        window.Controls.Add(browser);
        WindowTheme.Apply(window);
        liveManagerForm = window;
        liveManagerWebView = browser;
        liveWindowReady = false;

        window.FormClosing += (_, e) =>
        {
            if (!closingApplication && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (!keepLiveInBackground)
                    window.WindowState = FormWindowState.Minimized;
                if (!IsDisposed) { Show(); BringToFront(); Activate(); }
            }
        };
        window.Show();
        try
        {
            await browser.EnsureCoreWebView2Async(environment);
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.gpokefarm.test", EncontrarPastaDeInterface(),
                CoreWebView2HostResourceAccessKind.DenyCors);
            browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            browser.CoreWebView2.Settings.IsWebMessageEnabled = true;
            browser.CoreWebView2.WebMessageReceived += ReceberMensagemJanelaLive;
            browser.CoreWebView2.Navigate("https://app.gpokefarm.test/index.html?view=live");
        }
        catch (Exception ex)
        {
            liveManagerForm = null;
            liveManagerWebView = null;
            window.Dispose();
            MessageBox.Show(this, "Não foi possível abrir o Live Manager.\n\n" + ex.Message,
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task AbrirGuiaOficialAsync(int accountId, string platform, string channel,
        bool autoOpened = false, bool manualAccess = false)
    {
        if (!liveEnabledAccounts.Contains(accountId) ||
            platform is not ("Twitch" or "Kick") ||
            !System.Text.RegularExpressions.Regex.IsMatch(channel, "^[A-Za-z0-9_.-]{2,25}$")) return;
        if (!streamTabsWindows.TryGetValue(accountId, out var window) || window.IsDisposed)
        {
            window = new StreamBrowserTabsForm(accountId);
            window.KeepRunningOnClose=desktopPreferences.KeepLivesInBackground;
            window.HiddenInBackground+=()=>{if(desktopTray!=null)desktopTray.Visible=true;};
            window.PrepareProfileExtensions=profile=>ApplyLiveExtensionsAsync(accountId,profile);
            window.ChatVisibilityRequested+=hidden=>_=SetAllLiveChatsHiddenAsync(hidden);
            _=window.SetChatsHiddenAsync(desktopPreferences.LiveChatsHidden);
            window.SetAccountName(accountIdentities.GetName(accountId));
            window.BonusLogUpdated+=(user,entry)=>ReceiveBonusLog(accountId,user,entry);
            window.ChannelAllowed=(platform,name)=>!ChannelExclusionsFor(accountId).IsExcluded(platform,name);
            window.SetOutputMuted(liveOutputMuted);
            window.OutputMuteRequested+=SetAllLiveOutputMuted;
            if (knownKickBalances.TryGetValue(accountId, out var cached))
                foreach (var item in cached) window.SeedKnownKickPoints(item.Key, item.Value);
            window.KickPointsUpdated += (channel, points, approximate, observedAt) =>
            {
                if (!knownKickBalances.TryGetValue(accountId, out var values))
                    knownKickBalances[accountId] = values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                values[channel] = points;
                if (IsDisposed || interfaceWebView.CoreWebView2 == null) return;
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:kick-points", accountId, name = channel, points, approximate, observedAt
                }));
            };
            window.TwitchPointsUpdated+=(channel,points,approximate,observedAt)=>{
                if(IsDisposed||interfaceWebView.CoreWebView2==null)return;
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="gpokefarm:twitch-points",accountId,name=channel,points,approximate,observedAt}));
            };
            window.StreamingLoginUpdated += (platform, username) =>
            {
                _=PublishLiveAutomationAsync(platform);
                if (IsDisposed || interfaceWebView.CoreWebView2 == null) return;
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:stream-login", accountId, platform, username
                }));
            };
            streamTabsWindows[accountId] = window;
            var efficiency=EfficiencyFor(accountId);window.ConfigureLimits(efficiency.twitch,efficiency.kick,efficiency.lowQuality);
            window.RewardCatalogUpdated+=(platform,name,catalog)=>ReceiveLiveCatalog(accountId,platform,name,catalog);
            window.AuthorizeLiveReward+=(platform,name,user,payload)=>AuthorizeLiveRedemption(accountId,platform,name,user,payload);
            window.AuthorizeLiveChest+=(platform,name,user)=>liveEnabledAccounts.Contains(accountId)&&!ChannelExclusionsFor(accountId).IsExcluded(platform,name)&&user!=null&&LiveAutomation(platform).State.chestsEnabled&&LiveAutomation(platform).Error==null&&BonusLogs.SaveError==null;
            window.SessionNeedsAttention+=platform=>{_=PublishLiveAutomationAsync(platform);};
            window.SessionScanCompleted+=platform=>{_=TrySessionRedemptionAsync(accountId,platform);};
            _=PublishLiveAutomationAsync("Twitch");_=PublishLiveAutomationAsync("Kick");
            // Não sincronizar automaticamente com o cache ao criar a janela:
            // o Live Manager fará isso sequencialmente após a verificação atual.
            window.OpenChannelsChanged += ()=>SincronizarLeitoresDePontos();
            window.FormClosed += (_, _) =>
            {
                streamTabsWindows.Remove(accountId);
                SincronizarLeitoresDePontos();
            };
            if(autoOpened&&desktopPreferences.KeepLivesInBackground){window.StartInBackground();if(desktopTray!=null)desktopTray.Visible=true;}else window.Show();
        }
        else if (!autoOpened)
        {
            if (window.WindowState == FormWindowState.Minimized)
                window.WindowState = FormWindowState.Normal;
            window.Show();
            window.BringToFront();
        }
        // Um checkbox pode ter sido desmarcado enquanto a janela era preparada.
        if (!liveEnabledAccounts.Contains(accountId))
        {
            if (!window.IsDisposed)
            {
                window.ClosePermanently();
                if (!window.IsDisposed) window.Dispose();
            }
            streamTabsWindows.Remove(accountId);
            return;
        }
        await window.OpenChannelAsync(platform, channel, focus: !autoOpened, autoOpened: autoOpened, manualAccess: manualAccess);
    }

    private void EntregarSelecaoLive()
    {
        if (!liveWindowReady || liveManagerWebView?.CoreWebView2 == null ||
            pendingLiveAccountId is not int accountId) return;
        liveManagerWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            type = "gpokefarm:live-select", accountId,
            streamId = pendingLiveStreamId
        }));
        pendingLiveAccountId = null;
        pendingLiveStreamId = null;
    }

    private void ReceberMensagemJanelaLive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!OrigemInterfaceValida(e.Source)) return;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var msg = doc.RootElement;
            if (msg.ValueKind == JsonValueKind.String &&
                msg.GetString() == "gpokefarm:live-window-ready")
            {
                liveWindowReady = true;
                if (latestLiveSync != null)
                    liveManagerWebView?.CoreWebView2?.PostWebMessageAsJson(latestLiveSync);
                EntregarSelecaoLive();
                PublicarContasPermitidasLive();
                return;
            }
            if (msg.ValueKind != JsonValueKind.Object ||
                !msg.TryGetProperty("type", out var type)) return;

            if (type.GetString() == "gpokefarm:live-accounts-set")
            {
                if (!msg.TryGetProperty("enabledAccounts", out var value) ||
                    value.ValueKind != JsonValueKind.Array) return;
                var ids = new HashSet<int>();
                foreach (var entry in value.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Number ||
                        !entry.TryGetInt32(out int id) || id < 1 || id > MaxAccounts)
                        return; // pacote malformado: nenhuma alteracao
                    ids.Add(id);
                }
                AtualizarContasPermitidasLive(ids);
                return;
            }

            if (type.GetString() == "gpokefarm:live-keep-background")
            {
                if (msg.TryGetProperty("enabled", out var enabled) &&
                    (enabled.ValueKind == JsonValueKind.True || enabled.ValueKind == JsonValueKind.False))
                    keepLiveInBackground = enabled.GetBoolean();
                return;
            }

            if (type.GetString() == "gpokefarm:live-audio-mute")
            {
                if (msg.TryGetProperty("muted", out var muted) &&
                    (muted.ValueKind == JsonValueKind.True || muted.ValueKind == JsonValueKind.False))
                    SetAllLiveOutputMuted(muted.GetBoolean());
                return;
            }

            if (type.GetString()?.StartsWith("gpokefarm:hunt-", StringComparison.Ordinal) == true)
            {
                if (type.GetString() != "gpokefarm:hunt-overlay") ReceberComandoReact(sender,e);
                return;
            }
            if (type.GetString() != "gpokefarm:live-action" ||
                !msg.TryGetProperty("action", out var action)) return;
            if (action.GetString() == "open-native-tab")
            {
                if (msg.TryGetProperty("accountId", out var account) &&
                    account.TryGetInt32(out var accountId) &&
                    accountId >= 1 && accountId <= MaxAccounts &&
                    msg.TryGetProperty("platform", out var platformEl) &&
                    msg.TryGetProperty("name", out var nameEl) &&
                    platformEl.ValueKind == JsonValueKind.String &&
                    nameEl.ValueKind == JsonValueKind.String)
                {
                    string platform = platformEl.GetString() ?? "";
                    string channel = nameEl.GetString() ?? "";
                    _ = AbrirGuiaOficialAsync(accountId, platform, channel);
                }
                return;
            }
            switch (action.GetString())
            {
                case "hunt-game":
                    int gameAccount = msg.TryGetProperty("accountId",out var selectedGameAccount) && selectedGameAccount.TryGetInt32(out int selectedId) ? selectedId : 1;
                    interfaceWebView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new {type="gpokefarm:focus-account",accountId=gameAccount}));
                    if (WindowState == FormWindowState.Minimized) WindowState=FormWindowState.Normal;
                    Show(); BringToFront(); Activate();
                    break;
                case "hunt":
                    interfaceWebView.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"gpokefarm:open-hunt\"}");
                    Show(); BringToFront(); Activate();
                    break;
                case "hide":
                    if (liveManagerForm != null && !liveManagerForm.IsDisposed && !keepLiveInBackground)
                        liveManagerForm.WindowState = FormWindowState.Minimized;
                    Show();
                    BringToFront();
                    Activate();
                    break;
                case "refresh":
                    foreach (var reader in backgroundTwitchReaders.Values) reader.RequestRefresh();
                    pendingLiveRefreshId = msg.TryGetProperty("requestId", out var request) &&
                        request.ValueKind == JsonValueKind.String ? request.GetString() : null;
                    nextStreamCheckUtc = DateTime.MinValue;
                    if (streamChecking) queueLiveRefresh = true;
                    else _ = AtualizarStreamsAsync();
                    break;
                case "grid":
                    if (liveManagerForm != null && !liveManagerForm.IsDisposed)
                        liveManagerForm.WindowState = FormWindowState.Minimized;
                    Show();
                    Activate();
                    interfaceWebView.CoreWebView2?.PostWebMessageAsJson(
                        "{\"type\":\"gpokefarm:live-action\",\"action\":\"grid\"}");
                    break;
                case "add-channel":
                case "remove-channel":
                case "save-links":
                    interfaceWebView.CoreWebView2?.PostWebMessageAsJson(msg.GetRawText());
                    break;
            }
        }
        catch (JsonException) { /* Mensagem incompleta ou não suportada. */ }
    }

    private void ReceiveGameAlert(int accountId, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (IsDisposed || interfaceWebView.CoreWebView2 == null) return;
        // Do not accept messages from an arbitrary page the user might navigate to.
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var source) ||
            source.Scheme != Uri.UriSchemeHttps ||
            (source.Host != "pokeidle.io" && source.Host != "www.pokeidle.io")) return;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var msg = doc.RootElement;
            if (msg.ValueKind != JsonValueKind.Object ||
                !msg.TryGetProperty("type", out var type) ||
                type.ValueKind != JsonValueKind.String) return;

            if(type.GetString()=="spk:mobile-service-result"){ReceiveMobileService(accountId,msg);return;}
            RecordMobileEvent(accountId,msg);

            if (type.GetString() == "gpokefarm:auto-market-status")
            {
                string SafeValue(string field, int max = 180)
                {
                    if (!msg.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String) return "";
                    var raw = value.GetString() ?? "";
                    return raw.Length > max ? raw[..max] : raw;
                }
                var stock = new List<object>();
                if (msg.TryGetProperty("stock", out var list) && list.ValueKind == JsonValueKind.Array)
                    foreach (var entry in list.EnumerateArray().Take(12))
                    {
                        if (!entry.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
                            !entry.TryGetProperty("quantity", out var stockQuantityProperty) || !stockQuantityProperty.TryGetInt32(out var qty)) continue;
                        stock.Add(new { name = name.GetString()?.Length > 35 ? name.GetString()![..35] : name.GetString(), quantity = qty });
                    }
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {
                    type = "gpokefarm:auto-market-status", accountId,
                    state = SafeValue("state", 30), detail = SafeValue("detail"), stock,
                    pendingKey = SafeValue("pendingKey", 8)
                }));
                return;
            }
            if(type.GetString()=="spk:toggle-borderless"){ToggleBorderless();return;}
            if(type.GetString()=="spk:hunt-xp-changed"){PostHuntMessage(new{type="gpokefarm:hunt-xp-changed",accountId});return;}
            if(type.GetString()=="spk:stream-boosts"){ReceiveStreamBoosts(accountId,msg);return;}
            if(type.GetString()=="spk:official-partners")
            {
                if(!msg.TryGetProperty("platform",out var platformEl)||platformEl.ValueKind!=JsonValueKind.String||platformEl.GetString() is not("Twitch" or "Kick")||!msg.TryGetProperty("channels",out var rows)||rows.ValueKind!=JsonValueKind.Array)return;
                string platform=platformEl.GetString()!;
                var channels=rows.EnumerateArray().Take(500).Where(c=>c.ValueKind==JsonValueKind.Object&&c.TryGetProperty("name",out var n)&&n.ValueKind==JsonValueKind.String&&Regex.IsMatch(n.GetString()??"","^[A-Za-z0-9_.-]{2,25}$")).Select(c=>new{name=c.GetProperty("name").GetString()!,online=c.TryGetProperty("online",out var on)&&on.ValueKind==JsonValueKind.True}).DistinctBy(c=>c.name,StringComparer.OrdinalIgnoreCase).ToArray();
                bool added=false;foreach(var c in channels)if(!watchedChannels.Any(w=>w.Platform==platform&&w.Name.Equals(c.name,StringComparison.OrdinalIgnoreCase))&&watchedChannels.Count<500){watchedChannels.Add(new(platform,c.name));added=true;}
                var catalogue=new{type="gpokefarm:game-bonus-channels",accountId,platform,channels,authoritative=true,needsSelectors=false,observedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()};
                officialPartnerCatalogues[(accountId,platform)]=catalogue;
                PostHuntMessage(catalogue);
                if(added)nextStreamCheckUtc=DateTime.MinValue;
                return;
            }
            if (type.GetString() == "spk:account-identity")
            {
                if(msg.TryGetProperty("nick",out var nick)&&nick.ValueKind==JsonValueKind.String)
                {
                    if(accountIdentities.Register(accountId,nick.GetString() ?? "")){gameEventAccounts.Add(accountId);if(streamTabsWindows.TryGetValue(accountId,out var lives)&&!lives.IsDisposed)lives.SetAccountName(nick.GetString());}
                    else {gameEventAccounts.Remove(accountId);greenGameAccounts.Remove(accountId);}
                }
                else {ClearStreamBoosts(accountId);accountIdentities.Unverify(accountId);gameEventAccounts.Remove(accountId);greenGameAccounts.Remove(accountId);}
                if (VerifiedPersonalNick(accountId) != null) _ = RestorePersonalToolsAsync(accountId);
                else ResetPersonalTools(accountId);
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {
                    type="gpokefarm:alert-monitor-status",accountId,state=gameEventAccounts.Contains(accountId)?"ready":"limited",
                    source="sessao-eventos",detail=gameEventAccounts.Contains(accountId)?"Drops e shinies acompanhados pelo fluxo da conta.":"Aguardando conexão e identificação da conta."
                }));
                return;
            }
            if(type.GetString()=="spk:personal-tools-state") {ReceivePersonalTools(accountId,msg);return;}
            if(type.GetString()=="spk:item-event") {ReceiveOwnedItem(accountId,msg);return;}
            if(type.GetString()=="spk:shiny-event")
            {
                ReceiveOwnedShiny(accountId,msg);
                return;
            }
            if (type.GetString() == "spk:hunt-travel")
            {
                ReceiveHuntTravel(accountId, msg);
                return;
            }
            if (type.GetString() == "spk:hunt-snapshot")
            {
                ReceiveHuntSnapshot(accountId, msg);
                return;
            }
            if(type.GetString()=="spk:pvp-state"){ReceivePvp(accountId,msg);return;}
            if(type.GetString()=="spk:market-snapshot") {ReceiveMarketSnapshot(accountId,msg);return;}
            if (type.GetString() == "gpokefarm:alert-monitor-status")
            {
                if(gameEventAccounts.Contains(accountId)&&(!msg.TryGetProperty("source",out var monitorSource)||monitorSource.ValueKind!=JsonValueKind.String||monitorSource.GetString()!="sessao-eventos"))return;
                string? ReadSafe(string field, int maxLength)
                {
                    if (!msg.TryGetProperty(field, out var value) ||
                        value.ValueKind != JsonValueKind.String) return null;
                    var result = value.GetString();
                    return result?.Length > maxLength ? result[..maxLength] : result;
                }
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:alert-monitor-status", accountId,
                    state = ReadSafe("state", 30), source = ReadSafe("source", 40),
                    detail = ReadSafe("detail", 150),
                    observedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                }));
                return;
            }
            if (type.GetString() != "gpokefarm:game-alert" ||
                !msg.TryGetProperty("eventType", out var kind) ||
                kind.ValueKind != JsonValueKind.String ||
                !new[] { "item", "shiny-seen", "shiny-captured" }.Contains(kind.GetString()) ||
                !msg.TryGetProperty("title", out var title) ||
                title.ValueKind != JsonValueKind.String ||
                title.GetString() is not string titleText ||
                titleText.Length is < 8 or > 140) return;
            if(kind.GetString() is "shiny-seen" or "shiny-captured")return;
            if(gameEventAccounts.Contains(accountId))return;
            var outgoing = new
            {
                type = "gpokefarm:game-alert",
                accountId,
                eventType = kind.GetString(),
                title = titleText,
                raw = msg.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.String
                    ? raw.GetString()?.Substring(0, Math.Min(raw.GetString()!.Length, 260)) : null,
                item = msg.TryGetProperty("item", out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null,
                quantity = msg.TryGetProperty("quantity", out var quantity) && quantity.ValueKind == JsonValueKind.Number && quantity.TryGetInt32(out var count) ? count : (int?)null,
                pokemon = msg.TryGetProperty("pokemon", out var pokemon) && pokemon.ValueKind == JsonValueKind.String ? pokemon.GetString() : null,
                level = msg.TryGetProperty("level", out var level) && level.ValueKind == JsonValueKind.Number && level.TryGetInt32(out var lvl) ? lvl : (int?)null,
                source = msg.TryGetProperty("source", out var sourceField) &&
                         sourceField.ValueKind == JsonValueKind.String ? sourceField.GetString() : null,
                observedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(outgoing));
        }
        catch (JsonException) { /* Ignore unrelated game messages. */ }
    }

    private void ReceberComandoReact(
        object? sender,
        CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!OrigemInterfaceValida(e.Source)) return;

        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var message = doc.RootElement;

            if (message.ValueKind == JsonValueKind.String)
            {
                string? command = message.GetString();
                if (command == "gpokefarm:ready")
                {
                    Text = "POKETRAINER";
                    PublicarContasPermitidasLive();
                }

                return;
            }

            if (message.ValueKind != JsonValueKind.Object ||
                !message.TryGetProperty("type", out var type))
                return;

            if(HandleDesktopSettings(message))return;
            if(HandleMobileCommand(message))return;
            if(HandleLiveAutomationCommand(message))return;
            if(type.GetString()=="gpokefarm:check-updates"){_ = CheckUpdatesAsync();return;}
            if(type.GetString()=="gpokefarm:session-watch")
            {
                sessionSummaryEnabled=message.TryGetProperty("visible",out var visible)&&visible.ValueKind==JsonValueKind.True;
                if(sessionSummaryEnabled)_=UpdateSessionSummaryAsync();
                return;
            }
            if(type.GetString()=="gpokefarm:download-update"){OpenValidatedUpdate();return;}
            if (type.GetString() == "gpokefarm:evo-read")
            {
                if(message.TryGetProperty("requestId",out var er)&&er.ValueKind==JsonValueKind.String&&er.GetString() is string eid&&eid.StartsWith("evo:",StringComparison.Ordinal)&&eid.Length<100&&
                   message.TryGetProperty("name",out var en)&&en.ValueKind==JsonValueKind.String&&en.GetString() is string name&&name.Trim().Length is >0 and <=80)
                    _=ReadPublicEvolutionAsync(eid,name.Trim());
                return;
            }
            if (type.GetString() == "gpokefarm:hunt-read")
            {
                if (message.TryGetProperty("accountId", out var huntAccount) && huntAccount.TryGetInt32(out int huntId) &&
                    huntId >= 1 && huntId <= MaxAccounts && message.TryGetProperty("requestId", out var huntRequest) &&
                    huntRequest.ValueKind == JsonValueKind.String && huntRequest.GetString() is string requestId && requestId.Length is > 0 and < 100)
                    _ = ReadHuntAsync(huntId, requestId);
                return;
            }
            if(type.GetString()=="gpokefarm:market-read")
            {
                if(message.TryGetProperty("accountId",out var account)&&account.TryGetInt32(out int marketId)&&marketId>=1&&marketId<=MaxAccounts&&
                    message.TryGetProperty("requestId",out var request)&&request.ValueKind==JsonValueKind.String&&request.GetString() is string marketRequest&&marketRequest.Length is >0 and <100)
                    _=ReadMarketAsync(marketId,marketRequest,message);
                return;
            }
            if(type.GetString()=="gpokefarm:market-cancel")
            {
                if(message.TryGetProperty("accountId",out var account)&&account.TryGetInt32(out int marketId)&&
                    message.TryGetProperty("requestId",out var request)&&request.ValueKind==JsonValueKind.String&&request.GetString() is string marketRequest)
                    _=CancelMarketReadAsync(marketId,marketRequest);
                return;
            }
            if (type.GetString() == "gpokefarm:hunt-open-pokemon")
            {
                if (message.TryGetProperty("accountId", out var accountValue) && accountValue.ValueKind == JsonValueKind.Number &&
                    accountValue.TryGetInt32(out int huntAccountId) && huntAccountId >= 1 && huntAccountId <= MaxAccounts &&
                    message.TryGetProperty("pokemonId", out var pokemonValue) && pokemonValue.ValueKind == JsonValueKind.String &&
                    pokemonValue.GetString() is string pokemonId && pokemonId.Length is > 0 and <= 100)
                    _ = OpenHuntPokemonAsync(huntAccountId, pokemonId);
                return;
            }
            if (type.GetString() == "gpokefarm:hunt-go")
            {
                if (message.TryGetProperty("accountId",out var a) && a.ValueKind==JsonValueKind.Number && a.TryGetInt32(out int id) && id>=1 && id<=MaxAccounts &&
                    message.TryGetProperty("slug",out var h) && h.ValueKind==JsonValueKind.String && h.GetString() is string slug && slug.Length is >0 and <=150 &&
                    message.TryGetProperty("requestId",out var r) && r.ValueKind==JsonValueKind.String && r.GetString() is string requestId && requestId.Length is >0 and <=100)
                    _=SelectHuntAsync(id,slug,requestId);
                return;
            }
            if (type.GetString() is "gpokefarm:alert-overlay" or "gpokefarm:auto-market-overlay" or "gpokefarm:settings-overlay" or "gpokefarm:hunt-overlay" or "gpokefarm:grid-overlay" or "gpokefarm:market-overlay" or "gpokefarm:live-dropdown-overlay" or "gpokefarm:evo-overlay" or "gpokefarm:accounts-overlay")
            {
                bool evoOverlay=type.GetString()=="gpokefarm:evo-overlay";
                bool accountsOverlay=type.GetString()=="gpokefarm:accounts-overlay";
                bool liveDropdownOverlay=type.GetString()=="gpokefarm:live-dropdown-overlay";
                bool gridOverlay = type.GetString() == "gpokefarm:grid-overlay";
                bool insightsOverlay = type.GetString() == "gpokefarm:market-overlay";
                bool huntOverlay = type.GetString() == "gpokefarm:hunt-overlay";
                bool marketOverlay = type.GetString() == "gpokefarm:auto-market-overlay";
                bool settingsOverlay = type.GetString() == "gpokefarm:settings-overlay";
                // Apenas a propria interface local pode definir a area de recorte.
                if (!message.TryGetProperty("visible", out var visibleElement) ||
                    (visibleElement.ValueKind != JsonValueKind.True &&
                     visibleElement.ValueKind != JsonValueKind.False))
                    return;

                if (visibleElement.ValueKind == JsonValueKind.False)
                {
                    if(evoOverlay)evoOverlayBounds=null;
                    else if(accountsOverlay)accountsOverlayBounds=null;
                    else if(liveDropdownOverlay)liveDropdownOverlayBounds=null;
                    else if (insightsOverlay) marketInsightsOverlayBounds = null;
                    else if (gridOverlay) gridOverlayBounds = null;
                    else if (huntOverlay) huntOverlayBounds = null;
                    else if (settingsOverlay) settingsOverlayBounds = null;
                    else if (marketOverlay) autoMarketOverlayBounds = null;
                    else alertOverlayBounds = null;
                    AtualizarPosicoes();
                    return;
                }

                if (!message.TryGetProperty("viewportWidth", out var vwElement) ||
                    !vwElement.TryGetInt32(out int vw) || vw <= 0 ||
                    !message.TryGetProperty("viewportHeight", out var vhElement) ||
                    !vhElement.TryGetInt32(out int vh) || vh <= 0 ||
                    !message.TryGetProperty("x", out var xElement) ||
                    !xElement.TryGetInt32(out int x) ||
                    !message.TryGetProperty("y", out var yElement) ||
                    !yElement.TryGetInt32(out int y) ||
                    !message.TryGetProperty("width", out var widthElement) ||
                    !widthElement.TryGetInt32(out int width) || width <= 0 ||
                    !message.TryGetProperty("height", out var heightElement) ||
                    !heightElement.TryGetInt32(out int height) || height <= 0)
                    return;

                double alertScaleX = (double)interfaceWebView.ClientSize.Width / vw;
                double alertScaleY = (double)interfaceWebView.ClientSize.Height / vh;
                var exactPopup=new Rectangle(interfaceWebView.Left+(int)Math.Floor(x*alertScaleX),interfaceWebView.Top+(int)Math.Floor(y*alertScaleY),(int)Math.Ceiling(width*alertScaleX),(int)Math.Ceiling(height*alertScaleY));
                double panelCssRadius=14;
                if(message.TryGetProperty("cornerRadius",out var panelRadius)&&panelRadius.TryGetDouble(out var cssRadiusValue)&&double.IsFinite(cssRadiusValue))panelCssRadius=Math.Clamp(cssRadiusValue,0,40);
                float nativePanelRadius=(float)(panelCssRadius*Math.Min(alertScaleX,alertScaleY));
                panelOverlayRadii[type.GetString()!]=nativePanelRadius;
                if(evoOverlay){evoOverlayBounds=exactPopup;evoOverlayRadius=nativePanelRadius;}
                else if(accountsOverlay){accountsOverlayBounds=exactPopup;accountsOverlayRadius=nativePanelRadius;}
                else if(liveDropdownOverlay)liveDropdownOverlayBounds=Rectangle.Intersect(interfaceWebView.Bounds,exactPopup);
                else if (insightsOverlay) marketInsightsOverlayBounds = Rectangle.Intersect(interfaceWebView.Bounds, exactPopup);
                else if (gridOverlay) gridOverlayBounds = Rectangle.Intersect(interfaceWebView.Bounds, exactPopup);
                else if (huntOverlay) huntOverlayBounds = Rectangle.Intersect(interfaceWebView.Bounds, exactPopup);
                else if (settingsOverlay) settingsOverlayBounds = Rectangle.Intersect(interfaceWebView.Bounds, exactPopup);
                else if (marketOverlay) autoMarketOverlayBounds = Rectangle.Intersect(interfaceWebView.Bounds, exactPopup);
                else
                {
                    // O recorte deve acompanhar os cantos do CSS, sem abrir um fundo quadrado.
                    alertOverlayBounds = new Rectangle(interfaceWebView.Left+(int)Math.Floor(x*alertScaleX),
                        interfaceWebView.Top+(int)Math.Floor(y*alertScaleY),(int)Math.Ceiling(width*alertScaleX),(int)Math.Ceiling(height*alertScaleY));
                    double cssRadius=14;
                    if(message.TryGetProperty("cornerRadius",out var radius)&&radius.TryGetDouble(out var parsed)&&double.IsFinite(parsed))cssRadius=Math.Clamp(parsed,0,40);
                    alertOverlayRadius=(float)(cssRadius*Math.Min(alertScaleX,alertScaleY));
                }
                AtualizarPosicoes();
                return;
            }

            if (type.GetString() == "gpokefarm:auto-market-config")
            {
                if (!message.TryGetProperty("accountId", out var target) ||
                    !target.TryGetInt32(out int accountId) || accountId < 1 || accountId > MaxAccounts ||
                    !message.TryGetProperty("config", out var cfg) || cfg.ValueKind != JsonValueKind.Object ||
                    !cfg.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 12 ||
                    cfg.GetRawText().Length > 4000) return;
                // All messages originate in the trusted local React UI. Script receives JSON only.
                autoMarketConfigs[accountId] = cfg.GetRawText();
                if (pokemonBrowsers.TryGetValue(accountId, out var b) && !b.IsDisposed &&
                    b.CoreWebView2 != null && (b.Source?.Host is "pokeidle.io" or "www.pokeidle.io"))
                    _ = b.CoreWebView2.ExecuteScriptAsync("window.__gpokefarmAutoMarket?.configure(" + autoMarketConfigs[accountId] + ");");
                return;
            }
            if (type.GetString() == "gpokefarm:auto-market-clear-uncertain")
            {
                if (!message.TryGetProperty("accountId", out var target) ||
                    !target.TryGetInt32(out int resetAccount) || resetAccount < 1 || resetAccount > MaxAccounts ||
                    !message.TryGetProperty("key", out var itemElement) ||
                    itemElement.ValueKind != JsonValueKind.String) return;
                string? itemKey = itemElement.GetString();
                if (itemKey is not ("b1" or "b2" or "b3" or "b4" or
                    "i200" or "i201" or "i202" or "i203" or "i204" or "i70070" or "i205" or "i206")) return;
                if (pokemonBrowsers.TryGetValue(resetAccount, out var gameBrowser) && !gameBrowser.IsDisposed &&
                    gameBrowser.CoreWebView2 != null &&
                    (gameBrowser.Source?.Host is "pokeidle.io" or "www.pokeidle.io"))
                    _ = gameBrowser.CoreWebView2.ExecuteScriptAsync(
                        "window.__gpokefarmAutoMarket?.resetUncertain(" + JsonSerializer.Serialize(itemKey) + ");");
                return;
            }
            if (type.GetString() == "gpokefarm:auto-market-preview")
            {
                if (message.TryGetProperty("accountId", out var requestedAccount) &&
                    requestedAccount.TryGetInt32(out int previewAccountId) &&
                    previewAccountId >= 1 && previewAccountId <= MaxAccounts &&
                    pokemonBrowsers.TryGetValue(previewAccountId, out var previewBrowser) &&
                    !previewBrowser.IsDisposed && previewBrowser.CoreWebView2 != null &&
                    (previewBrowser.Source?.Host is "pokeidle.io" or "www.pokeidle.io"))
                {
                    // A prévia preenche a quantidade, sem enviar compra.
                    string? key = message.TryGetProperty("key", out var requestedKey) &&
                        requestedKey.ValueKind == JsonValueKind.String ? requestedKey.GetString() : null;
                    if (key is "b1" or "b2" or "b3" or "b4" or "i200" or "i201" or "i202" or "i203" or "i204" or "i70070" or "i205" or "i206")
                        _ = previewBrowser.CoreWebView2.ExecuteScriptAsync(
                            "window.__gpokefarmAutoMarket?.preview(" + JsonSerializer.Serialize(key) + ");");
                }
                return;
            }
            if (type.GetString() == "gpokefarm:auto-market-scan")
            {
                if (message.TryGetProperty("accountId", out var target) && target.TryGetInt32(out int accountId) &&
                    accountId >= 1 && accountId <= MaxAccounts &&
                    pokemonBrowsers.TryGetValue(accountId, out var b) && !b.IsDisposed &&
                    b.CoreWebView2 != null && (b.Source?.Host is "pokeidle.io" or "www.pokeidle.io"))
                    _ = b.CoreWebView2.ExecuteScriptAsync("window.__gpokefarmAutoMarket?.scan();");
                return;
            }
            if (type.GetString() == "gpokefarm:show-game-alert")
            {
                if (!message.TryGetProperty("title", out var titleElement) ||
                    titleElement.ValueKind != JsonValueKind.String ||
                    titleElement.GetString() is not string alertTitle || alertTitle.Length > 140 ||
                    !message.TryGetProperty("accountId", out var alertAccount) ||
                    !alertAccount.TryGetInt32(out int notifyAccount) || notifyAccount < 1 || notifyAccount > MaxAccounts)
                    return;
                string toastText = alertTitle;
                string? toastType=message.TryGetProperty("eventType",out var eventType)&&eventType.ValueKind==JsonValueKind.String?eventType.GetString():null;
                if(toastType is not("item" or "shiny-seen" or "shiny-captured"))return;
                if(!desktopPreferences.AllowsDesktopNotice(toastType))return;
                if(GameAlertToastHost.IsShinyType(toastType)&&message.TryGetProperty("pokemon",out var shinyName)&&shinyName.ValueKind==JsonValueKind.String&&shinyName.GetString() is string name&&name.Trim().Length is >0 and <=80)
                    toastText=(toastType=="shiny-captured"?"Shiny Capturado: ":"Shiny Avistado: ")+name.Trim();
                if (message.TryGetProperty("item", out var toastItem) && toastItem.ValueKind == JsonValueKind.String &&
                    toastItem.GetString() is string itemName && itemName.Length is > 0 and <= 100 &&
                    message.TryGetProperty("quantity", out var toastQuantity) && toastQuantity.ValueKind == JsonValueKind.Number &&
                    toastQuantity.TryGetInt32(out int amount) &&
                    amount > 0 && amount <= 1000000)
                    toastText = $"Recebeu {amount}x {itemName}";
                string? alertId = message.TryGetProperty("alertId", out var alertIdentifier) &&
                    alertIdentifier.ValueKind == JsonValueKind.String ? alertIdentifier.GetString() : null;
                string? eventNick=message.TryGetProperty("trainerNick",out var nickLabel)&&nickLabel.ValueKind==JsonValueKind.String&&nickLabel.GetString() is string label&&label.Length is >0 and <=32?label:accountIdentities.GetName(notifyAccount);
                gameAlertToastHost ??= new GameAlertToastHost();
                gameAlertToastHost.Show(this, notifyAccount, toastText, () =>
                {
                    if (!closingApplication && !IsDisposed && interfaceWebView.CoreWebView2 != null && alertId != null)
                        interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                        { type = "gpokefarm:dismiss-game-alert", alertId }));
                }, eventNick, alertId,toastType,GameAlertToastHost.SafeItemIcon(message.TryGetProperty("icon",out var alertIcon)&&alertIcon.ValueKind==JsonValueKind.String?alertIcon.GetString():null));
                return;
            }
            if(type.GetString()=="gpokefarm:dismiss-toast"&&message.TryGetProperty("alertId",out var dismiss)&&dismiss.ValueKind==JsonValueKind.String)
            {gameAlertToastHost?.Dismiss(dismiss.GetString()??"");return;}
            if(type.GetString()=="gpokefarm:clear-toast-queue"){gameAlertToastHost?.Clear();return;}
            if(type.GetString()=="spk:toggle-borderless"){ToggleBorderless();return;}
            if(type.GetString()=="gpokefarm:alert-toast-preferences"){
                if(message.TryGetProperty("prefs",out var preferences)&&preferences.ValueKind==JsonValueKind.Object){
                    foreach(var key in nativeAlertPrefs.Keys.ToArray())if(preferences.TryGetProperty(key,out var v)&&v.ValueKind is JsonValueKind.True or JsonValueKind.False)nativeAlertPrefs[key]=v.GetBoolean();
                    bool windows=nativeAlertPrefs["windows"],changed=false;
                    foreach(var entry in new[]{("rare-drops","item"),("shiny-seen","shiny-seen"),("shiny-captured","shiny-captured")}){
                        bool enabled=windows&&nativeAlertPrefs[entry.Item2];
                        if(desktopPreferences.DesktopNotifications[entry.Item1]!=enabled){desktopPreferences.DesktopNotifications[entry.Item1]=enabled;changed=true;}
                    }
                    if(!windows&&desktopPreferences.DesktopNotifications["market-sale"]){desktopPreferences.DesktopNotifications["market-sale"]=false;changed=true;}
                    if(changed)try{desktopPreferences.Save();}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
                }return;
            }
            if(type.GetString()=="gpokefarm:pvp-watch"){
                pvpWatching=message.TryGetProperty("visible",out var visible)&&visible.ValueKind==JsonValueKind.True;
                if(pvpWatching){foreach(int id in pokemonBrowsers.Keys.ToArray())_=ReadPvpAsync(id);}else _=StopPvpAsync();return;
            }
            if(type.GetString() is "gpokefarm:single-tools-get" or "gpokefarm:single-tools-action")
            {
                if(message.TryGetProperty("accountId",out var account) && account.TryGetInt32(out int id) && id is >=1 and <=4)
                {
                    if(type.GetString()=="gpokefarm:single-tools-get") {_=ReadPersonalToolsAsync(id);_=ReadUltraStatesAsync(new[]{id});}
                    else if(message.TryGetProperty("action",out var action) && action.GetString() is "vote" or "pvp" or "vote-reminder" or "pass")
                        _=RunPersonalActionAsync(id,action.GetString()!,message.TryGetProperty("enabled",out var enabled) && enabled.ValueKind==JsonValueKind.True);
                }
                return;
            }
            if(type.GetString()=="gpokefarm:display-settings-get"){PublishDisplaySettings();return;}
            if(type.GetString()=="gpokefarm:toggle-borderless"){ToggleBorderless();return;}
            if(type.GetString()=="gpokefarm:account-zoom"){
                if(message.TryGetProperty("accountId",out var zoomAccount)&&zoomAccount.TryGetInt32(out int zoomId)&&message.TryGetProperty("percent",out var zoomPercent)&&zoomPercent.TryGetInt32(out int percent))SetAccountZoom(zoomId,percent,message.TryGetProperty("mode",out var zoomMode)&&zoomMode.ValueKind==JsonValueKind.String?zoomMode.GetString()=="grid":displayGridMode);return;
            }
            if(type.GetString()=="gpokefarm:start-live-session")
            {
                liveAutoStartRequested=true;
                automaticLivesHandled=true;
                RevealExistingLiveWindows();
                if(message.TryGetProperty("accountOrder",out var order)&&order.ValueKind==JsonValueKind.Array){var ids=order.EnumerateArray().Where(v=>v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)&&n>=1&&n<=4).Select(v=>v.GetInt32()).Distinct().ToArray();liveAccountOrder.Clear();liveAccountOrder.AddRange(ids);}
                nextStreamCheckUtc=DateTime.MinValue;
                if(streamChecking)queueLiveRefresh=true;else _=AtualizarStreamsAsync();
                return;
            }
            if(type.GetString()=="gpokefarm:open-live-platform")
            {
                if(message.TryGetProperty("accountId",out var account)&&account.TryGetInt32(out int id)&&id>=1&&id<=4&&message.TryGetProperty("platform",out var platform)&&platform.ValueKind==JsonValueKind.String&&platform.GetString() is "Twitch" or "Kick")_ = OpenLivePlatformAsync(id,platform.GetString()!);
                return;
            }
            if (type.GetString() == "gpokefarm:open-native-channel")
            {
                if (message.TryGetProperty("accountId", out var account) &&
                    account.TryGetInt32(out int accountId) && accountId >= 1 && accountId <= MaxAccounts &&
                    message.TryGetProperty("platform", out var p) && p.ValueKind == JsonValueKind.String &&
                    message.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                    _ = AbrirGuiaOficialAsync(accountId, p.GetString() ?? "", n.GetString() ?? "", manualAccess: message.TryGetProperty("manualAccess",out var manual)&&manual.ValueKind==JsonValueKind.True);
                return;
            }
            if (type.GetString() == "gpokefarm:open-live")
            {
                int? accountId = null;
                if (message.TryGetProperty("accountId", out var idEl) &&
                    idEl.ValueKind == JsonValueKind.Number && idEl.TryGetInt32(out int id) &&
                    id >= 1 && id <= MaxAccounts) accountId = id;
                string? streamId = message.TryGetProperty("streamId", out var selectedEl) &&
                    selectedEl.ValueKind != JsonValueKind.Null ? selectedEl.ToString() : null;

                // A ordem vem das abas do usuário; não depender da ordem de um HashSet.
                if (message.TryGetProperty("accountOrder", out var orderEl) &&
                    orderEl.ValueKind == JsonValueKind.Array)
                {
                    var ordered = orderEl.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.Number &&
                            item.TryGetInt32(out int number) && number >= 1 && number <= MaxAccounts)
                        .Select(item => item.GetInt32())
                        .Distinct().Take(MaxAccounts).ToArray();
                    if (ordered.Length > 0)
                    {
                        liveAccountOrder.Clear();
                        liveAccountOrder.AddRange(ordered);
                    }
                }

                _ = AbrirJanelaLiveAsync(accountId, streamId);
                if (streamId == null)
                {
                    // O clique explícito em Live Manager libera o carregamento.
                    // Uma nova consulta à Twitch/Kick é obrigatória antes da primeira guia.
                    liveAutoStartRequested = true;
                    nextStreamCheckUtc = DateTime.MinValue;
                    if (streamChecking) queueLiveRefresh = true;
                    else _ = AtualizarStreamsAsync();
                }
                return;
            }
            if (type.GetString() == "gpokefarm:live-metrics")
            {
                if (liveWindowReady && liveManagerWebView?.CoreWebView2 != null)
                    liveManagerWebView.CoreWebView2.PostWebMessageAsJson(message.GetRawText());
                return;
            }
            if (type.GetString() == "gpokefarm:live-sync")
            {
                latestLiveSync = message.GetRawText();
                if (liveWindowReady && liveManagerWebView?.CoreWebView2 != null)
                    liveManagerWebView.CoreWebView2.PostWebMessageAsJson(latestLiveSync);
                return;
            }
            if (type.GetString() == "gpokefarm:live-audio-mute")
            {
                if (message.TryGetProperty("muted", out var muted) &&
                    (muted.ValueKind == JsonValueKind.True || muted.ValueKind == JsonValueKind.False))
                    SetAllLiveOutputMuted(muted.GetBoolean());
                return;
            }
            if (type.GetString() == "gpokefarm:kick-points-cache")
            {
                if (message.TryGetProperty("balances", out var balances) && balances.ValueKind == JsonValueKind.Array)
                    foreach (var item in balances.EnumerateArray().Take(150))
                    {
                        if (!item.TryGetProperty("accountId", out var accountEl) ||
                            !accountEl.TryGetInt32(out int id) || id < 1 || id > MaxAccounts ||
                            !item.TryGetProperty("name", out var nameEl) || nameEl.ValueKind != JsonValueKind.String ||
                            !item.TryGetProperty("points", out var pointsEl) ||
                            !pointsEl.TryGetInt32(out int points) || points < 0) continue;
                        string name = nameEl.GetString() ?? "";
                        if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z0-9_.-]{2,25}$")) continue;
                        if (!knownKickBalances.TryGetValue(id, out var cached))
                            knownKickBalances[id] = cached = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                        cached[name] = points;
                        if (streamTabsWindows.TryGetValue(id, out var streamWindow) && !streamWindow.IsDisposed)
                            streamWindow.SeedKnownKickPoints(name, points);
                    }
                return;
            }
            if(type.GetString()=="gpokefarm:live-accounts-set")
            {
                if(message.TryGetProperty("enabledAccounts",out var ids)&&ids.ValueKind==JsonValueKind.Array){var selected=new HashSet<int>();foreach(var id in ids.EnumerateArray()){if(!id.TryGetInt32(out int n)||n<1||n>4)return;selected.Add(n);}AtualizarContasPermitidasLive(selected);}return;
            }
            if (type.GetString() == "gpokefarm:channels-set")
            {
                if (message.TryGetProperty("channels", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    watchedChannels.Clear();
                    foreach (var item in list.EnumerateArray().Take(500))
                    {
                        if (!item.TryGetProperty("platform", out var platform) ||
                            !item.TryGetProperty("name", out var name)) continue;
                        string? p = platform.GetString(), n = name.GetString();
                        if (p is not ("Twitch" or "Kick") || string.IsNullOrWhiteSpace(n)) continue;
                        watchedChannels.Add(new StreamMonitorService.Channel(p, n.Trim()));
                    }
                    nextStreamCheckUtc = DateTime.MinValue;
                    if (streamChecking) queueLiveRefresh = true;
                    else _ = AtualizarStreamsAsync();
                }
                return;
            }
            if (type.GetString() == "gpokefarm:streams-refresh")
            {
                foreach (var reader in backgroundTwitchReaders.Values) reader.RequestRefresh();
                nextStreamCheckUtc = DateTime.MinValue;
                if (streamChecking) queueLiveRefresh = true;
                else _ = AtualizarStreamsAsync();
                return;
            }
            if (type.GetString() == "gpokefarm:scan-session-stats")
            {
                if (message.TryGetProperty("accountId", out var scanId) &&
                    scanId.TryGetInt32(out int targetId) &&
                    targetId >= 1 && targetId <= MaxAccounts &&
                    readyAccounts.Contains(targetId) &&
                    pokemonBrowsers.TryGetValue(targetId, out var targetBrowser) &&
                    !targetBrowser.IsDisposed && targetBrowser.CoreWebView2 != null &&
                    targetBrowser.Source?.Host is "pokeidle.io" or "www.pokeidle.io")
                {
                    _ = targetBrowser.CoreWebView2.ExecuteScriptAsync(
                        "window.__gpokefarmScanSessionStats?.();");
                }
                return;
            }
            if(type.GetString()=="gpokefarm:stream-boosts-get"){SendStreamBoosts();return;}
            if(type.GetString()=="gpokefarm:official-partners-get"){SendOfficialPartnerCatalogues();return;}
            if(type.GetString()=="gpokefarm:live-channel-exclusions-get"){SendChannelExclusions();return;}
            if(type.GetString()=="gpokefarm:live-channel-exclusions-set"){ChangeChannelExclusions(message);return;}
            if(type.GetString()=="gpokefarm:bonus-log-export"){ExportBonusLog();return;}
            if(type.GetString()=="gpokefarm:bonus-logs-get"){SendBonusLogs();return;}
            if(type.GetString() is "gpokefarm:reload-accounts" or "gpokefarm:ultra-get" or "gpokefarm:ultra-set")
            {
                if(!message.TryGetProperty("accounts",out var list)||list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>4)return;
                var ids=list.EnumerateArray().Where(v=>v.TryGetInt32(out int n)&&n is >=1 and <=MaxAccounts).Select(v=>v.GetInt32()).Distinct().ToArray();
                if(type.GetString()=="gpokefarm:reload-accounts")_=ReloadGridAccountsAsync(ids);
                else if(type.GetString()=="gpokefarm:ultra-get")_=ReadUltraStatesAsync(ids);
                else if(message.TryGetProperty("enabled",out var state)&&state.ValueKind is JsonValueKind.True or JsonValueKind.False)_=SetUltraAccountsAsync(ids,state.GetBoolean());
                return;
            }
            if (type.GetString() == "gpokefarm:reload-account")
            {
                if(message.TryGetProperty("accountId",out var reloadId)&&reloadId.TryGetInt32(out int id)&&id is >=1 and <=MaxAccounts)ReloadGameAccount(id);
                return;
            }
            if (type.GetString() == "gpokefarm:logout-account")
            {
                if (message.TryGetProperty("accountId", out var logoutId) && logoutId.TryGetInt32(out int id) && id is >= 1 and <= MaxAccounts)
                    _ = OpenAccountLogoutAsync(id);
                return;
            }
            if (type.GetString() == "gpokefarm:close-account")
            {
                if (message.TryGetProperty("accountId", out var closedId) &&
                    closedId.TryGetInt32(out int toClose) &&
                    toClose >= 1 && toClose <= MaxAccounts)
                    FecharConta(toClose);
                return;
            }
            if (type.GetString() != "gpokefarm:game-slots") return;

            int viewportWidth = message.GetProperty("viewportWidth").GetInt32();
            int viewportHeight = message.GetProperty("viewportHeight").GetInt32();
            if (viewportWidth <= 0 || viewportHeight <= 0)
                return;

            displayGridMode=message.TryGetProperty("gridMode",out var gridModeValue)&&gridModeValue.ValueKind==JsonValueKind.True;
            double scaleX = (double)interfaceWebView.ClientSize.Width / viewportWidth;
            double scaleY = (double)interfaceWebView.ClientSize.Height / viewportHeight;
            accountSlots.Clear();

            foreach (var slot in message.GetProperty("slots").EnumerateArray())
            {
                int id = slot.GetProperty("account").GetInt32();
                if (id < 1 || id > MaxAccounts || accountSlots.ContainsKey(id))
                    continue;

                int x = slot.GetProperty("x").GetInt32();
                int y = slot.GetProperty("y").GetInt32();
                int w = slot.GetProperty("width").GetInt32();
                int h = slot.GetProperty("height").GetInt32();

                var bounds = new Rectangle(
                    interfaceWebView.Left + (int)Math.Round(x * scaleX) + 2,
                    interfaceWebView.Top + (int)Math.Round(y * scaleY) + 2,
                    Math.Max(0, (int)Math.Round(w * scaleX) - 4),
                    Math.Max(0, (int)Math.Round(h * scaleY) - 4));

                var visible = Rectangle.Intersect(interfaceWebView.Bounds, bounds);
                if (visible.Width >= 120 && visible.Height >= 100)
                    accountSlots[id] = visible;
            }

            AtualizarPosicoes();
            foreach (int id in accountSlots.Keys.ToArray())
                if (!pokemonBrowsers.ContainsKey(id) && !loadingAccounts.Contains(id))
                    _ = InicializarPokemonAsync(id);
            requestedGameAccounts.Clear();
            if(message.TryGetProperty("accounts",out var opened)&&opened.ValueKind==JsonValueKind.Array)
            {
                foreach(var entry in opened.EnumerateArray().Take(MaxAccounts))
                    if(entry.TryGetInt32(out int id)&&id is >=1 and <=MaxAccounts)requestedGameAccounts.Add(id);
            }
            else requestedGameAccounts.UnionWith(accountSlots.Keys);
            RememberDesktopAccounts();
            _ = InicializarContasEmSegundoPlanoAsync();
        }
        catch (Exception ex) when (
            ex is JsonException || ex is InvalidOperationException ||
            ex is KeyNotFoundException || ex is FormatException)
        {
        }
    }

    private async Task InicializarPokemonAsync(int id)
    {
        if (environment == null || loadingAccounts.Contains(id) ||
            pokemonBrowsers.ContainsKey(id))
            return;

        loadingAccounts.Add(id);
        startupAccountOpenedAt.TryAdd(id,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        RecordStartupProgress($"Abrindo conta {id}.");
        EnviarEstadoBrowser(id, "loading");
        var browser = new WebView2
        {
            Visible = false,
            Size = new Size(1, 1),
            DefaultBackgroundColor = Color.FromArgb(23, 20, 17)
        };
        pokemonBrowsers[id] = browser;
        Controls.Add(browser);

        try
        {
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = $"Pokemon_{id}";
            options.IsInPrivateModeEnabled = false;
            _ = browser.Handle;
            await browser.EnsureCoreWebView2Async(environment, options);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(FrameLimiterScript.Value + "\nwindow.__ptFrames?.configure(" + desktopPreferences.Fps + ");");
            try { await ApplyAccountExtensionsAsync(id, browser.CoreWebView2); }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { extensionDetail = "Não foi possível restaurar uma extensão na C" + id + ". Confira Configurações > Extensões."; }
            ApplyAccountZoom(id,browser);
            InstallDisplayShortcuts(browser);
            browser.ZoomFactorChanged+=(_,_)=>{if(mobileActionAccount==id)return;if(browser.IsDisposed||browser.CoreWebView2==null||Math.Abs(browser.ZoomFactor-DesiredAccountZoom(id))<.001)return;int percent=(int)Math.Round(browser.ZoomFactor*100);if(percent>=50&&percent<=150)SetAccountZoom(id,percent,displayGridMode);};
            browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(GridLayoutScript.Value);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(PersonalToolsScript.Value);
            // Install before navigation, so each account receives its own event stream.
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(MarketReaderScript.Value);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(PvpReaderScript.Value);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync("Object.defineProperty(window,'__spkSessionEpoch',{value:"+JsonSerializer.Serialize(currentSessionEpoch)+",configurable:false});"+SessionReaderScript.Value);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(HuntReaderScript.Value);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(GameAlertObserverScript);
            await browser.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(AutoMarketObserverScript);
            browser.CoreWebView2.NavigationStarting += (_, _) => {ClearStreamBoosts(id);accountIdentities.Unverify(id);gameEventAccounts.Remove(id);greenGameAccounts.Remove(id);
                ResetPersonalTools(id);
                NotifyAlertMonitor(id,"limited","Aguardando conexão e login da conta.");};
            browser.CoreWebView2.WebMessageReceived += (_, args) => ReceiveGameAlert(id, args);
            browser.CoreWebView2.NavigationCompleted += (_, nav) =>
            {
                if(nav.IsSuccess&&!browser.IsDisposed){ApplyGameGridLayout(id,browser,force:true);ApplyAccountZoom(id,browser);
                    _ = browser.CoreWebView2.ExecuteScriptAsync("window.__ptFrames?.configure(" + desktopPreferences.Fps + ");void 0;");
                    if(pvpWatching)_=ReadPvpAsync(id);}
                if(!nav.IsSuccess)NotifyAlertMonitor(id,"error","Não foi possível carregar o jogo desta conta.");
                EnviarEstadoBrowser(id, nav.IsSuccess ? "ready" : "error",
                    nav.IsSuccess ? null : nav.WebErrorStatus.ToString());
                if (nav.IsSuccess && autoMarketConfigs.TryGetValue(id, out var savedConfig) &&
                    (browser.Source?.Host is "pokeidle.io" or "www.pokeidle.io"))
                    _ = browser.CoreWebView2.ExecuteScriptAsync("window.__gpokefarmAutoMarket?.configure(" + savedConfig + ");");
            };
            browser.CoreWebView2.Navigate("https://pokeidle.io/");
            readyAccounts.Add(id);
            AtualizarPosicoes();
        }
        catch (Exception ex)
        {
            EnviarEstadoBrowser(id, "error", ex.Message);
            pokemonBrowsers.Remove(id);
            Controls.Remove(browser);
            browser.Dispose();
            MessageBox.Show(this,
                $"Erro ao abrir a Conta {id}:\n\n{ex.Message}",
                "POKETRAINER", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            loadingAccounts.Remove(id);
        }
    }

    private async Task InicializarContasEmSegundoPlanoAsync()
    {
        if(initializingBackgroundAccounts||environment==null||closingApplication)return;
        initializingBackgroundAccounts=true;
        var attempted=new HashSet<int>();
        try
        {
            while(!closingApplication&&!IsDisposed)
            {
                var ids=requestedGameAccounts.Where(id=>!attempted.Contains(id)&&!pokemonBrowsers.ContainsKey(id)&&!loadingAccounts.Contains(id)).Order().ToArray();
                if(ids.Length==0)break;
                attempted.UnionWith(ids);
                await Task.WhenAll(ids.Select(InicializarPokemonAsync));
            }
        }
        finally{
            initializingBackgroundAccounts=false;
            if(!closingApplication&&!IsDisposed){startupAccountsComplete=true;RecordStartupProgress("Contas abertas juntas. Aguardando a conexão com o jogo.");TryStartAutomaticLives();}
        }
    }

    private void AtualizarPosicoes()
    {
        foreach (var (id, browser) in pokemonBrowsers)
        {
            if(PrepareMobileBrowser(id,browser))continue;
            ApplyGameGridLayout(id,browser);
            if (!readyAccounts.Contains(id) ||
                !accountSlots.TryGetValue(id, out var slot) ||
                slot.Width < 120 || slot.Height < 100)
            {
                browser.Visible = false;
                continue;
            }

            ApplyAccountZoom(id,browser);
            browser.Bounds = slot;
            browser.Visible = true;
            AplicarRecorteAlertas(browser);
            browser.BringToFront();
        }
        PositionInternalVote();
    }

    // Nao oculta/descarta/recarrega o navegador real do jogo.
    // A Region de cada WebView2 exclui apenas a area coberta pelo painel de
    // notificacoes. Assim o React fica visivel dentro do recorte nativo.
    private void AplicarRecorteAlertas(WebView2 browser)
    {
        Region? mask = null;
        foreach (var item in new (Rectangle? Bounds,string Type)[] {
            (autoMarketOverlayBounds,"gpokefarm:auto-market-overlay"),(settingsOverlayBounds,"gpokefarm:settings-overlay"),
            (huntOverlayBounds,"gpokefarm:hunt-overlay"),(gridOverlayBounds,"gpokefarm:grid-overlay"),
            (marketInsightsOverlayBounds,"gpokefarm:market-overlay"),(liveDropdownOverlayBounds,"gpokefarm:live-dropdown-overlay") })
        {
            if(item.Bounds is not Rectangle popup||popup.IsEmpty)continue;
            var localPopup=new Rectangle(popup.Left-browser.Left,popup.Top-browser.Top,popup.Width,popup.Height);
            if(Rectangle.Intersect(new Rectangle(0,0,browser.Width,browser.Height),localPopup).IsEmpty)continue;
            mask??=new Region(new Rectangle(0,0,browser.Width,browser.Height));
            float radius=panelOverlayRadii.TryGetValue(item.Type,out var savedRadius)?savedRadius:14;
            using var rounded=OverlayGeometry.RoundedRectangle(localPopup,radius);
            mask.Exclude(rounded);
        }
        foreach(var overlay in new[]{(Bounds:evoOverlayBounds,Radius:evoOverlayRadius),(Bounds:accountsOverlayBounds,Radius:accountsOverlayRadius)})
        {
            if(overlay.Bounds is not Rectangle bounds||bounds.IsEmpty)continue;
            var local=new Rectangle(bounds.Left-browser.Left,bounds.Top-browser.Top,bounds.Width,bounds.Height);
            if(Rectangle.Intersect(new Rectangle(0,0,browser.Width,browser.Height),local).IsEmpty)continue;
            mask??=new Region(new Rectangle(0,0,browser.Width,browser.Height));
            using var outline=OverlayGeometry.RoundedRectangle(local,overlay.Radius);
            mask.Exclude(outline);
        }
        if(alertOverlayBounds is Rectangle alert&&!alert.IsEmpty)
        {
            var local=new Rectangle(alert.Left-browser.Left,alert.Top-browser.Top,alert.Width,alert.Height);
            if(!Rectangle.Intersect(new Rectangle(0,0,browser.Width,browser.Height),local).IsEmpty)
            {
                mask??=new Region(new Rectangle(0,0,browser.Width,browser.Height));
                using var outline=OverlayGeometry.RoundedRectangle(local,alertOverlayRadius);
                mask.Exclude(outline);
            }
        }

        var previous = browser.Region;
        browser.Region = mask;
        previous?.Dispose();
    }


    private void EnviarEstadoBrowser(int id, string state, string? detail = null)
    {
        if (interfaceWebView.CoreWebView2 == null) return;
        interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
        {
            type = "gpokefarm:browser-state", accountId = id, state, detail
        }));
    }

    private void FecharConta(int id)
    {
        pvpSnapshots.Remove(id);
        gameGridLayouts.Remove(id);
        streamBoosts.Remove(id);
        requestedGameAccounts.Remove(id);gameEventAccounts.Remove(id);greenGameAccounts.Remove(id);
        NotifyAlertMonitor(id,"closed","Conta fechada: acompanhamento encerrado.");
        accountIdentities.Unverify(id,forget:true);
        if (pokemonBrowsers.Remove(id, out var browser))
        {
            Controls.Remove(browser);
            browser.Dispose();
        }
        if (backgroundKickReaders.Remove(id, out var obsoleteReader)) obsoleteReader.Dispose();
        if (backgroundTwitchReaders.Remove(id, out var obsoleteTwitchReader)) obsoleteTwitchReader.Dispose();
        readyAccounts.Remove(id);
        loadingAccounts.Remove(id);
        accountSlots.Remove(id);
    }

    private async Task AtualizarDadosAsync()
    {
        if (refreshing || interfaceWebView.CoreWebView2 == null) return;
        refreshing = true;
        try
        {
            if (DateTime.UtcNow >= nextMetricsReadUtc)
            {
                nextMetricsReadUtc = DateTime.UtcNow.AddSeconds(5);
                var metrics = metricsService.Read();
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:system-metrics",
                    cpu = metrics.Cpu,
                    gpu = metrics.Gpu,
                    ramUsedGb = metrics.RamUsedGb,
                    ramTotalGb = metrics.RamTotalGb
                }));
            }

            _ = AtualizarStreamsAsync();

            if(sessionSummaryEnabled)await UpdateSessionSummaryAsync();

            if (DateTime.UtcNow < nextAccountReadUtc) return;
            nextAccountReadUtc = DateTime.UtcNow.AddSeconds(12);
            foreach (int id in readyAccounts.ToArray())
            {
                if (!pokemonBrowsers.TryGetValue(id, out var browser) ||
                    browser.CoreWebView2 == null || browser.IsDisposed)
                    continue;
                if (!Uri.TryCreate(browser.Source?.ToString(), UriKind.Absolute, out var uri) ||
                    !string.Equals(uri.Host, "pokeidle.io", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    string json = await browser.CoreWebView2.ExecuteScriptAsync(AccountReadScript);
                    using var result = JsonDocument.Parse(json);
                    if (result.RootElement.ValueKind != JsonValueKind.Object) continue;
                    var data = result.RootElement;
                    bool? loggedIn = null;
                    if (data.TryGetProperty("gameLoggedIn", out var state))
                    {
                        if (state.ValueKind == JsonValueKind.True) loggedIn = true;
                        if (state.ValueKind == JsonValueKind.False) loggedIn = false;
                    }
                    if(loggedIn==true)greenGameAccounts.Add(id);else greenGameAccounts.Remove(id);
                    string? trainer = data.TryGetProperty("trainer", out var name) &&
                        name.ValueKind == JsonValueKind.String ? name.GetString() : null;
                    int? trainerLevel = data.TryGetProperty("trainerLevel", out var level) &&
                        level.ValueKind == JsonValueKind.Number && level.TryGetInt32(out int lv)
                        && lv > 0 && lv < 100000 ? lv : null;

                    string? Field(string name) => data.TryGetProperty(name, out var value) &&
                        value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                    int? NumberField(string name) => data.TryGetProperty(name, out var value) &&
                        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) &&
                        number > 0 && number < 100000 ? number : null;

                    interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                    {
                        type = "gpokefarm:account-status", accountId = id,
                        gameLoggedIn = loggedIn,
                        trainer, trainerLevel,
                        pokemon = Field("pokemon"),
                        pokemonLevel = NumberField("pokemonLevel"),
                        twitchUser = Field("twitchUser"),
                        kickUser = Field("kickUser"),
                        twitchBonus = Field("twitchBonus"),
                        kickBonusActive = data.TryGetProperty("kickBonusActive", out var kick) &&
                            kick.ValueKind == JsonValueKind.True,
                        discoveredChannels = data.TryGetProperty("discoveredChannels", out var discovered) &&
                            discovered.ValueKind == JsonValueKind.Array ?
                            discovered.EnumerateArray().Select(item => new {
                                platform = item.TryGetProperty("platform", out var p) ? p.GetString() : null,
                                name = item.TryGetProperty("name", out var n) ? n.GetString() : null
                            }).Cast<object>().ToArray() : Array.Empty<object>()
                    }));
                    string modalJson = await browser.CoreWebView2.ExecuteScriptAsync(BonusModalReadScript);
                    using var modalResult = JsonDocument.Parse(modalJson);
                    var modal = modalResult.RootElement;
                    if (modal.ValueKind == JsonValueKind.Object &&
                        modal.TryGetProperty("platform", out var platformEl) &&
                        platformEl.ValueKind == JsonValueKind.String &&
                        modal.TryGetProperty("channels", out var listEl) &&
                        listEl.ValueKind == JsonValueKind.Array)
                    {
                        string platform = platformEl.GetString() ?? "";
                        if (platform is "Twitch" or "Kick")
                        {
                            var channels = listEl.EnumerateArray()
                                .Where(c => c.ValueKind == JsonValueKind.Object &&
                                            c.TryGetProperty("name", out var n) &&
                                            n.ValueKind == JsonValueKind.String)
                                .Take(150)
                                .Select(c => new {
                                    name = c.GetProperty("name").GetString(),
                                    online = c.TryGetProperty("online", out var on) && on.ValueKind == JsonValueKind.True,
                                    watching = c.TryGetProperty("watching", out var watching) && watching.ValueKind == JsonValueKind.True,
                                    bonusActivated = c.TryGetProperty("bonusActivated", out var bonus) && bonus.ValueKind == JsonValueKind.True
                                }).ToArray();
                            bool needsSelectors = modal.TryGetProperty("needsSelectors", out var unknown)
                                && unknown.ValueKind == JsonValueKind.True;
                            if (channels.Length > 0 || !needsSelectors)
                                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new {
                                    type = "gpokefarm:game-bonus-channels", accountId = id,
                                    platform, channels, needsSelectors,
                                    observedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                                }));
                        }
                    }
                }
                catch (Exception) { /* Jogo navegando ou DOM não disponível neste instante. */ }
            }
        }
        catch (Exception) { /* Mantém o aplicativo funcionando se uma leitura falhar. */ }
        finally { refreshing = false; }
    }

    private void SincronizarLeitoresDePontos()
    {
        if (closingApplication || IsDisposed) return;
        // Kick ja le o saldo nas abas abertas: nenhum navegador oculto adicional.
        foreach (var reader in backgroundKickReaders.Values) reader.Dispose();
        backgroundKickReaders.Clear();
        foreach (var accountId in backgroundTwitchReaders.Keys.ToArray())
        {
            if (!liveEnabledAccounts.Contains(accountId) ||
                !streamTabsWindows.TryGetValue(accountId, out var window) || window.IsDisposed ||
                window.GetTwitchChannelsNeedingReader().Length == 0)
            {
                backgroundTwitchReaders[accountId].Dispose();
                backgroundTwitchReaders.Remove(accountId);
            }
        }
        foreach (var pair in streamTabsWindows.ToArray())
        {
            int accountId = pair.Key;
            if (!liveEnabledAccounts.Contains(accountId) || pair.Value.IsDisposed) continue;
            var names = pair.Value.GetTwitchChannelsNeedingReader();
            if (names.Length == 0) continue;
            if (!backgroundTwitchReaders.TryGetValue(accountId, out var reader))
            {
                reader = new TwitchPointsBackgroundReader(this, accountId);
                reader.PointsUpdated += (channel, points, approximate, observedAt) =>
                {
                        if (closingApplication || IsDisposed || interfaceWebView.CoreWebView2 == null) return;
                    interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                    {
                        type = "gpokefarm:twitch-points", accountId, name = channel, points, approximate, observedAt
                    }));
                };
                backgroundTwitchReaders[accountId] = reader;
            }
            reader.SetChannels(names);
        }
    }

    private bool reconcilingLiveWindows;
    private Dictionary<string,bool>? pendingLiveWindowStatuses;
    private void QueueLiveWindowReconciliation(IReadOnlyDictionary<string,bool> statuses)
    {
        pendingLiveWindowStatuses=new Dictionary<string,bool>(statuses,StringComparer.OrdinalIgnoreCase);
        if(!reconcilingLiveWindows)_=ReconcileLiveWindowsAsync();
    }
    private async Task ReconcileLiveWindowsAsync()
    {
        reconcilingLiveWindows=true;
        try{
            while(pendingLiveWindowStatuses!=null&&!closingApplication&&!IsDisposed){
                var onlineStatuses=pendingLiveWindowStatuses;pendingLiveWindowStatuses=null;
            if (liveAutoStartRequested && !closingApplication && !IsDisposed)
            {
                var verifiedLives = onlineStatuses
                    .Where(item => item.Value && (item.Key.StartsWith("Twitch:", StringComparison.OrdinalIgnoreCase)||item.Key.StartsWith("Kick:",StringComparison.OrdinalIgnoreCase)))
                    .OrderBy(item=>item.Key.StartsWith("Twitch:",StringComparison.OrdinalIgnoreCase)?0:1)
                    .Select(item => item.Key.Split(':', 2))
                    .Where(parts => parts.Length == 2 && parts[1].Length > 1)
                    .ToArray();

                // Ordenação das abas: primeiro termina a Conta 1 (ou a primeira
                // definida pela interface), depois começa a seguinte.
                var orderedAccounts = liveAccountOrder
                    .Concat(readyAccounts.OrderBy(id => id))
                    .Distinct()
                    .Where(id => readyAccounts.Contains(id) && liveEnabledAccounts.Contains(id))
                    .ToArray();
                foreach (int accountId in orderedAccounts)
                {
                    if (closingApplication || IsDisposed || !liveAutoStartRequested) break;
                    if (!liveEnabledAccounts.Contains(accountId)) continue;
                    if (!streamTabsWindows.TryGetValue(accountId, out var window) || window.IsDisposed)
                    {
                        var firstLive=verifiedLives.FirstOrDefault();
                        if(firstLive==null)continue;
                        await AbrirGuiaOficialAsync(accountId, firstLive[0], firstLive[1], autoOpened: true);
                        // Dar tempo à primeira navegação antes de criar outras WebViews.
                        await Task.Delay(2200);
                    }
                    if (!liveEnabledAccounts.Contains(accountId) ||
                        !streamTabsWindows.TryGetValue(accountId, out window) || window.IsDisposed)
                        continue;
                    // A própria janela abre canais um por um e respeita o Auto Kick.
                    await window.SynchronizeOnlineAsync(onlineStatuses,freshStatusSnapshot:false);
                    // Intervalo entre contas, sem disparar simultaneamente 4 perfis.
                    if (accountId != orderedAccounts[^1] && !closingApplication)
                        await Task.Delay(1600);
                }
            }
            else
            {
                foreach(int accountId in dropdownLiveAccounts.ToArray())
                    if(liveEnabledAccounts.Contains(accountId)&&streamTabsWindows.TryGetValue(accountId,out var opened)&&!opened.IsDisposed)
                        await opened.SynchronizeOnlineAsync(onlineStatuses,freshStatusSnapshot:false);
                // Antes do primeiro clique, atualizamos somente o status no painel.
                // Janelas abertas manualmente também não ganham guias automáticas.
            }

            }
        }
        catch(Exception ex)when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
        finally{reconcilingLiveWindows=false;}
    }
    private async Task AtualizarStreamsAsync()
    {
        if (closingApplication || IsDisposed || interfaceWebView.IsDisposed ||
            streamChecking || interfaceWebView.CoreWebView2 == null ||
            DateTime.UtcNow < nextStreamCheckUtc) return;

        streamChecking = true;
        nextStreamCheckUtc = DateTime.UtcNow.AddSeconds(StreamRefreshSeconds);

        try
        {
            var uniqueChannels = watchedChannels
                .Where(c => (c.Platform == "Twitch" || c.Platform == "Kick") &&
                    !string.IsNullOrWhiteSpace(c.Name) && c.Name.Length <= 25 &&
                    c.Name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_' || (c.Platform == "Kick" && ch == '-')))
                .GroupBy(c => $"{c.Platform}:{c.Name}", StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(500)
                .ToArray();

            var statuses = new List<StreamMonitorService.Status>();

            foreach (var batch in uniqueChannels.Where(c => c.Platform == "Twitch").Chunk(100))
            {
                const string unavailable = "Servico online da Twitch indisponivel. Verifique sua conexao e tente atualizar.";
                try
                {
                    string query = string.Join(",", batch.Select(c => c.Name));
                    string path = "api/twitch/status?canais=" + Uri.EscapeDataString(query);
                    using var response = await twitchBackendClient.GetAsync(path);

                    if (!response.IsSuccessStatusCode)
                    {
                        statuses.AddRange(batch.Select(c => new StreamMonitorService.Status(
                            "Twitch", c.Name, null, Error: $"Backend HTTP {(int)response.StatusCode}")));
                        continue;
                    }

                    await using var responseStream = await response.Content.ReadAsStreamAsync();
                    using var doc = await JsonDocument.ParseAsync(responseStream);
                    if (!doc.RootElement.TryGetProperty("canais", out var data) ||
                        data.ValueKind != JsonValueKind.Array)
                        throw new JsonException("Campo canais ausente na resposta online.");

                    var returned = new Dictionary<string, StreamMonitorService.Status>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in data.EnumerateArray())
                    {
                        if (row.ValueKind != JsonValueKind.Object ||
                            !row.TryGetProperty("login", out var loginEl) ||
                            loginEl.ValueKind != JsonValueKind.String) continue;

                        string login = loginEl.GetString() ?? "";
                        if (login.Length == 0) continue;

                        bool? online = row.TryGetProperty("online", out var onlineEl)
                            ? onlineEl.ValueKind == JsonValueKind.True ? true
                              : onlineEl.ValueKind == JsonValueKind.False ? false : null
                            : null;
                        string? title = row.TryGetProperty("titulo", out var titleEl) &&
                            titleEl.ValueKind == JsonValueKind.String ? titleEl.GetString() : null;
                        int? viewers = row.TryGetProperty("espectadores", out var viewersEl) &&
                            viewersEl.ValueKind == JsonValueKind.Number && viewersEl.TryGetInt32(out int n)
                            ? n : null;

                        returned[login] = new StreamMonitorService.Status(
                            "Twitch", login, online, title, viewers);
                    }

                    foreach (var channel in batch)
                    {
                        statuses.Add(returned.TryGetValue(channel.Name, out var result)
                            ? result
                            : new StreamMonitorService.Status("Twitch", channel.Name, null,
                                Error: "Canal não retornado pelo backend"));
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
                {
                    statuses.AddRange(batch.Select(c => new StreamMonitorService.Status(
                        "Twitch", c.Name, null, Error: ex is JsonException
                            ? "Resposta inesperada do servico online da Twitch" : ex is HttpRequestException ? ex.Message : unavailable)));
                }
            }

            foreach (var batch in uniqueChannels.Where(c => c.Platform == "Kick").Chunk(50))
            {
                try
                {
                    var query = string.Join(",", batch.Select(c => c.Name));
                    using var response = await twitchBackendClient.GetAsync(
                        "api/kick/status?canais=" + Uri.EscapeDataString(query));
                    if (!response.IsSuccessStatusCode)
                    {
                        string error = response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable
                            ? "Configure Kick:ClientId e Kick:ClientSecret no backend"
                            : $"API Kick HTTP {(int)response.StatusCode}";
                        try
                        {
                            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                            if (problem.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                            {
                                var info = detail.GetString();
                                if (!string.IsNullOrWhiteSpace(info) && info.Length <= 220) error = info;
                            }
                        }
                        catch (JsonException) { }
                        statuses.AddRange(batch.Select(c => new StreamMonitorService.Status(
                            "Kick", c.Name, null, Error: error)));
                        continue;
                    }
                    await using var content = await response.Content.ReadAsStreamAsync();
                    using var doc = await JsonDocument.ParseAsync(content);
                    var received = new Dictionary<string, StreamMonitorService.Status>(StringComparer.OrdinalIgnoreCase);
                    foreach (var item in doc.RootElement.GetProperty("canais").EnumerateArray())
                    {
                        var login = item.GetProperty("login").GetString() ?? "";
                        if (string.IsNullOrWhiteSpace(login)) continue;
                        bool online = item.GetProperty("online").GetBoolean();
                        var title = item.TryGetProperty("titulo", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                        int? viewers = item.TryGetProperty("espectadores", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int count) ? count : null;
                        received[login] = new StreamMonitorService.Status("Kick", login, online, title, viewers);
                    }
                    foreach (var c in batch)
                        statuses.Add(received.TryGetValue(c.Name, out var s) ? s :
                            new StreamMonitorService.Status("Kick", c.Name, null, Error: "Canal não retornado pela Kick"));
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
                {
                    statuses.AddRange(batch.Select(c => new StreamMonitorService.Status(
                        "Kick", c.Name, null, Error: ex is HttpRequestException ? ex.Message : "Servico online da Kick indisponivel")));
                }
            }

            var onlineStatuses = statuses.Where(x => x.Online.HasValue)
                .GroupBy(x => x.Platform + ":" + x.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First().Online!.Value,
                    StringComparer.OrdinalIgnoreCase);
            lastKnownStreamStatuses.Clear();
            foreach (var item in onlineStatuses) lastKnownStreamStatuses[item.Key] = item.Value;
            SincronizarLeitoresDePontos();
            // Só iniciar lives automáticas após abrir o Live Manager. Os status
            // desta mesma consulta devem confirmar online=true; cache não inicia live.
            foreach(var window in streamTabsWindows.Values.ToArray())
                if(!window.IsDisposed)await window.SynchronizeOnlineAsync(onlineStatuses,manageOpenings:false);
            QueueLiveWindowReconciliation(onlineStatuses);
            if (!IsDisposed && interfaceWebView.CoreWebView2 != null)
                interfaceWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:stream-status",
                    channels = statuses.Select(item => new
                    {
                        platform = item.Platform, name = item.Name, online = item.Online,
                        title = item.Title, viewers = item.Viewers, error = item.Error
                    }).ToArray(),
                    checkedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                }));

            if (!queueLiveRefresh && pendingLiveRefreshId != null &&
                liveWindowReady && liveManagerWebView?.CoreWebView2 != null)
            {
                int verified = statuses.Count(item => item.Online.HasValue);
                int failed = statuses.Count - verified;
                liveManagerWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:live-refresh-result",
                    requestId = pendingLiveRefreshId,
                    result = verified > 0 && failed == 0 ? "success" : verified > 0 ? "partial" : "error",
                    verified, failed,
                    message = statuses.Count == 0 ? "Nenhum canal cadastrado" :
                        verified == 0 ? "Não foi possível verificar os canais" :
                        failed > 0 ? "Alguns canais não responderam" : "Status atualizado",
                    checkedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                }));
                pendingLiveRefreshId = null;
            }
        }
        catch (Exception)
        {
            if (!closingApplication && !IsDisposed && !queueLiveRefresh && pendingLiveRefreshId != null &&
                liveWindowReady && liveManagerWebView?.CoreWebView2 != null)
            {
                liveManagerWebView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    type = "gpokefarm:live-refresh-result", requestId = pendingLiveRefreshId,
                    result = "error", verified = 0, failed = 0,
                    message = "Falha ao consultar os canais"
                }));
                pendingLiveRefreshId = null;
            }
        }
        finally
        {
            streamChecking = false;
            if (queueLiveRefresh && !closingApplication && !IsDisposed)
            {
                queueLiveRefresh = false;
                nextStreamCheckUtc = DateTime.MinValue;
                _ = AtualizarStreamsAsync();
            }
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        closingApplication = true;
        internalVotePanel?.Dispose();
        StopMobile();
        if (liveManagerForm != null && !liveManagerForm.IsDisposed)
            liveManagerForm.Close();
        foreach (var window in streamTabsWindows.Values.ToArray())
            if (!window.IsDisposed) window.ClosePermanently();
        streamTabsWindows.Clear();
        foreach (var reader in backgroundKickReaders.Values.ToArray()) reader.Dispose();
        backgroundKickReaders.Clear();
        foreach (var reader in backgroundTwitchReaders.Values.ToArray()) reader.Dispose();
        backgroundTwitchReaders.Clear();
        refreshTimer.Stop();
        refreshTimer.Dispose();
        metricsService.Dispose();
        streamMonitor.Dispose();
        twitchBackendClient.Dispose();
        gameAlertToastHost?.Dispose();
        gameAlertToastHost = null;
        base.OnFormClosed(e);
    }

    private static string EncontrarPastaDeInterface()
    {
        string bundledUi = Path.Combine(AppContext.BaseDirectory, "ui");
        if (File.Exists(Path.Combine(bundledUi, "index.html")))
            return bundledUi;

        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            string candidate = Path.Combine(directory.FullName, "frontend", "dist");
            if (File.Exists(Path.Combine(candidate, "index.html")))
                return candidate;
            directory = directory.Parent;
        }

        throw new FileNotFoundException(
            "Pasta frontend/dist não encontrada. Execute npm run build em frontend.");
    }
}

internal sealed class KickPointsBackgroundReader : IDisposable
{
    private readonly int accountId;
    private readonly Form owner;
    private readonly Panel hostPanel;
    private readonly WebView2 browser;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 18000 };
    private readonly Dictionary<string, (int points, bool approximate)> last =
        new(StringComparer.OrdinalIgnoreCase);
    private List<string> channels = new();
    private int nextIndex;
    private bool busy;
    private bool disposed;

    public event Action<string, int, bool>? PointsUpdated;

    public KickPointsBackgroundReader(Form owner, int accountId)
    {
        this.owner = owner;
        this.accountId = accountId;
        // A area e' posicionada fora do viewport; nao cria uma aba ou janela
        // de live. Um unico WebView e' reutilizado entre os canais desta conta.
        hostPanel = new Panel
        {
            Location = new Point(-5000, -5000),
            Size = new Size(440, 720),
            Visible = true,
            TabStop = false
        };
        browser = new WebView2
        {
            Dock = DockStyle.Fill,
            TabStop = false,
            DefaultBackgroundColor = Color.Black
        };
        hostPanel.Controls.Add(browser);
        owner.Controls.Add(hostPanel);
        hostPanel.SendToBack();
        timer.Tick += async (_, _) => await ScanNextAsync();
        timer.Start();
    }

    public void SetChannels(IEnumerable<string> onlineChannels)
    {
        if (disposed) return;
        channels = onlineChannels
            .Where(n => Regex.IsMatch(n, "^[A-Za-z0-9_.-]{2,25}$"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(25)
            .ToList();
        if (nextIndex >= channels.Count) nextIndex = 0;
        if (channels.Count > 0 && !busy)
            _ = ScanNextAsync();
    }

    private async Task EnsureBrowserAsync()
    {
        if (browser.IsDisposed || browser.CoreWebView2 != null) return;
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "G_Pokefarm", "StreamBrowserProfiles", $"Account_{accountId}");
        Directory.CreateDirectory(folder);
        var env = await CoreWebView2Environment.CreateAsync(userDataFolder: folder,options:new(){AreBrowserExtensionsEnabled=true});
        if (disposed || browser.IsDisposed) return;
        await browser.EnsureCoreWebView2Async(env);
        if (disposed || browser.IsDisposed || browser.CoreWebView2 == null) return;
        browser.CoreWebView2.IsMuted = true;
        browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
    }

    private async Task<bool> NavigateAsync(string url)
    {
        if (browser.CoreWebView2 == null) return false;
        var core = browser.CoreWebView2;
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnNavigation(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            tcs.TrySetResult(e.IsSuccess);
        }
        core.NavigationCompleted += OnNavigation;
        try
        {
            core.Navigate(url);
            var completed = await Task.WhenAny(tcs.Task, Task.Delay(16000));
            return completed == tcs.Task && await tcs.Task;
        }
        finally { core.NavigationCompleted -= OnNavigation; }
    }

    private async Task ScanNextAsync()
    {
        if (busy || disposed || owner.IsDisposed || channels.Count == 0 || browser.IsDisposed) return;
        busy = true;
        try
        {
            await EnsureBrowserAsync();
            if (disposed || browser.IsDisposed || browser.CoreWebView2 == null || channels.Count == 0) return;
            var name = channels[nextIndex % channels.Count];
            nextIndex = (nextIndex + 1) % channels.Count;
            if (!await NavigateAsync($"https://kick.com/{name}")) return;
            if (disposed || browser.IsDisposed || browser.CoreWebView2 == null) return;
            await Task.Delay(2800);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (disposed || browser.IsDisposed || browser.CoreWebView2 == null) return;
                var source = browser.CoreWebView2.Source;
                if (!Uri.TryCreate(source, UriKind.Absolute, out var address) ||
                    !address.Host.Equals("kick.com", StringComparison.OrdinalIgnoreCase) &&
                    !address.Host.Equals("www.kick.com", StringComparison.OrdinalIgnoreCase)) return;
                string result = await browser.CoreWebView2.ExecuteScriptAsync(KickPointsScript);
                using var doc = JsonDocument.Parse(result);
                var data = doc.RootElement;
                if (data.ValueKind == JsonValueKind.Object &&
                    data.TryGetProperty("channel", out var key) &&
                    key.ValueKind == JsonValueKind.String &&
                    string.Equals(key.GetString(), name, StringComparison.OrdinalIgnoreCase) &&
                    data.TryGetProperty("points", out var value) && value.TryGetInt32(out int amount) && amount >= 0)
                {
                    bool approximate = data.TryGetProperty("approximate", out var approx) &&
                        approx.ValueKind == JsonValueKind.True;
                    last[name] = (amount, approximate);
                    // Even equal balances are refreshed: frontend expires stale readings.
                    PointsUpdated?.Invoke(name, amount, approximate);
                    return;
                }
                await Task.Delay(2400);
            }
        }
        catch (Exception) { /* The Kick site may be unavailable or unauthenticated. */ }
        finally { busy = false; }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer.Stop();
        timer.Dispose();
        if (!browser.IsDisposed) browser.Dispose();
        if (!hostPanel.IsDisposed) hostPanel.Dispose();
    }

    private const string KickPointsScript = """
(() => {
  if (!/(^|\.)kick\.com$/i.test(location.hostname)) return null;
  const clean = v => String(v ?? '').replace(/[\u00a0\u202f]/g, ' ').replace(/\s+/g, ' ').trim();
  const visible = el => !!el && el.getClientRects().length > 0 &&
    getComputedStyle(el).visibility !== 'hidden' && getComputedStyle(el).display !== 'none';
  const parse = raw => {
    let v = clean(raw).replace(/\s+/g, '');
    v = v.replace(/^(?:pontos?|points?|saldo|balance)[:：-]?/i, '')
      .replace(/(?:pontos?|points?)$/i, '');
    const compact = v.match(/^(\d{1,7}(?:[.,]\d{1,2})?)\s*(k|mil|m|milh(?:ão|ões|ao|oes))$/i);
    if (compact) {
      const million = /^(?:m|milh)/i.test(compact[2]) && !/^mil$/i.test(compact[2]);
      const points = Math.round(Number(compact[1].replace(',', '.')) * (million ? 1000000 : 1000));
      return Number.isSafeInteger(points) && points >= 0 ? { points, approximate: true } : null;
    }
    if (!/^(?:\d{1,9}|\d{1,3}(?:[.,]\d{3}){1,3})$/.test(v)) return null;
    const points = Number(v.replace(/[.,]/g, ''));
    return Number.isSafeInteger(points) && points >= 0 ? { points, approximate: false } : null;
  };
  // Prefer balances whose surrounding attributes explicitly mention channel points.
  const pointSelectors = '[data-testid*="point" i], [aria-label*="point" i], [aria-label*="ponto" i], [title*="point" i], [title*="ponto" i], [class*="channel-point" i], [class*="channel_point" i], [class*="reward-point" i]';
  const roots = [...document.querySelectorAll(pointSelectors)].filter(visible);
  const chatSelectors = '[class*="chatroom" i], [class*="chat-container" i], [data-chat], [class*="chat-input" i]';
  const chats = [...document.querySelectorAll(chatSelectors)].filter(visible);
  for (const container of chats) for (const button of container.querySelectorAll('button,[role="button"]')) {
    if (!visible(button)) continue;
    const attrs = [button.getAttribute('aria-label'),button.getAttribute('title'),button.className,
      ...[...button.querySelectorAll('[data-ds-icon],svg,[aria-label],[title]')].slice(0, 8)
        .map(el => [el.getAttribute('data-ds-icon'),el.getAttribute('aria-label'),el.getAttribute('title')].join(' '))].join(' ');
    if (/(?:channel.?point|pontos?|reward.?point)/i.test(attrs)) roots.push(button);
  }
  const scored = new Map();
  function register(raw, score) {
    const result = parse(raw);
    if (!result) return;
    const key = result.points + ':' + result.approximate;
    const existing = scored.get(key);
    if (!existing || existing.score < score) scored.set(key, {...result, score});
  }
  for (const root of roots) {
    const attrs = [root.getAttribute('aria-label'),root.getAttribute('title'),root.getAttribute('data-testid'),root.className].join(' ');
    const named = /(?:channel.?point|pontos?|reward.?point)/i.test(attrs);
    const base = named ? 8 : 3;
    register(root.innerText || root.textContent, base);
    register(root.getAttribute('aria-label'), base + 1);
    register(root.getAttribute('title'), base + 1);
    // Balance is usually in a small span; avoid unrelated viewer/chat counts.
    for (const leaf of root.querySelectorAll('span,strong,b,[class*="balance" i],[data-testid]')) {
      if (!visible(leaf) || leaf.children.length > 1) continue;
      register(leaf.innerText || leaf.textContent, base + (leaf.children.length === 0 ? 2 : 1));
    }
  }
  if (!scored.size) return null;
  const list = [...scored.values()].sort((a,b) => b.score-a.score);
  const top = list.filter(item => item.score === list[0].score);
  // Multiple distinct high-confidence balances = ambiguous, never guess.
  let selected = top.length === 1 ? top[0] : null;
  if (!selected) {
    const exact = top.filter(v => !v.approximate);
    const approx = top.filter(v => v.approximate);
    if (exact.length === 1 && approx.every(v => Math.abs(exact[0].points-v.points) <=
        Math.max(50, Math.round(v.points * .05)))) selected = exact[0];
  }
  if (!selected) return null;
  return { channel: location.pathname.split('/').filter(Boolean)[0]?.toLowerCase() || '',
    points: selected.points, approximate: selected.approximate };
})()
""";
}
