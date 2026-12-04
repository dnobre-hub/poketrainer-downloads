import {huntEffectivenessLabel} from '../hunt/effectivenessLabel.mjs'
import HuntTour from './HuntTour'
﻿import {currentXpBonus,adjustXpProjection,XP_BONUS_NAMES} from '../hunt/bonuses.mjs'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { RefreshCw, Download, Search, ExternalLink } from 'lucide-react'
import { TYPES, TYPE_NAMES, normalizeTypes, bestMatch, availableAttacks, rankHunts, rankCollection, MAPS, huntsForPokemon } from '../hunt/engine.mjs'
import './HuntPanel.css'
import './HuntV2.css'
import {loadHuntSnapshot,saveHuntSnapshot} from '../hunt/cache.mjs'

const cacheKey = id => `superpokeidle:hunt:v1:${id}`
function load(id) { try { const s = JSON.parse(localStorage.getItem(cacheKey(id)) || 'null'); return s?.version === 1 && Array.isArray(s.pokemons) && Array.isArray(s.hunts) && Array.isArray(s.species) && s.player && typeof s.player==='object' ? s : null } catch { return null } }
const number = v => Number.isFinite(v) ? Math.round(v).toLocaleString('pt-BR') : '—'
const compact = v => Number.isFinite(v) ? v>=1e9?`${(v/1e9).toLocaleString('pt-BR',{maximumFractionDigits:1})} bi`:v>=1e6?`${(v/1e6).toLocaleString('pt-BR',{maximumFractionDigits:1})} mi`:v>=1e4?`${(v/1e3).toLocaleString('pt-BR',{maximumFractionDigits:1})} mil`:Math.round(v).toLocaleString('pt-BR') : '—'
const decimal = v => Number.isFinite(v) ? v.toLocaleString('pt-BR',{maximumFractionDigits:1}) : '—'
const label = p => p?.nome || `Pokémon #${p?.speciesId ?? '?'}`

