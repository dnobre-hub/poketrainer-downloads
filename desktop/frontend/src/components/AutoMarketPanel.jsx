import useAnchoredPanel from '../useAnchoredPanel'
import SystemGuide from './SystemGuide'
import HubIcon from './HubIcon'
import GoldAmount from './GoldAmount'
import ITEMS from '../market/supplies.json'
import useExclusivePanel from '../useExclusivePanel'
import { APP_VERSION } from '../appVersion'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { ShoppingCart, X, Coins, ShieldCheck, CheckCircle2, AlertTriangle,
  RefreshCw, Eye, LockKeyhole, BookOpen } from 'lucide-react'
import './AutoMarketPanel.css'

// v2.5: configuração própria por conta. As compras começam DESATIVADAS,
// inclusive quando a pessoa estava usando uma versão antiga do Auto Market.
const STORAGE = 'gpokefarm:auto-market:v5.3'
const PREVIOUS = 'gpokefarm:auto-market:v5'
const LEGACY = 'gpokefarm:auto-market:v4'
const CATEGORIES = [{id:'bolas',name:'Pokébolas'},{id:'potions',name:'Poções'},{id:'revives',name:'Revives'}]
const STATUS = {
  paused: 'Desativado', watching: 'Acompanhando estoque', checking: 'Verificando estoque',
  opening: 'Abrindo Market', category: 'Selecionando item', quantity: 'Preenchendo quantidade',
  purchase: 'Compra enviada', complete: 'Compra confirmada', preview: 'Teste aprovado',
  blocked: 'Verificação interrompida', error: 'Erro', 'needs-attention': 'Conferência necessária'
}
const fmt = n => Number(n).toLocaleString('pt-BR')
// Somente exibição: 30.000 no campo -> 30000 no motor de compras.
// Campo de texto sem setinhas, com edição livre e cursor preservado.
function campoInteiro(valor, limite) {
  const digitos = String(valor).replace(/\D/g, '').replace(/^0+(?=\d)/, '')
  if (!digitos) return { numero: 0, texto: '' }
  const bruto = Number(digitos)
  const numero = !Number.isSafeInteger(bruto) ? limite : Math.min(bruto, limite)
  return { numero, texto: fmt(numero) }
}
function posicaoAposDigitos(texto, quantidade) {
  if (!quantidade) return 0
  let vistos = 0
  for (let i = 0; i < texto.length; i++) {
    if (texto[i] >= '0' && texto[i] <= '9') vistos++
    if (vistos >= quantidade) return i + 1
  }
  return texto.length
}
function CampoNumero({ value, max, onValueChange, label }) {
  const [texto, setTexto] = useState(() => fmt(value))
  const [editando, setEditando] = useState(false)
  const entrada = useRef(null)
  const proximoCursor = useRef(null)

  useEffect(() => {
    if (!editando) setTexto(fmt(value))
  }, [value, editando])
  useLayoutEffect(() => {
    if (proximoCursor.current !== null && document.activeElement === entrada.current) {
      entrada.current.setSelectionRange(proximoCursor.current, proximoCursor.current)
      proximoCursor.current = null
    }
  }, [texto])

  const alterar = event => {
    const original = event.target.value
    const cursor = event.target.selectionStart ?? original.length
    const antes = original.slice(0, cursor).replace(/\D/g, '').length
    const proximo = campoInteiro(original, max)
    proximoCursor.current = posicaoAposDigitos(proximo.texto, antes)
    setTexto(proximo.texto)
    onValueChange(proximo.numero)
  }

  return <input ref={entrada} className="gpm-hunt-number-input"
    type="text" inputMode="numeric" autoComplete="off" spellCheck={false}
    aria-label={label} value={texto} onChange={alterar}
    onFocus={event => {
      setEditando(true)
      // Seleciona o zero inicial: basta digitar um número para substituí-lo.
      if (event.target.value === '0') event.target.select()
    }}
    onBlur={() => {
      proximoCursor.current = null
      setEditando(false)
      setTexto(fmt(value))
    }}/>
}

