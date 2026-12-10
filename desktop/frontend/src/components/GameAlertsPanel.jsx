import SystemGuide from './SystemGuide'
import HubIcon from './HubIcon'
import useExclusivePanel from '../useExclusivePanel'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import { Bell, Package, Sparkles, Settings2, X } from 'lucide-react'
import './GameAlertsPanel.css'
import { isSpecialDrop } from '../specialDrops.mjs'

const STORE = 'gpokefarm:game-alerts:v3'
const OLD_STORE = 'gpokefarm:game-alerts:v2'
const MAX_HISTORY=1000
const PREVIOUS_STORE = 'gpokefarm:game-alerts:v1'
const OPTIONS = 'gpokefarm:game-alert-prefs:v1'
const defaultPrefs = {
  item: true,
  'shiny-seen': true,
  'shiny-captured': true,
  windows: true
}

function readJson(key, fallback) {
  try { return JSON.parse(localStorage.getItem(key) || 'null') ?? fallback }
  catch { return fallback }
}
function validAlert(e) {
  return e && ['item', 'shiny-seen', 'shiny-captured'].includes(e.eventType) &&
    [1, 2, 3, 4].includes(Number(e.accountId)) &&
    typeof e.title === 'string' && e.title.length >= 8 && e.title.length <= 140
}
function toDate(ts) {
  const date = new Date(Number(ts) || Date.now())
  return Number.isNaN(date.getTime()) ? '' : date.toLocaleString('pt-BR')
}
const savedPrefs = () => {const saved=readJson(OPTIONS,{});return Object.fromEntries(Object.entries(defaultPrefs).map(([key,value])=>[key,typeof saved?.[key]==='boolean'?saved[key]:value]))}