export default function HuntPanel({ accounts, activeAccount, profiles, onOpenGame }) {
  const [comparison,setComparison]=useState(null),[compareBusy,setCompareBusy]=useState(false),[compareProgress,setCompareProgress]=useState('')
  const comparisonWorker=useRef(null),comparisonTimer=useRef(null)
  const cancelComparison=useCallback(()=>{comparisonWorker.current?.terminate();comparisonWorker.current=null;clearTimeout(comparisonTimer.current);setCompareBusy(false)},[])
  const [tourRequest,setTourRequest]=useState(0)
  const [bonusClock,setBonusClock]=useState(Date.now())
  useEffect(()=>{const timer=setInterval(()=>setBonusClock(Date.now()),1000);return()=>clearInterval(timer)},[])
  const bonusRefreshPending=useRef(false)
  const [account, setAccount] = useState(activeAccount || accounts[0]?.id || 1)
  const [snapshot, setSnapshot] = useState(() => load(activeAccount || accounts[0]?.id || 1))
  const [selected, setSelected] = useState('')
  const [manualTypes, setManualTypes] = useState(null)
  const [goal, setGoal] = useState('xp')
  const [query, setQuery] = useState('')
  const [pokemonQuery, setPokemonQuery] = useState('')
  const [ownedLimit,setOwnedLimit]=useState(100)
  const [onlyUnlocked, setOnlyUnlocked] = useState(true)
  const [onlyFour, setOnlyFour] = useState(false)
  const [map,setMap]=useState('all')
  const [detailsOpen,setDetailsOpen]=useState(false)
  const [view, setView] = useState('hunts')
  const [simulations,setSimulations]=useState({})
  const [simBusy,setSimBusy]=useState(false)
  const [safeOnly,setSafeOnly]=useState(false)
  const [busy, setBusy] = useState(false)
  const [fresh,setFresh]=useState(false)
  const [opening, setOpening] = useState(false)
  const [travel, setTravel] = useState('')
  const [imageFailed,setImageFailed]=useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('Última leitura salva; atualize para conferir a sessão atual.')
  const request = useRef(null), timeout = useRef(null)
  const openingId = useRef(null), openGame = useRef(onOpenGame)
  const openingTimer=useRef(null)
  const travelRequest=useRef(null),travelTimer=useRef(null)
  useEffect(()=>{openGame.current=onOpenGame},[onOpenGame])

  const refresh=useCallback(() => {
    if(request.current)return
    const bridge = window.chrome?.webview
    if (!bridge) { setError('Abra o aplicativo Windows para ler a conta do jogo.'); return }
    const id = `${account}-${Date.now()}-${Math.random().toString(36).slice(2)}`
    request.current = id; setBusy(true); setError('')
    clearTimeout(timeout.current)
    timeout.current = setTimeout(() => { request.current = null; setBusy(false); setFresh(false); setError('A leitura não terminou. Abra o jogo desta conta, recarregue e tente novamente.') }, 40000)
    bridge.postMessage({ type:'gpokefarm:hunt-read', accountId:Number(account), requestId:id })
  },[account])
  useEffect(() => {
    const bridge = window.chrome?.webview
    function onMessage(event) {
      const data = event.data
      if(data?.type==='gpokefarm:hunt-xp-changed'&&Number(data.accountId)===Number(account)){
        if(request.current)bonusRefreshPending.current=true;else refresh()
        return
      }
      if(data?.type==='gpokefarm:hunt-travel'&&Number(data.accountId)===Number(account)&&data.requestId===travelRequest.current){
        clearTimeout(travelTimer.current);travelRequest.current=null;setTravel('')
        if(data.success)openGame.current?.(Number(account))
        else setError(data.error||'O jogo não confirmou a mudança de hunt.')
        return
      }
      if (data?.type === 'gpokefarm:hunt-opened' && Number(data.accountId) === Number(account) &&
          String(data.pokemonId) === openingId.current) {
        clearTimeout(openingTimer.current);openingId.current = null; setOpening(false)
        if (data.success) openGame.current?.(Number(account))
        else setError(data.error || 'Não foi possível abrir a ficha no jogo.')
        return
      }
      if (data?.type !== 'gpokefarm:hunt-snapshot' || Number(data.accountId) !== Number(account) || data.requestId !== request.current) return
      clearTimeout(timeout.current); request.current = null; setBusy(false)
      if (data.error) { setFresh(false);setError(data.error); return }
      const s = data.snapshot
      if (s?.version !== 1 || !Array.isArray(s.pokemons) || !Array.isArray(s.hunts) || !Array.isArray(s.species)) { setFresh(false);setError('A estrutura recebida do jogo não foi reconhecida.'); return }
      setSnapshot(s)
      if(bonusRefreshPending.current){bonusRefreshPending.current=false;setTimeout(refresh,0)}
      setFresh(true)
      setNotice(`Pokémon atualizados da conta · ${s.coverage?.missingSpeciesIds?.length?`${s.coverage.missingSpeciesIds.length} espécies sem catálogo completo · `:''}${s.bonusXp?'XP com bônus total recebido do servidor':'Bônus total de XP não recebido; confira a ajuda'} · atualização a cada 15 segundos.`)
      saveHuntSnapshot(account,s).then(()=>{try{localStorage.removeItem(cacheKey(account))}catch{}}).catch(()=>setNotice('Leitura concluída; não foi possível salvar o cache local.'))
    }
    bridge?.addEventListener('message', onMessage)
    return () => { bridge?.removeEventListener('message', onMessage); clearTimeout(timeout.current); clearTimeout(travelTimer.current);clearTimeout(openingTimer.current); travelRequest.current=null; request.current = null; openingId.current = null }
  }, [account,refresh])
  useEffect(() => {
    let cancelled=false;
    setSnapshot(load(account)); setSelected(''); setManualTypes(null); setError(''); setBusy(false);setFresh(false)
    setOpening(false); openingId.current = null
    setTravel('');travelRequest.current=null;clearTimeout(travelTimer.current)
    setNotice('Última leitura salva; atualize para conferir a sessão atual.')
    refresh()
    loadHuntSnapshot(account).then(saved=>{if(!cancelled&&saved?.version===1&&Array.isArray(saved.species)&&Array.isArray(saved.pokemons)&&Array.isArray(saved.hunts))setSnapshot(current=>(current?.readAt||0)>=(saved.readAt||0)?current:saved)}).catch(()=>{})
    return()=>{cancelled=true}
  }, [account,refresh])
  useEffect(() => {
    if (!accounts.some(a => Number(a.id) === Number(account))) setAccount(accounts[0]?.id || 1)
  }, [accounts, account])
  useEffect(()=>{
    const timer=setInterval(()=>{if(!document.hidden)refresh()},15000)
    return()=>clearInterval(timer)
  },[refresh])
  useEffect(()=>{cancelComparison();setComparison(null);return cancelComparison},[account,cancelComparison])
  const species = useMemo(() => new Map((snapshot?.species || []).map(s => [s.pokeId, s])), [snapshot])
  const owned = snapshot?.pokemons || []
  const chosen = owned.find(p => String(p.id) === selected) || owned.find(p => String(p.id) === String(snapshot?.player?.activeId)) || owned[0]
  const comparingPokemon=!!chosen&&String(chosen.id)!==String(snapshot?.player?.activeId)
  useEffect(()=>setImageFailed(false),[chosen?.id,chosen?.sprite])
  const referenceImage=Number.isInteger(chosen?.speciesId)&&chosen.speciesId>0&&chosen.speciesId<=1025
    ? `https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/${chosen.shiny?'shiny/':''}${chosen.speciesId}.png` : null
  const sprite=chosen?.sprite||referenceImage
  const attacks = useMemo(()=>availableAttacks(chosen, species.get(chosen?.speciesId)),[chosen,species])
  const realAttackTypes=useMemo(()=>normalizeTypes(attacks.map(a=>a.type)),[attacks])
  const attackTypes = useMemo(()=>manualTypes ?? normalizeTypes(attacks.map(a => a.type)),[manualTypes,attacks])
  const ownTypes = normalizeTypes(chosen?.tipos?.length ? chosen.tipos : [species.get(chosen?.speciesId)?.type1,species.get(chosen?.speciesId)?.type2])
  const scopedSnapshot=useMemo(()=>snapshot?{...snapshot,hunts:huntsForPokemon(snapshot,chosen,map)}:null,[snapshot,chosen,map])
  const ranked = useMemo(() => rankHunts(scopedSnapshot, realAttackTypes, goal, onlyUnlocked), [scopedSnapshot, realAttackTypes, goal, onlyUnlocked])
  const rows = ranked.filter(h => (!onlyFour || h.coverage > 0) && `${h.nome || h.name} ${h.regiao || ''} ${h.targets.map(t => t.name).join(' ')}`.toLowerCase().includes(query.toLowerCase()))
  const collection = useMemo(() => view==='collection'?rankCollection(scopedSnapshot,onlyUnlocked):[],[scopedSnapshot,onlyUnlocked,view])
  const targets = useMemo(() => (scopedSnapshot?.species || []).filter(s=>scopedSnapshot.hunts.some(h=>h.especies.some(e=>e.pokeId===s.pokeId))).map(s => ({ ...s, match:bestMatch(attackTypes,[s.type1,s.type2],scopedSnapshot?.table) }))
    .filter(s => s.match && (!onlyFour || s.match.factor >= 4) && s.name?.toLowerCase().includes(query.toLowerCase()))
    .sort((a,b) => b.match.factor - a.match.factor || a.name.localeCompare(b.name)), [scopedSnapshot, attackTypes, query, onlyFour])

  useEffect(()=>{
    setSimulations({})
    if(!scopedSnapshot||!chosen){setSimBusy(false);return}
    setSimBusy(true)
    let worker,timer
    const fail=()=>{clearTimeout(timer);worker?.terminate();setSimBusy(false);setError('Não foi possível calcular os combates. Atualize a leitura.')}
    try {
      worker=new Worker(new URL('../hunt/simulation.worker.mjs',import.meta.url),{type:'module'})
      timer=setTimeout(fail,12000)
      worker.onmessage=({data})=>{clearTimeout(timer);setSimulations(data.results||{});setSimBusy(false);if(data.error)setError(data.error);worker.terminate()}
      worker.onerror=fail;worker.onmessageerror=fail
      worker.postMessage({id:1,snapshot:scopedSnapshot,pokemon:chosen})
    }catch{fail()}
    return()=>{clearTimeout(timer);worker?.terminate()}
  },[scopedSnapshot,chosen])
  const xpBonus=currentXpBonus(snapshot?.bonusXp,bonusClock)
  const simpleRows=rows.map(h=>({...h,simulation:adjustXpProjection(simulations[h.slug],snapshot?.bonusXp,bonusClock),rates:h.rates&&xpBonus?{...h.rates,xpPokemonPerKill:h.rates.xpPokemonPerKill*xpBonus.pk/snapshot.bonusXp.pk,xpTreinadorPerKill:h.rates.xpTreinadorPerKill*xpBonus.tr/snapshot.bonusXp.tr}:h.rates})).filter(h=>!safeOnly||(h.simulation?.status==='ok'&&h.simulation.worstHitPct<100&&h.simulation.lossPct<100)).sort((a,b)=>{
    if(goal==='coverage')return b.coverage-a.coverage
    const key=goal==='gold'?'goldH':goal==='trainer'?'xpTreinadorH':goal==='kills'?'killsH':'xpPokemonH'
    return (b.simulation?.[key]??-1)-(a.simulation?.[key]??-1)
  })
  const best=simpleRows.find(h=>h.simulation?.status==='ok'&&Number.isFinite(h.simulation.xpPokemonH)&&h.simulation.xpPokemonH>0&&h.simulation.lossPct<100&&h.simulation.worstHitPct<100)
  const calculationProblem = !simBusy ? simpleRows.find(row=>row.simulation?.status==='missing')?.simulation?.reason || (!snapshot?.cataloguePrepared ? snapshot?.catalogueError : null) : null
  const riskClass=m=>!m||m.status==='missing'?'unknown':m.status==='unviable'||m.worstHitPct>=100||m.lossPct>=100?'high':m.worstHitPct>=50?'medium':'low'
  const imageOf=id=>Number.isInteger(id)&&id>0&&id<=1025?`https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/${id}.png`:null

  function compareCollection(){
    if(!fresh||busy||!snapshot?.pokemons?.length){setError('Atualize a conta antes de comparar a coleção.');return}
    cancelComparison();setComparison(null);setCompareBusy(true);setCompareProgress(`0/${owned.length}`)
    try{
      const worker=new Worker(new URL('../hunt/collectionXp.worker.mjs',import.meta.url),{type:'module'})
      comparisonWorker.current=worker
      const fail=()=>{cancelComparison();setError('A comparação não terminou. Tente um mapa específico ou atualize a conta.')}
      comparisonTimer.current=setTimeout(fail,120000)
      worker.onerror=fail;worker.onmessageerror=fail
      worker.onmessage=({data})=>{
        if(comparisonWorker.current!==worker)return
        if(data.error){cancelComparison();setError(data.error);return}
        if(data.progress!==undefined)setCompareProgress(`${data.progress}/${data.total}`)
        if(data.done){setComparison({...data,readAt:snapshot.readAt,bonusXp:snapshot.bonusXp,map});cancelComparison()}
      }
      worker.postMessage({snapshot,map})
    }catch{cancelComparison();setError('Não foi possível iniciar a comparação. Atualize a conta.')}
  }
  const collectionBest=comparison?.rows?.[0]
  const collectionProjection=collectionBest?adjustXpProjection(collectionBest.simulation,comparison?.bonusXp,bonusClock):null
  function useCollectionBest(){
    if(!collectionBest)return
    if(!owned.some(p=>String(p.id)===collectionBest.pokemonId)){setError('Este Pokémon não está na leitura atual. Compare novamente.');return}
    setSelected(collectionBest.pokemonId);setMap(collectionBest.hunt.regiao);setGoal('xp');setQuery('');setOnlyFour(false);setManualTypes(null)
  }

  function download() {
    if (!snapshot) return
    const url = URL.createObjectURL(new Blob([JSON.stringify(snapshot,null,2)], { type:'application/json' }))
    const a = document.createElement('a'); a.href = url; a.download = `POKETRAINER_hunt_conta-${account}.json`; a.click()
    setTimeout(() => URL.revokeObjectURL(url),1000)
  }
  function showInGame() {
    if (!chosen || !window.chrome?.webview) { setError('Abra o aplicativo Windows para visualizar a ficha no jogo.'); return }
    openingId.current = String(chosen.id); setOpening(true); setError('')
    clearTimeout(openingTimer.current)
    openingTimer.current=setTimeout(()=>{openingId.current=null;setOpening(false);setError('O jogo não respondeu ao pedido de ficha. Tente novamente.')},10000)
    window.chrome.webview.postMessage({ type:'gpokefarm:hunt-open-pokemon', accountId:Number(account), pokemonId:String(chosen.id) })
  }
  function goToHunt(hunt){
    if(comparingPokemon){setError('A projeção usa um Pokémon diferente do que está em campo. Ative o Pokémon no jogo e atualize a leitura antes de viajar.');return}
    if(!fresh||busy){setError('Aguarde uma leitura atual da conta antes de trocar de hunt.');return}
    if(!window.chrome?.webview){setError('Abra o aplicativo Windows para ir até a hunt.');return}
    if(Number(hunt.nivel)>Number(snapshot?.player?.level)){setError('O nível do treinador não libera esta hunt.');return}
    const id=`travel-${account}-${Date.now()}`
    travelRequest.current=id;setTravel(hunt.slug);setError('')
    clearTimeout(travelTimer.current)
    travelTimer.current=setTimeout(()=>{travelRequest.current=null;setTravel('');setError('Sem confirmação do jogo. Confira a conexão e atualize a leitura.')},28000)
    window.chrome.webview.postMessage({type:'gpokefarm:hunt-go',accountId:Number(account),slug:hunt.slug,requestId:id})
  }
  return <section className="hunt-page hunt-simple hunt-v2"><HuntTour key={tourRequest} restartKey={tourRequest}/>
    <div className="hunt-layout"><aside className="hunt-box hunt-team">
      <h2><span className="hunt-step">1</span> Seu Pokémon</h2>
      <label>Conta<select value={account} onChange={e=>setAccount(Number(e.target.value))}>{accounts.map(a=><option key={a.id} value={a.id}>Conta {a.id} · {profiles[a.id]?.trainer||a.name||'Jogador'}</option>)}</select></label>
      <div className="hunt-trainer"><strong>{snapshot?.player?.nome||snapshot?.player?.nick||profiles[account]?.trainer||'Aguardando leitura'}</strong><span>Treinador Nv. {number(snapshot?.player?.level)} · {owned.length} Pokémon</span></div>

      <section className="hunt-collection-compare" aria-label="Comparar XP da coleção"><button className="hunt-find-xp" onClick={compareCollection} disabled={compareBusy||busy||!fresh||!owned.length}>{compareBusy?`Comparando ${compareProgress}…`:'Encontrar melhor XP da coleção'}</button>{compareBusy&&<button className="hunt-cancel-compare" onClick={cancelComparison}>Cancelar comparação</button>}</section>
      {chosen?<><button className="hunt-selected-card" onClick={()=>setDetailsOpen(v=>!v)} aria-expanded={detailsOpen} title="Clique para ver a ficha completa"><div className="hunt-pokemon-portrait">{sprite&&!imageFailed?<img src={sprite} alt={label(chosen)} onError={()=>setImageFailed(true)}/>:<span className="hunt-pokeball"/>}</div><span><b>{label(chosen)}</b><small>Nv. <strong>{number(chosen.level)}</strong> {chosen.shiny?'· Shiny':''}</small><span className="hunt-detected">{ownTypes.map(t=><span key={t}>{TYPE_NAMES[t]}</span>)}</span><small>{String(chosen.id)===String(snapshot?.player?.activeId)?'Em campo no jogo':`Comparação · em campo: ${label(owned.find(p=>String(p.id)===String(snapshot?.player?.activeId)))}`}</small><small>{detailsOpen?'Fechar ficha ↑':'Ver ficha e golpes ↓'}</small></span></button>
      <div className="hunt-mini-stats">{[['hp','HP'],['atk','ATK'],['def','DEF'],['spAtk','SP.ATK'],['spDef','SP.DEF'],['speed','SPD']].map(([k,title])=><div key={k}><small>{title}</small><b>{number(chosen.stats?.[k])}</b><small>IV {number(chosen.ivs?.[k])}</small></div>)}</div>
      {detailsOpen&&<div className="hunt-inline-details"><p>Potência <b>{number(chosen.potencia)}</b> · Qualidade <b>{chosen.quality??chosen.qualidade??'—'}</b></p><p>HP de combate <b>{number(chosen.maxHp)}</b> · Poder <b>{number(chosen.poder)}</b></p><table><thead><tr><th>Base</th><th>Espécie</th></tr></thead><tbody>{[['HP','baseHp'],['ATK','baseAtk'],['DEF','baseDef'],['SP.ATK','baseSpAtk'],['SP.DEF','baseSpDef'],['SPD','baseSpeed']].map(([k,base])=><tr key={k}><td>{k}</td><td>{number(species.get(chosen.speciesId)?.[base])}</td></tr>)}</tbody></table><b>Golpes lidos automaticamente</b><div className="hunt-move-list">{attacks.map((a,i)=><span key={i}><b>{a.name}</b> · {TYPE_NAMES[a.type]}</span>)}</div><button className="hunt-open-game" onClick={showInGame} disabled={opening}><ExternalLink size={13}/>{opening?'Abrindo…':'Ficha no jogo'}</button></div>}</>:<p className="hunt-empty">Entre no jogo desta conta. A leitura é automática.</p>}
      {comparison&&<div className="hunt-collection-result" role="status">{collectionBest?<><small>MELHOR PROJEÇÃO ENCONTRADA</small><b>{collectionBest.pokemonName}</b><span>{collectionBest.hunt.nome||collectionBest.hunt.name} · {compact(collectionProjection?.xpPokemonH)} XP/h estimado</span><button onClick={useCollectionBest}>Usar na comparação →</button></>:<p>Nenhum resultado viável com XP calculável. Confira os atributos, o mapa e as hunts liberadas.</p>}<small>{comparison.total} Pokémon · {comparison.checked} combinações · {comparison.missing} sem dados completos · {comparison.excludedRisk} descartadas por risco. Leitura: {new Date(comparison.readAt).toLocaleTimeString('pt-BR')}.</small><small>{comparison.map==='all'?'Todos os mapas':MAPS.find(m=>m.id===comparison.map)?.name} · Hunts liberadas · estimativa, não garantia de ganho.</small></div>}

      <input aria-label="Buscar na coleção" placeholder="Buscar Pokémon…" value={pokemonQuery} onChange={e=>setPokemonQuery(e.target.value)}/>
      <div className="hunt-owned hunt-pokemon-list" aria-label="Pokémon da conta">{owned.filter(p=>label(p).toLowerCase().includes(pokemonQuery.toLowerCase())).slice(0,ownedLimit).map(p=><button key={p.id} className={p.id===chosen?.id?'selected':''} aria-pressed={p.id===chosen?.id} title={`${label(p)} · Nv. ${number(p.level)}`} onClick={()=>{setSelected(String(p.id));setManualTypes(null);refresh()}}>{(p.sprite||imageOf(p.speciesId))&&<img src={p.sprite||imageOf(p.speciesId)} alt="" loading="lazy" onError={e=>{e.currentTarget.style.display='none'}}/>}<span className="hunt-compact-name">{p.shiny?'✦ ':''}{label(p)}</span></button>)}</div>
      {owned.filter(p=>label(p).toLowerCase().includes(pokemonQuery.toLowerCase())).length>ownedLimit&&<button className="hunt-more-owned" onClick={()=>setOwnedLimit(n=>n+100)}>Mostrar mais Pokémon</button>}
      <small className="hunt-help">Nada para colar: os dados vêm da sua sessão. Clique no Pokémon para abrir a ficha.</small>
    </aside><main className="hunt-results">    <header className="hunt-hero"><div><h1>Onde caçar?</h1><p>Escolha seu Pokémon, o mapa e compare o rendimento.</p></div><div className="hunt-hero-actions"><button className="hunt-primary" onClick={refresh} disabled={busy}><RefreshCw size={14} className={busy?'gpm-spin':''}/>{busy?'Lendo conta…':'Atualizar conta'}</button><button type="button" className="hunt-help-trigger" onClick={()=>setTourRequest(v=>v+1)} aria-label="Como usar o hunt">Como usar?</button></div></header>
    <div className="hunt-note" role="status">{error||notice}{snapshot&&<span> · {new Date(snapshot.readAt).toLocaleTimeString('pt-BR')}</span>}</div>
    <section className="hunt-xp-bonuses" aria-label="Bônus de XP da conta"><header><b>Bônus de XP {fresh?'ao vivo':'da leitura salva'}</b><span>Multiplicadores, sem somar porcentagens</span></header>{xpBonus?<><div className="hunt-xp-totals"><strong>Treinador <em>+{decimal((xpBonus.tr-1)*100)}%</em><small>×{xpBonus.tr.toLocaleString('pt-BR',{maximumFractionDigits:4})}</small></strong><strong>Pokémon <em>+{decimal((xpBonus.pk-1)*100)}%</em><small>×{xpBonus.pk.toLocaleString('pt-BR',{maximumFractionDigits:4})}</small></strong></div><details className="hunt-bonus-details"><summary>Ver bônus e cálculo</summary><div className="hunt-xp-parts">{xpBonus.parts.map((part,index)=><div key={`${part.id}-${index}`} className={part.active?'':'expired'}><b>{XP_BONUS_NAMES[part.id]||part.id}</b><span>{part.active?`Treinador +${decimal(((part.tr||1)-1)*100)}% / Pokémon +${decimal(((part.pk||1)-1)*100)}%`:'Encerrado'}</span><small>{part.active?(part.expiresAt>0?`${Math.floor((part.expiresAt-bonusClock)/3600000)}h ${Math.floor((part.expiresAt-bonusClock)%3600000/60000)}m`:'Ativo'):'Fora do cálculo'}</small></div>)}</div><small>O XP/h estimado já inclui estes fatores uma vez. O XP real da sessão já vem com os bônus. Boosts recebidos atualizam a leitura; os prazos são acompanhados a cada segundo.</small></details></>:<p>Total do servidor indisponível. Estimativa parcial; atualize a conta para confirmar os boosts.</p>}</section>
    {fresh&&snapshot?.measurement&&<section className="hunt-live-measurement"><b>Medição real da hunt atual</b>{snapshot.measurement.huntSlug&&!snapshot.player?.noCentro&&String(snapshot.measurement.pokemonId)===String(chosen?.id)?<><span>{number(snapshot.measurement.kills)} abates · {compact(snapshot.measurement.xpPokemon)} XP Pokémon · {compact(snapshot.measurement.xpTreinador)} XP treinador · {compact(snapshot.measurement.gold)} ouro recebido</span><strong>{snapshot.measurement.elapsedMs>=60000?`${compact(snapshot.measurement.xpPokemon*3600000/snapshot.measurement.elapsedMs)} XP/h · ${compact(snapshot.measurement.gold*3600000/snapshot.measurement.elapsedMs)} ouro/h`:'Coletando: a taxa por hora aparece após 1 minuto.'}</strong><details className="hunt-live-info"><summary>Sobre a medição</summary><p>Somente recompensas de abates observados, sem compras/vendas. Reinicia ao trocar a hunt, o Pokémon ativo ou reconectar. A tabela abaixo é uma estimativa.</p></details></>:<span>O Pokémon selecionado está em comparação. A medição real acompanha somente o Pokémon ativo caçando no jogo.</span>}</section>}
<h2 className="hunt-section-heading"><span className="hunt-step">2</span> Destinos e rendimento</h2>
      <div className="hunt-goals">{[['xp','XP Pokémon/h'],['trainer','XP treinador/h'],['gold','Ouro/h'],['kills','Abates/h'],['coverage','Vantagem ×4']].map(([id,text])=><button key={id} className={goal===id?'selected':''} onClick={()=>setGoal(id)}>{text}</button>)}<label><input type="checkbox" checked={onlyUnlocked} onChange={e=>setOnlyUnlocked(e.target.checked)}/> Só hunts liberadas</label></div>
      <div className="hunt-map-tabs" aria-label="Mapa"><button className={map==='all'?'selected':''} onClick={()=>setMap('all')}>Todos</button>{MAPS.map(m=><button key={m.id} className={map===m.id?'selected':''} aria-pressed={map===m.id} title={`Nível ${number(m.level)}${Number(chosen?.level)<m.level?' · Seu Pokémon ainda não tem nível':''}`} onClick={()=>setMap(m.id)}>{m.name}<small>Nv. {number(m.level)}{Number(chosen?.level)<m.level?' 🔒':''}</small></button>)}</div>
      {comparingPokemon&&<div className="hunt-comparison-warning" role="status"><b>Modo de comparação</b><p>Esta projeção usa {label(chosen)}, que não está em campo. Ative esse Pokémon no jogo e atualize a conta antes de usar Ir caçar.</p><button onClick={showInGame} disabled={opening}>{opening?"Abrindo…":"Abrir ficha no jogo"}</button></div>}
      {best?<div className="hunt-best" title="Melhor projeção entre as opções viáveis do filtro"><span className="hunt-crown" aria-hidden="true">♛</span><div className="hunt-best-copy"><b>{best.nome||best.name}</b><small>{MAPS.find(m=>m.id===best.regiao)?.name||best.regiao} · Nv. {number(best.nivel)}</small></div><div className="hunt-best-rates"><strong>{compact(best.simulation.xpPokemonH)} XP/h</strong><small>{compact(best.simulation.goldH)} ouro/h · {number(best.simulation.killsH)} abates/h</small></div><button className="hunt-go-button" disabled={!fresh||busy||!!travel||comparingPokemon} onClick={()=>goToHunt(best)}>Ir caçar →</button></div>:<p className="hunt-simple-status" role="status">{simBusy?'Calculando com os atributos do seu Pokémon…':!chosen?'Aguardando a leitura do Pokémon.':calculationProblem || 'Nenhuma recomendação segura encontrada. Confira os dados, o mapa e o risco nas linhas abaixo.'}</p>}
      <div className="hunt-filters"><label><Search size={13}/><input placeholder="Buscar hunt ou Pokémon…" value={query} onChange={e=>setQuery(e.target.value)}/></label><label><input type="checkbox" checked={safeOnly} onChange={e=>setSafeOnly(e.target.checked)}/> Menor risco</label><label><input type="checkbox" checked={onlyFour} onChange={e=>setOnlyFour(e.target.checked)}/> Só ×4</label></div>
      {simpleRows.length>0&&<p className="hunt-results-count">{Math.min(10,simpleRows.length)} de {simpleRows.length} opções · melhores resultados dos filtros selecionados</p>}
      <div className="hunt-table-wrap"><table><thead><tr><th>#</th><th>Hunt</th><th title="Estimativa para o Pokémon selecionado, com recompensas por abate e bônus recebidos da conta; treinador abaixo">XP/h estimado</th><th title="Abates estimados por hora, incluindo luta, deslocamento e pausa de onda">Abates/h</th><th title="Tempo médio estimado em combate contra um selvagem">Mata em</th><th title="Pior golpe do selvagem em % do seu HP. Não é chance de morrer.">Risco ⓘ</th><th>Ouro/h estimado</th><th></th></tr></thead><tbody>{simpleRows.slice(0,10).map((h,i)=>{const m=h.simulation,first=h.targets[0],image=imageOf(first?.id);return <tr key={h.slug} className={h.slug===best?.slug?'hunt-best-row':''}><td>{h.slug===best?.slug?'♛':i+1}</td><td><div className="hunt-row-title">{image&&<img src={image} alt="" loading="lazy" onError={e=>{e.currentTarget.style.display='none'}}/>}<div><b>{h.nome||h.name||h.slug}</b><small className="hunt-target-level">Nv. <strong>{number(h.nivel)}</strong> · {MAPS.find(r=>r.id===h.regiao)?.name||h.regiao}</small><span className="hunt-effectiveness" title="Efetividade por tipo dos golpes lidos; não é um multiplicador fixo de dano nem de XP.">{huntEffectivenessLabel(h)}</span></div></div><details className="hunt-row-detail"><summary>Ver combate</summary><p>{m?.reason||`${m?.move||'Golpe não identificado'} · Perda média de ${decimal(m?.lossPct)}% do HP por abate, sem cura.`}</p>{h.rates&&<p>Por abate: {compact(h.rates.xpPokemonPerKill)} XP Pokémon · {compact(h.rates.xpTreinadorPerKill)} XP treinador · {compact(h.rates.goldPerKill)} ouro. {h.rates.bonusSource==='total-servidor'?'Bônus total da conta aplicado.':'Bônus parcial disponível.'}</p>}{h.targets.map((t,j)=><div key={j}>{t.name} · {t.match?`${TYPE_NAMES[t.match.attack]} ×${t.match.factor}`:'Sem dados'}</div>)}</details></td><td><b className="hunt-xp-value">{compact(m?.xpPokemonH)}</b><small title="XP do treinador por hora">{compact(m?.xpTreinadorH)} treinador</small></td><td>{number(m?.killsH)}</td><td>{Number.isFinite(m?.seconds)?`${decimal(m.seconds)} s`:'—'}</td><td><span className={`hunt-risk ${riskClass(m)}`} title={m?.reason||`Pior golpe: ${decimal(m?.worstHitPct)}% do seu HP. Perda média por abate: ${decimal(m?.lossPct)}%. Um selvagem por vez, sem cura.`}>{m?.status==='unviable'?'Inviável':Number.isFinite(m?.worstHitPct)?`${decimal(m.worstHitPct)}%`:'—'}</span></td><td><b className="hunt-gold-value">{compact(m?.goldH)}</b></td><td><button className="hunt-go-button" disabled={!fresh||busy||!!travel||comparingPokemon||Number(h.nivel)>Number(snapshot?.player?.level)} onClick={()=>goToHunt(h)}>{travel===h.slug?'Aguardando jogo…':snapshot?.player?.huntSlug===h.slug?'Atual':'Ir caçar →'}</button></td></tr>})}</tbody></table>{!simpleRows.length&&<p className="hunt-empty">Nenhuma hunt para este mapa, nível e filtros. Tente outro mapa ou desmarque os filtros.</p>}{simBusy&&<p className="hunt-simple-status">Calculando combates…</p>}</div>
      <p className="hunt-reading-tip">Dica: comece com risco verde. Quanto menor o tempo para matar, maior tende a ser o rendimento. Passe o mouse em “Risco” para ver a explicação.</p>
      <details className="hunt-model-help"><summary>Como ler os números e opções avançadas</summary><p><b>XP/h e ouro/h:</b> projeções para este Pokémon, usando os bônus incluídos na leitura do jogo. Não são ganhos garantidos.</p><p><b>Abates/h:</b> inclui luta, deslocamento e pausa entre ondas. <b>Mata em:</b> só o tempo em combate.</p><p><b>Risco:</b> maior golpe do selvagem dividido pelo HP máximo de combate. Vermelho indica golpe ou perda média por abate de pelo menos 100%. “Menor risco” esconde essas hunts; não garante sobrevivência.</p><p>Modelo de um selvagem por vez, IV 16, qualidade 1 e potência 1. Recargas continuam entre abates simulados. Não considera vários inimigos juntos, cura, mortes, AoE, bicicleta, crítico ou bônus de dano de eventos/ginásios. Números ausentes ficam como —.</p><div className="hunt-detected">{attackTypes.map(t=><span key={t}>{TYPE_NAMES[t]}</span>)}</div><p>Os botões abaixo simulam vantagens na comparação por espécie. A tabela de hunts e o filtro ×4 usam somente os tipos dos golpes lidos do Pokémon. O cálculo de combate também usa os golpes automáticos.</p><div className="hunt-types">{TYPES.map(t=><button key={t} aria-pressed={attackTypes.includes(t)} className={attackTypes.includes(t)?'selected':''} onClick={()=>setManualTypes(old=>{const values=old??attackTypes;return values.includes(t)?values.filter(v=>v!==t):[...values,t]})}>{TYPE_NAMES[t]}</button>)}<button onClick={()=>setManualTypes(null)}>Automático</button></div><label className="hunt-extra-views">Outras comparações <select value={view} onChange={e=>setView(e.target.value)}><option value="hunts">Recolher</option><option value="collection">Cobertura da coleção</option><option value="species">Vantagens por espécie</option></select></label>{view==='collection'&&<div className="hunt-owned">{collection.filter(p=>(map==='all'||Number(p.level)>=MAPS.find(m=>m.id===map)?.level)&&(!onlyFour||p.coverage>0)).slice(0,100).map(p=><button key={p.id} onClick={()=>{setSelected(String(p.id));setManualTypes(null);refresh();setView('hunts')}}><span>{label(p)} · Nv. {number(p.level)}</span><b>{p.coverage===null?'—':`${Math.round(p.coverage*100)}% ×4`}</b></button>)}<p>Cobertura de tipos ponderada pelos spawns; não é ranking de XP.</p></div>}{view==='species'&&<div className="hunt-species">{targets.slice(0,150).map(p=><article key={p.pokeId}><b>{p.name}</b><span>{TYPE_NAMES[p.match.attack]} ×{p.match.factor}</span></article>)}</div>}<button className="hunt-secondary" onClick={download} disabled={!snapshot}><Download size={12}/> Exportar leitura</button><p>{snapshot?.estimateError||snapshot?.catalogueError||''}</p></details>
    </main></div>
  </section>
}