function integer(value, low, high, fallback) {
  const n = Number(value)
  if (!Number.isSafeInteger(n)) return fallback
  return Math.max(low, Math.min(high, n))
}
const blankRows = () => Object.fromEntries(ITEMS.map(item => [item.key, { below: 0, target: 0 }]))
function blank() { return { enabled: false, reserveGold: 0, rows: blankRows() } }
function sanitize(value, forceOff = false) {
  const defaultValue = blank()
  if (!value || typeof value !== 'object') return defaultValue
  return {
    enabled: !forceOff && value.enabled === true,
    reserveGold: integer(value.reserveGold, 0, Number.MAX_SAFE_INTEGER, 0),
    rows: Object.fromEntries(ITEMS.map(item => {
      const row = value.rows?.[item.key] || {}
      return [item.key, {
        below: integer(row.below, 0, 1000000, 0),
        target: integer(row.target, 0, 1000000, 0)
      }]
    }))
  }
}
function load() {
  const result = {}
  let saved = null
  try { saved = JSON.parse(localStorage.getItem(STORAGE) || 'null') } catch {}
  if (saved && typeof saved === 'object') {
    for (let account = 1; account <= 4; account++) result[account] = sanitize(saved[account])
    return result
  }
  // Importa metas já configuradas, mas exige reativação explícita após a correção.
  let previous = null
  try { previous = JSON.parse(localStorage.getItem(PREVIOUS) || 'null') } catch {}
  if (previous && typeof previous === 'object') {
    for (let account = 1; account <= 4; account++) result[account] = sanitize(previous[account], true)
    return result
  }
  // Importar somente os valores da Pokébola previamente selecionada;
  // a regra mudou de “comprar X unidades” para “comprar ATÉ X em estoque”.
  let legacy = null
  try { legacy = JSON.parse(localStorage.getItem(LEGACY) || 'null') } catch {}
  for (let account = 1; account <= 4; account++) {
    const current = blank()
    const ball = legacy?.[account]?.groups?.balls
    if (ball && ITEMS.some(item => item.key === ball.itemKey)) {
      const below = integer(ball.min, 0, 1000000, 0)
      const amount = integer(ball.quantity, 1, 9999, 1)
      current.rows[ball.itemKey] = { below, target: Math.min(1000000, below + amount) }
    }
    result[account] = current
  }
  return result
}
function toBackend(value) {
  return { enabled: value.enabled, reserveGold: value.reserveGold,
    rows: ITEMS.map(item => ({ key: item.key, ...value.rows[item.key] })) }
}

