import { useEffect, useRef, useState } from 'react'
import { GitFork, RefreshCw, Search } from 'lucide-react'
import { evolutionFamily, evolutionCatalogue, normalizeSpeciesName } from '../evolution.mjs'
const num=n=>Number.isFinite(n)?n.toLocaleString('pt-BR'):'—'
const statNames=[['baseHp','HP'],['baseAtk','ATK'],['baseDef','DEF'],['baseSpAtk','SP.ATK'],['baseSpDef','SP.DEF'],['baseSpeed','SPD']]
function Portrait({node}){
  const[failed,setFailed]=useState(false)
  useEffect(()=>setFailed(false),[node.pokeId,node.sprite])
  return <div className="evo-portrait">{node.sprite&&!failed?<img src={node.sprite} alt={node.name} loading="lazy" onError={()=>setFailed(true)}/>:<GitFork size={26}/>}</div>
}
export default function EvolutionContent(){
  const[data,setData]=useState(null),[selected,setSelected]=useState(null),[search,setSearch]=useState(''),[busy,setBusy]=useState(false),[error,setError]=useState(''),[warning,setWarning]=useState(''),[lastQuery,setLastQuery]=useState('')
  const request=useRef(null),timer=useRef(null)
  const read=name=>{
    const query=String(name||'').trim().slice(0,80)
    if(!query||busy)return
    const bridge=window.chrome?.webview
    if(!bridge){setError('Abra o aplicativo Windows para consultar o catálogo do jogo.');return}
    const requestId=`evo:${crypto.randomUUID()}:0`
    request.current={id:requestId,name:query};clearTimeout(timer.current);setBusy(true);setError('');setSearch(query);setLastQuery(query);setSelected(null)
    timer.current=setTimeout(()=>{request.current=null;setBusy(false);setError('O catálogo demorou para responder. Tente buscar novamente.')},43000)
    bridge.postMessage({type:'gpokefarm:evo-read',requestId,name:query})
  }
  useEffect(()=>{
    const bridge=window.chrome?.webview
    const receive=e=>{
      const m=e.data,pending=request.current
      if(m?.type!=='gpokefarm:hunt-snapshot'||!pending||m.requestId!==pending.id)return
      clearTimeout(timer.current);request.current=null;setBusy(false)
      if(m.error||!m.snapshot?.evolution){setError(m.error||'O catálogo não ficou disponível. Tente buscar novamente.');return}
      setData(m.snapshot.evolution);setSelected(m.snapshot.evolution.selectedSpecies||null)
      setWarning(m.snapshot.catalogueError||'');setLastQuery(pending.name)
    }
    bridge?.addEventListener('message',receive)
    return()=>{bridge?.removeEventListener('message',receive);clearTimeout(timer.current);request.current=null}
  },[])
  const family=evolutionFamily(data,selected),catalogue=evolutionCatalogue(data),names=new Map(catalogue.map(s=>[s.pokeId,s.name]))
  const term=normalizeSpeciesName(search),exact=names.get(selected)
  const results=term&&normalizeSpeciesName(exact)!==term?catalogue.filter(s=>normalizeSpeciesName(s.name).includes(term)).slice(0,24):[]
  return <>
    <form className="evo-query-form" onSubmit={event=>{event.preventDefault();read(search)}}>
      <label>Nome do Pokémon<div className="evo-search"><Search size={16}/><input autoComplete="off" maxLength={80} disabled={busy} aria-label="Nome do Pokémon para buscar evoluções" placeholder="Ex.: Mega Metagross ou Charizard" value={search} onChange={e=>setSearch(e.target.value)}/></div></label>
      <button type="submit" className="hub-blue-button" disabled={busy||!search.trim()}>{busy?<RefreshCw size={14} className="gpm-spin"/>:<Search size={14}/>} {busy?'Buscando…':'Buscar evoluções'}</button>
    </form>
    <p className="hub-panel-help">Digite o nome e clique em Buscar evoluções. A consulta mostra as etapas e os requisitos gerais do jogo, sem ler sua equipe ou sua mochila.</p>
    {error&&<p role="alert" className="hub-panel-error">{error}</p>}
    {warning&&<p className="evo-warning">{warning}</p>}
    {data?.warnings?.map((w,i)=><p className="evo-warning" key={i}>{w}</p>)}
    {!!results.length&&<div className="evo-search-results" aria-label="Sugestões de Pokémon">{results.map(s=><button disabled={busy} key={s.pokeId} onClick={()=>read(s.name)}>{s.name}</button>)}</div>}
    {data&&!error&&!busy&&lastQuery&&!selected&&<p className="hub-panel-help" role="status">{results.length?'Escolha o nome completo nas sugestões acima.':`Não encontramos “${lastQuery}”. Confira o nome e tente novamente.`}</p>}
    {selected&&<>
      <div className="evo-family-heading"><b>{exact||'Família evolutiva'}</b><span>{family.nodes.length} formas · catálogo do jogo</span></div>
      <div className="evo-stages">{family.nodes.map(node=><article key={node.pokeId} className={`evo-stage ${selected===node.pokeId?'is-selected':''}`}>
        <small className="evo-stage-number">ETAPA {node.depth+1}</small><Portrait node={node}/><button disabled={busy} className="evo-species-name" onClick={()=>read(node.name)}>{node.name}</button>
        <div className="evo-types">{[node.type1,node.type2].filter(Boolean).map(type=><span key={type}>{type}</span>)}</div>
        <div className="evo-base-stats">{statNames.map(([key,name])=><div key={key}><small>{name}</small><b>{num(node[key])}</b></div>)}</div>
        {family.edges.filter(e=>e.to===node.pokeId).map(edge=><div key={`${edge.from}:${edge.kind}`} className="evo-requirement">
          <b>{names.get(edge.from)} → {node.name}</b>
          <small>{edge.kind==='mega'?'Mega evolução · pedra específica':edge.level!=null?`Nível necessário: ${num(edge.level)}`:'Nível não informado pelo catálogo'}</small>
          <small>{edge.item?.name||'Pedra não identificada no catálogo disponível'}</small>
          {edge.shinyItem?.name&&<small>Se for Shiny: {edge.shinyItem.name}</small>}
          {edge.hasArt===false&&<em>Esta forma não tem arte jogável disponível</em>}
        </div>)}
        {!family.edges.some(e=>e.to===node.pokeId)&&<p className="evo-root">Primeira forma encontrada na linhagem</p>}
      </article>)}</div>
      {!family.edges.length&&<p className="hub-panel-help">Nenhuma outra evolução ligada a esta espécie foi encontrada no catálogo.</p>}
      <p className="hub-panel-help evo-footnote">Bases antes de IV, qualidade e refino. Variantes de Orre não são repetidas como novas etapas. Formas alternativas e Megas diferentes continuam separadas.</p>
    </>}
    {busy&&<div className="evo-loading" role="status"><RefreshCw size={23} className="gpm-spin"/><b>Buscando {lastQuery||'evoluções'} no catálogo…</b><span>A primeira consulta pode levar alguns segundos.</span></div>}
    {!data&&!busy&&!error&&<div className="evo-empty"><GitFork size={34}/><b>Qual evolução você quer consultar?</b><span>Informe o nome de um Pokémon para começar.</span></div>}
  </>
}