export default function GameAlertsPanel() {
  const [open, setOpen] = useState(false)
  const [settings, setSettings] = useState(false)
  const [filter,setFilter]=useState('all')
  const [shownCount,setShownCount]=useState(100)
  const [monitorByAccount, setMonitorByAccount] = useState({})
  const [alerts, setAlerts] = useState(() => {
    const stored = readJson(STORE, readJson(OLD_STORE,readJson(PREVIOUS_STORE, [])))
    return Array.isArray(stored) ? stored.filter(validAlert)
      .filter(a => a.eventType === 'item' ? isSpecialDrop(a.item,a.itemId) : a.source === 'sessao-propria').slice(0, MAX_HISTORY) : []
  })
  const [prefs, setPrefs] = useState(savedPrefs)
  const prefsRef = useRef(prefs)
  useEffect(()=>{
    const receive=e=>{const n=e.detail;if(!n)return;setPrefs(previous=>({...previous,windows:true,item:n['rare-drops']!==false,'shiny-seen':n['shiny-seen']!==false,'shiny-captured':n['shiny-captured']!==false}))}
    window.addEventListener('poketrainer:notification-settings',receive)
    return()=>window.removeEventListener('poketrainer:notification-settings',receive)
  },[])
  const recentRef = useRef(new Map(alerts.map(a=>[`${a.accountId}:${a.eventId||a.id}`,a.timestamp||0])))
  const rootRef = useRef(null)
  const popoverRef = useRef(null)

  useExclusivePanel(open,()=>setOpen(false))
  useEffect(() => { prefsRef.current = prefs; window.chrome?.webview?.postMessage({type:'gpokefarm:alert-toast-preferences',prefs}); try { localStorage.setItem(OPTIONS, JSON.stringify(prefs)) } catch {} }, [prefs])
  useEffect(()=>{if(!prefs.windows)window.chrome?.webview?.postMessage({type:'gpokefarm:clear-toast-queue'})},[prefs.windows])
  useEffect(() => { try { localStorage.setItem(STORE, JSON.stringify(alerts.slice(0, MAX_HISTORY))) } catch {} }, [alerts])
  useEffect(() => {
    const bridge = window.chrome?.webview
    if (!bridge) return
    function onAlert(event) {
      const data = event?.data
      if (data?.type === 'gpokefarm:dismiss-game-alert' && typeof data.alertId === 'string') {
        setAlerts(previous => previous.filter(alert => alert.id !== data.alertId))
        return
      }
      if (data?.type === 'gpokefarm:alert-monitor-status') {
        const id = Number(data.accountId)
        if (![1, 2, 3, 4].includes(id)) return
        setMonitorByAccount(prev => ({ ...prev, [id]: {
          state: String(data.state || 'limited'),
          source: String(data.source || ''),
          detail: String(data.detail || '').slice(0, 150),
          checkedAt: Date.now()
        } }))
        return
      }
      if(data?.type==='gpokefarm:desktop-settings'&&data.requestId&&!data.error&&data.values?.desktopNotifications){
        const n=data.values.desktopNotifications
        setPrefs(previous=>({...previous,windows:true,item:n['rare-drops']!==false,'shiny-seen':n['shiny-seen']!==false,'shiny-captured':n['shiny-captured']!==false}));return
      }
      if (data?.type !== 'gpokefarm:game-alert' || !validAlert(data)) return
      if(data.eventType==='item'&&!isSpecialDrop(data.item,data.itemId))return
      const now = Date.now()
      const eventId=typeof data.eventId==='string'&&data.eventId.length<=300?data.eventId:null
      const occurrence=eventId||`${data.eventType}:${data.title}:${Number.isFinite(data.observedAt)?data.observedAt:crypto.randomUUID()}`
      const signature=`${Number(data.accountId)}:${occurrence}`
      if(data.isTest!==true&&recentRef.current.has(signature))return
      recentRef.current.set(signature,now)
      while(recentRef.current.size>2000)recentRef.current.delete(recentRef.current.keys().next().value)
      const alert = {
        id: eventId?`${Number(data.accountId)}:${eventId}`:crypto.randomUUID(),
        eventId:occurrence,
        title: data.title,
        accountId: Number(data.accountId),
        trainerNick: typeof data.trainerNick === 'string' ? data.trainerNick : null,
        eventType: data.eventType,
        timestamp: Number.isFinite(data.observedAt)&&data.observedAt>0?data.observedAt:now,
        item: typeof data.item === 'string' ? data.item : null,
        itemId:Number.isSafeInteger(data.itemId)?data.itemId:null,
        icon:safeIcon(data.icon),
        quantity: Number.isInteger(data.quantity) ? data.quantity : null,
        pokemon: typeof data.pokemon === 'string' ? data.pokemon : null,
        level: Number.isInteger(data.level) ? data.level : null,
        source: typeof data.source === 'string' ? data.source : null,
        isTest: data.isTest === true,
        read: Boolean(popoverRef.current)
      }
      setAlerts(previous => [alert, ...previous].slice(0, MAX_HISTORY))
      if (prefsRef.current.windows && prefsRef.current[data.eventType]) {
        bridge.postMessage({ type: 'gpokefarm:show-game-alert', accountId: alert.accountId,
          title: alert.title, alertId: alert.id, item: alert.item, itemId:alert.itemId,quantity: alert.quantity,trainerNick:alert.trainerNick,eventType:alert.eventType,pokemon:alert.pokemon,icon:alert.icon })
      }
    }
    bridge.addEventListener('message', onAlert)
    return () => bridge.removeEventListener('message', onAlert)
  }, [])
  useEffect(() => {
    if (!open) return
    const handleOutside = e => {
      if (!rootRef.current?.contains(e.target) && !popoverRef.current?.contains(e.target))
        setOpen(false)
    }
    const handleEscape = e => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('pointerdown', handleOutside)
    document.addEventListener('keydown', handleEscape)
    return () => { document.removeEventListener('pointerdown', handleOutside); document.removeEventListener('keydown', handleEscape) }
  }, [open])

  // O jogo roda em outros controles WebView2 (HWND nativos) acima do React.
  // Reportamos o retangulo real do popover ao WinForms para recortar SOMENTE
  // a parte sobreposta do(s) navegador(es) do PokeIdle, sem ocultar o jogo.
  useLayoutEffect(() => {
    const bridge = window.chrome?.webview
    if (!open) return
    const popup = popoverRef.current
    if (!popup) return
    let scheduled = 0
    let lastMessage = ''
    const layoutAndReport = () => {
      scheduled = 0
      const trigger = rootRef.current?.getBoundingClientRect()
      if (!trigger) return
      const margin = 12
      const width = popup.offsetWidth
      const height = popup.offsetHeight
      const x = Math.max(margin, Math.min(trigger.right - width, window.innerWidth - width - margin))
      const y = Math.max(margin, Math.min(trigger.bottom + 10, window.innerHeight - height - margin))
      popup.style.left = `${Math.round(x)}px`
      popup.style.top = `${Math.round(y)}px`
      const bounds = popup.getBoundingClientRect()
      const message = {
        type: 'gpokefarm:alert-overlay', visible: true,
        x: Math.floor(bounds.left), y: Math.floor(bounds.top),
        width: Math.ceil(bounds.width), height: Math.ceil(bounds.height),
        viewportWidth: window.innerWidth, viewportHeight: window.innerHeight,
        cornerRadius:parseFloat(getComputedStyle(popup).borderTopLeftRadius)||14
      }
      const encoded = JSON.stringify(message)
      if (encoded !== lastMessage) {
        lastMessage = encoded
        bridge?.postMessage(message)
      }
    }
    const schedule = () => {
      if (!scheduled) scheduled = requestAnimationFrame(layoutAndReport)
    }
    // useLayoutEffect evita o painel piscar em posicao incorreta ao abrir.
    layoutAndReport()
    window.addEventListener('resize', schedule)
    window.addEventListener('scroll', schedule, true)
    const resizeObserver = typeof ResizeObserver !== 'undefined' ? new ResizeObserver(schedule) : null
    if (resizeObserver) {
      resizeObserver.observe(popup)
      if (rootRef.current) resizeObserver.observe(rootRef.current)
    }
    return () => {
      if (scheduled) cancelAnimationFrame(scheduled)
      window.removeEventListener('resize', schedule)
      window.removeEventListener('scroll', schedule, true)
      resizeObserver?.disconnect()
      bridge?.postMessage({ type: 'gpokefarm:alert-overlay', visible: false })
    }
  }, [open])

  const filteredAlerts=alerts.filter(a=>filter==='all'||(filter==='item'?a.eventType==='item':a.eventType!=='item'))
  const unread = alerts.filter(a => !a.read).length
  const toggle = option => setPrefs(old => ({ ...old, [option]: !old[option] }))
  return (
    <div className="gpm-alert-root" ref={rootRef}>
      <button type="button" className="gpm-top-tool gpm-alert-trigger"
        title="Central de Notificações" aria-expanded={open}
        onClick={() => { if(!open){setAlerts(old=>old.map(a=>({...a,read:true})));window.chrome?.webview?.postMessage({type:'gpokefarm:clear-toast-queue'})};setOpen(old => !old); setSettings(false) }}>
        <HubIcon name="alerts"/>
        <span>Alertas</span>
        {unread > 0 && <span className="gpm-alert-count">{unread > 99 ? '99+' : unread}</span>}
      </button>
      {open && createPortal(<section ref={popoverRef} className="gpm-alert-popover" role="dialog" aria-label="Central de Notificações">
        <header className="gpm-alert-header">
          <div><strong><Bell size={18}/>{settings ? 'Configurar alertas' : 'Central de Notificações'}</strong>
            <small>{settings ? 'Preferências salvas neste computador' : `${unread} não lidas · ${alerts.length} no histórico`}</small></div>
          <div className="gpm-alert-actions">
            <SystemGuide id="alerts"/>
            <button type="button" onClick={() => setSettings(old => !old)} title={settings ? 'Voltar ao histórico' : 'Configurações'}><Settings2 size={17}/></button>
            <button type="button" onClick={() => setOpen(false)} title="Fechar"><X size={17}/></button>
          </div>
        </header>
        {settings ? <div className="gpm-alert-settings">
          <div className="gpm-monitor-status">
            <b>Estatísticas da Sessão</b>
            <small>O POKETRAINER acompanha as novidades da sua sessão sem abrir janelas e sem interromper suas batalhas. Você pode continuar jogando normalmente.</small>
            {Object.keys(monitorByAccount).length === 0 && <small>Aguardando o jogo carregar para começar o acompanhamento.</small>}
            {Object.entries(monitorByAccount).sort((a,b) => Number(a[0]) - Number(b[0])).map(([id, monitor]) =>
              <div key={id} className="gpm-monitor-row">
                <div><b>Conta {id} · {monitor.state === 'ready' ? 'Drops e shinies acompanhados' : monitor.state === 'limited' ? 'Acompanhando avisos' : monitor.state === 'error' ? 'Acompanhamento indisponível' : monitor.state === 'closed' ? 'Conta fechada' : 'Verificando novidades'}</b>
                  <small>{monitor.detail} · {toDate(monitor.checkedAt)}</small></div>
                <button type="button" onClick={() => window.chrome?.webview?.postMessage({type:'gpokefarm:scan-session-stats',accountId:Number(id)})}>Atualizar</button>
              </div>)}
          </div>
          <label><input type="checkbox" checked={prefs.item} onChange={() => toggle('item')}/> <span><b>Drops raros</b><small>Fragmentos, Boss Tokens e Osso de Sacrifício. Pedras evolutivas comuns continuam sem avisos.</small></span></label>
          <label><input type="checkbox" checked={prefs['shiny-seen']} onChange={() => toggle('shiny-seen')}/> <span><b>Shiny avistado</b><small>Avistamentos confirmados na tentativa de captura das suas contas abertas.</small></span></label>
          <label><input type="checkbox" checked={prefs['shiny-captured']} onChange={() => toggle('shiny-captured')}/> <span><b>Shiny capturado</b><small>Receba um aviso depois que a captura de um shiny for concluída.</small></span></label>
          <label><input type="checkbox" checked={prefs.windows} onChange={() => toggle('windows')}/> <span><b>Notificação do Windows</b><small>Avisos também das contas que estão em segundo plano, com som baixo.</small></span></label>
          <p>O acompanhamento funciona sem abrir as Estatísticas da Sessão na sua frente. Cada conta aberta e conectada é acompanhada, mesmo sem estar selecionada. Ao desconectar ou fechar uma conta, o acompanhamento dela para. Histórico local: últimos 1.000 eventos.</p>
        </div> : <>
          <nav className="gpm-alert-filters" aria-label="Filtrar notificações">{[['all','Todos'],['item','Drops'],['shiny','Shinies']].map(([id,label])=><button key={id} className={filter===id?'selected':''} onClick={()=>{setFilter(id);setShownCount(100)}}>{label}<span>{alerts.filter(a=>id==='all'||(id==='item'?a.eventType==='item':a.eventType!=='item')).length}</span></button>)}</nav>
          <div className="gpm-alert-list">
            {filteredAlerts.length === 0 && <div className="gpm-alert-empty"><Bell size={26}/><b>Nenhum evento registrado</b><small>Novos drops e shinies identificados no PokéIdle aparecerão aqui.</small></div>}
            {filteredAlerts.slice(0,shownCount).map(a => <button type="button" key={a.id} className={`gpm-alert-row ${a.read ? 'read' : 'new'} ${a.eventType==='shiny-seen'||a.eventType==='shiny-captured'?'shiny':''}`}
              onClick={() => {setAlerts(old => old.filter(item => item.id !== a.id));window.chrome?.webview?.postMessage({type:'gpokefarm:dismiss-toast',alertId:a.id})}}>
              <span className="gpm-alert-kind">{a.eventType === 'item' ? <AlertItemIcon icon={a.icon}/> : <Sparkles size={22}/>}</span>
              <span className="gpm-alert-row-body"><b>{a.title}</b><small>Conta {a.accountId}{a.trainerNick ? ` · ${a.trainerNick}` : ''} · {toDate(a.timestamp)}{a.level ? ` · Nível ${a.level}` : ''}{a.source === 'sessao-propria' ? ' · Confirmado na sua conta' : a.source?.startsWith('sessao') ? ' · Estatísticas' : ''}{a.isTest ? ' · SIMULAÇÃO' : ''}</small></span>
              <span className="gpm-alert-row-state">{a.read ? 'Lido' : 'Novo'}</span>
            </button>)}
            {filteredAlerts.length>shownCount&&<button className="gpm-alert-more" onClick={()=>setShownCount(n=>n+100)}>Mostrar mais · {filteredAlerts.length-shownCount} no histórico</button>}
          </div>
          <footer className="gpm-alert-footer">

            <button type="button" onClick={() => setAlerts(old => old.filter(a => !a.read))}>Limpar lidas</button>
          </footer>
        </>}
      </section>, document.body)}
    </div>
  )
}

function safeIcon(icon){return typeof icon==='string'&&icon.length<200&&/^\/(assets|img|site|items)\/[\w/.-]+$/.test(icon)&&!icon.includes('..')?icon:null}
function AlertItemIcon({icon}){const[failed,setFailed]=useState(false);useEffect(()=>setFailed(false),[icon]);const path=safeIcon(icon);return path&&!failed?<img src={`https://pokeidle.io${path}`} alt="" onError={()=>setFailed(true)}/>:<Package size={23}/>}