export default function AutoMarketPanel({ accounts, activeAccount }) {
  const [open, setOpen] = useState(false)
  const [category, setCategory] = useState('bolas')
  const [account, setAccount] = useState(Number(activeAccount) || 1)
  const [configs, setConfigs] = useState(load)
  const [statuses, setStatuses] = useState({})
  const panelRef = useRef(null)
  const sentConfigs = useRef({})
  const selected = configs[account] || blank()
  const status = statuses[account]
  const bridge = () => window.chrome?.webview
  const hasRule = ITEMS.some(item => selected.rows[item.key].below > 0 &&
    selected.rows[item.key].target > selected.rows[item.key].below)

  const update = patch => setConfigs(previous => ({
    ...previous,
    [account]: sanitize({ ...previous[account], ...patch })
  }))
  const changeItem = (key, patch) => update({
    rows: { ...selected.rows, [key]: { ...selected.rows[key], ...patch } }
  })

  useExclusivePanel(open,()=>setOpen(false))
  useEffect(() => {
    try { localStorage.setItem(STORAGE, JSON.stringify(configs)) } catch {}
    for (const [accountId, value] of Object.entries(configs)) {
      const signature=JSON.stringify(value)
      if(sentConfigs.current[accountId]===signature)continue
      if(bridge()){
        bridge().postMessage({ type: 'gpokefarm:auto-market-config', accountId: Number(accountId), config: toBackend(value) })
        sentConfigs.current[accountId]=signature
      }
    }
  }, [configs])
  useEffect(() => {
    const webview = bridge()
    if (!webview) return
    const receive = event => {
      const data = event?.data
      if (data?.type !== 'gpokefarm:auto-market-status' || ![1, 2, 3, 4].includes(Number(data.accountId))) return
      setStatuses(previous => ({ ...previous, [data.accountId]: data }))
    }
    webview.addEventListener('message', receive)
    return () => webview.removeEventListener('message', receive)
  }, [])
  useAnchoredPanel(open,panelRef,{overlay:'gpokefarm:auto-market-overlay',width:580})

  const scan = () => bridge()?.postMessage({ type: 'gpokefarm:auto-market-scan', accountId: account })
  const preview = key => bridge()?.postMessage({ type: 'gpokefarm:auto-market-preview', accountId: account, key })
  const clear = () => {
    if (!status?.pendingKey) return
    bridge()?.postMessage({ type: 'gpokefarm:auto-market-clear-uncertain', accountId: account, key: status.pendingKey })
  }
  const stockByName = Object.fromEntries((status?.stock || []).map(row => [row.name, row.quantity]))

  return <div className="gpm-root">
    <button type="button" className="gpm-top-tool" aria-expanded={open} onClick={() => setOpen(value => !value)} title="Auto Market">
      <HubIcon name="market"/> <span>Auto Market</span>
    </button>
    {open && createPortal(<section ref={panelRef} className="gpm-hunt-panel" role="dialog" aria-label="Auto Market">
      <header className="gpm-hunt-header">
        <div className="gpm-hunt-logo"><ShoppingCart size={15}/> <b>Auto Market</b></div>
        <div className="gpm-hunt-brand"><b>SUPRIMENTOS</b><small>Pokébolas · Poções · Revives · v{APP_VERSION}</small></div>
        <SystemGuide id="automarket"/><button type="button" className="gpm-hunt-close" onClick={() => setOpen(false)} aria-label="Fechar"><X size={16}/></button>
      </header>
      <main className="gpm-hunt-body">
        <details className="gpm-hunt-help">
          <summary><BookOpen size={15}/> Reposição em três passos</summary>
          <div className="gpm-hunt-help-steps">
            <p><b>1.</b> Escolha a conta. <b>Abaixo de</b> é o gatilho; <b>Comprar até</b> é o estoque desejado.</p>
            <p><b>2.</b> Configure Pokébolas, poções e revives nas abas. <b>Ver estoque</b> lê as quantidades; <b>Testar</b> confere o item sem comprar.</p>
            <p><b>3.</b> Ligue a reposição. O sistema compra somente os itens configurados, até a meta, respeitando sua reserva de gold.</p>
          </div>
          <div className="gpm-hunt-tips">
            <div><CheckCircle2 size={14}/><span><b>Faça:</b> comece com uma meta pequena e confira a primeira compra.</span></div>
            <div><AlertTriangle size={14}/><span><b>Evite:</b> comprar manualmente, fechar a loja ou trocar de conta durante a reposição.</span></div>
          </div>
        </details>

        <section className="gpm-hunt-settings">
          <div className="gpm-hunt-control"><div><b>AUTOMAÇÃO</b><small>{selected.enabled ? 'Ligada — acompanhando o estoque' : 'Desligada — nenhuma compra automática'}</small></div>
            <label className="gpm-hunt-switch"><input type="checkbox" checked={selected.enabled} disabled={!hasRule && !selected.enabled}
              onChange={event => update({ enabled: event.target.checked })}/><span>{selected.enabled ? 'LIGADA' : 'DESLIGADA'}</span></label></div>
          <div className="gpm-hunt-settings-grid">
            <label>Conta do PokeIdle
              <select value={account} onChange={event => setAccount(Number(event.target.value))}>
                {(accounts?.length ? accounts : [{ id: 1 }]).map(entry =>
                  <option key={entry.id} value={entry.id}>Conta {entry.id}</option>)}
              </select>
            </label>
            <label>Guardar sempre este gold
              <div className="gpm-hunt-gold-field"><Coins size={15}/><CampoNumero value={selected.reserveGold} max={Number.MAX_SAFE_INTEGER}
                label="Gold reservado" onValueChange={reserveGold => update({ reserveGold })}/></div>
            </label>
          </div>
          <p className="gpm-hunt-hint">0 = sem reserva. Se o jogo não informar o saldo e você definir uma reserva, a compra será bloqueada para proteger o gold.</p>
        </section>

        <section className="gpm-hunt-balls">
          <div className="gpm-hunt-section-title"><ShoppingCart size={15}/><strong>REPOSIÇÃO</strong><span>0 desativa o item</span></div>
          <nav className="gpm-supply-tabs" aria-label="Categorias de suprimentos">{CATEGORIES.map(c=><button type="button" key={c.id} aria-pressed={category===c.id} onClick={()=>setCategory(c.id)}><img src={ITEMS.find(i=>i.category===c.id)?.sprite} alt=""/><span>{c.name}</span><small>{ITEMS.filter(i=>i.category===c.id&&selected.rows[i.key].below>0&&selected.rows[i.key].target>selected.rows[i.key].below).length}/{ITEMS.filter(i=>i.category===c.id).length}</small></button>)}</nav>
          <div className="gpm-hunt-tablehead"><span>ITEM / ESTOQUE</span><span>ABAIXO DE</span><span>COMPRAR ATÉ</span><span>TESTE</span></div>
          {ITEMS.filter(item=>item.category===category).map(item => {
            const row = selected.rows[item.key]
            const valid = row.below > 0 && row.target > row.below
            const hadValues = row.below > 0 || row.target > 0
            const quantity = stockByName[item.name]
            return <div className={`gpm-hunt-item ${valid ? 'is-enabled' : ''}`} key={item.key}>
              <div className="gpm-hunt-item-label">
                <span className="gpm-supply-art" aria-hidden="true">
                  <img src={item.sprite} alt="" loading="lazy"/>
                </span>
                <div><b>{item.name}</b><GoldAmount value={item.price}/><em>{Number.isInteger(quantity) ? `Estoque: ${fmt(quantity)}` : 'Estoque: —'}</em></div>
              </div>
              <label className="gpm-hunt-mobile-label" aria-label={`Abaixo de ${item.name}`}><span>Abaixo de</span>
                <CampoNumero value={row.below} max={1000000} label={`Abaixo de ${item.name}`}
                  onValueChange={below => changeItem(item.key, { below })}/></label>
              <label className="gpm-hunt-mobile-label" aria-label={`Comprar ${item.name} até`}><span>Comprar até</span>
                <CampoNumero value={row.target} max={1000000} label={`Comprar ${item.name} até`}
                  onValueChange={target => changeItem(item.key, { target })}/></label>
              <button type="button" className="gpm-hunt-test" onClick={() => preview(item.key)} title={`Preencher 5 ${item.name} sem comprar`}
                disabled={!bridge()}><Eye size={13}/><span>Testar</span></button>
              {hadValues && !valid && <span className="gpm-hunt-invalid">Para ativar, “Comprar até” precisa ser maior que “Abaixo de”.</span>}
            </div>
          })}
          <div className="gpm-hunt-example">Exemplo: com 90 Ultra Balls, <b>Abaixo de 100</b> e <b>Comprar até 230</b>, o sistema compra <b>140 Ultra Balls</b>.</div>
        </section>

        <section className="gpm-hunt-status">
          <div className="gpm-hunt-section-title"><ShieldCheck size={15}/><strong>ÚLTIMA VERIFICAÇÃO</strong></div>
          <div className="gpm-hunt-message"><span className={`gpm-hunt-status-dot ${status?.state || ''}`}/>
            <div><b>{STATUS[status?.state] || 'Aguardando teste'}</b><p>{status?.detail || 'Use “Ver estoque” para confirmar a leitura antes de ativar.'}</p></div></div>
          <div className="gpm-hunt-actions"><button type="button" onClick={scan} disabled={!bridge()}><RefreshCw size={14}/> Ver estoque</button>
            <span>{bridge()
              ? 'O botão Testar de cada linha não gasta gold.'
              : 'A consulta de estoque e o teste de reposição precisam do aplicativo desktop.'}</span></div>
          {status?.state === 'needs-attention' && status?.pendingKey && <div className="gpm-hunt-review">
            <AlertTriangle size={16}/><p>Confira a compra no inventário e o saldo antes de permitir outra tentativa.</p>
            <button type="button" onClick={clear}>Conferi, liberar</button>
          </div>}
        </section>
        <footer className="gpm-hunt-footer"><LockKeyhole size={14}/> Compras reais ficam desligadas até você ativar. O Market ficará visível durante as compras; nunca force o fechamento.</footer>
      </main>
    </section>, document.body)}
  </div>
}
