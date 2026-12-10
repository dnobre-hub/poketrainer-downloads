// POKETRAINER V2 — reposição de Pokébolas, poções e revives.
// Motor isolado em uma classe parcial; não modifica alertas, lives ou outras janelas.
namespace G_Pokefarm;

public sealed partial class ShellForm
{
    private const string AutoMarketObserverScript = """
(() => {
  'use strict';
  const VERSION = '2-supplies-3-mobile-clear';
  if (window.__gpokefarmAutoMarket?.version === VERSION) return;
  window.__gpokefarmAutoMarket?.shutdown?.();

  // Mesmos códigos utilizados no Console do PokeIdle e na tela Comprar.
  const ITEMS = {
    b1: { name: 'Poke Ball', price: 5, category: 'bolas', container: '#auto-ball-opts' },
    b2: { name: 'Great Ball', price: 20, category: 'bolas', container: '#auto-ball-opts' },
    b3: { name: 'Super Ball', price: 50, category: 'bolas', container: '#auto-ball-opts' },
    b4: { name: 'Ultra Ball', price: 130, category: 'bolas', container: '#auto-ball-opts' },
    i200: { name: 'Small Potion', price: 50, category: 'potions', container: '#auto-potion-opts' },
    i201: { name: 'Great Potion', price: 150, category: 'potions', container: '#auto-potion-opts' },
    i202: { name: 'Ultra Potion', price: 400, category: 'potions', container: '#auto-potion-opts' },
    i203: { name: 'Hyper Potion', price: 800, category: 'potions', container: '#auto-potion-opts' },
    i204: { name: 'Ultimate Potion', price: 1500, category: 'potions', container: '#auto-potion-opts' },
    i70070: { name: 'Golden Potion', price: 2500, category: 'potions', container: '#auto-potion-opts' },
    i205: { name: 'Revive', price: 600, category: 'revives', container: '#auto-revive-opts' },
    i206: { name: 'Max Revive', price: 2500, category: 'revives', container: '#auto-revive-opts' }
  };
  const STOCK_ICONS = {
    b1:'ball-poke.png', b2:'ball-great.png', b3:'ball-super.png', b4:'ball-ultra.png',
    i200:'small_potion.png', i201:'great_potion.png', i202:'ultra_potion.png',
    i203:'hyper_potion.png', i204:'ultimate_potion.png', i70070:'golden-potion.png',
    i205:'revive.png', i206:'max_revive.png'
  };
  const JOURNAL_KEY = 'gpokefarm:automarket:v250:journal';
  const PREVIOUS_KEY = 'gpokefarm:automarket:v240:orders';
  const OLD_KEY = 'gpokefarm:automarket:orders-v221';
  const clean = v => String(v ?? '').replace(/\s+/g, ' ').trim();
  const normalize = v => clean(v).normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
  const integer = (value, minimum, maximum) => {
    const n = Number(value);
    return Number.isSafeInteger(n) && n >= minimum && n <= maximum ? n : null;
  };
  function number(value) {
    const raw = clean(value).replace(/\s/g, '');
    if (!/^\d[\d.,]*$/.test(raw)) return null;
    const parsed = Number(raw.replace(/[.,](?=\d{3}(?:[.,]|$))/g, '').replace(',', '.'));
    return Number.isSafeInteger(parsed) && parsed >= 0 ? parsed : null;
  }
  function isVisible(el) {
    if (!el || !el.isConnected || !el.getClientRects().length) return false;
    const style = getComputedStyle(el);
    return style.display !== 'none' && style.visibility !== 'hidden' && style.opacity !== '0';
  }
  function storeRead(key) {
    try {
      const value = JSON.parse(localStorage.getItem(key) || '{}');
      return value && typeof value === 'object' && !Array.isArray(value) ? value : {};
    } catch { return {}; }
  }
  function storeWrite(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); return true; }
    catch { return false; }
  }

  let config = { enabled: false, reserveGold: 0, rows: [] };
  let active = false;
  let destroyed = false;
  let checkTimer = null;
  let wakeTimer = null;
  let lastStatus = '';
  let purchaseKey = null;
  let heldBlockedMessage = '';
  let configuredOnce = false;
  function stock(key) {
    const item = ITEMS[key];
    if (!item) return null;
    const container = document.querySelector(item.container);
    if (!container) return null;
    const candidates = [...container.querySelectorAll('button.auto-chip')].filter(button => {
      const label = normalize(button.getAttribute('title'));
      const expected = normalize(item.name);
      const image = button.querySelector('img')?.getAttribute('src')?.split(/[?#]/)[0].split('/').pop();
      return image === STOCK_ICONS[key] || label === expected || label.startsWith(expected + ' ') || label.startsWith(expected + ' —');
    });
    if (candidates.length !== 1) return null;
    const chip = candidates[0];
    const quantity = number(chip.querySelector('.q')?.textContent);
    if (quantity !== null) return quantity;
    if (chip.classList.contains('vazio')) return 0;
    return null;
  }
  function stocks() {
    return Object.entries(ITEMS).map(([key, item]) => ({ key, name: item.name, quantity: stock(key) }))
      .filter(item => item.quantity !== null);
  }
  function send(state, detail, key = null) {
    const payload = { type: 'gpokefarm:auto-market-status', state,
      detail: clean(detail).slice(0, 180), pendingKey: key && ITEMS[key] ? key : null,
      stock: stocks(), checkedAt: Date.now() };
    const signature = [state, payload.detail, key, JSON.stringify(payload.stock)].join('|');
    if (signature === lastStatus && state === 'watching') return;
    lastStatus = signature;
    try { window.chrome?.webview?.postMessage(payload); } catch {}
  }
  const unique = (root, selector, predicate = () => true) => {
    const found = [...root.querySelectorAll(selector)].filter(el => isVisible(el) && predicate(el));
    return found.length === 1 ? found[0] : null;
  };
  // DOM real confirmado no inspecionar do PokeIdle, sem deduzir ancestrais.
  function marketScope() {
    const body = document.querySelector('#mk-corpo');
    return isVisible(body) ? body : null;
  }
  function marketOpen() {
    return !!marketScope();
  }
  async function openMarket(preview) {
    if (destroyed) throw new Error('Motor encerrado.');
    if (marketOpen()) {
      if (!preview) throw new Error('O Market já está aberto. Feche-o antes da reposição automática.');
      return { owned: false };
    }
    const button = [...document.querySelectorAll('button[data-modal="market"]')]
      .find(el => isVisible(el) && !el.disabled);
    if (!button) throw new Error('Botão Market não encontrado: button[data-modal="market"].');
    send('opening', 'Abrindo o Market...');
    button.click();
    for (let i = 0; i < 70; i++) {
      await delay(150);
      if (destroyed) throw new Error('Motor encerrado.');
      if (marketOpen()) return { owned: true };
    }
    throw new Error('O Market não exibiu #mk-corpo após abrir.');
  }
  function card(key) {
    const body = marketScope();
    if (!body || body.getAttribute('data-tela') !== `compra:${ITEMS[key]?.category}` ||
        body.getAttribute('data-aba') !== 'compra') return null;
    return [...body.querySelectorAll(`.mk-grade.mk-vitrine .mk-card[data-chave="${key}"]`)]
      .find(isVisible) || null;
  }
  function cardIsReady(key) {
    const item = card(key);
    return !!(item && isVisible(inputOf(item)) &&
      item.querySelector('button.mk-acao.mk-pal-comprar'));
  }
  async function selectProduct(key) {
    if (cardIsReady(key)) return;
    let body = marketScope();
    if (!body) throw new Error('A loja abriu, mas o #mk-corpo não está visível.');

    if (body.getAttribute('data-aba') !== 'compra') {
      // Não confundir a aba Comprar com os botões Comprar dos produtos.
      const tab = [...document.querySelectorAll('button')].find(button =>
        isVisible(button) && !button.disabled && !button.closest('.mk-card') &&
        normalize(button.textContent) === 'comprar');
      if (!tab) throw new Error('Não encontrei a aba Comprar do Market.');
      tab.click();
      await delay(220);
    }
    if (cardIsReady(key)) return;

    body = marketScope();
    if (!body) throw new Error('A loja desapareceu antes de selecionar o produto.');
    const categoryNames = { bolas: /^(pokebolas|poke balls|balls)/, potions: /^(pocoes|potions)/, revives: /^(revives|reviver)/ };
    const category = [...body.querySelectorAll('button.mk-cat')].find(button => {
      const name = normalize(button.querySelector('.mk-cat-txt b')?.textContent ||
        button.querySelector('.mk-cat-txt')?.textContent || button.textContent);
      return isVisible(button) && !button.disabled && categoryNames[ITEMS[key].category]?.test(name);
    });
    if (!category) throw new Error(`Não encontrei a categoria ${ITEMS[key].category} no Market.`);
    category.click();
    for (let i = 0; i < 60; i++) {
      await delay(150);
      if (destroyed) throw new Error('Motor encerrado.');
      if (cardIsReady(key)) return;
    }
    const state = marketScope();
    throw new Error(`O card ${key} não apareceu. Tela: ${state?.getAttribute('data-tela') || 'indisponível'}, aba: ${state?.getAttribute('data-aba') || 'indisponível'}.`);
  }
  function inputOf(itemCard) {
    return itemCard?.querySelector('.mk-qtd input[type="number"]') || null;
  }
  function buyOf(itemCard) {
    return itemCard ? unique(itemCard, 'button.mk-acao.mk-pal-comprar', button => !button.disabled) : null;
  }
  function unitPrice(itemCard) {
    // O preço do jogo está no span.mk-moeda, separado do sufixo /un.
    const price = number(itemCard?.querySelector('.mk-pal-preco .mk-moeda')?.textContent);
    if (price !== null) return price;
    const value = clean(itemCard?.querySelector('.mk-pal-preco')?.textContent);
    const match = value.match(/(\d[\d.,]*)\s*\/\s*un\.?/i);
    return match ? number(match[1]) : null;
  }
  function buyTotal(button) {
    const value = clean(button?.querySelector('.mk-moeda')?.textContent);
    // O número dentro de .mk-moeda é o total dinâmico que o próprio jogo exibe.
    return number(value);
  }
  function goldBalance() {
    const root = marketScope();
    if (!root) return null;
    // O saldo real é irmão de #mk-corpo, dentro do cabeçalho do Market.
    const header = document.querySelector('#mk-saldo');
    if (isVisible(header)) {
      const amount = number(header.querySelector('.mk-moeda')?.textContent);
      if (amount !== null) return amount;
    }
    const selectors = '[data-market-gold],[data-gold-balance],.mk-saldo,.mk-gold';
    const values = [...root.querySelectorAll(selectors)]
      .filter(el => isVisible(el) && !el.closest('.mk-card'))
      .map(el => number(el.getAttribute('data-market-gold') ||
        el.getAttribute('data-gold-balance') || clean(el.textContent)))
      .filter(v => v !== null);
    const distinct = [...new Set(values)];
    if (distinct.length === 1) return distinct[0];
    if (distinct.length > 1) return null;
    // Fallback: número isolado no cabeçalho da loja, antes das categorias.
    const title = root.getBoundingClientRect().top;
    const headerValues = [...root.querySelectorAll('span,b,strong')].filter(el => {
      if (!isVisible(el) || el.closest('.mk-card')) return false;
      if (el.getBoundingClientRect().top > title + 145) return false;
      const raw = clean(el.textContent);
      return /^\d{1,3}(?:[.,]\d{3})+$/.test(raw);
    }).map(el => number(el.textContent)).filter(v => v !== null);
    return [...new Set(headerValues)].length === 1 ? headerValues[0] : null;
  }
  async function fillQuantity(key, qty) {
    const itemCard = card(key);
    const input = inputOf(itemCard);
    if (!itemCard || !input || !isVisible(input) || input.disabled)
      throw new Error('Não encontrei o campo de quantidade do item.');
    // EXATAMENTE o método testado pelo usuário no Console do PokeIdle.
    const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
    if (!setter) throw new Error('O navegador não disponibilizou o campo de quantidade.');
    setter.call(input, String(qty));
    input.dispatchEvent(new Event('input', { bubbles: true }));
    input.dispatchEvent(new Event('change', { bubbles: true }));
    await delay(900);
    const updated = inputOf(card(key));
    if (!updated || Number(updated.value) !== qty)
      throw new Error(`O jogo não confirmou a quantidade ${qty} no campo.`);
  }
  function validateOrder(key, qty, reserveGold) {
    const itemCard = card(key);
    const input = inputOf(itemCard);
    const buy = buyOf(itemCard);
    const price = unitPrice(itemCard);
    const total = buyTotal(buy);
    const expected = price === null ? null : price * qty;
    if (!itemCard || !input || !buy) throw new Error('Campo ou botão Comprar não disponível.');
    if (Number(input.value) !== qty) throw new Error('A quantidade mudou antes da compra.');
    if (price === null || price <= 0) throw new Error('Não consegui ler o preço unitário da loja.');
    if (price !== ITEMS[key].price) throw new Error(`Preço alterado: ${price} gold/unidade. Confira o Market.`);
    if (!Number.isSafeInteger(expected) || total !== expected)
      throw new Error(`Total divergente: deveria ser ${expected}, loja mostra ${total ?? 'desconhecido'}.`);
    const gold = goldBalance();
    if (reserveGold > 0 && gold === null)
      throw new Error('Não encontrei seu saldo para respeitar a reserva de gold. Nenhuma compra enviada.');
    if (gold !== null && gold - reserveGold < expected)
      throw new Error(`Gold insuficiente com a reserva de ${reserveGold.toLocaleString('pt-BR')}.`);
    return { buy, price, expected, gold };
  }
  function journalOf(key) { return storeRead(JOURNAL_KEY)[key] || null; }
  function hasOldPending(key) {
    for (const oldKey of [PREVIOUS_KEY, OLD_KEY]) {
      const rec = storeRead(oldKey)[key];
      if (['pending','uncertain','running'].includes(rec?.state)) return true;
    }
    return false;
  }
  function saveOrder(key, data) {
    const all = storeRead(JOURNAL_KEY);
    all[key] = data;
    return storeWrite(JOURNAL_KEY, all);
  }
  function getRow(key) { return config.rows.find(row => row.key === key && row.below > 0 && row.target > row.below); }
  function candidateRow() {
    for (const row of config.rows) {
      if (row.below <= 0 || row.target <= row.below) continue;
      const owned = stock(row.key);
      if (owned === null) continue;
      const rec = journalOf(row.key);
      if (['pending','uncertain'].includes(rec?.state) || hasOldPending(row.key))
        return { row, owned, block: true };
      if (rec?.state === 'progress' && owned < rec.target && rec.target === row.target)
        return { row, owned, block: false }; // Continuar a mesma reposição (até 9.999 por lote).
      if (owned < row.below) {
        if (rec?.state === 'done' && rec.below === row.below && rec.target === row.target) {
          // Uma compra terminou enquanto o estoque ficou abaixo do gatilho:
          // não iniciar novo ciclo até rearmar acima do mínimo.
          return { row, owned, wait: true };
        }
        return { row, owned, block: false };
      }
      // Re-armar somente depois que o estoque atingir novamente o limite.
      if (rec?.state === 'done' && owned >= row.below) saveOrder(row.key, { ...rec, state: 'armed' });
    }
    return null;
  }
  async function closeMarketIfOwned(market) {
    if (!market?.owned || destroyed || !marketOpen()) return;
    // Identificador EXATO fornecido pelo usuário no DevTools.
    const close = document.querySelector('#modal-fechar');
    if (close && isVisible(close) && !close.disabled) {
      close.click();
      await delay(200);
    } else {
      // Manter o último diagnóstico de compra; não sobrescrever por causa do X.
    }
  }
  async function run(mode = 'automatic', previewKey = null) {
    if (destroyed || active || window.__ptReloading || document.readyState === 'loading') return;
    active = true;
    let market = null;
    let key = null;
    let clicked = false;
    let stage = 'Início';
    try {
      if (mode === 'scan') {
        const found = stocks();
        send(found.length ? 'watching' : 'blocked', found.length ?
          `Estoque de ${found.length} itens atualizado. Nenhuma compra realizada.` :
          'Os contadores de estoque ainda não foram encontrados no jogo.');
        return;
      }
      if (mode === 'automatic' && !config.enabled) return;
      const selected = mode === 'preview'
        ? { row: { key: previewKey, below: 0, target: 5 }, owned: stock(previewKey) }
        : candidateRow();
      if (!selected || !selected.row || !ITEMS[selected.row.key]) {
        if (mode === 'automatic' && config.enabled)
          send('watching', 'Estoque acompanhado. Nenhuma compra necessária.');
        else send('blocked', 'Escolha um item válido para o teste.');
        return;
      }
      key = selected.row.key;
      if (selected.block) {
        send('needs-attention', `Confira a última compra de ${ITEMS[key].name} antes de liberar outra.`, key);
        return;
      }
      if (selected.wait) { send('watching', `${ITEMS[key].name}: reposição anterior concluída. Aguardando rearmar o mínimo.`); return; }
      if (selected.owned === null) { send('blocked', `Estoque de ${ITEMS[key].name} não identificado no jogo.`); return; }
      if (mode === 'automatic' && marketOpen()) {
        // Não ocultar um erro anterior enquanto o Market permanecer aberto.
        if (!heldBlockedMessage)
          send('watching', 'Market aberto. A compra automática aguardará você fechar.');
        return;
      }
      heldBlockedMessage = '';
      const qty = mode === 'preview' ? 5 : Math.min(9999, selected.row.target - selected.owned);
      if (qty < 1 || !Number.isSafeInteger(qty)) { send('watching', 'Estoque já está no objetivo.'); return; }
      const snapshot = JSON.stringify(config);
      send('checking', `${ITEMS[key].name}: estoque ${selected.owned}, objetivo ${selected.row.target}.`);
      stage = 'Abrir Market';
      market = await openMarket(mode === 'preview');
      stage = 'Encontrar produto';
      send('category', `Selecionando ${ITEMS[key].name}...`);
      await selectProduct(key);
      stage = 'Preencher quantidade';
      send('quantity', `Preenchendo ${qty.toLocaleString('pt-BR')} unidades...`);
      await fillQuantity(key, qty);
      stage = 'Conferir preço e gold';
      let verified = validateOrder(key, qty, mode === 'preview' ? 0 : config.reserveGold);
      if (mode === 'preview') {
        send('preview', `Prévia aprovada: ${qty}x ${ITEMS[key].name} = ${verified.expected.toLocaleString('pt-BR')} gold. Nenhuma compra enviada.`);
        return;
      }
      if (destroyed || !config.enabled || snapshot !== JSON.stringify(config))
        throw new Error('Configurações alteradas durante a compra. Nenhum pedido enviado.');
      if (stock(key) !== selected.owned)
        throw new Error('O estoque mudou durante a verificação. A compra será recalculada no próximo ciclo.');
      if (journalOf(key)?.state === 'pending' || journalOf(key)?.state === 'uncertain' || hasOldPending(key))
        throw new Error('Existe uma compra anterior aguardando conferência.');
      // Conferir novamente imediatamente antes do clique, sem temporizadores artificiais.
      stage = 'Validar pedido';
      verified = validateOrder(key, qty, config.reserveGold);
      const reservation = { state: 'pending', at: Date.now(), before: selected.owned,
        qty, below: selected.row.below, target: selected.row.target, cost: verified.expected };
      if (!saveOrder(key, reservation)) throw new Error('Não consegui salvar a proteção contra compras duplicadas.');
      purchaseKey = key;
      send('purchase', `Enviando uma compra de ${qty}x ${ITEMS[key].name} (${verified.expected.toLocaleString('pt-BR')} gold).`, key);
      clicked = true;
      stage = 'Enviar pedido';
      verified.buy.click(); // EXATAMENTE UM CLIQUE, sem confirm() e sem repetir no erro.
      let confirmed = null;
      for (let i = 0; i < 45; i++) {
        await delay(400);
        const observed = stock(key);
        if (observed !== null && observed >= selected.owned + qty) { confirmed = observed; break; }
      }
      if (confirmed !== null) {
        const completed = confirmed >= selected.row.target;
        saveOrder(key, { ...reservation, state: completed ? 'done' : 'progress', after: confirmed, completedAt: Date.now() });
        purchaseKey = null;
        send('complete', `Compra confirmada: ${qty}x ${ITEMS[key].name}. Estoque: ${confirmed.toLocaleString('pt-BR')}.`);
      } else {
        saveOrder(key, { ...reservation, state: 'uncertain', checkedAt: Date.now() });
        send('needs-attention', `Pedido enviado, mas não confirmei as ${qty} unidades. Confira o inventário antes de liberar outra compra.`, key);
      }
    } catch (error) {
      if (clicked || purchaseKey) {
        if (key) {
          const existing = journalOf(key);
          if (existing?.state === 'pending') saveOrder(key, { ...existing, state: 'uncertain' });
        }
        send('needs-attention', 'Compra enviada, mas o resultado ficou incerto. Confira o estoque e o gold antes de liberar.', key);
      } else {
        const message = `${stage}: ${clean(error?.message || error)}`.slice(0, 180);
        heldBlockedMessage = marketOpen() ? message : '';
        send('blocked', message, key);
      }
    } finally {
      try { await closeMarketIfOwned(market); }
      catch { /* Falha de interface ao fechar não pode prender o motor ativo. */ }
      finally { active = false; }
    }
  }
  function configure(incoming) {
    if (destroyed || !incoming || !Array.isArray(incoming.rows)) return;
    const reserveGold = integer(incoming.reserveGold, 0, Number.MAX_SAFE_INTEGER);
    if (reserveGold === null) return;
    const rows = [];
    for (const entry of incoming.rows.slice(0, Object.keys(ITEMS).length)) {
      const key = String(entry.key || '');
      if (!ITEMS[key] || rows.some(row => row.key === key)) continue;
      const below = integer(entry.below, 0, 1000000);
      const target = integer(entry.target, 0, 1000000);
      if (below === null || target === null) continue;
      rows.push({ key, below, target });
    }
    config = { enabled: incoming.enabled === true, reserveGold, rows };
    if (!configuredOnce) {
      configuredOnce = true;
      send('paused', `Motor de compras v${VERSION} conectado. Use Testar antes de ativar.`);
    }
    if (wakeTimer) clearTimeout(wakeTimer);
    wakeTimer = setTimeout(() => run('automatic'), 1500);
  }
  const mobileQuotes=new Map(),mobileOrderKey='poketrainer:mobile-market:orders:v1';
  let localInput=0;const countLocalInput=e=>{if(e.isTrusted)localInput++};
  document.addEventListener?.('pointerdown',countLocalInput,true);
  document.addEventListener?.('keydown',countLocalInput,true);
  const mobileOwner=()=>window.__spkSession?.summary?.();
  function mobileStock(key){const row=window.__spkSession?.mobile?.()?.inventory?.find(i=>i.key===key);return Number.isSafeInteger(row?.quantity)&&row.quantity>=0?row.quantity:stock(key)}
  function mobileCatalog(){return Object.entries(ITEMS).map(([key,item])=>({key,name:item.name,price:item.price,quantity:mobileStock(key),pending:['pending','uncertain'].includes(journalOf(key)?.state)||hasOldPending(key)}))}
  function saveMobileOrder(id,value){const log=storeRead(mobileOrderKey);if(Object.keys(log).length>=128&&!log[id]){for(const [k,v]of Object.entries(log))if(!['pending','uncertain'].includes(v.state))delete log[k];}log[id]=value;return storeWrite(mobileOrderKey,log)}
  function mobileOrderStatus(owner,id){const s=mobileOwner(),order=storeRead(mobileOrderKey)[id];if(!s?.connected||s.trainer!==owner||order?.owner!==owner)return null;const receipt=journalOf(order.key);if(['pending','uncertain'].includes(order.state)&&receipt?.remoteId===id){if(receipt.state==='done'){order.state='complete';order.detail='Compra confirmada pelo estoque recebido do jogo.';saveMobileOrder(id,order)}else if(receipt.state==='cleared'){order.state='reviewed';order.detail='Pedido conferido manualmente no PC. Uma nova compra exige outra confirmação.';saveMobileOrder(id,order)}}return order}
  function mobileClear(owner,key){
    const state=mobileOwner();if(destroyed||active||!ITEMS[key]||!state?.connected||state.trainer!==owner)return{ok:false,state:'blocked',detail:'Conta indisponivel ou compra ainda em andamento. Aguarde antes de remover.'};
    const all=storeRead(JOURNAL_KEY);if(all[key]&&['pending','uncertain'].includes(all[key].state)){all[key]={...all[key],state:'cleared',clearedAt:Date.now()};if(!storeWrite(JOURNAL_KEY,all))return{ok:false,state:'blocked',detail:'Nao foi possivel salvar a conferencia.'}}
    for(const legacyKey of [PREVIOUS_KEY,OLD_KEY]){const log=storeRead(legacyKey);if(log[key]&&['pending','uncertain','running'].includes(log[key].state)){log[key]={...log[key],state:'cleared',clearedAt:Date.now()};if(!storeWrite(legacyKey,log))return{ok:false,state:'blocked',detail:'Nao foi possivel salvar a conferencia.'}}}
    const orders=storeRead(mobileOrderKey);for(const [id,o]of Object.entries(orders))if(o.owner===owner&&o.key===key&&['pending','uncertain'].includes(o.state))orders[id]={...o,state:'reviewed',detail:'Pendencia removida apos conferencia manual.'};if(!storeWrite(mobileOrderKey,orders))return{ok:false,state:'blocked',detail:'Nao foi possivel salvar a conferencia.'};
    if(purchaseKey===key)purchaseKey=null;return{ok:true,state:'reviewed',detail:'Pendencia removida. Nenhuma compra foi reenviada.'};
  }
  async function mobileQuote(owner,key,quantity,quoteId){
    if(active||destroyed)return{ok:false,state:'blocked',detail:'O Market está ocupado. Tente novamente em instantes.'};
    const state=mobileOwner(),qty=integer(quantity,1,9999);
    if(!ITEMS[key]||qty===null||!state?.connected||state.trainer!==owner||!/^[a-f0-9]{32}$/.test(quoteId))return{ok:false,state:'blocked',detail:'Conta ou quantidade inválida.'};
    if(['pending','uncertain'].includes(journalOf(key)?.state)||hasOldPending(key))return{ok:false,state:'uncertain',detail:'Existe uma compra deste item aguardando conferência no PC.'};
    active=true;let market=null;const inputVersion=localInput;
    try{
      market=await openMarket(false);await selectProduct(key);await fillQuantity(key,qty);
      const order=validateOrder(key,qty,config.reserveGold),before=mobileStock(key);
      if(before===null||order.gold===null||mobileOwner()?.trainer!==owner||localInput!==inputVersion)throw new Error('A conta, a tela ou o estoque mudou. Faça uma nova consulta.');
      const quote={id:quoteId,owner,key,quantity:qty,name:ITEMS[key].name,price:order.price,total:order.expected,gold:order.gold,before,expiresAt:Date.now()+60000};
      for(const [id,q]of mobileQuotes)if(q.expiresAt<Date.now())mobileQuotes.delete(id);mobileQuotes.set(quoteId,quote);
      return{ok:true,state:'quote',detail:'Confira a conta, a quantidade e o total antes de comprar.',quote};
    }catch(e){return{ok:false,state:'blocked',detail:clean(e?.message||e).slice(0,180)}}
    finally{try{await closeMarketIfOwned(market)}finally{active=false}}
  }
  async function mobileBuy(owner,quoteId,orderId){
    if(active||destroyed)return{ok:false,state:'blocked',detail:'O Market está ocupado.'};
    const quote=mobileQuotes.get(quoteId),existing=mobileOrderStatus(owner,orderId);
    if(existing)return{ok:existing.state==='complete',...existing};
    if(!quote||quote.owner!==owner||quote.expiresAt<Date.now()||!/^[a-f0-9]{32}$/.test(orderId))return{ok:false,state:'blocked',detail:'A consulta expirou. Confira novamente o preço.'};
    mobileQuotes.delete(quoteId);active=true;let market=null,clicked=false,record=null;const inputVersion=localInput;
    const finish=(state,detail,extra={})=>{const value={owner,key:quote.key,quantity:quote.quantity,total:quote.total,state,detail,...extra,at:Date.now()};if(!saveMobileOrder(orderId,value))return{ok:false,state:'uncertain',detail:'Confira o estoque no PC antes de repetir.'};return{ok:state==='complete',...value}};
    try{
      if(!mobileOwner()?.connected||mobileOwner()?.trainer!==owner)throw new Error('A conta mudou.');
      if(['pending','uncertain'].includes(journalOf(quote.key)?.state)||hasOldPending(quote.key))throw new Error('Existe um pedido aguardando conferência.');
      market=await openMarket(false);await selectProduct(quote.key);await fillQuantity(quote.key,quote.quantity);
      const verified=validateOrder(quote.key,quote.quantity,config.reserveGold),before=mobileStock(quote.key);
      if(before===null||verified.price!==quote.price||verified.expected!==quote.total||verified.gold===null||quote.expiresAt<Date.now()||localInput!==inputVersion||mobileOwner()?.trainer!==owner)throw new Error('A conta, o preço ou a tela mudou. Consulte novamente.');
      record={state:'pending',at:Date.now(),before,qty:quote.quantity,below:0,target:before+quote.quantity,cost:quote.total,remoteId:orderId};
      if(!saveMobileOrder(orderId,{owner,key:quote.key,quantity:quote.quantity,total:quote.total,state:'pending',at:Date.now()})||!saveOrder(quote.key,record))throw new Error('Não consegui registrar o pedido com segurança.');
      purchaseKey=quote.key;clicked=true;verified.buy.click();
      for(let i=0;i<45;i++){await delay(400);const after=mobileStock(quote.key);if(after!==null&&after>=before+quote.quantity){saveOrder(quote.key,{...record,state:'done',after,completedAt:Date.now()});purchaseKey=null;return finish('complete',`Compra confirmada: ${quote.quantity}x ${ITEMS[quote.key].name}.`,{stock:after});}}
      saveOrder(quote.key,{...record,state:'uncertain',checkedAt:Date.now()});return finish('uncertain','Pedido enviado sem confirmação do estoque. Confira no PC antes de comprar novamente.');
    }catch(e){if(clicked){if(record)saveOrder(quote.key,{...record,state:'uncertain'});return finish('uncertain','O resultado ficou incerto. Confira o estoque no PC antes de repetir.');}return finish('blocked',clean(e?.message||e).slice(0,180))}
    finally{try{await closeMarketIfOwned(market)}finally{active=false}}
  }
  window.__gpokefarmAutoMarket = {
    get busy() { return active; },
    version: VERSION,
    configure,
    scan: () => run('scan'),
    preview: key => run('preview', key),
    mobileCatalog,mobileQuote,mobileBuy,mobileOrderStatus,mobileClear,
    resetUncertain(key) {
      if (destroyed || active || !ITEMS[key]) return;
      const all = storeRead(JOURNAL_KEY);
      if (all[key] && ['pending','uncertain'].includes(all[key].state)) {
        all[key] = { ...all[key], state: 'cleared', clearedAt: Date.now() };
        storeWrite(JOURNAL_KEY, all);
      }
      for (const legacyKey of [PREVIOUS_KEY, OLD_KEY]) {
        const old = storeRead(legacyKey);
        if (old[key] && ['pending','uncertain','running'].includes(old[key].state)) {
          old[key] = { ...old[key], state: 'cleared', clearedAt: Date.now() };
          storeWrite(legacyKey, old);
        }
      }
      if (purchaseKey === key) purchaseKey = null;
      send('paused', `${ITEMS[key].name}: bloqueio liberado após conferência manual.`);
    },
    shutdown() { destroyed = true;document.removeEventListener?.('pointerdown',countLocalInput,true);document.removeEventListener?.('keydown',countLocalInput,true); if (checkTimer) clearInterval(checkTimer); if (wakeTimer) clearTimeout(wakeTimer); }
  };
  checkTimer = setInterval(() => run('automatic'), 14000);
  wakeTimer = setTimeout(() => run('automatic'), 6000);
})();
""";
}
