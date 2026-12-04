(() => {
  if (window.top !== window || !['pokeidle.io', 'www.pokeidle.io'].includes(location.hostname) || window.__spkPersonalTools) return;
  let socket = null, nick = null, auto = null, queued = false, revision = 0, busy = false;
  let voteInfo = null, voteTimer = null, pendingVote = false, confirmedAt = null, identityVersion = 0;
  let passReady = false, passObserver = null, passScheduled = false;
  const passState = () => {
    const button = document.getElementById('btn-passe') || document.querySelector('.menu-topo button[data-modal="passe"]');
    const known = passReady && !!button && !!nick && !!socket && socket.readyState === 1;
    return { known, available: known && !button.disabled && button.classList.contains('tem-premio') };
  };
  const voteState = () => ({ known: !!voteInfo, available: !!voteInfo?.active && Date.now() >= voteInfo.nextAt,
    nextAt: voteInfo?.active ? voteInfo.nextAt : null, total: voteInfo?.total ?? null, pending: pendingVote, confirmedAt });
  const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
  const state = () => ({ nick, auto, queued, connected: !!socket && socket.readyState === 1, vote: voteState(), pass: passState() });
  const publish = () => window.chrome?.webview?.postMessage({ type: 'spk:personal-tools-state', state: state() });
  function queuePassRead() {
    if (passScheduled) return;
    passScheduled = true;
    requestAnimationFrame(() => { passScheduled = false; passReady = !!nick && !!socket && socket.readyState === 1; publish(); });
  }
  function observePass() {
    const buttons = [...document.querySelectorAll('#btn-passe,.menu-topo button[data-modal="passe"]')];
    if (!buttons.length || passObserver) return;
    passObserver = new MutationObserver(queuePassRead);
    buttons.forEach(button => passObserver.observe(button, { attributes: true, attributeFilter: ['class', 'disabled', 'aria-disabled'] }));
    queuePassRead();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', observePass, { once: true });
  else observePass();
  function resetVote() { identityVersion++; clearTimeout(voteTimer); voteInfo = null; pendingVote = false; confirmedAt = null; passReady = false; queuePassRead(); }
  function readVote(data) {
    if (!state().connected || !nick || !data || typeof data.ativo !== 'boolean' || !Number.isFinite(data.esperaMs) || data.esperaMs < 0) return;
    const total = Number.isSafeInteger(data.votos) && data.votos >= 0 ? data.votos : null;
    if (pendingVote && voteInfo?.total != null && total != null && total > voteInfo.total) { pendingVote = false; confirmedAt = Date.now(); }
    voteInfo = { active: data.ativo, nextAt: Date.now() + Math.min(data.esperaMs, 30 * 86400000), total };
    clearTimeout(voteTimer);
    if (data.ativo && data.esperaMs > 0) voteTimer = setTimeout(publish, Math.min(data.esperaMs + 50, 2147483647));
    publish();
  }
  // Observe only the game's own status response. Never read request bodies,
  // send vote submissions, or interact with the external CAPTCHA.
  const fetchOriginal = window.fetch;
  window.fetch = function (...args) {
    const requestOwner = nick, version = identityVersion;
    const result = Reflect.apply(fetchOriginal, this, args);
    try {
      const uri = new URL(typeof args[0] === 'string' || args[0] instanceof URL ? args[0] : args[0].url, location.href);
      if (uri.origin === location.origin && uri.pathname === '/idlehub/me')
        result.then(response => {
          if (response.ok) response.clone().json().then(data => {
            if (requestOwner === nick && version === identityVersion) readVote(data);
          }).catch(() => {});
        }).catch(() => {});
    } catch {}
    return result;
  };
  function capture(message, source) {
    if (message?.t === 'welcome') { socket = source; nick = null; auto = null; queued = false; revision++; resetVote(); }
    if (source !== socket) return;
    const identity = message.estado?.nick ?? message.estado?.nome;
    if (typeof identity === 'string' && identity !== nick) { nick = identity; auto = null; queued = false; revision++; resetVote(); }
    let changed = false;
    if (typeof message.estado?.automation?.pvpAutoFila === 'boolean') { auto = message.estado.automation.pvpAutoFila; changed = true; }
    if (message.t === 'pvp' && typeof message.fila?.na === 'boolean') { queued = message.fila.na; changed = true; }
    if (message.t === 'pvp' && message.filaAutoDesligada) { auto = false; changed = true; }
    if (message.t === 'batalha' && Array.isArray(message.ev) && message.ev.some(event => event?.k === 'votoCreditado')) {
      confirmedAt = Date.now(); pendingVote = false; clearTimeout(voteTimer);
      voteInfo = voteInfo ? { ...voteInfo, active: false } : null;
      changed = true;
    }
    if (changed) { revision++; publish(); }
  }
  function disconnect() { socket = null; nick = null; auto = null; queued = false; revision++; resetVote(); publish(); }
  const failure = (detail, retryable = false) => ({ success: false, detail, retryable, state: state() });
  const modalOpen = () => { const modal = document.getElementById('modal'); return modal && !modal.classList.contains('hidden') ? modal : null; };
  async function setPvp(desired, expectedNick) {
    if (busy) return failure('Aguarde a ação anterior.', true);
    if (!state().connected || !nick || nick.toLowerCase() !== String(expectedNick).toLowerCase()) return failure('Aguarde o login desta conta.', true);
    busy = true;
    const owner = nick;
    const sameSession = () => nick === owner && state().connected;
    let openedHere = false;
    try {
      let modal = modalOpen();
      if (modal && modal.querySelector('.modal-caixa')?.dataset.modal !== 'pvp') return failure('Feche o painel aberto no jogo e tente novamente.');
      if (!modal) {
        const button = document.querySelector('.menu-topo button[data-modal="pvp"]');
        if (!button || button.disabled) return failure('O menu PvP ainda não está disponível.', true);
        button.click(); openedHere = true;
      }
      let toggle;
      for (let i = 0; i < 25; i++) {
        if (!sameSession()) return failure('A conta mudou durante a ação.');
        toggle = document.getElementById('pvp-auto-fila');
        if (toggle) break;
        await delay(100);
      }
      if (!toggle) return failure('O jogo ainda não apresentou o controle de PvP.', true);
      if (toggle.disabled && desired) return failure('O jogo exige VIP para a fila automática de PvP.');
      // Preserve all official validation, handlers and VIP restrictions.
      if (auto !== desired) {
        if (toggle.disabled) return failure('O controle de PvP está indisponível.');
        if (toggle.checked !== desired) toggle.click();
        else toggle.dispatchEvent(new Event('change', { bubbles: true }));
        for (let i = 0; i < 35 && auto !== desired && sameSession(); i++) await delay(100);
        if (!sameSession()) return failure('A conta desconectou durante a ação.');
        if (auto !== desired) return failure('O servidor não confirmou a mudança do PvP. Confira o jogo.');
      }
      const button = document.getElementById('pvp-fila-bt');
      const inQueue = queued || button?.classList.contains('cancelar') === true;
      if (button && !button.disabled && ((desired && !inQueue) || (!desired && inQueue))) {
        const before = revision;
        button.click();
        for (let i = 0; i < 15 && revision === before && sameSession(); i++) await delay(100);
      }
      if (!sameSession()) return failure('A conta desconectou durante a ação.');
      const reason = button?.dataset.motivo;
      const detail = !desired ? 'PvP automático desativado.' : queued ? 'PvP automático ativo. Procurando adversário.'
        : reason === 'nivel' ? 'PvP automático salvo; o jogo exige nível mínimo para buscar.'
        : reason === 'time' ? 'PvP automático salvo; configure a equipe no jogo.'
        : 'PvP automático ativo. A busca seguirá a fila e os intervalos do jogo.';
      return { success: true, detail, state: state() };
    } finally {
      const modal = modalOpen();
      if (openedHere && sameSession() && modal?.querySelector('.modal-caixa')?.dataset.modal === 'pvp') document.getElementById('modal-fechar')?.click();
      busy = false;
    }
  }
  async function vote(expectedNick) {
    if (!state().connected || !nick || nick.toLowerCase() !== String(expectedNick).toLowerCase()) return failure('Aguarde o login desta conta.');
    const existing = modalOpen();
    if (existing && existing.querySelector('.modal-caixa')?.dataset.modal !== 'votar') return failure('Feche o painel aberto no jogo para abrir a votação.');
    const button = document.getElementById('btn-votar');
    if (!button || button.disabled) return failure('O botão de votação não está disponível nesta conta.');
    if (!existing) button.click();
    const owner = nick;
    for (let i = 0; i < 30; i++) {
      if (nick !== owner || !state().connected) return failure('A conta mudou durante a abertura do voto.');
      const link = document.getElementById('vt-ir');
      if (link) {
        if (link.getAttribute('aria-disabled') === 'true' || link.classList.contains('travado')) return failure('O voto ainda não está disponível. Confira o prazo no painel do jogo.');
        try {
          const uri = new URL(link.href);
          if (uri.protocol !== 'https:' || !['idlehub.io', 'www.idlehub.io'].includes(uri.hostname) || uri.port && uri.port !== '443' || uri.username || uri.password || uri.href.length > 2048) return failure('Confira o link de votação no painel oficial do jogo.');
          return { success: true, url: uri.href, detail: 'Link oficial pronto. O CAPTCHA será concluído por você.', state: state() };
        } catch { return failure('O jogo não apresentou um link de votação válido.'); }
      }
      await delay(100);
    }
    return failure('O painel de votação não apresentou o link. Confira o jogo e tente novamente.');
  }
  function markVoteOpened(expectedNick) {
    if (!state().connected || nick?.toLowerCase() !== String(expectedNick).toLowerCase()) return;
    pendingVote = true; confirmedAt = null; publish();
  }
  async function openPass(expectedNick) {
    if (!state().connected || !nick || nick.toLowerCase() !== String(expectedNick).toLowerCase()) return failure('Aguarde o login desta conta.');
    const modal = modalOpen();
    if (modal && modal.querySelector('.modal-caixa')?.dataset.modal !== 'passe') return failure('Feche o painel aberto no jogo para abrir o passe.');
    const button = document.getElementById('btn-passe') || document.querySelector('.menu-topo button[data-modal="passe"]');
    if (!button || button.disabled) return failure('O passe ainda não está disponível nesta conta.');
    if (!modal) button.click();
    const owner = nick;
    for (let i = 0; i < 15; i++) {
      if (nick !== owner || !state().connected) return failure('A conta mudou durante a abertura do passe.');
      if (modalOpen()?.querySelector('.modal-caixa')?.dataset.modal === 'passe')
        return { success: true, detail: 'Passe aberto no jogo.', state: state() };
      await delay(100);
    }
    return failure('O jogo não confirmou a abertura do passe.');
  }
  Object.defineProperty(window, '__spkPersonalTools', { value: Object.freeze({ capture, disconnect, state, setPvp, vote, markVoteOpened, openPass }) });
})();
