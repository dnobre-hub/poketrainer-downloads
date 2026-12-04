import useAnchoredPanel from '../useAnchoredPanel'
import SystemGuide from './SystemGuide'
import HubIcon from './HubIcon'
import useExclusivePanel from '../useExclusivePanel'
import {useEffect,useRef,useState} from 'react'
import {createPortal} from 'react-dom'
import {ChevronDown,RefreshCw,X,Radio,History,ArrowLeft,SlidersHorizontal,Coins} from 'lucide-react'
import './LiveDropdown.css'
import './LivePoints.css'
import LiveChannelExclusions from './LiveChannelExclusions'
import LiveOptimizationSettings from './LiveOptimizationSettings'
import {channelExclusionKey,accountExclusions} from '../liveChannelExclusions.mjs'
const number=n=>Number.isSafeInteger(n)?n.toLocaleString('pt-BR'):'—'
const statuses={info:'Registro',confirmed:'Resgatado',attempt:'Aguardando',error:'Erro',unconfirmed:'Sem confirmação'}
export default function LiveDropdown({accounts,profiles,enabledAccounts,ready,onChange,streams,onRefresh,onOpen,onActivate,pointsPanel}){
 const[open,setOpen]=useState(false),[view,setView]=useState('menu'),[filter,setFilter]=useState('confirmed'),[logs,setLogs]=useState([]),[logError,setLogError]=useState(''),[refreshing,setRefreshing]=useState(false),[refreshNote,setRefreshNote]=useState('')
 const refreshStart=useRef(0),refreshTimer=useRef(null),trigger=useRef(null),panel=useRef(null)
 const[excluded,setExcluded]=useState({})
 useEffect(()=>{if(open)window.chrome?.webview?.postMessage({type:'gpokefarm:live-channel-exclusions-get'})},[open])
 useExclusivePanel(open,()=>setOpen(false))
 useEffect(()=>{
  const bridge=window.chrome?.webview
  const done=e=>{
   if(e.data?.type==='gpokefarm:live-channel-exclusions')setExcluded(accountExclusions(e.data))
   if(e.data?.type==='gpokefarm:bonus-logs'){setLogs(Array.isArray(e.data.entries)?e.data.entries.slice(0,2000):[]);setLogError(e.data.error||'')}
   if(e.data?.type==='gpokefarm:bonus-log-export'&&e.data.error)setLogError(e.data.error)
   if(e.data?.type!=='gpokefarm:stream-status'||!refreshStart.current)return
   clearTimeout(refreshTimer.current);refreshTimer.current=setTimeout(()=>{setRefreshing(false);setRefreshNote('Status atualizado');refreshStart.current=0},Math.max(0,700-(Date.now()-refreshStart.current)))
  }
  bridge?.addEventListener('message',done);return()=>{bridge?.removeEventListener('message',done);clearTimeout(refreshTimer.current)}
 },[])
 const refresh=()=>{if(refreshing)return;setRefreshing(true);setRefreshNote('Atualizando lives...');refreshStart.current=Date.now();clearTimeout(refreshTimer.current);refreshTimer.current=setTimeout(()=>{setRefreshing(false);setRefreshNote('Consulta demorou. Tente novamente.');refreshStart.current=0},30000);onRefresh?.()}
 const openLogs=()=>{setView('logs');window.chrome?.webview?.postMessage({type:'gpokefarm:bonus-logs-get'})}
 useEffect(()=>{if(!open)return;const outside=e=>{if(!panel.current?.contains(e.target)&&!trigger.current?.contains(e.target))setOpen(false)},escape=e=>{if(e.key==='Escape'){setOpen(false);trigger.current?.focus()}};document.addEventListener('pointerdown',outside);document.addEventListener('keydown',escape);return()=>{document.removeEventListener('pointerdown',outside);document.removeEventListener('keydown',escape)}},[open])
 useAnchoredPanel(open,panel,{overlay:'gpokefarm:live-dropdown-overlay',width:view==='points'?800:view==='logs'?760:view==='automation'?720:view==='channels'?560:352,height:view==='points'?720:null,fallbackRef:trigger})
 const entries=logs.filter(row=>filter==='all'||row.status==='confirmed')
 return <><button ref={trigger} className={`nav-pill ${open?'selected':''}`} title="Live Manager" aria-expanded={open} aria-controls="live-dropdown" onClick={()=>{if(!open)setView('menu');setOpen(v=>!v)}}><HubIcon name="live"/><span>Live Manager</span><ChevronDown size={14}/></button>
 {open&&createPortal(<section className={`live-dropdown ${refreshing?'ld-refreshing':''} ld-view-${view}`} aria-busy={refreshing} id="live-dropdown" ref={panel} role="dialog" aria-label="Live Manager">
  <header>{view!=='menu'&&<button onClick={()=>setView('menu')} title="Voltar ao menu"><ArrowLeft size={15}/></button>}<b>{view==='logs'?'Histórico de resgates':view==='automation'?'Automação e desempenho':view==='channels'?'Canais permitidos':view==='points'?'Resgatar pontos':'Live Manager'}</b>
  {(view==='accounts'||view==='points')&&<button onClick={refresh} disabled={refreshing} className="ld-refresh" title="Atualizar status dos parceiros"><RefreshCw size={15}/></button>}
   <SystemGuide key={view==='automation'?'live-automation':'live'} id={view==='automation'?'live-automation':'live'}/><button onClick={()=>setOpen(false)} aria-label="Fechar Live Manager"><X size={16}/></button></header>
  {view==='menu'&&<div className="ld-menu">{pointsPanel&&<button type="button" className="ld-points-entry" onClick={()=>{setView('points');onRefresh?.()}}><Coins size={18}/><span><b>Resgatar pontos</b><small>Canais e saldos da Twitch e Kick por conta</small></span></button>}<button onClick={()=>{setView('accounts');onActivate?.()}}><Radio size={18}/><span><b>Abrir lives</b><small>Iniciar lives e gerenciar contas ativas</small></span></button><button onClick={()=>setView('channels')}><RefreshCw size={18}/><span><b>Canais permitidos</b><small>Excluir streamings de todas as contas</small></span></button><button onClick={openLogs}><History size={18}/><span><b>Sistema de log</b><small>Twitch e Kick: pedidos e confirmações</small></span></button><button onClick={()=>setView('automation')}><SlidersHorizontal size={18}/><span><b>Automação e desempenho</b><small>Limites de lives, baús e resgates por canal</small></span></button></div>}
  {view==='points'&&<div className="ld-points-content"><p className="ld-points-hint">Escolha uma conta e um canal abaixo. Clique no saldo ou em VER para abrir a live e acessar os resgates.</p>{pointsPanel}</div>}
  {view==='automation'&&<LiveOptimizationSettings accounts={accounts} profiles={profiles} streams={streams}/>}
  {view==='channels'&&<LiveChannelExclusions accounts={accounts} profiles={profiles} streams={streams}/>}
  {view==='accounts'&&<><p role="status">{refreshNote||'As lives das contas ativas iniciam automaticamente.'}</p>{accounts.map((a,index)=>{const p=profiles[a.id],enabled=enabledAccounts.includes(a.id);return <article key={a.id}><div className="ld-account"><span><b>{p?.trainer||`Conta ${index+1}`}</b><small>C{index+1} · Nv. {p?.trainerLevel??'—'}</small></span><label><input type="checkbox" checked={enabled} disabled={!ready} onChange={e=>onChange(e.target.checked?[...enabledAccounts,a.id]:enabledAccounts.filter(id=>id!==a.id))}/>{enabled?'Ativa':'Pausada'}</label></div><div className="ld-platforms">{['Twitch','Kick'].map(platform=>{const count=streams.filter(s=>Number(s.accountId)===a.id&&s.platform===platform&&s.online===true&&!excluded[a.id]?.has(channelExclusionKey(s.platform,s.name))).length;return <button key={platform} className={platform.toLowerCase()} aria-label={`${platform}: ${count} canais online`} title={`${platform}: ${count} canais online`} disabled={!ready||!enabled} onClick={()=>{onOpen(a.id,platform);setOpen(false)}}>{platform==='Twitch'?<svg width="17" height="17" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M4 2 2 6v16h6v2l4-4h5l7-7V2H4zm18 10-4 4h-6l-4 4v-4H4V4h18v8zM16 6h2v6h-2V6zm-5 0h2v6h-2V6z"/></svg>:<span className="ld-kick" aria-hidden="true">K</span>}<strong>{count}</strong></button>})}</div></article>})}<footer>Desativar fecha apenas as lives da conta. O jogo continua aberto.</footer></>}
  {view==='logs'&&<><p>Registrado neste computador. Um resgate só aparece como confirmado após resposta da plataforma. Saldos não lidos são exibidos como “—”.</p>
   <div className="ld-log-controls"><button aria-pressed={filter==='confirmed'} onClick={()=>setFilter('confirmed')}>Resgatados ({logs.filter(r=>r.status==='confirmed').length})</button><button aria-pressed={filter==='all'} onClick={()=>setFilter('all')}>Todos os registros</button><button onClick={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:bonus-log-export'})}>Exportar registro completo</button><button title="Atualizar histórico" onClick={()=>window.chrome?.webview?.postMessage({type:'gpokefarm:bonus-logs-get'})}><RefreshCw size={13}/></button></div>
   {logError&&<p className="ld-log-error" role="alert">{logError}</p>}
   <div className="ld-log-table"><table><thead><tr><th>Conta / Twitch</th><th>Canal / Recompensa</th><th>Data e hora</th><th>Antes</th><th>Agora</th><th>Resultado</th></tr></thead><tbody>{entries.slice(0,300).map(row=>{const index=accounts.findIndex(a=>a.id===row.accountId);return <tr key={`${row.accountId}:${row.id}`}><td><b>{row.trainer||'Conta'}{index>=0?` · C${index+1}`:''}</b><small>{row.twitchUser||'Login Twitch não lido'}</small></td><td>{row.channel}<small>{row.platform||'Twitch'}</small><small>{row.kind==='reward'?row.reward:row.kind==='chest'?'Baú Twitch':row.kind==='configuration'?'Configurações':row.reward||'Coletor'}</small></td><td>{new Date(row.completedAt||row.attemptedAt).toLocaleString('pt-BR')}</td><td>{number(row.before)}</td><td>{number(row.after)}</td><td><span className={`ld-log-status ${row.status}`} title={row.error||'Resposta de resgate da Twitch'}>{statuses[row.status]||'Sem confirmação'}</span><small>{row.mode==='manual'?'Manual':'Automático'}</small>{row.clickDelivered!=null&&<small>{row.clickDelivered?'Clique entregue':'Clique não entregue'}{row.requestObserved?' · pedido observado':''}</small>}{row.error&&<small className="ld-log-error">{row.error}</small>}</td></tr>})}</tbody></table>{!entries.length&&<div className="ld-log-empty"><History size={26}/><b>Nenhum {filter==='confirmed'?'baú confirmado':'registro'} ainda.</b><span>Os próximos resgates aparecerão aqui.</span></div>}</div>
   <footer>Últimos 2.000 registros na memória · 300 exibidos por filtro. O registro completo permanece salvo e pode ser exportado. Sair e reabrir uma live não transforma tentativas pendentes em sucesso.</footer>
  </>}
 </section>,document.body)}
 </>
}
